# Orders module

Status: **built**, domain to infrastructure, together with checkout. Builds on
[domain-decisions.md](../domain-decisions.md) (D2, D3, D7, D8) and
[foundation-decisions.md](../foundation-decisions.md) (F1–F5). Module decisions are in
section 8. Unlike Inventory, this module was designed and built in one go, so there is no
separate "as built" section. Section 10 lists what is deliberately not done yet.

---

## 1. Responsibility

**Orders turns "I want these products" into a committed order, and owns the order's
commercial lifecycle.**

**Orders owns:** checkout quotes, orders, order items, status history, the payment deadline,
and warehouse selection (because it needs prices).

**Orders does not:**
- change stock. It *asks* Inventory to reserve and release through `IInventoryService`.
- own prices. It *copies* Catalog's current price into the quote and then into the order.
- process payments or shipments. Payments and Fulfillment *tell* Orders what happened through
  `IOrderService`.

---

## 2. Vocabulary

| Term | Meaning |
|---|---|
| **Quote** | An offer: "warehouse W can give you these quantities at these prices". Reserves nothing. Valid 5 minutes. |
| **Requested / Offered** | What the customer asked for, and what the chosen warehouse can supply (0 to Requested). |
| **Accept** | The customer agrees to a quote. Orders re-checks everything, then creates the order and reserves stock in one transaction. |
| **Refreshed quote** | What the customer gets back when the old quote no longer holds. The old one is marked *Superseded*. |
| **Order** | The committed transaction: accepted quantities, price snapshots, a payment deadline. |
| **Payment deadline** | `CreatedAt + 15 minutes`. The single source of truth for expiry (D3). |

A quote, an order and a reservation are **three different things** (spec section 6): an offer,
a commitment, and an inventory promise.

---

## 3. Aggregates

### 3.1 CheckoutQuote

```
         Accept(orderId)
  Open ─────────────────► Accepted     (an order exists)
   ├──── Reject() ──────► Rejected
   └──── Supersede(new) ► Superseded   (a newer quote replaced it)
```

| Field | Notes |
|---|---|
| `QuoteId`, `CustomerId`, `WarehouseId` | The warehouse is chosen when the quote is prepared |
| `Lines` | One per requested product: SKU, name, unit price (snapshots), Requested, Offered. Lines offered 0 are kept so the customer sees what is missing. |
| `CreatedAt`, `ExpiresAt` | `ExpiresAt = CreatedAt + 5 min` |
| `OrderId` / `SupersededBy` | Set when accepted / superseded |

Behavior:
- `Prepare(customer, requested, warehouses, now)`: runs warehouse selection and creates an open
  quote, or fails with `Orders.NothingAvailable` (spec 1.3.8).
- `CheckCanAccept(now)`: open and not expired.
- `StillHolds(currentCatalog, currentStock)`: every offered line is still orderable, at the
  same price, with enough available stock *in the same warehouse*.
- `Accept`, `Supersede`, `Reject` (idempotent).

### 3.2 Order

```
PendingPayment ─► Confirmed ─► Processing ─► Shipped ─► Delivered
      ├─► Cancelled   (customer, before payment)
      └─► Expired     (payment deadline passed)
```

| Field | Notes |
|---|---|
| `OrderId`, `CustomerId`, `WarehouseId`, `QuoteId` | One order per quote (unique index) |
| `Items` | `OrderItem`: its own `OrderItemId` (shipment items point to it), product ID, SKU, name, unit price, quantity. `LineTotal` is calculated. |
| `Total` | Sum of line totals, stored so Payments needn't load items |
| `CreatedAt`, `PaymentDeadline` | Deadline = created + 15 min |
| `History` | `OrderStatusChange(From, To, ChangedAt, ChangedBy)`, append-only |

Every transition is a method that checks the current status and appends to history. Nothing
assigns `Status` directly (spec 3.3).

| Method | Allowed from | Otherwise |
|---|---|---|
| `Confirm(now, by)` | PendingPayment, not past the deadline | Already confirmed or further: success, no change. Past deadline: `PaymentDeadlinePassed`. Cancelled/Expired: `OrderNotPendingPayment`. |
| `Cancel(now, by)` | PendingPayment | Already cancelled: success, outcome `AlreadyCancelled`. Expired: `OrderAlreadyExpired`. Paid: `OrderAlreadyPaid`. |
| `Expire(now)` | PendingPayment, past the deadline | `OrderNotPendingPayment` / `PaymentDeadlineNotReached` |
| `StartProcessing`, `MarkAsShipped`, `MarkAsDelivered` | Confirmed / Processing / Shipped | Already there: success. Otherwise `InvalidStatusTransition`. |

At exactly the deadline, payment still confirms and expiry is still refused. One instant can't
satisfy both.

### 3.3 Warehouse selection (a domain service)

`WarehouseSelection.Choose` is the spec's section 2 algorithm, as a pure function:

1. For each active warehouse, offered = `min(requested, available)`, or 0 if the product
   can't be ordered.
2. Value = Σ offered × current price.
3. Highest value wins; tie → more distinct products; tie → lower priority number.

The spec's example (A: $400, B: $900 → B) is a unit test.

---

## 4. Checkout, step by step

### 4.1 Request a quote

1. Validate: 1–100 lines, distinct products, quantities > 0.
2. Ask Catalog for each product. Unknown → `Orders.ProductNotFound`.
3. Ask Inventory for availability in every active warehouse.
4. `CheckoutQuote.Prepare`. Nothing available anywhere → `Orders.NothingAvailable`.
5. Save the quote, return it. **Nothing is reserved.**

### 4.2 Accept a quote

1. Load it (another customer's quote looks like it doesn't exist). **Already accepted → return
   that order** (a double click is harmless).
2. Open and not expired? Otherwise `QuoteExpired` / `QuoteNotOpen`.
3. Ask Catalog and Inventory **again**. Never trust the quote's numbers (spec 1.3).
4. `StillHolds`? If not: prepare a new quote from the original *requested* quantities (it may
   pick another warehouse), mark the old one Superseded, commit, return the new quote.
5. `Order.Place` with the offered quantities → `IInventoryService.ReserveStockAsync` (all or
   nothing). If Inventory says `InsufficientStock` or `WarehouseInactive`, someone got there
   between step 3 and now: same as step 4.
6. Mark the quote Accepted, add the order, **commit once**: order + items + history +
   reservation + balances + quote in one transaction (spec 1.3.9).

**The spec's exercise (section 10), as the code does it.** Quote offers 6; someone reserves 4;
the customer accepts. Step 3 sees 2 available, step 4 returns a new quote offering 2, and the
old quote is marked Superseded. No order exists until the customer accepts the new quote. If
both customers accept *at the same moment*, both pass step 3, and the balance's row version
makes one commit fail. `UseCaseRunner` retries that one in a fresh scope; it then sees 2
available and returns the refreshed quote.

### 4.3 Other use cases

| Use case | Called by | One transaction does |
|---|---|---|
| Reject quote | Customer | Quote → Rejected (idempotent) |
| Cancel order | Customer | Order → Cancelled + Inventory releases (reason Cancelled). Second cancel: nothing. |
| Expire order | Worker, every 30 s | Order → Expired + Inventory releases (reason Expired). Skips orders no longer pending. |
| Confirm payment | Payments, via `IOrderService` | Order → Confirmed. **Doesn't commit**: Payments commits with its own change. |
| Start processing / mark shipped / mark delivered | Fulfillment, via `IOrderService` | Status change. **Doesn't commit.** |
| Get quote, get order, list my orders | Customer | Reads only |

---

## 5. Public contract (Orders.Contracts)

`IOrderService`: `GetOrderAsync`, `ListOrdersAwaitingShipmentAsync` (Fulfillment's work queue,
[FU2](fulfillment.md#7-module-decisions)), `ConfirmPaymentAsync`, `StartProcessingAsync`,
`MarkShippedAsync`, `MarkDeliveredAsync`. Same rules as Inventory's contract:
- Exposes no entities: `OrderInfo` / `OrderLineInfo` records, and its own `OrderState` enum
  (translated at the boundary so other modules never reference `Orders.Domain`).
- Business outcomes are results.
- **Never commits.** "Record the payment and confirm the order" is one transaction owned by
  Payments (spec section 5).
- Status changes are idempotent, so a repeated message can't break an order.

**Inventory's contract gained `InventoryErrorCodes`** (`InsufficientStock`, `WarehouseInactive`).
Orders reacts to those two codes; without published constants it would have to copy strings or
reference Inventory's internals. A unit test in Inventory keeps the constants and the errors in
step.

---

## 6. Concurrency

| Race | What stops it |
|---|---|
| Two customers accepting quotes for the same stock | Inventory balance row version (D1). Loser retries, gets a refreshed quote. |
| One quote accepted twice at once (double click, two tabs) | Quote row version, and a unique index on `Orders.QuoteId`. Loser retries, finds the quote accepted, returns the same order. Tested against SQL Server. |
| Payment vs expiration, payment vs cancellation | Order row version (D3). Tested: a stale confirm after a cancel fails to commit. Also `Confirm` refuses after the deadline on its own. |
| Worker's overdue list is stale | `ExpireOrderHandler` re-loads the order and skips it if it is no longer pending. |

---

## 7. Database

All tables in schema `orders`. No foreign keys to other schemas (D8): `CustomerId`,
`WarehouseId`, `ProductId` are plain columns.

| Table | Key | Constraints and indexes |
|---|---|---|
| `Quotes` | `Id` | `RowVersion` |
| `QuoteLines` | (`QuoteId`, `ProductId`) | `CHECK Requested > 0`, `CHECK 0 ≤ Offered ≤ Requested`; FK → Quotes |
| `Orders` | `Id` | Unique `QuoteId` (`IX_Orders_QuoteId`); FK → Quotes; index (`Status`, `PaymentDeadline`) for the Worker; index (`CustomerId`, `CreatedAt`) for "my orders"; `CHECK TotalAmount > 0`; `RowVersion` |
| `OrderItems` | `Id` (`OrderItemId`) | Unique (`OrderId`, `ProductId`); `CHECK Quantity > 0`; `CHECK UnitPriceAmount > 0`; FK → Orders |
| `OrderStatusHistory` | `Id` (identity, EF-only) | FK → Orders |

Money is two columns everywhere (`…Amount decimal(18,2)`, `…Currency nchar(3)`), mapped once in
`MoneyMapping`, same as Catalog's price.

**Why quote lines and order items aren't "owned" like Inventory's reservation items.** They
hold a `Money`, which EF Core maps as a complex type, and EF Core 10 can't put a complex type
inside an owned type (the builder simply has no `ComplexProperty`). So they are ordinary
one-to-many entities, and the repositories load them with `Include`. History entries hold only
simple values, so they stay owned and load automatically.

---

## 8. Module decisions

**O1. StockFlow chooses the warehouse, not the customer.** Spec 1.3.1 says checkout "starts
with a warehouse selection"; section 2 defines the algorithm, so the system runs it. A customer
never picks one.

**O2. A price change also supersedes the quote.** The spec says quotes protect against price
changes, but not which way. Chosen: accepting re-checks prices, and any change produces a
refreshed quote. The customer never pays a price they didn't see, and StockFlow never sells
below today's price. The alternative (honor the quoted price for 5 minutes) is defensible too.
It would be a one-line change in `StillHolds`.

**O3. Quote expiry is calculated, not stored.** An open quote past `ExpiresAt` can't be
accepted. No `Expired` status and no job: nothing is reserved, so nothing needs cleaning up.

**O4. Archived products are offered 0, not rejected.** Same rule whether a product was
archived before the quote or between quote and accept. A product Catalog doesn't know at all
is an error (`ProductNotFound`).

**O5. A refreshed quote is a success, not an error.** `AcceptQuoteResponse` carries either the
new order's ID or the refreshed quote. The customer needs the new quote's data, and an `Error`
has only a code and a message.

**O6. Accepting is idempotent.** An accepted quote returns its order. The database backs this
up with the unique index on `Orders.QuoteId`.

**O7. History records which user took each step.** `user:{id}` for every step a person
takes: the customer's user who places, pays or cancels, the employee who starts, ships or
delivers the shipment. Only the Worker's expiration records `system`. The user comes from the
token (A4); Payments and Fulfillment pass it through `IOrderService`. It stays one text column,
so both kinds fit. (Before Identity existed, the module that acted was recorded instead.)

**O8. Customer ownership is checked in the use case.** Handlers take the customer ID as input
(the API will take it from the signed-in user). Someone else's quote or order returns
*NotFound*, not *Forbidden*, so its existence isn't revealed.

---

## 9. Tests

- `tests/Modules/StockFlow.Orders.UnitTests`, 46 tests:
  - `Domain/`: warehouse selection (including the spec's $400 vs $900 example), quote
    lifecycle, every order transition.
  - `Application/`: handlers over in-memory fakes. Catalog and Inventory are faked *through
    their contracts*, exactly as Orders sees them.
- `tests/StockFlow.IntegrationTests/Orders`, 8 tests against LocalDB with all three modules'
  migrations:
  - a full checkout committing order and reservation together;
  - the spec's stale-quote exercise;
  - a price change;
  - two simultaneous accepts of one quote giving one order;
  - cancel and expire releasing stock;
  - payment losing to a cancellation on the row version;
  - the customer's order list.

```powershell
dotnet ef migrations add <Name> --project src/Modules/Orders/StockFlow.Orders.Infrastructure --output-dir Persistence/Migrations
dotnet ef database update --project src/Modules/Orders/StockFlow.Orders.Infrastructure
```

---

## 10. Not done yet (known gaps)

- **Outbox.** Spec section 5 puts an `OrderCreated` outbox message in the checkout transaction.
  No outbox exists yet, and nothing would consume the message, so the order raises no domain
  events for now (as in Catalog, F4). It needs a `BuildingBlocks` outbox table written during
  `UnitOfWork.CommitAsync`, and a Worker dispatcher.
- **Readable order numbers** (`SF-2026-000123`, F2): not needed by any use case yet.

---

## 11. Check your understanding

- Why does accepting a quote ask Catalog and Inventory again, instead of trusting the quote?
- Why is warehouse selection in Orders and not in Inventory?
- What stops one quote becoming two orders, and why are there two mechanisms?
- Why don't `ConfirmPaymentAsync` and the reservation calls commit?
- At 10:15:00 exactly, for an order created at 10:00:00, can it be paid? Can it expire?
- Why does the Worker re-load each order instead of trusting its own list?
