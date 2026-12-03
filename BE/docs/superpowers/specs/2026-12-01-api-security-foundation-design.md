# API security foundation — design

## Purpose and scope

This step turns the existing API startup shell into a secure application foundation. It connects the approved `SportsCenterManagement` SQL Server database, authenticates existing Identity users with username or email plus password, authorizes requests by the four approved roles, gives clients consistent errors, and exposes documented endpoints through Swagger during development.

This step creates the foundation only. It does not introduce member registration, password-reset, refresh-token rotation, business controllers, or a UI.

## Configuration and composition

`SportsCenterManagement.Api` remains the composition root. It reads its SQL Server connection string from `ConnectionStrings:SportsCenterManagement` and binds JWT settings from `Jwt`.

Development may use `appsettings.Development.json` for a local SQL Server connection. The JWT signing key is never committed: local development reads it from .NET User Secrets and deployed environments provide it through configuration environment variables. Startup fails clearly when required JWT fields are absent or the signing key is shorter than 32 bytes.

The API registers `SportsCenterDbContext` with SQL Server, `ApplicationUser` plus `IdentityRole` with Entity Framework stores, and Identity password/lockout configuration. Existing short Identity table names (`Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`) remain unchanged.

## Authentication and authorization

An `AuthController` offers one anonymous endpoint, `POST /api/auth/login`. Its request has one `login` value and a password. The service first resolves `login` as a username and then as an email. A successful password sign-in issues a JWT access token; an invalid credential, disabled account, locked account, or unconfirmed user produces the corresponding safe problem response without revealing sensitive account details.

The JWT uses HMAC-SHA256 and includes standard subject, unique-name, JWT ID and role claims. It has issuer, audience and expiry from the `Jwt` options. Validation checks the issuer, audience, signature and expiry with zero clock-skew. Access-token lifetime defaults to 60 minutes and is configurable.

Authentication is enabled before authorization. The fallback policy requires an authenticated caller; explicitly anonymous endpoints opt out with `[AllowAnonymous]`. Roles are read from the Identity store and supplied as role claims, so `[Authorize(Roles = "CenterManager")]` and multi-role expressions work directly. The authorized roles are `CenterManager`, `Coach`, `Member`, and `Receptionist`.

## Error contract

Unhandled exceptions are caught by a top-level middleware that logs the exception and returns RFC 7807 `ProblemDetails` with status 500, a stable trace identifier, and no stack trace or database details.

Framework validation errors use the standard validation-problem format with status 400. Authentication challenges return 401, authorization failures return 403, and unknown routes return 404. Every error response uses `application/problem+json` and includes the request trace identifier.

## Swagger

Swagger is enabled only in Development. It describes controllers, response problem types and a Bearer security scheme. Swagger UI supports pasting a token in the form `Bearer <token>` so protected endpoints can be exercised after login.

## Files and responsibilities

| Location | Responsibility |
|---|---|
| `Api/Program.cs` | Dependency injection, middleware order, Swagger and options validation. |
| `Api/Controllers/AuthController.cs` | Anonymous login HTTP endpoint and HTTP response mapping. |
| `Application/Interfaces/IAuthService.cs` | Login use-case contract. |
| `Application/Services/AuthService.cs` | Credential handling and access-token issuance orchestration. |
| `Application/Contracts/Auth/*` | Login request and token response DTOs. |
| `Infrastructure/Identity/*` | JWT option model and token implementation that depends on Identity and configuration. |
| `Api/Middleware/ExceptionHandlingMiddleware.cs` | Safe unexpected-error response. |
| `Api/appsettings*.json` | Non-secret configuration shape and development SQL connection only. |

## Request flow

1. A client calls `POST /api/auth/login` with login and password.
2. The controller validates the request and calls the authentication service.
3. The service finds the Identity user, checks sign-in eligibility, verifies the password, loads roles, and creates a signed access token.
4. The controller returns token type, access token and UTC expiration time.
5. A later protected request sends the token in `Authorization: Bearer <token>`.
6. JWT validation populates the authenticated principal; authorization checks the endpoint role requirement.

## Verification

The implementation must build without warnings or errors. An integration-level check must prove the API starts with a valid local configuration, Swagger is reachable in Development, anonymous login is reachable, protected routes challenge unauthenticated calls with 401, insufficient roles receive 403, and the global exception handler returns an RFC 7807 response without sensitive details.

## Decisions

- JWT access tokens are stateless and do not add tables or change the approved 26-table schema.
- Refresh tokens are deferred because no approved authentication flow requires token renewal yet.
- SQL Server is the only Identity store for this project; no in-memory fallback is provided.
- Database credentials and JWT signing keys are configuration secrets, never source-controlled values.
