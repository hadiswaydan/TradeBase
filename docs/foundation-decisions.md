# Foundation decisions

Technical choices that every module depends on. Changing one later means touching every module,
so they are settled before the first line of code. They complement the domain decisions in
[domain-decisions.md](domain-decisions.md).

Status: **accepted.** In every section, the recommendation is the decision.

---

## F1. Business outcomes: results or exceptions?

**The problem.** "Not enough stock", "quote has changed", "SKU already taken" and "order can't be
cancelled" are not bugs. They are normal answers the system gives many times a day. How does a
use case tell its caller about them?

| Option | How it works | Trade-off |
|---|---|---|
| **A. Exceptions everywhere** | `throw new InsufficientStockException()`; middleware turns it into a 4xx response | Familiar, little code. But failure paths are invisible in method signatures, and exceptions are slow and noisy for *expected* outcomes. |
| **B. Result type everywhere** | Every method returns success or a typed error | Explicit, but guard clauses and genuine bugs also become results, which hides real problems. |
| **C. Results for expected outcomes, exceptions for bugs** | Business failures a user can trigger return a result; broken invariants and programming errors throw | Two mechanisms, but each has one clear job. |

**Recommendation: C.**

| Situation | Mechanism | Example |
|---|---|---|
| A user can cause it by acting normally | **Result** with a typed error | Not enough stock, quote superseded, SKU taken, cancelling a confirmed order |
| Only a bug can cause it | **Exception** | A negative quantity reaching a balance, an unknown enum value, a missing dependency |
| The request is malformed | **Validation** before the use case runs (FluentValidation) | Empty product list, quantity of 0 in the request |

**The test to apply, added during implementation:** *could a validator have rejected this
without loading any data?*
- **Yes** (quantity of 0, same warehouse twice, bad code format): validation rejects it. If it
  still reaches the domain, that's a bug, so the domain **throws**.
- **No**, it depends on current state (stock already reserved by others, a reservation already
  shipped): the domain returns a **result**.

Where the domain owns a format rule, it exposes it for validators to reuse
(`WarehouseCode.IsValid`), so the rule exists once.

**Consequences.**
- A small, home-made `Result` / `Error` type in SharedKernel. No library, so you can explain every
  line. (`ErrorOr` and `FluentResults` exist if you want to compare later.)
- An `Error` has a **code** (`Inventory.InsufficientStock`), a **message** and a **kind**:
  Validation, NotFound, Conflict, BusinessRule, or Unauthorized.
- The API maps the kind to an HTTP status in one place: 400, 404, 409, 422, 401, returned as
  ProblemDetails. (Unauthorized was added with Identity: a wrong password fits none of the
  other four. Only signing in returns it.)
- **Overrides the spec's example.** `Order.Cancel()` returns a result instead of throwing
  `InvalidOrderStateException`, because a customer clicking "cancel" on a confirmed order is a
  normal event. Cancelling an already cancelled order is a **success** (idempotent, spec 1.5).
- The Inventory contract already follows this (Inventory design, section 6).

---

## F2. How are IDs created?

**The problem.** Every aggregate needs an identity. Who creates it, and of what type?

| Option | Trade-off |
|---|---|
| **A. Database identity (`int`)** | Small and ordered. But the ID is unknown until the row is inserted, and checkout needs the `OrderId` *before* saving, to create the reservation and the outbox message in the same transaction. Sequential numbers in URLs also reveal order volume to customers. |
| **B. Random GUID (`Guid.NewGuid()`)**, created in code | Known immediately, unguessable. Random order fragments the clustered index. |
| **C. Time-ordered GUID (`Guid.CreateVersion7()`)**, created in code | Known immediately, unguessable, roughly ordered by creation time. |

**Recommendation: C, wrapped in strongly typed IDs.**
- The aggregate gets its ID **when it is created in code**, not when it is saved. The domain owns
  identity.
- Each ID is its own type (`OrderId`, `ProductId`…) wrapping a `Guid`, so mixing them up is a
  compile error. Cross-module ones live in SharedKernel (D7).
- **Caveat to know and be able to explain:** SQL Server sorts `uniqueidentifier` values by their
  *last* bytes first, so version 7 GUIDs are not perfectly sequential in SQL Server indexes. At
  StockFlow's scale this fragmentation doesn't matter. If it ever does, the generator can be
  swapped in one place.

**Related, for later.** Customers will want a readable order number (`SF-2026-000123`). That is a
separate business field, not the primary key.

---

## F3. How does code get the current time?

**The problem.** Quote expiry (5 minutes), payment deadline (15 minutes) and expiration all depend
on "now". If code calls `DateTime.UtcNow` directly, a test for "payment fails after 15 minutes"
has to wait 15 minutes.

| Option | Trade-off |
|---|---|
| **A. Call `DateTime.UtcNow` directly** | Simple, untestable for time rules |
| **B. Custom `IClock` interface** | Works, but reinvents something .NET already has |
| **C. .NET's built-in `TimeProvider`** | Standard since .NET 8; a fake version exists for tests (`FakeTimeProvider`) |

**Recommendation: C, with one extra rule for the domain.**
- **Application layer** gets `TimeProvider` injected and reads the time once per use case.
- **Domain methods receive `now` as a parameter**: `order.Confirm(now)`, `quote.Accept(now)`. The
  domain holds no clock, so domain tests are plain and deterministic: pass any time you like.
- All timestamps are **UTC**, stored as `DateTimeOffset` (`datetimeoffset` in SQL Server).
- Calls to `DateTime.Now` / `DateTime.UtcNow` are **banned by an analyzer**
  (`Microsoft.CodeAnalysis.BannedApiAnalyzers`), so the rule is enforced, not remembered.

---

## F4. What goes in SharedKernel, and how do domain events work?

**The problem.** Every aggregate needs identity, equality and a way to say "something happened".
How much shared machinery is that, and where do events go?

**Base types. Recommendation: minimal.**

| Type | Purpose |
|---|---|
| `Entity<TId>` | Identity and identity-based equality |
| `AggregateRoot<TId>` | An entity that can record domain events |
| `IDomainEvent` | Marker for events |
| Strongly typed IDs (D7), `Result` / `Error` (F1), later `Money` | Shared primitives |

- **No `ValueObject` base class.** C# `record` and `record struct` already give value equality.
- **`RowVersion` is not on the domain classes.** It is a persistence concern, configured as an EF
  Core shadow property in Infrastructure. The domain stays free of database details.

**Domain events. Three options for when they run.**

| Option | When handlers run | Trade-off |
|---|---|---|
| **A. Before commit, inside the transaction** | Same transaction as the change | Handlers can change other aggregates atomically. But hidden side effects make use cases hard to follow, and one failing handler rolls back everything. |
| **B. After commit, through the outbox** | A worker, after the data is saved | Reliable and decoupled. Handlers can't be part of the original transaction. |
| **C. Both** | Some before, some after | Most flexible, hardest to explain. |

**Recommendation: B only, for v1.**
- Aggregates record domain events (`OrderConfirmed`).
- Cross-module work that **must** be atomic is already done explicitly: the use case calls the
  other module's contract inside its transaction (spec section 5). No hidden handlers.
- Work that can happen **later** (email the customer, update read models) goes through the
  outbox (spec section 5).
- **Domain events stay inside the module.** When other modules need to know, the module maps its
  domain event to an **integration event** defined in its Contracts project, and *that* is what
  the outbox stores. Internal names can change without breaking other modules.

**As implemented (with the outbox):** see [outbox.md](outbox.md). The unit of work collects
the domain events of every aggregate it saves, each module's mapper turns the ones other
modules should hear about into integration events, and those are written to one outbox table
in the same transaction. The Worker delivers them.

**Related, for later: no mediator library.** Use cases are plain classes injected and called
directly. This keeps the call path visible. (MediatR, the common choice, also moved to a
commercial license in 2025.)

---

## F5. How do several modules share one transaction?

**The problem.** Checkout changes Orders (order) and Inventory (balances, reservation) and writes
an outbox message, and must commit once (spec section 5). Each module owns its own tables. How do
their database changes end up in one transaction?

| Option | Trade-off |
|---|---|
| **A. One `DbContext` for the whole app** | Simplest. But every module can query every table, so module ownership exists only on paper. |
| **B. One `DbContext` per module, all sharing one connection and one transaction** | Each module maps only its own tables, in its own schema, with its own migrations. Needs a small coordinator so every context uses the same connection and transaction. |
| **C. `TransactionScope` around several contexts** | Little code, but separate connections inside one scope can be promoted to a distributed transaction, which the spec rules out. |

**Recommendation: B.**
- Each module has its **own DbContext**, mapping its own schema (`catalog`, `inventory`, `orders`…),
  with its own migrations.
- Per request (or per Worker job), one **scoped connection and transaction** lives in
  `BuildingBlocks.Infrastructure`. Every module's DbContext in that scope is attached to it.
- The application layer sees only a **unit of work** abstraction (`BuildingBlocks.Application`):
  begin, commit. The use case that starts the business operation owns the boundary. For checkout,
  that's Orders.
- Contract implementations (e.g. Inventory's ReserveStock) save their changes but **never
  commit** (Inventory design, section 6). They run in the same scope, so they join the transaction
  automatically.
- **Retry the whole use case, in a fresh scope.** After a concurrency conflict (D1) or a transient
  SQL error, the contexts hold stale data. The safe retry is: throw everything away, open a new
  scope, run the use case again from the start. Maximum 3 attempts, then report a conflict.

**Consequence.** This is the most technical decision here, and it becomes real when Inventory
gets persistence (step 4 of the build order). It's decided now so the domain and contracts are
designed to fit it.

**As implemented (with Catalog).** In `BuildingBlocks.Infrastructure/Persistence`:
- `DatabaseSession`: one SQL connection per scope. Every `ModuleDbContext` registers itself with
  it when constructed, so the unit of work knows which contexts a request used.
- `UnitOfWork.CommitAsync`: opens one transaction, saves every enlisted context into it,
  commits. **The transaction wraps only the writes**; reads earlier in the use case run without
  one. Consistency is enforced at write time by indexes, CHECKs and row versions.
- Each context saves with `SaveChangesAsync(false)` and accepts its changes only after the
  commit, so a failure in the second context can't leave the first one believing it saved.
- A unique-index violation becomes `UniqueConstraintViolationException(constraintName)`, which
  use cases translate into their own error (D6).
- A row-version mismatch (`DbUpdateConcurrencyException`) or a deadlock (SQL error 1205) becomes
  `ConcurrencyConflictException`.
- **Retry, built with Inventory:** `UseCaseRunner` (BuildingBlocks.Infrastructure) runs a use case
  in a new DI scope and, on `ConcurrencyConflictException`, throws the scope away and runs it again
  from the start, up to 3 attempts. New scope = new DbContexts = fresh data. Hosts call use cases
  through it; use cases know nothing about retries.

---

## How these decisions meet in one use case

Accepting a checkout quote, with F1–F5 applied:

1. Request validation rejects malformed input (F1).
2. A new scope opens one connection and transaction (F5).
3. The use case reads `now` from `TimeProvider` once (F3) and creates an `OrderId` in code (F2).
4. Inventory's ReserveStock returns success or `Inventory.InsufficientStock` as a **result**
   (F1). On insufficient stock, a refreshed quote is returned and nothing is committed.
5. The order records `OrderPlaced` (F4); infrastructure maps it to an integration event in the
   outbox.
6. One commit (F5). A concurrency conflict → new scope, retry from step 2.
