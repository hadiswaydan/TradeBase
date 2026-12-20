# HTTP API

Status: **built** for every module, with end-to-end tests
(`tests/StockFlow.IntegrationTests/Api`). Written after the code, so it describes what exists.

---

## 1. What the API host does, and what it doesn't

The API host (`src/Hosts/StockFlow.Api`) is the **composition root** plus a thin HTTP layer.
Every controller action does exactly three things:

1. Read the request: route values, query string, body, and **who is calling** (from the token).
2. Run **one** use case through the `UseCaseRunner` (own scope, retry on conflicts, F5).
3. Turn the `Result` into a response: success → 200/201/204, failure → ProblemDetails.

No business rule lives in a controller. If you catch yourself writing an `if` about stock,
prices or order status in one, it belongs in a handler or the domain.

```
HTTP request ─► Controller ─► UseCaseRunner ─► Handler ─► Domain
                    ▲                              │
                    └──── Result ◄─────────────────┘
                    (ErrorResponse maps the error kind to a status code)
```

---

## 2. Decisions

**A1. Controllers in the API host, one folder per module.** `Controllers/Catalog`,
`Controllers/Inventory`, and so on. They share a small base class, `ApiController`, that holds
the runner and the error mapping. Modules stay free of ASP.NET: rule 5 (only hosts reference
Infrastructure) and the Application layer never see HTTP.
*Why controllers, not minimal APIs:* the project was scaffolded with them, attributes keep the
route, the policy and the response types next to the action, and they read top to bottom.

**A2. Every error is a ProblemDetails body with a `code`.**

| Error kind | Status | Example code |
|---|---|---|
| Validation | 400 | `Validation.Failed` |
| Unauthorized | 401 | `Identity.InvalidCredentials` |
| NotFound | 404 | `Orders.OrderNotFound` |
| Conflict | 409 | `Identity.EmailTaken` |
| BusinessRule | 422 | `Inventory.InsufficientStock` |

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.2",
  "title": "Unauthorized",
  "status": 401,
  "detail": "The email or password is incorrect.",
  "code": "Identity.InvalidCredentials",
  "traceId": "00-…"
}
```

The mapping exists once, in `ApiController.StatusCodeFor`. Clients may rely on `code`, never on
`detail`. Three more cases, handled outside the controllers:
- A concurrency conflict that survived all three attempts → **409** with code
  `ConcurrencyConflict` (`ConcurrencyConflictHandler`). The client may try again.
- Any other exception is a bug → **500**, logged, details hidden.
- No token or a token that doesn't fit the policy → **401** or **403**, also as ProblemDetails
  (`UseStatusCodePages`).

**A3. Who may call what.** Policies come from Identity's roles (ID3). A policy only says *which
kind of user* may call an endpoint; the use case still checks *which* order or quote (O8).

| Area | Anyone | Customer | Warehouse staff | Administrator |
|---|---|---|---|---|
| Register, sign in | ✓ | | | |
| My profile, change password | | ✓ | ✓ | ✓ |
| Rename my company | | ✓ | | |
| Browse products, list active categories | ✓ | ✓ | ✓ | ✓ |
| Change products and categories | | | | ✓ |
| Warehouses: list, stock, movements, receive, transfer | | | ✓ | ✓ |
| Shipments: work queue, create, pick, pack, ship, deliver | | | ✓ | ✓ |
| Warehouses: register, update, activate, deactivate | | | | ✓ |
| Quotes, orders, paying them, their shipment (always their own) | | ✓ | | |
| Customer accounts, employees | | | | ✓ |

Administrators can do warehouse work too: the WarehouseStaff policy accepts both roles.

**A4. Who is acting comes from the token, never from the request.** Orders' commands take a
`CustomerId`, but no request body has one: the controller reads it from the token
(`CurrentCustomerId()`). The same goes for the signed-in user (`CurrentUserId()`), which
Orders' history and Inventory's movements record as who acted, and for the acting
administrator when deactivating an employee. Where a command also needs an ID from the URL (`PUT /api/products/{id}`), the body is
a small request record without it (`UpdateProductDetailsRequest`), and the controller builds the
command. That way an ID can't be given twice, once in the URL and once in the body.

**A5. The API can prepare its own database, when configured.** At startup
(`Startup/DatabaseSetup.cs`):
- `Database:MigrateOnStartup = true` applies every module's migrations. It is on in
  `appsettings.Development.json` only. A production deployment would migrate as a separate step,
  so that several API instances starting together don't race.
- An `Identity:FirstAdministrator` section (Email, Password, FullName) creates that
  administrator if no user has the email yet. Only an administrator can create employees, so
  the first one has to come from somewhere. It goes through `CreateEmployeeHandler`, so the
  usual password rules apply. The section belongs in user secrets, like the signing key.

---

## 3. Endpoints

| Method and route | Who | Use case | Success |
|---|---|---|---|
| `POST /api/account/register` | Anyone | Register customer | 201 |
| `POST /api/account/sign-in` | Anyone | Sign in | 200, token |
| `GET /api/account/me` | Signed in | Get my profile | 200 |
| `PUT /api/account/password` | Signed in | Change password | 204 |
| `PUT /api/account/company-name` | Customer | Rename customer account | 204 |
| `GET /api/customer-accounts?search=&page=&pageSize=` | Admin | List customer accounts | 200 |
| `POST /api/customer-accounts/{id}/suspend` · `/reactivate` | Admin | Suspend / reactivate | 204 |
| `GET /api/employees` | Admin | List employees | 200 |
| `POST /api/employees` | Admin | Create employee | 201 |
| `POST /api/employees/{userId}/deactivate` · `/reactivate` | Admin | Deactivate / reactivate | 204 |
| `GET /api/products?categoryId=&page=&pageSize=` | Anyone | Browse products | 200 |
| `GET /api/products/{id}` | Anyone | Get product | 200 |
| `POST /api/products` | Admin | Create product | 201 |
| `PUT /api/products/{id}` | Admin | Update name and description | 204 |
| `PUT /api/products/{id}/price` · `/category` | Admin | Change price / move to category | 204 |
| `POST /api/products/{id}/archive` · `/activate` | Admin | Archive / activate | 204 |
| `GET /api/categories?includeInactive=` | Anyone (inactive: admin) | List categories | 200 |
| `POST /api/categories` · `PUT /api/categories/{id}` | Admin | Create / update category | 201 / 204 |
| `POST /api/categories/{id}/deactivate` · `/activate` | Admin | Deactivate / activate | 204 |
| `GET /api/warehouses` | Staff | List warehouses | 200 |
| `POST /api/warehouses` · `PUT /api/warehouses/{id}` | Admin | Register / update warehouse | 201 / 204 |
| `POST /api/warehouses/{id}/deactivate` · `/activate` | Admin | Deactivate / activate | 204 |
| `GET /api/warehouses/{id}/stock` | Staff | Stock levels | 200 |
| `GET /api/warehouses/{id}/products/{productId}/movements` | Staff | Movement history | 200 |
| `POST /api/warehouses/{id}/receipts` | Staff | Receive stock | 200, receipt ID |
| `POST /api/stock-transfers` | Staff | Transfer stock | 200, transfer ID |
| `POST /api/quotes` | Customer | Request quote | 201 |
| `GET /api/quotes/{id}` | Customer | Get quote | 200 |
| `POST /api/quotes/{id}/accept` | Customer | Accept quote | 201 order placed, or 200 refreshed quote |
| `POST /api/quotes/{id}/reject` | Customer | Reject quote | 204 |
| `GET /api/orders?page=&pageSize=` | Customer | List my orders | 200 |
| `GET /api/orders/{id}` | Customer | Get order | 200 |
| `POST /api/orders/{id}/cancel` | Customer | Cancel order | 204 |
| `POST /api/orders/{id}/payment/attempts` | Customer | Pay order (`Idempotency-Key` header) | 200, attempt Succeeded or Failed |
| `GET /api/orders/{id}/payment` | Customer | Get payment with its attempts | 200 |
| `GET /api/orders/{id}/shipment` | Customer | Get the order's shipment and tracking number | 200 |
| `GET /api/shipments/queue?warehouseId=` | Staff | Paid orders waiting for a shipment | 200 |
| `GET /api/shipments?status=&warehouseId=` | Staff | List shipments | 200 |
| `GET /api/shipments/{id}` | Staff | Get shipment | 200 |
| `POST /api/shipments` | Staff | Create shipment for a Confirmed order | 201 |
| `POST /api/shipments/{id}/start-picking` · `/pack` · `/deliver` | Staff | Next step (repeatable) | 204 |
| `POST /api/shipments/{id}/ship` | Staff | Ship with tracking number (once) | 204 |
| `GET /api/notifications?page=&pageSize=` | Customer | Emails sent to my business, newest first ([N6](modules/notifications.md#6-module-decisions)) | 200 |

**Accepting a quote has two successful answers.** If prices and stock still match, the order is
placed: 201, with the order's URL in `Location`. If something changed, nothing is placed and the
answer is 200 with a refreshed quote (O5); the customer looks at it and accepts that one.
Neither is an error: the customer did nothing wrong.

**Paying has the same shape** ([Payments, P4](modules/payments.md#7-module-decisions)): a declined
card is 200 with `"status": "Failed"`, because the attempt was made and recorded. Send a new
`Idempotency-Key` for each try and the same one when resending; the same key always gets the
same answer and is never charged twice.

Not exposed, on purpose: reserve, release and consume stock (Orders and Fulfillment call them
through `IInventoryService`), confirming an order (Payments does it when a payment succeeds)
and the order's fulfillment steps (shipment endpoints move the order along), and expiring
orders (the Worker).

---

## 4. Trying it

`src/Hosts/StockFlow.Api/StockFlow.Api.http` walks through the whole flow: the administrator
sets up a product and a warehouse with stock, a customer registers, gets a quote, orders and
pays (once declined, then successfully), and the administrator ships and delivers it.
Visual Studio, Rider and VS Code (REST Client) can run it; each request reuses the token and
IDs from the earlier answers. Set up user secrets first (README, section 8).

The API description is at `/openapi/v1.json` in Development.

---

## 5. Not done yet (known gaps)

- **A browsable API page.** Only the OpenAPI JSON is served. A UI (Scalar or Swagger UI) is
  one package and one line away, with a bearer-token field.
- **Reading one employee, category, receipt or transfer.** No use case needs it yet, so
  creating an employee or a category points `Location` at the list.
- **Rate limiting on sign-in.** Lockout stops guessing one account's password (ID7) but not
  trying one password on many accounts. ASP.NET Core's rate limiter would close that.

---

## 6. Check your understanding

- Why does no request body contain a `CustomerId`?
- A handler returns `Error.BusinessRule(...)`. Which line decides that this becomes 422?
- Why does accepting a quote answer 200 instead of 409 when the quote no longer holds?
- What would break if two API instances both had `Database:MigrateOnStartup` on in production?
