# Inventory module

Status: **built**, domain to infrastructure. Sections 1–9 are the design as decided on paper;
[section 11](#11-as-built) records what the code does and where it differs. Builds on [domain-decisions.md](../domain-decisions.md)
(D1, D3, D4, D7, D8). Module-specific decisions are in section 9.

---

## 1. Responsibility

**Inventory answers two questions and keeps one promise:**
- *How much physical stock is where?* (`OnHand`)
- *How much of it can still be sold?* (`Available = OnHand − Reserved`)
- *Stock set aside for an order stays set aside* until it is released or shipped.

**Inventory owns:** warehouses, balances, reservations, transfers, movements.

**Inventory does not:**
- know prices, customers or order status;
- choose the warehouse for an order. Warehouse selection uses prices, so it belongs to Orders.
  Inventory only reports availability.
- decide when a reservation ends. Orders decides (D3); Inventory carries it out.

---

## 2. Vocabulary

| Term | Meaning |
|---|---|
| **OnHand** | Units physically in the warehouse |
| **Reserved** | Units promised to orders but not yet shipped |
| **Available** | `OnHand − Reserved`. Never stored, always calculated. |
| **Receipt** | Goods arriving from a supplier. Increases OnHand. |
| **Reservation** | A promise of stock to one order, in one warehouse |
| **Release** | Ending a reservation without shipping (cancel or expire) |
| **Consume** | Ending a reservation by shipping it |
| **Transfer** | Moving stock between two warehouses, instantly (D4) |
| **Movement** | Immutable record of one physical stock change |

---

## 3. Value objects

| Value object | Rule | Notes |
|---|---|---|
| `WarehouseId` | Non-empty identifier | Owned by Inventory |
| `ProductId` | Non-empty identifier | Owned by Catalog. Inventory stores it but never loads a Product. Type lives in SharedKernel (D7). |
| `OrderId` | Non-empty identifier | Owned by Orders. Type lives in SharedKernel (D7). |
| `Quantity` | Whole number > 0 | Used for every *requested change*. A zero or negative change is rejected before it reaches a balance. Whole units only (I1). |
| `WarehouseCode` | Short, unique, upper-case (e.g. `AMS-01`) | Human-readable. Uniqueness checked like SKU (D6). |

`OnHand` and `Reserved` are plain non-negative whole numbers, not `Quantity`, because zero is a
valid stock level but not a valid change.

---

## 4. Aggregates

### 4.1 Warehouse

| Field | Notes |
|---|---|
| `WarehouseId` | |
| `Code` | `WarehouseCode`, unique |
| `Name` | |
| `Priority` | Whole number, lower = preferred. Last tie-breaker in warehouse selection. Must be unique so selection is deterministic. |
| `IsActive` | |

| Behavior | Rule |
|---|---|
| Register | Code and name required, priority unique |
| Rename / change priority | Priority stays unique |
| Deactivate / activate | Idempotent. Deactivation blocks only new reservations (I2). |

Small aggregate. Its job is identity and the active flag.

### 4.2 InventoryBalance: the heart of the module

One per (warehouse, product).

| Field | Notes |
|---|---|
| `InventoryBalanceId` | Its own ID, like every other aggregate |
| `WarehouseId` + `ProductId` | Unique together (unique index) |
| `OnHand` | ≥ 0 |
| `Reserved` | 0 ≤ Reserved ≤ OnHand |
| `RowVersion` | Optimistic concurrency (D1) |

**Invariant:** `0 ≤ Reserved ≤ OnHand`, after every method, always.

| Behavior | OnHand | Reserved | Precondition | Produces a movement? |
|---|---|---|---|---|
| `Receive(q)` | + q | | none | yes, Receipt |
| `Reserve(q)` | | + q | Available ≥ q | no |
| `Release(q)` | | − q | Reserved ≥ q | no |
| `Ship(q)` | − q | − q | Reserved ≥ q | yes, Shipment |
| `TransferOut(q)` | − q | | **Available** ≥ q (reserved stock can't leave, D4) | yes, TransferOut |
| `TransferIn(q)` | + q | | none | yes, TransferIn |

**Design choice: methods that change OnHand return the movement.** `Receive`, `Ship`,
`TransferOut` and `TransferIn` each hand back the `InventoryMovement` describing what they did.
The use case saves it. This makes "every physical change creates a movement" hard to forget: the
only way to change `OnHand` is a method that produces one.

**Lifecycle.** A balance is opened (`InventoryBalance.Open`) the first time a warehouse receives a
product (by receipt or transfer in) and starts at OnHand 0, Reserved 0. It is never deleted, even
at zero, because movements refer to it and the history matters.

**Changed during implementation: own ID instead of a composite key.** The design first used the
(warehouse, product) pair as the identity. In code, every aggregate now derives from
`AggregateRoot<TId>` with a single `Id`, and EF Core can't map one ID property onto two key
columns. So the balance gets its own `InventoryBalanceId`, and the pair becomes a unique index.
The rule "one balance per warehouse and product" is guaranteed the same way.

### 4.3 InventoryReservation

| Field | Notes |
|---|---|
| `ReservationId` | |
| `OrderId` | Exactly one reservation per order (unique) |
| `WarehouseId` | Exactly one warehouse |
| `Status` | Active, Released, Consumed |
| `ReleaseReason` | Cancelled or Expired, set when released |
| `ExpiresAt` | Copy of the order's deadline. **Informational only** (D3). |
| `CreatedAt`, `EndedAt` | |
| `Items` | `ReservationItem(ProductId, Quantity)` |

**Invariants.**
- At least one item. Each product appears once. Each quantity > 0.
- Items never change after creation.
- Only an `Active` reservation can end.

**State machine.**

```
          Release(reason)
 Active ───────────────► Released   (terminal)
   │
   └──── Consume() ─────► Consumed   (terminal)
```

- `Release` on an already Released reservation: does nothing (idempotent, matches cancellation).
  It returns `AlreadyReleased` instead of `Released`, so the use case knows **not** to release
  the balances again. Without that signal, a repeated cancel would give the stock back twice.
- `Release` on a Consumed reservation: error. The goods have left.
- `Consume` on a Released reservation: error. The stock was given back.

**Key point: the reservation and the balances are separate aggregates that must change together.**
Creating a reservation for 6 keyboards means `balance.Reserve(6)` *and* a new reservation record,
in one transaction. The Inventory **use case** coordinates that, never the caller. Orders asks
"reserve this for order X" and Inventory handles both pieces.

### 4.4 StockTransfer

Immutable record, no status (D4).

| Field | Notes |
|---|---|
| `TransferId` | |
| `SourceWarehouseId`, `DestinationWarehouseId` | Must differ |
| `Items` | `TransferItem(ProductId, Quantity)`, each product once, quantity > 0 |
| `CreatedAt` | |
| `CreatedBy` | The employee's `UserId` (from the token). Its movements record the same person. |

Created only together with the balance changes it describes.

### 4.5 InventoryMovement

Append-only. Never updated, never deleted.

| Field | Notes |
|---|---|
| `MovementId` | |
| `WarehouseId`, `ProductId` | Which balance |
| `Type` | Receipt, Shipment, TransferOut, TransferIn |
| `QuantityChange` | **Signed**: + for Receipt / TransferIn, − for Shipment / TransferOut |
| `ReferenceType`, `ReferenceId` | What caused it: a receipt, an order, a transfer |
| `OccurredAt` | |
| `PerformedBy` | The employee's `UserId`: who received, transferred or shipped. Every movement has one, because stock only moves when a person acts (expiration releases reservations, which is not a movement). No foreign key to Identity's tables (D8). |

**Why signed:** it gives a free audit check. For every balance,
**sum of `QuantityChange` = `OnHand`.** An integration test can assert this after every scenario,
and a mismatch means something changed stock without a movement.

---

## 5. Use cases (Inventory.Application)

Each row is one transaction.

| Use case | Called by | Steps | Fails when |
|---|---|---|---|
| **Register warehouse** | Admin (API) | Check code + priority unique, create | Duplicate code or priority |
| **Receive stock** | Warehouse employee | Ask Catalog the product exists → load or create balance → `Receive` → save movement | Unknown warehouse; product unknown to Catalog (archived is allowed, I3) |
| **Get availability** | Orders (checkout quote, warehouse selection) | Read balances of active warehouses for the requested products | Never; returns zero where nothing is stocked |
| **Reserve stock** | Orders (accept quote) | Check warehouse is active → for each line: load balance → `Reserve` → create reservation | Warehouse inactive (I2); any line short: **nothing** is reserved, returns which lines and what is available now |
| **Release reservation** | Orders (cancel, expire) | Load reservation by order → `Release(reason)` → each balance `Release` | Reservation already Consumed |
| **Consume reservation** | Fulfillment (ship) | Load reservation by order → `Consume` → each balance `Ship` → movements | Reservation not Active |
| **Transfer stock** | Warehouse employee | Load source balances → `TransferOut`; load/create destination → `TransferIn`; create transfer + movements | Same warehouse; source short on *available* stock |

**Reserve is all-or-nothing.** The partial-availability decision already happened in the quote.
By the time Reserve runs, the customer agreed to exact quantities. If any line can no longer be
met, Inventory reserves nothing and reports it; Orders then issues a refreshed quote. Inventory
never quietly reserves less than asked.

---

## 6. Public contract (Inventory.Contracts)

What other modules can see, described in words.

| Operation | Input | Output |
|---|---|---|
| **GetAvailability** | List of product IDs | For each **active** warehouse: ID, priority, and available quantity per requested product |
| **ReserveStock** | Order ID, warehouse ID, lines (product, quantity), expires at | Success with reservation ID, **or** Insufficient stock with the current available quantity per short line |
| **ReleaseReservation** | Order ID, reason (Cancelled/Expired) | Success (also when already released) or error if consumed |
| **ConsumeReservation** | Order ID | Success or error if not active |

Rules for the contract:
- **Keyed by order ID.** One reservation per order, so callers don't need to track reservation IDs.
- **Returns results, not exceptions, for business outcomes.** "Not enough stock" is a normal
  answer, not a crash.
- **Never commits on its own.** These operations join the caller's transaction. Checkout must be
  able to reserve stock *and* create the order, then commit once. If Inventory committed
  separately, a failure while creating the order would leave stock reserved for an order that
  doesn't exist. How the shared transaction works is an infrastructure question for later.
- **Exposes no entities.** Callers never see `InventoryBalance` or `InventoryReservation`.

---

## 7. Concurrency

- **Balances**: `RowVersion` (D1). Two checkouts racing for the same product: one save fails,
  its transaction rolls back, the use case retries from the start.
- **Reservations**: the unique index on `OrderId` stops two reservations for the same order (for
  example a double-clicked "accept").
- **Release vs. consume** on the same reservation: the reservation also carries a `RowVersion`,
  so only one can win. In practice Orders' own state machine already prevents this (a shipped
  order can't be cancelled), so this is a second line of defense.
- **Deadlocks**: a checkout touching several products updates several balance rows. Two such
  checkouts can lock rows in opposite orders. Always loading and changing balances in a fixed
  order (product ID ascending) reduces this; the retry policy covers the rest.

---

## 8. Database sketch

All tables in schema `inventory`.

| Table | Key | Constraints and indexes |
|---|---|---|
| `Warehouses` | `WarehouseId` | Unique `Code`; unique `Priority` |
| `InventoryBalances` | `InventoryBalanceId` | Unique (`WarehouseId`, `ProductId`); `CHECK OnHand ≥ 0`, `CHECK Reserved ≥ 0`, `CHECK Reserved ≤ OnHand`; `RowVersion` |
| `Reservations` | `ReservationId` | Unique `OrderId`; index on (`Status`, `ExpiresAt`) for the backstop report; `RowVersion` |
| `ReservationItems` | (`ReservationId`, `ProductId`) | `CHECK Quantity > 0` |
| `StockTransfers` | `TransferId` | `CHECK Source ≠ Destination` |
| `StockTransferItems` | (`TransferId`, `ProductId`) | `CHECK Quantity > 0` |
| `InventoryMovements` | `MovementId` | Index on (`WarehouseId`, `ProductId`, `OccurredAt`); index on (`ReferenceType`, `ReferenceId`) |

Foreign keys inside the schema: balances, reservations and transfers → `Warehouses`; items →
their parent. No foreign keys to other modules' tables, so `ProductId` and `OrderId` are plain
columns (D8).

---

## 9. Module decisions

Shared ID types (D7) and cross-module foreign keys (D8) affect every module, so they are in
[domain-decisions.md](../domain-decisions.md). The rest are Inventory's own.

**I1. Whole units only.** `Quantity`, `OnHand` and `Reserved` are whole numbers. Selling by
weight or length is out of scope for v1.

**I2. Deactivating a warehouse blocks only new reservations.**

| While inactive | Allowed? |
|---|---|
| Appears in GetAvailability | no, so checkout never selects it |
| New reservation | no, Reserve stock fails |
| Existing reservations ship, release | yes, accepted orders are still honored |
| Receive stock | yes |
| Transfer in / out | yes, so stock can be moved out before closing a site |

**I3. Received products must exist in Catalog; archived products are allowed.** Receive stock
asks `Catalog.Contracts` whether the product exists. Archived products can still be received
(returns, leftover deliveries); they just can't be ordered, which Catalog and Orders enforce.
This adds a reference from `Inventory.Application` to `Catalog.Contracts`.

**I4. No stock adjustments in v1. Known gap.** Damage, loss and count corrections are real
needs but not in the spec. Adding them later means a new `Adjust` behavior, a new movement type,
and a rule for when a count comes in *below* `Reserved` (some orders can no longer be served).

---

## 10. Check your understanding

- Why does `TransferOut` check *Available* but `Ship` checks *Reserved*?
- Why is Reserve all-or-nothing when the business allows partial fulfillment?
- Why does Inventory's contract refuse to commit its own transaction?
- Which single query proves no stock changed without a movement?
- Why is `OnHand` not a `Quantity`?

---

## 11. As built

Where to find each piece, and where the code differs from the paper design above.

### Layers

| Project | What's in it |
|---|---|
| `Inventory.Domain` | The aggregates from section 4, unchanged. Each got a private parameterless constructor for EF Core only. |
| `Inventory.Contracts` | `IInventoryService` (section 6), `StockLine`, `WarehouseAvailability`, `StockReleaseReason`. References SharedKernel only (C9). |
| `Inventory.Application` | Use cases, repository interfaces, `IInventoryReadStore`, errors, constraint names. |
| `Inventory.Infrastructure` | `InventoryDbContext` (schema `inventory`), mappings, repositories, read store, `InventoryService`, `InventoryModule`, migration `InitialInventory`. |

### Use cases

| Use case | Handler | Commits? |
|---|---|---|
| Register / update / activate / deactivate warehouse | `Warehouses/WarehouseUseCases.cs` | yes |
| Receive stock | `Stock/ReceiveStock.cs` | yes |
| Transfer stock | `Stock/TransferStock.cs` | yes |
| Reserve stock, release, consume | `Reservations/ReservationUseCases.cs` | **no**: the caller commits (section 6) |
| List warehouses, warehouse stock, movements | `Queries/InventoryQueries.cs` | read only |
| Get availability | `IInventoryReadStore`, reached through `IInventoryService` | read only |

The reservation handlers are only reached through `IInventoryService`; `InventoryService` is a
thin adapter over them.

### Differences from the paper design

- **ReserveStock returns `Result`, not a reservation ID.** Everything is keyed by order, so no
  caller needs the ID. On insufficient stock the error lists every short line with what is
  available now; Orders calls GetAvailability for structured numbers when building a refreshed quote.
- **The contract publishes its error codes** (`InventoryErrorCodes`: `InsufficientStock`,
  `WarehouseInactive`), added when Orders was built. Orders reacts to them without copying
  strings or referencing Inventory's internals; `ContractTests` keeps them in step with the errors.
- **Receive and transfer take several lines.** One delivery is one receipt; every movement of it
  points to the same receipt ID, which the use case returns. There is no Receipt aggregate.
- **Transfer is all-or-nothing**, like Reserve: every short line is reported and nothing moves.
- **RowVersion is a shadow property.** It exists in the EF model and the table, not in the domain
  classes. Balances and reservations have one; warehouses, transfers and movements don't need one.
- **No index on (`ReferenceType`, `ReferenceId`).** The movement's reference is an EF *complex
  type* (like Catalog's `Money`), because a transfer's two movements share one reference object
  and an *owned* type can belong to only one parent. EF Core 10 can't index complex-type columns.
  No query needs the index yet; add it when one does.
- **Who moved the stock was added after Identity.** `PerformedBy` on movements and `CreatedBy`
  on transfers came in a second migration, `RecordWhoMovedStock`. The use cases take the user
  from the command; `ConsumeReservationAsync` takes the employee who shipped.
- **Two more CHECKs than the sketch:** `Priority >= 1` on warehouses and `QuantityChange <> 0`
  on movements.
- **Deadlock ordering is left to EF.** EF sorts the UPDATE statements of one save by table and
  key, so two transactions touching the same balances lock them in the same order. A deadlock
  that still happens is SQL error 1205, which the unit of work turns into a retry.

### Concurrency, as it works in code

| Situation | What stops it | What the caller sees |
|---|---|---|
| Two requests change the same balance | `RowVersion` → `ConcurrencyConflictException` | `UseCaseRunner` retries in a fresh scope |
| Two receipts open the same new balance | Unique (`WarehouseId`, `ProductId`) | Turned into `ConcurrencyConflictException`: the retry finds the balance and adds to it |
| Two reservations for one order | Unique `OrderId` | `UniqueConstraintViolationException("IX_Reservations_OrderId")` at the **caller's** commit: Orders must handle it |
| Release and consume race | Reservation `RowVersion` | Retry; the second attempt sees the final status and returns its error |
| Duplicate warehouse code / priority | Unique indexes | Same error as the check (`WarehouseCodeTaken` / `WarehousePriorityTaken`) |

### Tests

- `tests/Modules/TradeBase.Inventory.UnitTests`: domain tests and handler tests with in-memory fakes
  (`Application/InventoryWorld.cs` builds every handler over one set of fakes).
- `tests/TradeBase.IntegrationTests/Inventory`: real SQL Server (LocalDB). They cover round trips,
  the movement-sum audit check, the row version rejecting a stale write, `UseCaseRunner` retrying
  with fresh data, and the unique index stopping a second reservation for one order.

### Commands

```powershell
dotnet ef migrations add <Name> --project src/Modules/Inventory/TradeBase.Inventory.Infrastructure --output-dir Persistence/Migrations
dotnet ef database update --project src/Modules/Inventory/TradeBase.Inventory.Infrastructure
```
