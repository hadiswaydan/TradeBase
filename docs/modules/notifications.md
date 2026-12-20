# Notifications module

Status: **built**, domain to infrastructure, with unit, API and architecture tests. Builds on
the [outbox](../outbox.md) (OB1–OB6) and [foundation-decisions.md](../foundation-decisions.md)
(F1–F5). Module decisions are in section 6; section 8 lists what is deliberately not done yet.

---

## 1. Responsibility

**Notifications answers one question: what have we told the customer?**

It emails the customer's business when something happens to their order: the order was placed,
the payment was received, the order shipped. It keeps a record of every email it sent.

**Notifications does not:**
- decide anything about orders, payments or shipments. It only hears about them, after they were
  committed, through the outbox.
- know who a customer is. It asks Identity, through `ICustomerDirectory`.
- send real email yet. The sender is simulated and writes each email to the log (N4).

Nothing calls Notifications. It reacts to integration events; the only way in from outside is
the customer's list of their notifications (`GET /api/notifications`).

---

## 2. Vocabulary

| Term | Meaning |
|---|---|
| **Notification** | One email sent to one person: who, what it said, when. Created only once sent. |
| **Kind** | What it tells the customer: `OrderPlaced`, `PaymentReceived` or `OrderShipped`. |
| **About** | What a notification is about, by kind: the order, the payment or the shipment. |
| **Recipient** | An email address of a user of the customer's account, as it was when sent. |

---

## 3. From event to email

| Integration event (from) | Handler | Kind | About | The email says |
|---|---|---|---|---|
| `OrderPlacedIntegrationEvent` (Orders) | `OrderPlacedHandler` | `OrderPlaced` | the order | Order received, its total, pay in time or it expires |
| `PaymentSucceededIntegrationEvent` (Payments) | `PaymentSucceededHandler` | `PaymentReceived` | the payment | Payment received and its amount; the order is confirmed |
| `ShipmentShippedIntegrationEvent` (Fulfillment) | `ShipmentShippedHandler` | `OrderShipped` | the shipment | The order is on its way, with the tracking number |

Each handler does the same three things, through `CustomerNotifier`:
1. **Find who to write to.** Ask Identity for the customer's name and the emails of its users.
   An unknown customer is a bug: the handler throws, and the outbox records it and retries.
2. **Choose the words.** `NotificationTexts` builds the subject and plain-text body from the
   event's own values. Every email StockFlow sends is in that one file (N5).
3. **Send each person the email once.** For each address: if a notification of this kind, about
   this thing, to this address exists, skip it. Otherwise send it, then record it.

The handler doesn't commit. The outbox dispatcher commits the new notifications together with
marking the event processed (OB3).

---

## 4. The aggregate

`Notification`: `Kind`, `AboutId`, `CustomerId`, `OrderId`, `Recipient` (up to 256),
`Subject` (up to 200), `Body` (up to 4,000), `SentAt`.

One factory, `Notification.Sent(...)`, called after the email went out. It trims the texts and
throws on a blank or too long one, or an empty `AboutId`: those are bugs in the caller (F1). A
notification never changes afterwards, so it has no status and no other methods.

`OrderId` is on every notification, whatever it is about, so the customer's list can show which
order each email concerned.

---

## 5. Database

One table, `notifications.Notifications`.

| Index | Why |
|---|---|
| **Unique** (`Kind`, `AboutId`, `Recipient`) | One email per kind, thing and person (N2). Also stops two Workers racing. |
| (`CustomerId`, `SentAt`) | "My notifications, newest first." |

No foreign keys to other modules' tables (D8). Migrations:
```
dotnet ef migrations add <Name> --project src/Modules/Notifications/StockFlow.Notifications.Infrastructure --output-dir Persistence/Migrations
```

---

## 6. Module decisions

**N1. The handler sends the email itself; the outbox's retries are the email's retries.** The
alternative is a second queue: the handler stores the email as pending, and another job sends
it. That repeats what the outbox already does (attempts, errors, giving up after 5). So the
handler sends during the delivery: if sending fails, the handler throws, nothing is recorded,
and the outbox tries again later (OB4).

**N2. A sent email is recognised by kind, thing and recipient.** The outbox delivers at least
once, so the same event can arrive twice. Before sending, the notifier checks for a
notification with the same kind, `AboutId` and recipient; the unique index makes it certain
even if two Workers race. One gap remains, by design: if the email is sent and then the commit
fails, the retry sends it again. Recording the email first and sending it after the commit
would only move the gap (a crash between commit and send loses the email instead), and a
second email is the better failure.

**N3. Recipients come from Identity, at the moment the event is handled.** Identity owns users
and their emails, so Notifications asks it through `ICustomerDirectory` (Identity.Contracts)
instead of keeping its own copy. Every user of the customer's account gets the email (today
an account has exactly one). The address is stored on the notification, so the record shows
where the email actually went even if the user's email changes later.

The Worker, where the handlers run, signs nobody in and has no JWT signing key. So Identity
offers `AddIdentityDirectory()`, which registers only the directory and Identity's database;
`AddIdentityModule(jwt)` includes it for the API.

**N4. Sending email is a port; the simulation writes it to the log.** Like Payments' gateway
(P2): `IEmailSender` in Application, `SimulatedEmailSender` in Infrastructure. A real email
service is one new class, registered instead in `NotificationsModule`. Because nothing is
really sent, the customer can read their emails at `GET /api/notifications` (N6).

**N5. Emails are plain text, written from the event alone.** `NotificationTexts` holds every
subject and body. The text uses only what the event carries and the customer's name, so it
describes the moment it happened; nothing is looked up again later. No HTML and no template
engine: there are three short emails.

**N6. A customer can list the emails sent to their business.** `GET /api/notifications`,
customers only, newest first, paged like the order list. Notifications sent to another business
are never included. Staff have no endpoint yet.

---

## 7. Tests

- **Domain (unit):** a notification keeps what was sent, trimmed; blank or too long texts and an
  empty `AboutId` are bugs.
- **Handlers (unit, with fakes):** each event sends the right email to the customer and records
  it against the right thing; the same event twice sends one email; every user of the account
  gets it; an unknown customer and a failed send throw and record nothing; one order gets one
  email of each kind.
- **API (`NotificationsApiTests`):** place, pay and ship an order through the API, run the
  outbox dispatcher, and the customer sees three notifications to their email, with the amount
  and tracking number; delivering all three events again sends nothing new; another customer
  sees none of them; anonymous callers get 401 and staff 403.
- **Architecture:** Notifications.Application references only the four Contracts it needs
  (README, section 3).

---

## 8. Not done yet (known gaps)

- **Real email.** Only the simulated sender exists (N4).
- **More emails.** Cancelled and expired orders, delivery, and Identity's email confirmation and
  password reset. Each needs an integration event first (outbox, section 4).
- **Preferences.** Customers can't choose which emails they get.
- **Staff view.** No endpoint lists notifications across customers.
- **Retention.** Notifications are kept forever.

---

## 9. Check your understanding

1. The email service is down when `PaymentSucceeded` is delivered. What happens to the event,
   and when does the customer get the email?
2. Why is the unique index on (`Kind`, `AboutId`, `Recipient`) and not on (`Kind`, `OrderId`)?
3. Why does the Worker call `AddIdentityDirectory()` and not `AddIdentityModule(jwt)`?
