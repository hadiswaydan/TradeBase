# Domain decisions

Decisions that close the gaps the original specification left open. Each one names what was
chosen, why, and what it changes in the model. Where a decision overrides the specification, it
says so.

---

## D1. Over-reservation is prevented by a domain method plus optimistic concurrency

**Decision.** `InventoryBalance.Reserve(quantity)` checks `OnHand - Reserved >= quantity` in C# and
refuses otherwise. `InventoryBalance` carries a `RowVersion`. SQL `CHECK` constraints back the
rule up in the database.

**Overrides the spec.** The conditional `UPDATE ... WHERE OnHand - Reserved >= @quantity` is
**not** used. There is one write path: load the aggregate, call the method, save.

**How a conflict plays out.**
1. Two checkouts load the same balance (same `RowVersion`).
2. Both call `Reserve()` in memory. Both pass, because each sees the old numbers.
3. The first save succeeds and the `RowVersion` changes.
4. The second save matches zero rows, so EF Core throws `DbUpdateConcurrencyException`. The whole
   transaction rolls back, including the order and any other balances in it.
5. The use case retries from the start: reload, re-check, decide again.

**Database safety net.**
- `CHECK (OnHand >= 0)`
- `CHECK (Reserved >= 0)`
- `CHECK (Reserved <= OnHand)`

These should never fire. If one does, there's a bug in the domain code, not a normal business
case.

**Why.** The rule lives where the data lives, it can be unit-tested without a database, and the
learning goal is to understand aggregates and optimistic concurrency.

**Accepted cost.** Under heavy contention on one product, retries increase. That's acceptable at
this scale and can be revisited later.

---

## D2. Order mirrors fulfillment milestones; Shipment owns logistics detail

**Decision.** Order states:

```
PendingPayment ─► Confirmed ─► Processing ─► Shipped ─► Delivered
      │
      ├─► Cancelled   (terminal)
      └─► Expired     (terminal)
```

Shipment states: `Pending ─► Picking ─► Packed ─► Shipped ─► Delivered`.

| Shipment event | Order effect |
|---|---|
| Shipment created (picking starts) | `order.StartProcessing()` |
| Picking ─► Packed | none (logistics detail) |
| Shipped | `order.MarkAsShipped()` |
| Delivered | `order.MarkAsDelivered()` |

**Rules.**
- Order never knows about Picking or Packed.
- Shipment never changes the order's items, prices or totals.
- Shipping is one transaction: consume the reservation, decrease `OnHand`, set the shipment to
  Shipped, set the order to Shipped (spec section 5).
- Fulfillment changes the order only through `Orders.Contracts`, never by loading `Order`.

**Why.** Customers and sales need "where is my order" at a coarse level. Warehouse staff need the
detail. Each aggregate answers its own audience.

---

## D3. The order's payment deadline is the single source of truth

**Decision.**
- `Order.PaymentDeadline = CreatedAt + 15 minutes` is authoritative.
- The **Expire order** use case (run by the Worker) finds `PendingPayment` orders past their
  deadline and, in **one transaction**, calls `order.Expire()` and releases the reservation.
- `InventoryReservation.ExpiresAt` is set to the same deadline but is informational only. A
  backstop job may report reservations still active long after that time (a bug signal), but it
  never releases them on its own.

**Race between payment and expiration.** Both change the `Order`, so `Order` also carries a
`RowVersion`. Whichever saves first wins; the other gets a concurrency conflict and re-reads.
- If expiration won, the payment use case sees `Expired` and fails the attempt.
- If payment won, the expiration use case sees `Confirmed` and skips the order.
- `order.Confirm()` also refuses when `now > PaymentDeadline`, so a late payment can't confirm
  even if the Worker hasn't run yet.

**Why.** One clock can't disagree with itself. Inventory doesn't decide commercial outcomes;
Orders does, and Inventory follows.

---

## D4. Stock transfers have no status

**Decision.** A transfer is instantaneous and atomic. `StockTransfer` is an **immutable record**
written once:

- `TransferId`, `SourceWarehouseId`, `DestinationWarehouseId`, `Items`, `CreatedAt`, `CreatedBy`

**Invariants, checked at creation.**
- Source ≠ destination.
- Every item quantity > 0.
- The source has enough **available** stock (`OnHand - Reserved`) for each item. Reserved stock
  cannot be transferred away.

**One transaction:** decrease source `OnHand`, increase destination `OnHand` (creating the
destination balance if needed), write the `StockTransfer`, write two `InventoryMovement`s per item
(`TransferOut`, `TransferIn`) with `ReferenceId = TransferId`.

**Overrides the spec.** The `Status` field is removed.

**Why.** A status describes a lifecycle, and this has none. "In transit" can be added later as two
steps (dispatch, receive) if needed.

---

## D5. The idempotency key belongs to PaymentAttempt

**Decision.**
- `Payment` (one per order): `PaymentId`, `OrderId`, `Amount`, `Currency`, `Status`, `Attempts`.
- `PaymentAttempt`: `AttemptId`, `IdempotencyKey`, `Status`, `FailureReason`, `CreatedAt`.

**Behavior.**
- The client sends a new key for each *intentional* retry and the same key when resending the
  same request (network timeout, double click).
- Same key again ─► return the stored result of that attempt. Nothing is processed twice.
- New key ─► new attempt, allowed only while the order is `PendingPayment`.
- `Payment` refuses any new attempt once one has `Succeeded`.

**Database guarantees.**
- Unique index on `Payment.OrderId` (one payment per order).
- Unique index on `PaymentAttempt.IdempotencyKey`.
- Filtered unique index: at most one `Succeeded` attempt per `PaymentId`.

**Overrides the spec.** `IdempotencyKey` moves from `Payment` to `PaymentAttempt`.

---

## D6. SKU uniqueness is checked in the application layer and guaranteed by the database

**Decision.**
1. The `Sku` value object normalizes its value (trimmed, upper-case) and validates the format.
2. The **Create product** use case asks the repository whether the SKU exists and returns a
   clear error if it does.
3. A unique index on `Products.Sku` guarantees it. If two requests race past step 2, the database
   rejects the second, and Infrastructure translates the unique-key violation into the **same**
   error as step 2.

**Why both.** The check in step 2 gives a good error message. The index gives correctness, because
the check alone can't see a row another transaction hasn't committed yet. An aggregate can't
enforce this rule on its own, since `Product` can't see other products.

---

## D7. Cross-module ID types live in SharedKernel

**Decision.** Strongly typed IDs that more than one module uses (`ProductId`, `OrderId`,
`WarehouseId`, `CustomerId`, `UserId`) are defined in `TradeBase.SharedKernel`. IDs used by only
one module (`ReservationId`, `TransferId`, `MovementId`…) stay in that module's Domain.

**Why.** A Domain project may reference only SharedKernel. Inventory's domain must hold a
`ProductId`, but can't reference Catalog. Putting the ID type in SharedKernel keeps type safety
without coupling the modules.

**Guardrail.** SharedKernel gets **IDs only**, plus later `Money` and the entity base class. Never
a `Product` or `Order` class. If SharedKernel starts growing business types, it has become the
dumping ground the spec warns about.

---

## D8. No foreign keys between modules' tables

**Decision.** Each module has its own SQL schema in the one database. Foreign keys exist inside a
schema (`inventory.Reservations` → `inventory.Warehouses`), never across schemas
(`inventory.InventoryBalances.ProductId` does **not** reference `catalog.Products`).

**Why.** A cross-schema foreign key would let the database tie two modules together in a way no
project reference shows. Without them, each module's tables can be migrated and reasoned about on
their own.

**Accepted cost.** The database no longer guarantees that a referenced product or order exists.
The application layer checks it where it matters (for example I3 in the Inventory design). Since
products are archived, never deleted, a reference can't be left dangling.

---

## Concurrency exercise, revisited with these decisions

> The quote offers 6 keyboards. Another customer reserves 4. The first customer accepts.

1. Accepting the quote reloads `InventoryBalance`: available is now 2.
2. 2 ≠ 6, so the quote becomes `Superseded`, a new quote offering 2 is returned, and no order or
   reservation is created.
3. If instead both customers accept **at the same moment**, both pass the in-memory check, but D1's
   `RowVersion` makes one save fail. That use case retries, sees 2 available, and goes back to
   step 2.
