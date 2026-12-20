# Fulfillment module

Status: **built**, domain to infrastructure, with unit and API tests. Builds on
[domain-decisions.md](../domain-decisions.md) (D2, D8) and
[foundation-decisions.md](../foundation-decisions.md) (F1–F5). Module decisions are in
section 7; section 9 lists what is deliberately not done yet.

---

## 1. Responsibility

**Fulfillment answers: where is the parcel?**

It owns:
- the shipment of each paid order, and its warehouse steps: picking, packing, shipping and
  delivery (spec 1.6, 3.5);
- the tracking number.

It does **not**:
- own the order's status. It *tells* Orders through `IOrderService` (D2), and Orders decides
  whether the change is allowed;
- own stock. When the parcel ships, it asks Inventory to consume the reservation;
- change the order's items, prices or totals (D2).

---

## 2. Vocabulary

| Term | Meaning |
|---|---|
| **Shipment** | Getting one paid order from the shelves to the customer. One per order. |
| **Shipment item** | One line to pick: the order item, its product, the quantity. |
| **Work queue** | Paid (Confirmed) orders that no shipment has started yet. |
| **Tracking number** | The carrier's reference for the parcel, set when it ships. |

---

## 3. The aggregate

```
Shipment (aggregate root)                one per order (unique OrderId)
├── ShipmentId
├── OrderId, CustomerId, WarehouseId     copied from the order (FU3)
├── Status: Pending → Picking → Packed → Shipped → Delivered
├── TrackingNumber?                      set by Ship
├── CreatedAt, ShippedAt?, DeliveredAt?
└── Items ──► ShipmentItem               value objects, stored in their own table
              (OrderItemId, ProductId, Quantity)
```

**Rules the aggregate protects:**
- At least one item, each order item once, quantities above zero. Orders never places anything
  else, so breaking these **throws** (F1).
- One step at a time, always forward. A step out of order is `Fulfillment.InvalidStatusTransition` (409).
- Repeating picking, packing or delivery changes nothing. Repeating **shipping** is refused (FU4).

How the shipment and the order move together (D2):

| Shipment step | Order | Stock |
|---|---|---|
| Created (Pending) | Confirmed → **Processing** | — |
| Picking, Packed | — | — |
| Shipped | Processing → **Shipped** | reservation consumed: Reserved and OnHand both go down |
| Delivered | Shipped → **Delivered** | — |

---

## 4. Use cases

| Use case | Who | What happens, in one transaction |
|---|---|---|
| List the work queue | Staff | Confirmed orders, oldest first, from Orders (FU2). |
| Create shipment | Staff | Order must be Confirmed and have no shipment. Shipment created with every line; order → Processing. |
| Start picking / pack | Staff | Shipment status only. |
| Ship | Staff | Shipment → Shipped with the tracking number; Inventory consumes the reservation; order → Shipped. |
| Deliver | Staff | Shipment and order → Delivered. |
| Get / list shipments | Staff | Any shipment; list filtered by status and warehouse, oldest first. |
| Get my order's shipment | Customer | Their own only (O8). |

### 4.1 Shipping, step by step

`ShipShipmentHandler`:

1. Validate the tracking number (1–50 characters).
2. Load the shipment. Missing → `ShipmentNotFound`.
3. `shipment.Ship(trackingNumber)`. Not Packed → 409, and **nothing else runs**: no stock moves.
4. `IInventoryService.ConsumeReservationAsync`. A refusal returns the error without committing.
5. `IOrderService.MarkShippedAsync`. Same.
6. Commit once: three modules, one transaction (spec section 5).

### 4.2 Why stock can't leave twice

| Situation | What stops it |
|---|---|
| A clerk presses "ship" again later | Step 3: a Shipped shipment can't ship (FU4). |
| Two clerks press it at the same moment | Both pass step 3 on their own copy. Both change the shipment row; its row version lets one save. The other gets a concurrency conflict, the runner retries it in a fresh scope, and step 3 now refuses. The reservation's row version is a second guard. |
| Two clerks create the same shipment at once | The unique index on `OrderId` lets one save, and the order's row version too. The retry answers `ShipmentAlreadyExists` (409). |

The API tests `Two_clerks_…_at_once_…` send both races for real.

---

## 5. Public contract (Fulfillment.Contracts)

Empty: no other module asks Fulfillment anything yet.

Fulfillment calls:
- **Orders** (`IOrderService`): `GetOrderAsync`, `ListOrdersAwaitingShipmentAsync` (added for
  this module), `StartProcessingAsync`, `MarkShippedAsync`, `MarkDeliveredAsync`.
- **Inventory** (`IInventoryService`): `ConsumeReservationAsync`.

---

## 6. Database

Schema `fulfillment`, its own migration history.

| Table | Notes |
|---|---|
| `Shipments` | `Status nvarchar(20)`, `TrackingNumber nvarchar(50) NULL`, `RowVersion`. Unique `IX_Shipments_OrderId`. Index on (`Status`, `CreatedAt`) for the staff list. No foreign key to `orders.Orders` (D8). |
| `ShipmentItems` | Key (`ShipmentId`, `OrderItemId`). `CHECK (Quantity > 0)`. |

---

## 7. Module decisions

**FU1. Creating the shipment is when the order becomes Processing.** D2's table says
"shipment created (picking starts)". The shipment starts as Pending, the warehouse's own queue
of parcels to pick, while the customer already sees Processing. Picking and packing are warehouse
detail the order never sees.

**FU2. The work queue comes from Orders.** "Which orders are paid and waiting?" is a question
about order status, which Orders owns. When this was built there was no outbox to build a local
copy from, so Orders' contract gained `ListOrdersAwaitingShipmentAsync`. Creating a shipment
moves the order to Processing in the same commit, so it leaves the queue at once. The outbox
exists now: a local queue fed by an order-confirmed event would remove this call, at the cost
of a queue that lags a few seconds behind payments.

**FU3. The shipment copies what it needs from the order.** Items (order item, product,
quantity), customer and warehouse are copied at creation, so a picking list or "is this my
shipment?" needs no call to Orders. They can't go stale: an order's lines never change after
it is placed.

**FU4. Shipping happens once; the other steps can repeat.** Picking, packing and delivery only
change a status, so a repeat is harmless and answers success, like the order's steps. Shipping
also takes stock out of the warehouse, and a second tracking number would be ambiguous, so a
repeat is a 409.

**FU5. Staff move shipments; customers only read theirs.** `/api/shipments/…` requires the
WarehouseStaff policy (which accepts administrators). Customers get
`GET /api/orders/{id}/shipment`, under their order, like the payment.

---

## 8. Tests

- **Unit tests** (`StockFlow.Fulfillment.UnitTests`, 33): the aggregate's rules and tracking
  numbers, and every use case with in-memory fakes (Orders and Inventory through their
  contracts, following the same state rules).
- **API tests** (`StockFlow.IntegrationTests/Api/FulfillmentApiTests`, 7): the whole path from a
  paid order to delivered against the real database, the stock afterwards, both races, and who
  may do what.

---

## 9. Not done yet (known gaps)

- **Partial and split shipments.** One shipment carries the whole order, from one warehouse
  (spec 1.6.2–1.6.3).
- **Carrier integration.** The tracking number is typed in; nothing checks it with a carrier,
  and delivery is recorded by staff, not reported by the carrier.
- **Returns.** A delivered order is final.
- **Who picked and packed.** The employee who creates, ships and delivers a shipment is
  recorded in the order's history (O7), and the one who ships it on the stock movements. Picking
  and packing change only the shipment, which doesn't record who did them.
- **Paging.** Lists return at most 100 rows.
- **Events.** Shipping writes `ShipmentShippedIntegrationEvent` to the outbox
  ([outbox.md](../outbox.md)). Creating and delivering a shipment raise no event yet.

---

## 10. Check your understanding

- Why does the shipment copy `ProductId` and `Quantity` instead of asking Orders each time?
- Two clerks press "ship" at the same moment. Walk through what each request does, and why stock
  goes down once.
- Why is repeating "pack" a success, but repeating "ship" a 409?
- Why does the work queue come from Orders rather than from Fulfillment's own tables?
