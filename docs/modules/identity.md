# Identity module

Status: **built**, domain to infrastructure, plus token checking in the API host. Builds on
[domain-decisions.md](../domain-decisions.md) (D6, D7, D8) and
[foundation-decisions.md](../foundation-decisions.md) (F1–F5). Module decisions are in
section 7. Section 9 lists what is deliberately not done yet.

---

## 1. Responsibility

**Identity answers two questions: who is this person, and what kind of user are they?**

**Identity owns:** logins (email, password, lockout), the three roles, customer accounts (the
businesses that buy) and employee profiles. It issues the access token every other endpoint
relies on.

**Identity does not:**
- decide what a role may do in another module. The API's policies say *which role* may call an
  endpoint; the use case still checks ownership (O8).
- know about orders, payments or stock (spec section 4: "must not directly manipulate business
  transactions").

Nothing in other modules calls Identity. They get the signed-in user from the **token**: user
ID, role, and for customers the `CustomerId` that Orders already stores.

---

## 2. Vocabulary

| Term | Meaning |
|---|---|
| **User** | A person who signs in. Email, password hash, lockout state, one role. Stored by ASP.NET Core Identity as `ApplicationUser`. |
| **Customer account** | A business (spec 3.6). Its ID is the `CustomerId` on quotes and orders. Has users; today exactly one. |
| **Employee profile** | A StockFlow employee's name and whether they still work here. Same ID as their user. |
| **Role** | `Customer`, `WarehouseStaff` or `Administrator`. Exactly one per user. |
| **Access token** | A signed JWT the client sends as `Authorization: Bearer …`. Valid for 60 minutes. |
| **Lockout** | After 5 wrong passwords in a row, the user is refused for 15 minutes, even with the right password. |

---

## 3. The three objects, and where each lives

```
 Infrastructure (ASP.NET Core Identity)        Domain (plain C#)
 ┌──────────────────────────────┐   CustomerId   ┌────────────────────┐
 │ ApplicationUser               │──────────────►│ CustomerAccount     │
 │  email, password hash,        │   (nullable)   │  CompanyName, Status│
 │  lockout, security stamp      │               └────────────────────┘
 │  + role (UserRoles table)     │   same ID      ┌────────────────────┐
 │                               │◄──────────────│ EmployeeProfile     │
 └──────────────────────────────┘                │  FullName, IsActive │
                                                 └────────────────────┘
```

**Why `ApplicationUser` is not in the domain.** It must derive from Identity's
`IdentityUser<Guid>`, and README rule 1 says a Domain project references nothing but
SharedKernel. So the domain holds the two business objects, and the login stays a framework
type in Infrastructure (ID1).

### 3.1 CustomerAccount

| Field | Notes |
|---|---|
| `Id` (`CustomerId`) | Shared ID type (D7), created by Identity (F2) |
| `CompanyName` | Up to 200 characters. Not unique: two businesses may share a name. |
| `Status` | `Active` or `Suspended` |
| `RegisteredAt`, `SuspendedAt` | From `TimeProvider` (F3) |

Methods: `Register`, `Rename`, `Suspend(now)`, `Reactivate()`. Suspend and reactivate are
idempotent. The domain never fails; every rule that can fail needs a user or a password, so it
lives in a use case (same as Catalog).

### 3.2 EmployeeProfile

| Field | Notes |
|---|---|
| `Id` (`UserId`) | The employee's user ID. One profile per employee login. |
| `FullName` | Up to 200 characters |
| `IsActive`, `CreatedAt`, `DeactivatedAt` | Deactivating keeps the row |

`UserId` lives in Identity.Domain because only Identity uses it (D7). It moves to SharedKernel
when Orders' history or Inventory's movements start recording a user (see section 9).

---

## 4. Use cases

| Use case | Who | What it does |
|---|---|---|
| Register customer | Anyone | Creates the customer account **and** its user (role Customer) in one transaction |
| Sign in | Anyone | Checks the password, counts failures, checks the account is active, issues a token |
| Change password | Signed-in user | Requires the current password |
| Rename customer account | Customer | Changes the company name of *their* account |
| Suspend / reactivate customer account | Administrator | Suspended accounts can't sign in |
| Create employee | Administrator | Creates the user (WarehouseStaff or Administrator) and profile in one transaction |
| Deactivate / reactivate employee | Administrator | Can't deactivate yourself |
| Get my profile, list customer accounts, list employees | User / Administrator | Reads only |

### 4.1 Sign in, step by step

1. Validate the input.
2. Find the user by email. **Unknown email → `InvalidCredentials`.**
3. Check the password through Identity, which counts the failure or resets the count.
4. **Commit, whatever the outcome.** The failure count must be saved, or five failures would
   never add up to a lockout.
5. Wrong password → `InvalidCredentials` (the same error as step 2). Locked out → `LockedOut`.
6. Only now, with the right password: customer whose account is suspended →
   `CustomerAccountSuspended`; employee who is deactivated → `EmployeeDeactivated`.
7. Issue the token.

All sign-in errors have kind **Unauthorized** (HTTP 401), added to F1 for this module.

---

## 5. Tokens (Identity.Contracts and the API)

The token carries:

| Claim | Value |
|---|---|
| `sub` | User ID |
| `email` | Email |
| `role` | One of the three roles |
| `customer_id` | Customers only: their `CustomerId` |
| `jti` | A unique token ID |

`Identity.Contracts` holds the names (`IdentityRoles`, `IdentityClaims`) and two helpers,
`User.GetUserId()` and `User.GetCustomerId()`, for endpoints. Orders' handlers will take their
`CustomerId` input from `GetCustomerId()` (O8).

The API host checks every token (`Api/Authentication/AuthenticationSetup.cs`) with
`JwtSettings.CreateValidationParameters()`, the same settings Identity signs with, and defines
three policies: `Customer`, `WarehouseStaff` (administrators included), `Administrator`.

**Configuration.** `Identity:Jwt:Issuer`, `Audience` and `AccessTokenMinutes` are in
`appsettings.json`. The signing key is a secret, so it is **not** in any committed file. The
API refuses to start without it. Locally:

```powershell
dotnet user-secrets set "Identity:Jwt:SigningKey" "<at least 32 random characters>" --project src/Hosts/StockFlow.Api
```

---

## 6. Database

All tables in schema `identity`. Identity's tables are renamed without the `AspNet` prefix.

| Table | Notes |
|---|---|
| `Users` | Identity's columns + `CustomerId` (FK → CustomerAccounts, indexed). **`UserNameIndex`** is unique on the normalized user name, which is the email. |
| `Roles` | The three roles, inserted by the migration with fixed IDs |
| `UserRoles` | One row per user |
| `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims` | Come with Identity; unused for now |
| `CustomerAccounts` | `CHECK Status IN ('Active','Suspended')`; index on `CompanyName` |
| `EmployeeProfiles` | Key = user ID. No FK to `Users` (see ID2). |

No row versions: no Identity rule depends on what was read before writing. Identity's own
`ConcurrencyStamp` column protects the user row (lockout counts, password changes), and the
unit of work turns a mismatch into a retry (F5).

```powershell
dotnet ef migrations add <Name> --project src/Modules/Identity/StockFlow.Identity.Infrastructure --output-dir Persistence/Migrations
dotnet ef database update --project src/Modules/Identity/StockFlow.Identity.Infrastructure
```

---

## 7. Module decisions

**ID1. ASP.NET Core Identity does credentials, behind an application port.** Password hashing,
lockout and the password policy are easy to get subtly wrong, and the spec names Identity. The
handlers talk to `IUserAccounts`; `UserAccounts` implements it with `UserManager`. So handlers
are tested with a fake, and no Identity type reaches the application layer. `AddIdentityCore`
is used, not `AddIdentity`: the latter adds cookie sign-in for server-rendered pages, which a
token API doesn't need. `SignInManager` isn't used either (it needs an HTTP request); its
password-check steps are repeated in `UserAccounts.CheckPasswordAsync`.

**ID2. A login, a business and an employee are three objects.** A customer account is a
company; its users are people. Keeping them apart lets an account get more users later without
moving data (spec 3.6), and keeps the domain free of password fields. The link is
`ApplicationUser.CustomerId`. `EmployeeProfile` shares its user's ID instead; EF Core can't put
a foreign key between a `UserId` column and Identity's `Guid` key, so the two rows are kept
together by being created in the same transaction by the same use case.

**ID3. One role per user, three fixed roles.** Every rule so far depends on *kind of user*, not
on fine-grained permissions. The roles are data the code relies on, so the migration inserts
them. Role names are public constants in Contracts because API policies use them.

**ID4. Short-lived JWT access tokens, no refresh tokens yet.** The token lets every endpoint
authorize without a database call. HMAC-SHA256 with one secret, because the same app issues and
checks. The cost: a token stays valid for up to 60 minutes after its account is suspended or
its password changed (section 9).

**ID5. Identity's writes join the unit of work.** Out of the box, every `UserManager` call saves
immediately. Registration must save the user and the account together, or a failure could
leave an email taken by a login that belongs to nothing. `StagingUserStore` turns
`AutoSaveChanges` off, and skips the update `UserManager` makes on a user that hasn't been
inserted yet (without that, EF sends an UPDATE for a row that doesn't exist; the integration
tests fail if it is removed). The user name is set to the email, so Identity's unique
`UserNameIndex` also guarantees unique emails, and a race past Identity's own check returns the
same `EmailTaken` (D6). `IdentityModuleDbContext` derives from `IdentityDbContext`, so it can't
derive from `ModuleDbContext`; it enlists with the `DatabaseSession` itself (now a public
method).

**ID6. Customers sign themselves up; employees are created by administrators.** A customer
account is active immediately; there is no approval step. Suspending an account or
deactivating an employee blocks sign-in but cancels nothing: orders already placed carry on.

**ID7. Password policy: 12 characters, no composition rules; lockout after 5 failures for 15
minutes.** Length matters more than "one digit and one symbol" (NIST SP 800-63B), and
composition rules push people to `Password1!`. Lockout slows down password guessing. Lockout
timing is Identity's own: it reads the system clock, not `TimeProvider` (F3 can't reach inside
a library). So tests can't jump past a lockout; they only check that it starts.

**ID8. Sign-in doesn't reveal which emails exist.** Unknown email and wrong password give the
same error, and account status is only reported to someone who knew the password. One leak
remains, by design: `LockedOut` tells a guesser the email exists, because a real user needs to
know why they can't sign in.

---

## 8. Tests

- `tests/Modules/StockFlow.Identity.UnitTests`, 35 tests:
  - `Domain/`: customer account and employee profile rules, idempotent status changes.
  - `Application/`: every handler over fakes, including the sign-in order of checks (ID8)
    and that a failed sign-in is still committed (ID7).
- `tests/StockFlow.IntegrationTests/Identity`, 10 tests against LocalDB with real ASP.NET Core
  Identity:
  - register, sign in, and validate the token with the API's own validation settings;
  - a rejected password and a duplicate email save **no** customer account (ID5);
  - four simultaneous registrations with one email create exactly one user;
  - five wrong passwords lock the user out, across separate requests; a success resets the count;
  - suspend / reactivate, employee roles and deactivation, password change, account search.

---

## 9. Not done yet (known gaps)

- **HTTP endpoints.** Register, sign in, "me", and the administrator screens. No module has
  endpoints yet; the handlers and the token checking are ready for them.
- **The first administrator.** Only an administrator can create employees, so the first one
  needs a seeding step (a command-line option or a startup task reading user secrets).
- **Revoking tokens.** A suspended customer or a changed password doesn't end tokens already
  issued. Options: refresh tokens with short access tokens, or checking Identity's security
  stamp on each request.
- **Email confirmation and password reset.** Both need Identity's token providers and the
  Notifications module to send the email.
- **Timing.** Signing in with an unknown email skips the password hash, so it answers slightly
  faster than a wrong password. Hashing a dummy password would close that.
- **Who did it.** Orders' history (O7) and Inventory's `PerformedBy` (I4) still record actors as
  text. With users in place, `UserId` can move to SharedKernel and be recorded instead.
- **A contract for other modules.** Nothing needs one yet. Notifications will need the
  customer's email (e.g. `ICustomerDirectory`) when it is built.

---

## 10. Check your understanding

- Why is `ApplicationUser` in Infrastructure while `CustomerAccount` is in Domain?
- What would go wrong if registration saved the user and the account in two transactions?
- Why does sign-in commit even when the password is wrong?
- Why is the password checked *before* the account status?
- A customer is suspended at 10:00 with a token issued at 09:50. Until when can they still
  call the API, and what would fix that?
- How does an Orders endpoint learn the `CustomerId` without calling Identity?
