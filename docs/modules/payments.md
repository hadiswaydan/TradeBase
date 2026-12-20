# Payments module

Status: **built**, domain to infrastructure, with unit, integration and API tests. Builds on
[domain-decisions.md](../domain-decisions.md) (D3, D5, D8) and
[foundation-decisions.md](../foundation-decisions.md) (F1–F5). Module decisions are in
section 7; section 9 lists what is deliberately not done yet.

---

## 1. Responsibility

**Payments answers one question: has this order been paid?**

It owns:
- the payment of each order and every attempt at paying it;
- the rule that nothing is ever charged twice (spec 1.4.8);
- talking to the payment provider, today a simulation (spec 1.4).

It does **not**:
- decide whether an order may still be paid. Orders owns the deadline and the order's status
  (D3), and Payments asks Orders before charging;
- release stock. A failed payment keeps the reservation (spec 1.4.5); only expiration or
  cancellation releases it, both in Orders;
- store card details. The client sends a *payment token* that stands for the card (P2).

---

## 2. Vocabulary

| Term | Meaning |
|---|---|
| **Payment** | The payment of one order: the amount, a status, and its attempts. One per order. |
| **Attempt** | One try at paying, with the provider's answer: Succeeded or Failed (with a reason). |
| **Idempotency key** | The client's name for one attempt. Same key = same request resent; new key = new try (D5). |
| **Payment token** | Stands for the customer's card. Real providers issue it in the browser; the simulation reads the outcome from it. |
| **Gateway** | The payment provider behind the `IPaymentGateway` port. |

---

## 3. The aggregate

```
Payment (aggregate root)                 one per order (unique OrderId)
├── PaymentId
├── OrderId, CustomerId                  copied from the order
├── Amount (Money)                       the order total, fixed at the first attempt
├── Status: Pending | Succeeded
├── CreatedAt, CompletedAt?
└── Attempts ──► PaymentAttempt          any number Failed, at most one Succeeded
                 ├── PaymentAttemptId
                 ├── IdempotencyKey      unique across all attempts
                 ├── Status: Succeeded | Failed
                 ├── FailureReason?
                 └── CreatedAt
```

**Rules the aggregate protects:**
- Once one attempt succeeded, no new attempt is accepted (`CheckNewAttemptAllowed`, D5).
- A key is used once per payment.
- An attempt never changes after it is recorded.
- The amount is greater than zero.

Recording an attempt after success, or reusing a key, **throws**: the use case checked both on
the same instance a moment earlier, so reaching them is a bug (F1).

---

## 4. Paying, step by step

`PayOrderHandler`, run through the `UseCaseRunner`. One transaction.

1. **Same key again?** If an attempt with this key exists, return its stored answer. Nothing
   is charged. (A key used for a *different* order is refused: `IdempotencyKeyReused`.)
2. **Load the order** through `IOrderService`. Missing, or someone else's → `OrderNotFound` (O8).
3. **Load or start the payment.** Already paid → `AlreadyPaid` (409).
4. **Can the order still be paid?** Not PendingPayment → `OrderNotPayable`; deadline passed →
   `PaymentDeadlinePassed` (both 422). Checked **before** charging, so a late customer pays nothing.
5. **Charge** through the gateway, passing the idempotency key along.
6. **Record the answer.**
   - Succeeded → record it and call `IOrderService.ConfirmPaymentAsync` (doesn't commit).
   - Failed → record it with the reason. The order stays PendingPayment.
7. **Commit once**, for both modules (spec section 5).

```
Customer ──POST /api/orders/{id}/payment/attempts──► PayOrderHandler
                Idempotency-Key: 7f3c…                 │
                { "paymentToken": "sim_success" }      ├─► IPaymentRepository   (1, 3)
                                                       ├─► IOrderService         (2, 6)
                                                       ├─► IPaymentGateway       (5)
                                                       └─► IUnitOfWork.Commit    (7)
```

### 4.1 Why it can't charge twice

| Situation | What stops it |
|---|---|
| The client resends after a timeout | Step 1 finds the attempt by its key and returns it. |
| Two copies arrive at the same moment | Both pass step 1. The unique index on the key lets one commit; the other gets `UniqueConstraintViolationException`, which the handler turns into a concurrency conflict. The runner retries it in a fresh scope, and step 1 then finds the stored attempt. |
| Two *different* keys both succeed at once | Both change the payment's status: the row version lets one save. As a backstop, a filtered unique index allows one Succeeded attempt per payment. The retry then answers `AlreadyPaid`. |
| Payment and expiration race (D3) | Both change the order, whose row version lets one save. If expiration won, the retry sees an expired order and refuses in step 4. |

The API test `Two_copies_of_one_request_at_the_same_moment_make_one_attempt` sends a double click
for real.

---

## 5. Public contract (Payments.Contracts)

No service: no other module needs to ask Payments anything yet. It holds one integration
event, `PaymentSucceededIntegrationEvent`, written to the outbox when a payment succeeds
([outbox.md](../outbox.md)). Notifications will learn about payments from it, not from a call.

Payments itself calls Orders through `IOrderService`: `GetOrderAsync` and `ConfirmPaymentAsync`.

---

## 6. Database

Schema `payments`, its own migration history.

| Table | Notes |
|---|---|
| `Payments` | `Amount decimal(18,2)`, `Currency nchar(3)`, `Status nvarchar(20)`, `RowVersion`. Unique `IX_Payments_OrderId`. `CHECK (Amount > 0)`. No foreign key to `orders.Orders` (D8). |
| `PaymentAttempts` | `IdempotencyKey nvarchar(100)`, `Status nvarchar(20)`, `FailureReason nvarchar(500) NULL`. Unique `IX_PaymentAttempts_IdempotencyKey`. Filtered unique `IX_PaymentAttempts_OneSucceededPerPayment` on `PaymentId WHERE Status = 'Succeeded'`. |

The three indexes are D5's "database guarantees", one for one.

---

## 7. Module decisions

**P1. A payment is created by the first attempt, not by the order.** Orders doesn't know
Payments exists, and an order that is never paid needs no payment row. The amount is copied from
the order then, along with the customer ID, so "is this my payment?" needs no call to Orders.

**P2. The provider is a port; the simulation reads the outcome from the token.**
`IPaymentGateway` in Application, `SimulatedPaymentGateway` in Infrastructure. The simulation
accepts `sim_success`, `sim_declined` and `sim_insufficient_funds`, and declines anything else,
as a real provider refuses tokens it didn't issue. A real provider means a new class registered
in `PaymentsModule`; the use case doesn't change (spec 1.4).

**P3. No "pending" attempt.** An attempt is saved together with the provider's answer, so
every stored attempt is final. The spec lists `Pending` as a payment status: that is the
payment's status while no attempt has succeeded, not an attempt's. A real provider that answers
later (webhooks) would add a pending attempt then.

**P4. A declined card is a successful request.** `POST …/attempts` answers 200 with
`"status": "Failed"` and the reason. The attempt was made and recorded, and the customer did
nothing wrong; this is O5's reasoning for refreshed quotes. Errors (4xx) are kept for requests
that were refused *without* charging: already paid, too late, someone else's order.

**P5. The key travels in the `Idempotency-Key` header.** That is the name payment providers and
the IETF draft use, and it keeps the body about the payment itself. A missing header gets the
usual 400 validation answer.

---

## 8. Tests

- **Unit tests** (`StockFlow.Payments.UnitTests`, 29): the aggregate's rules, and every path of
  `PayOrderHandler` with in-memory fakes (Orders through its contract, a gateway that answers
  what the test says, a clock the test moves).
- **API tests** (`StockFlow.IntegrationTests/Api/PaymentApiTests`, 9): the real database and
  indexes, including two copies of one request at the same moment.

---

## 9. Not done yet (known gaps)

- **Charged but not saved.** Step 4 checks the deadline before charging, but if it passes
  in the milliseconds before step 6, or a second key's success loses the race in section 4.1,
  the charge has happened and nothing is saved. Harmless with the simulation. A real provider
  needs either a refund in that path, or "authorize now, capture after commit".
- **Same key, different request.** Real providers refuse a key reused with a different
  body; here the stored answer is returned without comparing.
- **Refunds.** Cancelling is only possible before payment (spec 1.5), so there is nothing to
  refund yet.
- **Failed payments.** Only a success is announced (`PaymentSucceededIntegrationEvent`); a
  declined attempt raises no event.

---

## 10. Check your understanding

- Why does the handler ask Orders about the deadline in step 4, when `Order.Confirm` checks
  it again in step 6?
- A client sends the same key twice, one second apart. Which line answers the second request?
- Why is the "one successful attempt" index filtered, instead of unique on `PaymentId`?
- Why is a declined card 200 and not 402 or 422?
