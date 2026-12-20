# Transactional outbox

Status: **built**, with unit, integration, API and architecture tests. Builds on
[foundation-decisions.md](foundation-decisions.md) F4 (domain events, delivered after commit)
and F5 (one connection and one transaction per scope). Decisions are in section 6; section 8
lists what is deliberately not done yet.

---

## 1. The problem

When an order is placed, other modules will want to react: Notifications emails the customer,
for example. Calling Notifications inside the checkout would make checkout fail when email fails.
Calling it *after* the commit has the opposite problem: if the process stops between the commit
and the call, the email is never sent, and nothing remembers that it should have been.

The outbox solves both. The event is written to a table **in the same transaction** as the
order. If the order is committed, so is the event; if it's rolled back, so is the event. A
background job then delivers what was committed, and keeps trying until it succeeds.

---

## 2. How an event travels

Placing an order, from the aggregate to a handler in another module:

1. `Order.Place` records the domain event `OrderPlaced` (Orders.Domain).
2. `AcceptQuoteHandler` commits, as it always did. It does nothing new.
3. `UnitOfWork.CommitAsync` asks `OutboxWriter` to look at every aggregate the scope tracks.
   For each domain event, every module's `IIntegrationEventMapper` is asked "is this one of
   yours, and should others hear about it?" Orders' mapper answers with an
   `OrderPlacedIntegrationEvent` (Orders.Contracts), which becomes an `OutboxMessage` row.
4. The order, the reservation and the message are saved in **one transaction** (F5).
5. In the Worker, `DispatchOutboxJob` asks `OutboxDispatcher` every 5 seconds for what is
   waiting. For each message, in its own scope: read the event back from JSON, call every
   `IIntegrationEventHandler<OrderPlacedIntegrationEvent>`, mark the message processed, commit.

| Piece | Project | Role |
|---|---|---|
| `IDomainEvent`, `AggregateRoot.Raise` | SharedKernel | The aggregate says what happened |
| `IIntegrationEvent` | SharedKernel | Marker for events other modules may read |
| `OrderPlacedIntegrationEvent`… | each module's Contracts | The events themselves: public, plain values |
| `IIntegrationEventMapper` + one class per module | BuildingBlocks.Infrastructure + module Infrastructure | Domain event → integration event, or nothing |
| `OutboxWriter`, called by `UnitOfWork` | BuildingBlocks.Infrastructure | Writes the messages into the commit |
| `OutboxMessage`, `OutboxDbContext` | BuildingBlocks.Infrastructure | The table and its own migrations |
| `IIntegrationEventHandler<T>` | BuildingBlocks.Application | What a module implements to react |
| `OutboxDispatcher` | BuildingBlocks.Infrastructure | Delivers waiting messages |
| `DispatchOutboxJob` | Worker | Runs the dispatcher on a timer |

---

## 3. The events

| Integration event | Raised by | When | Carries |
|---|---|---|---|
| `OrderPlacedIntegrationEvent` | Orders (`Order.Place`) | A quote is accepted | OrderId, CustomerId, Total, Currency |
| `PaymentSucceededIntegrationEvent` | Payments (`Payment.RecordSucceededAttempt`) | The provider charged the customer; the order is confirmed in the same commit | PaymentId, OrderId, CustomerId, Amount, Currency |
| `ShipmentShippedIntegrationEvent` | Fulfillment (`Shipment.Ship`) | The parcel left; the order is Shipped in the same commit | ShipmentId, OrderId, CustomerId, TrackingNumber |

Each also has `OccurredAt`. Notifications handles all three: it emails the customer
([notifications.md](modules/notifications.md)). An event no module handles is simply marked
processed.

---

## 4. Adding an event or a handler

**A new event** (say Orders wants others to know an order was cancelled):
1. The aggregate raises a domain event: `Raise(new OrderCancelled(Id, now))`, a record in
   Orders.Domain.
2. Orders.Contracts gets `OrderCancelledIntegrationEvent`, with plain values only (OB5).
3. `OrdersIntegrationEventMapper.Map` gets one more `if`.

The use case doesn't change: the unit of work picks the event up on its own.

**A new handler** (how Notifications reacts to `OrderPlacedIntegrationEvent`):
1. Notifications.Application references Orders.Contracts (and the reference goes into the
   architecture test's list, README section 3).
2. A class implements `IIntegrationEventHandler<OrderPlacedIntegrationEvent>`. It stages its
   database changes and doesn't commit; the dispatcher commits them with the message.
3. The module registers its handlers with `AddIntegrationEventHandlersFromAssemblyContaining<T>()`,
   which finds every handler in the assembly, and the Worker adds the module. (Naming the
   events in the registration would make Infrastructure reference other modules' Contracts.)

---

## 5. Database

One table, `outbox.OutboxMessages`, with its own migration history in the `outbox` schema
(`dotnet ef migrations add <Name> --project src/BuildingBlocks/StockFlow.BuildingBlocks.Infrastructure --output-dir Outbox/Migrations`).

| Column | Notes |
|---|---|
| `Id` | Guid v7, made in code |
| `Type` | `Namespace.Type, Assembly` of the integration event (OB5), up to 300 characters |
| `Content` | The event as JSON |
| `OccurredAt` | When it happened in the module that raised it |
| `ProcessedAt` | When it was delivered; null while waiting |
| `Attempts`, `LastError` | Failed deliveries so far, and the last one's message (up to 2,000 characters) |
| `RowVersion` | So two Workers can't both mark the same message processed |

The filtered index `IX_OutboxMessages_Pending` covers only waiting messages, so it stays as
small as the backlog however many messages have been delivered.

---

## 6. Decisions

**OB1. One outbox table for the whole app, owned by BuildingBlocks.** Every module shares one
connection and one transaction (F5), so one table is enough to make writing the event atomic,
and one dispatcher reads it. The alternative, a table in each module's schema, is the choice
when modules may move to separate databases; that isn't planned, and it would mean seven
tables and a dispatcher that polls each. The outbox has its own `OutboxDbContext` (a
`ModuleDbContext` like any module's), so it never shares a context with a module.

**OB2. The unit of work writes the events; use cases don't.** As F4 decided: aggregates record
domain events, and each module's mapper decides which become integration events. Because the
unit of work collects them, a use case can't forget to publish, and a domain method that
raises an event publishes it whichever use case calls it. A domain event no mapper accepts
stays inside its module.

**OB3. At-least-once delivery, one message per scope and transaction.** The dispatcher runs the
handlers, marks the message processed and commits both together. So a handler's **database**
changes happen exactly once: they are saved if and only if the message is marked done.
Anything else a handler does (send an email) can happen again if something fails afterwards:
the retry goes to every handler, including those that had already succeeded. Handlers must
cope with seeing an event twice.

**OB4. A failing message is retried 5 times, then left for a person.** A failure is recorded
(`Attempts`, `LastError`) in a fresh scope, so the handler's half-done changes are thrown away.
The job delivers one batch of 50 per 5-second tick, so the retries are spread over time
instead of used up within a second. After the fifth failure the message stays in the table,
unprocessed, and the log says so. Messages are delivered oldest first, but a failing message
doesn't hold up the ones after it, so **order isn't guaranteed**: a handler mustn't assume
`PaymentSucceeded` arrives after `OrderPlaced`.

**OB5. Messages store the event's type name and JSON; events hold plain values.** The type name
is what lets the dispatcher turn the JSON back into the right class. So an integration event is
a public contract: renaming its class strands the messages still waiting, and a change that
isn't backward compatible is a new event. Events hold `Guid`, `decimal`, `string` and
`DateTimeOffset`, not `OrderId` or `Money`, so any module can read them without converters.
An architecture test enforces it.

**OB6. The dispatcher runs only in the Worker.** The API writes messages; it never delivers them,
so a slow handler can't slow a request. The dispatcher lives in BuildingBlocks.Infrastructure,
not in the Worker, so the integration tests can run it directly.

---

## 7. Tests

- **Domain (unit):** each event is raised once, on the real change, with the right values:
  `Place`, a succeeded payment attempt (and none for a failed one), `Ship` (and none for a
  refused second `Ship`).
- **Writing (integration):** accepting a quote writes exactly one `OrderPlaced` with the order's
  total; when two accepts race, the loser's event is rolled back with its order.
- **Dispatching (integration, `OutboxDispatcherTests`):** delivered to every handler and marked
  processed once; a failure is recorded and retried (and goes to every handler again); given up
  after 5 attempts; a handler's database changes are saved with the message, or thrown away
  with a failure; a message whose type no longer exists is a failure, not a crash.
- **API:** the full order flow leaves `OrderPlaced`, `PaymentSucceeded` and `ShipmentShipped`,
  in that order; two clerks shipping at once leave one `ShipmentShipped`.
- **Architecture:** domain events live in Domain projects, integration events in Contracts
  projects, and integration events hold only plain values.

---

## 8. Not done yet (known gaps)

- **Clean-up.** Processed messages stay in the table forever. A job deleting those older than,
  say, 30 days would keep it small.
- **A way to see and retry stuck messages.** A message given up after 5 attempts can only be
  found and reset in SQL.
- **Per-handler retries.** A retry goes to every handler. Tracking which handlers already
  succeeded (an "inbox" per handler) would let a retry skip them.
- **More events.** Only the three Notifications needs. Others (order cancelled, expired,
  delivered) are added when a handler needs them (section 4).
- **Throughput.** One batch of 50 every 5 seconds is 10 messages a second. Plenty for now; a
  busier system would loop while batches come back full.

---

## 9. Check your understanding

1. Payments' commit fails after the provider charged the card. Is a `PaymentSucceeded` message
   written? Why not?
2. A handler sends an email, then the commit marking the message processed fails. What happens
   next, and what does that mean for the handler?
3. Why does `OrderPlacedIntegrationEvent` carry `Guid OrderId` and not `OrderId`?
