# API Security Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Connect the API to the approved SQL Server database and provide secure Identity login, JWT authorization, standardized errors, and development Swagger.

**Architecture:** The API composition root registers SQL Server EF Core, Identity, JWT bearer validation and MVC error behavior. Application owns the login DTOs and contract; Infrastructure implements the Identity-backed token service; API owns HTTP endpoints, middleware and Swagger configuration.

**Tech Stack:** .NET 10, ASP.NET Core Identity, EF Core SQL Server, JWT Bearer, Swashbuckle, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-01-api-security-foundation-design.md`

## Global Constraints

- Preserve the approved 26-table SQL schema and existing Identity mappings (`Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`).
- JWT signing keys and production database credentials must never be committed; signing keys require at least 32 bytes.
- JWT validation must verify issuer, audience, signature and expiry with zero clock-skew.
- The only roles are `CenterManager`, `Coach`, `Member`, and `Receptionist`.
- Swagger is development-only; protected endpoints require authenticated users by default.
- All unexpected failures return RFC 7807 responses without stack traces or database details.

## Review Focus

- Missing or short JWT signing key: startup fails with a clear configuration error; cover in Task 1.
- A disabled or locked Identity user: login does not issue a token or disclose sensitive account state; cover in Task 3.
- A valid token with an unknown issuer, audience, expired timestamp, or invalid signature: protected route returns 401; cover in Task 4.
- An authenticated user missing the endpoint role: request returns 403; cover in Task 4.
- An exception with sensitive details: response is `application/problem+json` with a trace ID and no exception details; cover in Task 5.

---

## File Structure

| File | Responsibility |
|---|---|
| `src/SportsCenterManagement.Api/Program.cs` | Composition, middleware order, Swagger and API policies. |
| `src/SportsCenterManagement.Api/appsettings*.json` | Non-secret configuration shape and development connection string. |
| `src/SportsCenterManagement.Api/Controllers/AuthController.cs` | Login HTTP endpoint. |
| `src/SportsCenterManagement.Api/Controllers/DiagnosticsController.cs` | Development verification endpoints for authenticated and role behavior. |
| `src/SportsCenterManagement.Api/Middleware/ExceptionHandlingMiddleware.cs` | Safe handling of unexpected exceptions. |
| `src/SportsCenterManagement.Application/Contracts/Auth/*` | Login request and login result DTOs. |
| `src/SportsCenterManagement.Application/Interfaces/IAuthService.cs` | Authentication service contract. |
| `src/SportsCenterManagement.Infrastructure/Identity/*` | JWT settings, result types and Identity-backed authentication implementation. |
| `tests/SportsCenterManagement.Tests/*` | Unit and integration coverage for configuration, token issuance, authorization and errors. |

### Task 1: Configuration, SQL Server and Identity registration

**Files:**
- Modify: `src/SportsCenterManagement.Api/Program.cs`
- Modify: `src/SportsCenterManagement.Api/appsettings.json`
- Modify: `src/SportsCenterManagement.Api/appsettings.Development.json`
- Modify: `src/SportsCenterManagement.Api/SportsCenterManagement.Api.csproj`
- Create: `src/SportsCenterManagement.Infrastructure/Identity/JwtOptions.cs`
- Test: `tests/SportsCenterManagement.Tests/ApiConfigurationTests.cs`

**Interfaces:**
- Produces: `JwtOptions` with `Issuer`, `Audience`, `SigningKey`, and `AccessTokenMinutes`; valid options are injected using `IOptions<JwtOptions>`.
- Produces: configured `SportsCenterDbContext` and `UserManager<ApplicationUser>` in the API DI container.

- [ ] **Step 1: Write failing configuration tests**

Test that valid options bind successfully and a missing or shorter-than-32-byte signing key throws during startup validation.

- [ ] **Step 2: Run configuration tests to verify they fail**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~ApiConfigurationTests`

Expected: FAIL because JWT options and startup validation do not exist.

- [ ] **Step 3: Add `JwtOptions` and API registrations**

Configure SQL Server with `ConnectionStrings:SportsCenterManagement`; register Identity EF stores, password and lockout behavior, and options validation. Add the required JWT bearer and Swagger packages to the API project.

- [ ] **Step 4: Add non-secret configuration**

Set issuer, audience and a 60-minute access-token lifetime in `appsettings.json`; put the local integrated-security SQL Server connection in `appsettings.Development.json`; document User Secrets commands for the signing key in the README.

- [ ] **Step 5: Run configuration tests and build**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~ApiConfigurationTests; dotnet build SportsCenterManagement.sln --no-restore`

Expected: PASS with zero warnings and errors.

### Task 2: Authentication contract and token issuer

**Files:**
- Create: `src/SportsCenterManagement.Application/Contracts/Auth/LoginRequest.cs`
- Create: `src/SportsCenterManagement.Application/Contracts/Auth/LoginResponse.cs`
- Create: `src/SportsCenterManagement.Application/Interfaces/IAuthService.cs`
- Create: `src/SportsCenterManagement.Infrastructure/Identity/AuthResult.cs`
- Create: `src/SportsCenterManagement.Infrastructure/Identity/IdentityAuthService.cs`
- Modify: `src/SportsCenterManagement.Infrastructure/SportsCenterManagement.Infrastructure.csproj`
- Test: `tests/SportsCenterManagement.Tests/IdentityAuthServiceTests.cs`

**Interfaces:**
- Consumes: `JwtOptions` via `IOptions<JwtOptions>`, `UserManager<ApplicationUser>` and `SignInManager<ApplicationUser>`.
- Produces: `Task<AuthResult> LoginAsync(string login, string password, CancellationToken cancellationToken)` through `IAuthService`.
- Produces: a `LoginResponse` containing `AccessToken`, `TokenType`, `ExpiresAtUtc`, `UserId`, `UserName`, and roles.

- [ ] **Step 1: Write failing token-issuance tests**

Test valid credentials create a token carrying subject, name, JWT ID and the caller’s `CenterManager` role; test invalid credentials produce the same safe failure result.

- [ ] **Step 2: Run authentication-service tests to verify they fail**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~IdentityAuthServiceTests`

Expected: FAIL because contracts and service do not exist.

- [ ] **Step 3: Create contracts and `IdentityAuthService`**

Search username first and email second. Reject unknown, disabled, locked, unconfirmed and invalid-password users with non-enumerating failure responses. For successful users, load Identity roles and generate HMAC-SHA256 tokens with issuer, audience and expiry from options.

- [ ] **Step 4: Run authentication-service tests**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~IdentityAuthServiceTests`

Expected: PASS.

### Task 3: Login API endpoint

**Files:**
- Create: `src/SportsCenterManagement.Api/Controllers/AuthController.cs`
- Modify: `src/SportsCenterManagement.Api/Program.cs`
- Test: `tests/SportsCenterManagement.Tests/AuthControllerTests.cs`

**Interfaces:**
- Consumes: `IAuthService.LoginAsync(string, string, CancellationToken)` and `LoginRequest`.
- Produces: anonymous `POST /api/auth/login`, returning `200` with `LoginResponse` or safe RFC 7807 `401` response.

- [ ] **Step 1: Write failing controller tests**

Test a successful service result returns 200 and a safe invalid-credential result returns 401 with `application/problem+json`. Add cases for locked and disabled users confirming that neither receives a token or exposes the account state.

- [ ] **Step 2: Run controller tests to verify they fail**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~AuthControllerTests`

Expected: FAIL because controller does not exist.

- [ ] **Step 3: Implement `AuthController`**

Mark the login action `[AllowAnonymous]`, validate the request model, delegate to the service, and return typed success or problem responses without putting authentication details in the error body.

- [ ] **Step 4: Run controller tests**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~AuthControllerTests`

Expected: PASS.

### Task 4: JWT authorization, role policies and Swagger

**Files:**
- Modify: `src/SportsCenterManagement.Api/Program.cs`
- Create: `src/SportsCenterManagement.Api/Controllers/DiagnosticsController.cs`
- Test: `tests/SportsCenterManagement.Tests/AuthorizationIntegrationTests.cs`

**Interfaces:**
- Consumes: JWT options, Bearer authentication and Identity role claim type.
- Produces: global authenticated-user fallback policy and development-only Swagger Bearer scheme.
- Produces: diagnostic protected endpoints requiring authenticated users and `CenterManager`, only for foundation verification.

- [ ] **Step 1: Write failing authorization integration tests**

Test missing token receives 401, a correctly signed invalid issuer/audience/expired token receives 401, a valid `Member` token calling the manager endpoint receives 403, and a valid `CenterManager` token receives 200.

- [ ] **Step 2: Run authorization tests to verify they fail**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~AuthorizationIntegrationTests`

Expected: FAIL because JWT middleware, fallback policy and diagnostics endpoints do not exist.

- [ ] **Step 3: Configure Bearer authentication, policies and Swagger**

Validate issuer, audience, lifetime and signing key with zero clock-skew; call authentication before authorization. Enable Swagger only under Development and define Bearer security requirements. Add diagnostics routes protected by `[Authorize]` and `[Authorize(Roles = "CenterManager")]`.

- [ ] **Step 4: Run authorization integration tests**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~AuthorizationIntegrationTests`

Expected: PASS.

### Task 5: Global exception handling and end-to-end verification

**Files:**
- Create: `src/SportsCenterManagement.Api/Middleware/ExceptionHandlingMiddleware.cs`
- Modify: `src/SportsCenterManagement.Api/Program.cs`
- Modify: `README.md`
- Test: `tests/SportsCenterManagement.Tests/ExceptionHandlingIntegrationTests.cs`

**Interfaces:**
- Produces: exception middleware returning `ProblemDetails` with status 500, content type `application/problem+json`, stable trace ID and no sensitive internals.

- [ ] **Step 1: Write failing exception response test**

Add a development-only test route that throws a message containing a fake SQL secret. Assert 500, `application/problem+json`, non-empty trace ID and absence of the fake secret or stack trace.

- [ ] **Step 2: Run exception test to verify it fails**

Run: `dotnet test tests/SportsCenterManagement.Tests --filter FullyQualifiedName~ExceptionHandlingIntegrationTests`

Expected: FAIL because unexpected exceptions do not yet return the required problem response.

- [ ] **Step 3: Implement global exception handling**

Log the exception server-side and serialize only status, title, generic detail and `traceId`; place middleware early enough to wrap routing, authentication and controllers.

- [ ] **Step 4: Complete end-to-end verification**

Run: `dotnet test SportsCenterManagement.sln; dotnet build SportsCenterManagement.sln --no-restore`

Expected: all tests PASS and build has zero warnings and errors.

- [ ] **Step 5: Manually verify development Swagger**

Run the API with the HTTPS launch profile and request `/swagger/index.html`; confirm it returns 200 and exposes the Bearer authorization dialog.

## Self-Review

- Spec coverage: Tasks 1–5 cover SQL Server/Identity, login/JWT, four roles, default authorization, error handling, Swagger and development verification.
- Type consistency: `JwtOptions`, `IAuthService.LoginAsync`, `AuthResult`, `LoginRequest`, and `LoginResponse` are defined before API consumers use them.
- Review focus: all five high-risk cases have explicit owning tests.
- Scope: refresh-token rotation, registration, reset-password and business controllers remain intentionally outside this plan.
