# QA Project Context — Sports Center Management

> Read by the QA skills in `.agents/skills` before they ask discovery questions.

---

## Product

- **Name:** Sports Center Management
- **Type:** Internal management API (backend only; the frontend lives in a separate project)
- **Description:** ASP.NET Core Web API that runs a sports centre: accounts and roles, members, employees and coaches, membership plans and purchases, sports/classes/class sessions, class and PT bookings, attendance, workout plans, cash orders/payments/receipts, reports, notifications, support requests and an audit log.
- **URLs:**
  - Development (HTTP): http://localhost:5184
  - Development (HTTPS): https://localhost:7186
  - Swagger UI: http://localhost:5184/swagger
  - All business endpoints are under `/api/v1`
- **Key user flows:**
  - Sign in / refresh / change password / password recovery
  - Member self-registration and account administration (lock, unlock, roles)
  - Membership purchase, renewal, pause, resume, cancel and expiry
  - Class scheduling, publishing, booking and cancellation
  - PT booking, completion, no-show and attendance
  - Cash order → payment confirmation → receipt
  - Manager dashboard and reports (revenue, members, memberships, classes, coaches)
  - Notifications and member support requests
  - Manager audit log

---

## Tech Stack

### Backend

- **Framework:** ASP.NET Core Web API on .NET 10
- **Language:** C# (nullable enabled, implicit usings)
- **API style:** REST + JSON, RFC 7807 ProblemDetails for errors, error `code` per §25.1
- **Auth:** JWT bearer access tokens (60 min) + refresh tokens stored as SHA-256 hashes
- **Validation:** data annotations plus service-level rules; business rules always run server-side
- **Serialization:** `System.Text.Json`, camelCase

### Database

- **Engine:** SQL Server (local instance, database `SportsCenterManagement`, Windows authentication in Development)
- **ORM:** EF Core 10 (`SportsCenterDbContext`, 26-table approved schema)
- **Schema reference:** user-supplied `../01_create_sports_center_database.sql` (outside this repository); supplemental SQL lives in `database/`
- **Seeding:** development seeding is configuration-driven and idempotent

### Frontend

- Not part of this repository. CORS allows `http://localhost:5173` and `http://127.0.0.1:5173`.

---

## Repository Layout

| Path | Contents |
|---|---|
| `src/SportsCenterManagement.Domain` | Entities and domain rules |
| `src/SportsCenterManagement.Application` | Use-case contracts, DTOs, service interfaces, error codes |
| `src/SportsCenterManagement.Infrastructure` | EF Core, Identity, and service implementations |
| `src/SportsCenterManagement.Api` | Controllers, middleware, policies, composition root |
| `tests/SportsCenterManagement.Tests` | xUnit unit and integration tests (`WebApplicationFactory` + EF Core InMemory) |
| `docs/` | Specification-derived design notes |
| `README.md` | The API contract and behaviour reference (source of truth for QA) |

---

## Test Frameworks

- **Unit/integration:** xUnit 2.9, `Microsoft.AspNetCore.Mvc.Testing`, EF Core InMemory, coverlet
- **Test count/results:** obtain from the current `dotnet test` output; historical results do not establish the current status
- **Commands:**
  - `dotnet build SportsCenterManagement.sln`
  - `dotnet test SportsCenterManagement.sln --no-build`
- **Test data:** deterministic factories in `tests/SportsCenterManagement.Tests`; unique phone numbers per test because duplicate phones are rejected
- **No UI automation yet:** Playwright/Selenium/Appium skills apply only to a future frontend or to API-level HTTP tests

---

## CI/CD

- No pipeline is committed yet. Any CI work must run `dotnet restore`, `dotnet build` and `dotnet test` on the solution.

---

## Environments

- **Local:** SQL Server on the developer machine, `ASPNETCORE_ENVIRONMENT=Development`
- **Time zone:** all business dates and reports use Asia/Ho_Chi_Minh (UTC+7); stored timestamps are UTC
- **No staging or production environment is configured in this repository**

---

## Quality Goals

- **Specification reading notes:** [v1.1 scope, business rules and source gaps](../docs/spec-v1.1-reading-notes.md), read on 2026-12-03 from `C:/Users/cubin/Downloads/Sports_Center_Management_Spec_v1.1_No_Refund.docx`. These notes summarize requirements; they do not establish implementation compliance.
- Match `Sports_Center_Management_Spec_v1.1_No_Refund.docx` and the `README.md` contract exactly; the backend computes every amount, date and status — never the client
- No real personal data in tests or fixtures; use synthetic names, phones and emails
- Preserve history: business rows are cancelled/expired/archived, never deleted
- Every money rule (payments, receipts, revenue) must be verified server-side
- Regression suite must stay green; do not weaken or skip tests to make a check pass

---

## Risk Areas

- Payment confirmation and duplicate/idempotent requests (`Idempotency-Key`, one-success-per-order)
- Membership state machine (Active, Suspended, Cancelled, Expired, Scheduled) and renewal
- Concurrent booking of the last seat (`Serializable` transaction + filtered unique index)
- Coach double-booking across class sessions and PT sessions
- Attendance locking and credit consumption (exactly once)
- Role and ownership checks on every endpoint, including self-lock and last-manager protections
- Time-zone boundaries in reports (local calendar day vs UTC instant)

---

## Team & Process

- Backend-only delivery; each chapter of the specification is reviewed against the tests
- Report results in Vietnamese, concise and evidence-based


## SePay integration tests (2026-12-07)

The BE also supports disabled-by-default BankTransfer/SePay alongside Cash. `SePayProtocolTests`, `SePayCheckoutTests` (including lifecycle partial), and `SqlSePayCheckoutTests` cover signed fixture webhooks, exact matching, reconciliation, expiry and settlement atomicity. These tests use synthetic keys/accounts and disposable generated `SportsCenterSePay_<guid>` databases, not live SePay transfers. `database/SePayPayments.sql` upgrades SQL-baseline fixtures to the current payment model; EF-based fixtures apply migrations normally. Never configure a real bank or infer real-money authorization from test execution.
