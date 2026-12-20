# TradeBase

Multi-warehouse B2B ordering platform: partial availability at checkout, immediate inventory
reservation, simulated payments. Built as a **modular monolith** on .NET 10.

> Status: **all seven modules are complete** (Catalog, Inventory, Orders, Identity, Payments,
> Fulfillment and Notifications) from
> domain to infrastructure (EF Core, SQL Server), including checkout (quote → accept → order +
> reservation in one transaction), simulated payments that confirm the order, shipments from
> picking to delivery, the Worker job that expires unpaid orders, and sign-in with ASP.NET Core
> Identity and JWT access tokens. Shared persistence (unit of work, retry in a fresh scope, F5)
> exists, and an HTTP API exposes them ([docs/api.md](docs/api.md)). A transactional outbox
> carries integration events to the Worker ([docs/outbox.md](docs/outbox.md)), where
> Notifications emails the customer when an order is placed, paid and shipped.

---

## 1. Folder layout

```
TradeBase/
├── global.json                  Pins the .NET SDK (10.0.x) so everyone builds with the same one
├── Directory.Build.props        Settings applied to EVERY project (net10.0, nullable, warnings-as-errors)
├── Directory.Packages.props     Central Package Management: every NuGet version lives here, once
├── TradeBase.slnx               Solution file (new XML format)
├── appsettings.Shared.json      The database connection string, for the hosts, dotnet ef and the tests
├── src/
│   ├── Hosts/
│   │   ├── TradeBase.Api                  ASP.NET Core Web API (controllers, auth, middleware)
│   │   └── TradeBase.Worker               Background worker (outbox processing, order expiration)
│   ├── BuildingBlocks/
│   │   ├── TradeBase.SharedKernel         Tiny domain primitives shared by all modules
│   │   ├── TradeBase.BuildingBlocks.Application     Cross-cutting application abstractions
│   │   └── TradeBase.BuildingBlocks.Infrastructure  Shared technical plumbing
│   └── Modules/
│       ├── Catalog/        ┐
│       ├── Inventory/      │  each module has the same four projects:
│       ├── Orders/         │    TradeBase.<Module>.Domain
│       ├── Payments/       │    TradeBase.<Module>.Application
│       ├── Fulfillment/    │    TradeBase.<Module>.Infrastructure
│       ├── Identity/       │    TradeBase.<Module>.Contracts
│       └── Notifications/  ┘
└── tests/
    ├── Modules/TradeBase.<Module>.UnitTests   every module
    ├── TradeBase.IntegrationTests             Real API + real SQL Server
    └── TradeBase.ArchitectureTests            Enforces the dependency rules below
```

## 2. The four projects inside a module

| Project | Contains (later) | References |
|---|---|---|
| **Domain** | Aggregates, entities, value objects, domain events, invariants. Pure C#. | SharedKernel only |
| **Application** | Use cases (Checkout, CancelOrder…), ports/interfaces the use cases need. | own Domain, own Contracts, BuildingBlocks.Application, *other modules' Contracts* |
| **Infrastructure** | EF Core configurations, repositories, SQL, external services. Implements Application's interfaces. | own Application, BuildingBlocks.Infrastructure |
| **Contracts** | The module's **public API** for other modules: request/response DTOs, integration events, service interfaces (e.g. `IInventoryService`). | SharedKernel only (C9) |

**Why Contracts exists:** the spec says Orders may *ask* Inventory to reserve stock, but must not
load `InventoryBalance` and change it. If `Orders.Application` referenced `Inventory.Application`
or `Inventory.Domain`, nothing would stop that. By referencing only `Inventory.Contracts`, Orders
physically cannot see Inventory's entities. The compiler enforces the boundary.

**Why Domain has no reference to EF Core:** it's the dependency rule from Clean Architecture.
Dependencies point *inward*: Infrastructure → Application → Domain. Business rules don't depend
on the database. The database depends on the business rules.

## 3. Dependency graph (what references what today)

```
Api / Worker  ──►  every <Module>.Infrastructure  +  BuildingBlocks.Infrastructure
                   (the hosts are the "composition root": the only place everything is wired together)

<M>.Infrastructure ──► <M>.Application ──► <M>.Domain ──► SharedKernel
                                       ──► <M>.Contracts
                                       ──► BuildingBlocks.Application ──► SharedKernel

Cross-module (Application → other module's Contracts ONLY):
  Inventory.Application    ──► Catalog.Contracts      (product must exist to receive stock)
  Orders.Application       ──► Catalog.Contracts      (price + name snapshots at checkout)
                           ──► Inventory.Contracts    (availability, reserve, release)
  Payments.Application     ──► Orders.Contracts       (confirm order on successful payment)
  Fulfillment.Application  ──► Orders.Contracts       (work queue, order status changes)
                           ──► Inventory.Contracts    (consume reservation on shipment)
  Notifications.Application ─► Orders.Contracts       (react to "order placed")
                           ──► Payments.Contracts     (react to "payment succeeded")
                           ──► Fulfillment.Contracts  (react to "shipment shipped")
                           ──► Identity.Contracts     (who to email)
```

Catalog and Identity don't depend on any other module. Add a
cross-module reference only when a use case actually needs it, and be able to say which one.

## 4. Rules the ArchitectureTests project enforces

1. `*.Domain` references nothing except `SharedKernel` (no EF Core, no ASP.NET).
2. `*.Application` does not reference any `*.Infrastructure`, EF Core or ASP.NET Core.
3. A module never references another module's `Domain`, `Application` or `Infrastructure`, only its `Contracts`.
4. `*.Contracts` references nothing except `SharedKernel` (C9).
5. Only hosts reference `*.Infrastructure`.

Two more keep those rules honest:

- `SharedKernel` references nothing but .NET, since everything it used would reach every
  Domain and Contracts project.
- The cross-module references are exactly the list in section 3. A new one fails the test on
  purpose: add it to the test and to section 3, with the use case that needs it.

For events ([docs/outbox.md](docs/outbox.md)): domain events live in a Domain project,
integration events in a Contracts project, and integration events hold only plain values.

The tests read the **compiled** assemblies, with plain reflection (no library). The compiler
records a reference only when code uses a type from it, so a rule fails the moment code crosses
a boundary, even through a project it reaches indirectly. A test also checks that every
TradeBase assembly in the build is on the list the rules check, so a new module can't slip
past them.

D8 (no foreign keys across modules) needs no test of its own: each module's `DbContext` can only
map its own entities, and rule 3 keeps other modules' entities out of reach.

## 5. Decisions made during scaffolding (and why)

| Decision | Reason |
|---|---|
| Per-module Infrastructure projects | Each module owns its own persistence mapping (likely one SQL schema per module). Still **one database**, so cross-module transactions stay local. No distributed transactions. |
| BuildingBlocks kept tiny | The spec warns against a generic BuildingBlocks dumping ground. Only genuinely shared primitives go here (base `Entity`, outbox plumbing, unit-of-work abstraction). Business workflows never do. |
| Worker is a separate host | Outbox dispatch and the 15-minute payment expiration run independently of HTTP traffic. It reuses the same module Infrastructure. |
| Central Package Management | One version per package across 40 projects. No version drift. |
| `TreatWarningsAsErrors` | Nullable warnings become build errors, so null bugs surface at compile time. |
| No frontend yet | The spec prioritizes inventory + checkout. A `frontend/` (React + TS, Vite) comes later. |

## 6. Design documents

| Document | Contents |
|---|---|
| [docs/domain-decisions.md](docs/domain-decisions.md) | D1–D8: business rules the spec left open |
| [docs/foundation-decisions.md](docs/foundation-decisions.md) | F1–F5: technical choices every module depends on |
| [docs/modules/inventory.md](docs/modules/inventory.md) | Inventory module: design, decisions I1–I4, and what was built |
| [docs/modules/catalog.md](docs/modules/catalog.md) | Catalog module, as built, and decisions C1–C9 |
| [docs/modules/orders.md](docs/modules/orders.md) | Orders module and checkout: design as built, decisions O1–O8, known gaps |
| [docs/modules/identity.md](docs/modules/identity.md) | Identity module: users, customer accounts, employees, tokens; decisions ID1–ID8, known gaps |
| [docs/modules/payments.md](docs/modules/payments.md) | Payments module: payments, attempts, idempotency, the simulated provider; decisions P1–P5, known gaps |
| [docs/modules/fulfillment.md](docs/modules/fulfillment.md) | Fulfillment module: shipments from the work queue to delivery; decisions FU1–FU5, known gaps |
| [docs/modules/notifications.md](docs/modules/notifications.md) | Notifications module: emails from integration events, sent once per person; decisions N1–N6, known gaps |
| [docs/api.md](docs/api.md) | HTTP API: endpoints, who may call them, error responses; decisions A1–A5, known gaps |
| [docs/outbox.md](docs/outbox.md) | Transactional outbox: integration events, how they're written and delivered; decisions OB1–OB6, known gaps |

## 7. Next steps (from the spec, section 9)

1. ~~Catalog module~~, ~~Inventory module~~, ~~Orders module with checkout~~, ~~Identity
   module~~, ~~HTTP endpoints~~, ~~Payments module~~ and ~~Fulfillment module~~: done.
2. ~~Architecture tests~~: done (section 4).
3. ~~Transactional outbox~~: done ([docs/outbox.md](docs/outbox.md)).
4. ~~Notifications module~~: done ([docs/modules/notifications.md](docs/modules/notifications.md)).

## 8. Running the API locally

The API needs a JWT signing key, which is a secret and so is not in any committed file
([Identity, section 5](docs/modules/identity.md#5-tokens-identitycontracts-and-the-api)). Set it
once per machine:

```powershell
dotnet user-secrets set "Identity:Jwt:SigningKey" "<at least 32 random characters>" --project src/Hosts/TradeBase.Api
```

Only an administrator can create employees, so the API creates the first one at startup from
three more secrets ([API, A5](docs/api.md#2-decisions)). The password needs 12 characters or more:

```powershell
dotnet user-secrets set "Identity:FirstAdministrator:Email" "admin@tradebase.local" --project src/Hosts/TradeBase.Api
```

```powershell
dotnet user-secrets set "Identity:FirstAdministrator:Password" "<a local password, 12+ characters>" --project src/Hosts/TradeBase.Api
```

```powershell
dotnet user-secrets set "Identity:FirstAdministrator:FullName" "Local Administrator" --project src/Hosts/TradeBase.Api
```

Then start it. In Development the API creates the database and applies every module's
migrations itself:

```powershell
dotnet run --project src/Hosts/TradeBase.Api
```

`src/Hosts/TradeBase.Api/TradeBase.Api.http` then walks through the whole checkout, request by
request. Put the administrator password you chose in its `@adminPassword` line.

## 9. Running the tests

```powershell
dotnet test TradeBase.slnx
```

The unit and architecture tests need nothing. The integration tests need a SQL Server: each
test class makes its own empty database there (`TradeBase_Tests_<random>`), applies the
migrations, and deletes it when it's done. They never touch the `TradeBase` database.

That server is the one in the shared connection string (below); the database name in it is
replaced.

## 10. The database connection string

It is written once, in `appsettings.Shared.json` at the root of the repository: LocalDB, which
comes with Visual Studio, and a database named `TradeBase`. Everything reads it from there,
through `SharedSettings` (BuildingBlocks.Infrastructure):

| Who | How |
|---|---|
| API and Worker | Load the file as their lowest-priority settings, so their own appsettings, user secrets and environment variables can override it |
| `dotnet ef` tools | Each module's design-time factory calls `SharedSettings.ConnectionString()` |
| Integration tests | Use its server for their throwaway databases |

To use another SQL Server, such as one in Docker or in CI, don't edit the file: set the
environment variable `ConnectionStrings__TradeBase`. It overrides the file for all of them.
For example, in PowerShell:

```powershell
$env:ConnectionStrings__TradeBase = "Server=localhost,1433;Database=TradeBase;User Id=sa;Password=<the container's password>;TrustServerCertificate=True"
```

A deployed app has no repository around it, so it finds no file and takes the connection
string from its environment.
