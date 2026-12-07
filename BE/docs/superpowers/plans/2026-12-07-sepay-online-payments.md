# SePay Online Payments Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Support real SePay bank-transfer membership purchases with signed webhook settlement and durable reconciliation, alongside existing Cash.

**Architecture:** Extend the current Order/Payment checkout rather than creating a second payment system. Provider authentication, QR instructions, membership fulfillment and durable event processing have separate responsibilities. Payment/order/membership/event updates commit atomically; the webhook alone acknowledges verified provider messages.

**Tech Stack:** C#/.NET 10, ASP.NET Core, EF Core SQL Server, xUnit, WebApplicationFactory, existing InMemory fixtures; built-in cryptography and options validation; no provider SDK required.

**Spec:** `docs/superpowers/specs/2026-12-07-sepay-online-payments-design.md` (approved by user).

## Global Constraints

- Only BE files are in scope. Do not edit FE.
- The agreed checkout lifetime is 15 minutes.
- Cash Confirmation must never settle an online payment.
- Initial release supports online purchase of a new membership through the existing order/payment flow.
- Existing direct membership purchase and renewal endpoints remain cash collection operations with BR-04 identity checks.
- Payment method is BankTransfer; provider is SePay.
- Secrets belong in user-secrets/environment variables; never source, response DTOs, logs or QR URLs.
- Do not enter production secrets, deploy, register provider webhooks or initiate real money transfers.
- Preserve the current checkout and all existing edits. No state-changing Git operations are authorized; this checkout has no Git metadata. Omit commit steps rather than initialize Git or create a worktree.
- Implement inline in this chat after the user reviews this plan. Do not create a separate chat or delegate unless requested.
- Read applicable BE AGENTS.md and QA context/rules before authoring tests. Use the existing .NET stack.
- In paths below, `src/`, `tests/`, `database/`, and `docs/` are relative to BE.

## Review Focus

1. Catalog changes after checkout: membership must use the saved fulfillment snapshot (Tasks 3 and 4 tests).
2. Late webhook for an on-time transfer: use validated bank transaction time, permit settlement if the order is still payable (Task 5 tests).
3. Changed recipient configuration: match the immutable checkout account snapshot, not current settings alone (Tasks 3 and 5 tests).
4. Authenticated but mismatched/repeated bank data: journal it durably, do not grant benefits or mutate the first settlement (Task 5 tests).
5. Production response middleware/JWT policies: webhook must receive only provider authentication and return exact unwrapped JSON in non-legacy mode (Task 6 tests).

## File and interface boundaries

- `Domain/Entities/Payment.cs` and new `SePayPaymentEvent.cs`: financial state and event journal.
- `Infrastructure/Payments/SePay/`: options, instructions, signature validation, provider processing and expiry; keep these out of the large PaymentService body.
- `Infrastructure/Payments/MembershipPaymentFulfillment.cs`: shared membership materialization with no independent SaveChanges or notification side effects.
- Existing PaymentService owns authorized create/read/cash operations. SePay webhook service owns provider acceptance/settlement.
- Application DTOs/interfaces expose instructions and reconciliation without exposing the raw bank payload.
- API controller owns bounded raw-body reading and exact provider response; service owns transactional business decisions.
- All added services register in `Api/Program.cs`, where the current services/workers are registered.

### Task 1: SePay persistence and configuration

**Files:** Modify `Domain/Entities/Payment.cs`, `Infrastructure/Persistence/SportsCenterDbContext.cs`, `Infrastructure/Persistence/Configurations/PaymentConfiguration.cs`, `Api/Program.cs`, `Api/appsettings.json`; create `Domain/Entities/SePayPaymentEvent.cs`, `Infrastructure/Persistence/Configurations/SePayPaymentEventConfiguration.cs`, `Infrastructure/Payments/SePay/SePayOptions.cs`, `Infrastructure/Payments/SePay/SePayOptionsValidator.cs`, migration `AddSePayPayments` (generated timestamp), updated model snapshot and `database/SePayPayments.sql`.

**Interfaces:** Produce `SePayOptions` with Enabled, BankCode, BankAccountNumber, AccountHolder, WebhookSecret, TransferPrefix, PaymentLifetimeMinutes=15, AllowedTimestampSkewSeconds=300, TestMode. Payment adds Provider, TransferReference, ExpiresAt, BankCode, BankAccountNumber, AccountHolder, FulfillmentSnapshotJson, ProviderTransactionId and environment snapshot. Event includes the fields/dispositions in the approved spec. Expose `DbSet<SePayPaymentEvent> SePayPaymentEvents`.

- [ ] Add `SePayPersistenceTests`: success requires PaidAt for all methods, ReceivedBy only for Cash; BankTransfer rejects a cashier/missing reference/expiry/provider; duplicate event IDs and settlement transaction IDs fail; existing Cash rows remain valid. Add options tests: disabled defaults work, enabled invalid settings fail, secret is not required when disabled. Test a missing bank account and blank/short secret.
- [ ] Run `dotnet test SportsCenterManagement.sln --filter "FullyQualifiedName~SePayPersistenceTests|FullyQualifiedName~SePayOptionsTests"`; confirm the intended failing assertions/build before implementation.
- [ ] Add the entities/mappings/options and tests. Set Method varchar(20); require Cash or BankTransfer, fixed SePay provider for BankTransfer, nullable online fields for Cash. Preserve the unique successful-payment-per-order index. Add `(Environment, ProviderTransactionId)` event uniqueness, filtered reference/settled-transaction uniqueness, and indexes for pending expiry/event reconciliation. Use bounded strings/decimal amounts and rowversions consistent with adjacent mappings.
- [ ] Generate migration via `dotnet ef migrations add AddSePayPayments --project src/SportsCenterManagement.Infrastructure --startup-project src/SportsCenterManagement.Api`. Include a Down guard that throws before dropping any online data. Provide equivalent additive SQL and preserve paymentPolicy JSON properties while adding BankTransfer.
- [ ] Run targeted tests, `dotnet ef migrations has-pending-model-changes --project src/SportsCenterManagement.Infrastructure --startup-project src/SportsCenterManagement.Api`, and SQL migration forward/guard tests on a disposable database; confirm no unrelated model changes.

### Task 2: QR instructions and webhook authentication

**Files:** Create `Application/Contracts/Payments/PaymentInstructionsResponse.cs`, `Infrastructure/Payments/SePay/SePayPaymentInstructions.cs`, `Infrastructure/Payments/SePay/SePaySignatureValidator.cs`; test `tests/SportsCenterManagement.Tests/SePayProtocolTests.cs`.

**Interfaces:** `SePayPaymentInstructions.Create(Payment payment) -> PaymentInstructionsResponse`; `SePaySignatureValidator.IsValid(ReadOnlyMemory<byte> body, string? signature, string? timestamp, DateTimeOffset now) -> bool` using injected options; a private reference-generation function returns uppercase prefix + cryptographically random alphanumeric token. QR origin is fixed to the documented provider image endpoint `https://vietqr.app/img` with encoded acc/bank/amount/des/template parameters.

- [ ] Write protocol tests asserting amount/account/reference come from Payment snapshots, URI encoding is exact, QR lacks secret/member identity, and references are distinct and valid tokens. Test HMAC raw whitespace/Unicode, tampering, missing/malformed headers, timestamp beyond +/-300 seconds, future timestamp, and valid hash equality. Use fixed synthetic clock values.
- [ ] Run `dotnet test SportsCenterManagement.sln --filter FullyQualifiedName~SePayProtocolTests` and observe the intended failure.
- [ ] Implement instructions and signature validation with HMACSHA256 over UTF-8 timestamp, literal dot and original raw-body bytes. Parse signature hex strictly and compare digest bytes using CryptographicOperations.FixedTimeEquals. No reserialized JSON and no remote QR fetch with server-side arbitrary URLs.
- [ ] Run targeted tests; ensure no signing secret or full Authorization/signature is printed.

### Task 3: Online checkout and expiry

**Files:** Modify `Application/Contracts/Payments/CreatePaymentRequest.cs`, `PaymentResponse.cs`, `PaymentErrorCodes.cs`, `Application/Contracts/Memberships/StartMembershipPurchaseRequest.cs`, `Infrastructure/Payments/PaymentService.cs`, `Infrastructure/Memberships/MembershipPurchaseService.cs`; create `Infrastructure/Payments/SePay/SePayPaymentExpiry.cs` and `SePayPaymentExpiryWorker.cs`; test `SePayCheckoutTests.cs` and `SePayExpiryTests.cs`.

**Interfaces:** Add nullable Provider/ExpiresAt/PaymentInstructions to PaymentResponse. CreatePaymentRequest adds nullable Provider. `SePayPaymentExpiry.ExpireDueAsync(DateTime utcNow, CancellationToken cancellationToken) -> Task<int>`; worker invokes scoped service every minute using PeriodicTimer. Existing IPaymentService signatures remain unchanged. `POST /api/v1/memberships/purchase` accepts paymentMethod BankTransfer, defaulting the provider to SePay.

- [ ] Write checkout tests for owner/staff versus foreign-member access, disabled integration, invalid provider/method/PTService combinations, server amount, integer-positive VND, snapshot fields, 15-minute expiry, idempotent replay and method/provider switch conflict. Assert plan edits after creation do not mutate saved duration/benefits/name/amount.
- [ ] Write expiry tests proving a due Pending BankTransfer becomes Expired, Cash is unaffected, no membership/receipt/success notification appears, fresh checkout gets a new reference, and instructions are absent for non-payable states. Use explicit timestamps, not sleeps.
- [ ] Run targeted test filters to establish intended failures.
- [ ] Implement online creation and snapshot serialization inside existing transaction/idempotency boundaries. Same-method pending reuse must also compare provider/environment; expired payments remain historical. Apply expiry during checkout, payment reads and worker execution. Ensure early failures roll back an order created by MembershipPurchaseService.
- [ ] Run targeted tests and existing PaymentService/MembershipPurchaseContract tests; ensure Cash response compatibility and test default-disabled configuration without bank credentials.

### Task 4: Shared membership fulfillment and Cash separation

**Files:** Create `Infrastructure/Payments/MembershipPaymentFulfillment.cs`; modify `Infrastructure/Payments/PaymentService.cs`; create `Application/Contracts/Payments/MembershipFulfillmentSnapshot.cs`; tests `MembershipPaymentFulfillmentTests.cs`, existing `PaymentServiceTests.cs`, `CashReceiverAuthorizationTests.cs`.

**Interfaces:** `MembershipPaymentFulfillment.StageAsync(Order order, Payment payment, DateTime activationUtc, string? actorUserId, CancellationToken cancellationToken) -> Task<MembershipFulfillmentResult>`; result contains optional staged Membership and a stable rejection code/detail. This service stages entity changes but never saves, commits or sends notifications. Cash uses its existing current-plan behavior; SePay requires the saved snapshot. Inject into PaymentService and update its test registrations.

- [ ] Add tests for exact checkout snapshot fulfillment, blocked member/current membership/order conflict and missing malformed snapshot. Assert no staged success entities after a rejection.
- [ ] Add cash-confirmation tests that BankTransfer is rejected before settlement and before the existing Succeeded replay branch; preserve Cash receiver ownership checks and existing retry behavior.
- [ ] Run these tests and verify failures, then extract minimal shared fulfillment logic and update Cash caller to commit/publish as before. The online caller added in Task 5 owns its separate transaction.
- [ ] Run the fulfillment tests plus existing payment, membership and BR-04 tests; confirm no duplicate receipt/notification or changed Cash amount rules.

### Task 5: Durable SePay settlement and reconciliation

**Files:** Create `Application/Contracts/Payments/SePayWebhookRequest.cs`, `SePayWebhookResult.cs`, `SePayEventQuery.cs`, `SePayEventResponse.cs`, `Application/Interfaces/ISePayPaymentService.cs`, `Infrastructure/Payments/SePay/SePayPaymentService.cs`; tests `SePaySettlementTests.cs`, `SqlSePaySettlementTests.cs`.

**Interfaces:** `ISePayPaymentService.ProcessAsync(SePayWebhookRequest request, string payloadDigest, CancellationToken cancellationToken) -> Task<SePayWebhookResult>` and `ListEventsAsync(SePayEventQuery query, CancellationToken cancellationToken) -> Task<SePayEventPageResponse>`. Result distinguishes durable accepted Applied/exception/duplicate from transient failure. Controller authentication is required before ProcessAsync. All Environment values are server-configured, never accepted from an unauthenticated/client field.

- [ ] Write transaction tests for exact inbound payment, duplicate/reordered webhook, concurrent duplicates, changed content with same ID, second transaction for a settled order, and competing Cash/online requests. Assert exactly one Succeeded payment per order, one membership and one Applied event.
- [ ] Add table-driven reconciliation tests: outbound, wrong account/bank, unknown reference, multiple/substring references, invalid amount, under/overpayment, cancelled order, blocked member, current membership, future bank time, late transfer, and timely transfer delivered after expiry. Verify changed live recipient settings do not change the snapshot match. Verify TestMode events never settle Live payments.
- [ ] Run targeted tests and observe the intended failures. Implement strict provider ID/field validation, complete reference matching and explicit Vietnam-local transactionDate conversion. Normalize IDs and bounded strings; compute a body SHA-256 digest outside routine logs.
- [ ] Under scheduling serialization and a relational transaction, check/insert the provider event, validate against the stored payment, call Task 4 fulfillment, stage payment/order/audit/receipt state and Applied disposition, then commit. Durably persist each business-exception disposition before acknowledging. Duplicate IDs must not re-run fulfillment or overwrite the original payload/result. On rollback, clear only failed staged state and return a retryable failure.
- [ ] Publish notification after commit with existing deduplication. Preserve bank receipt evidence in event even when fulfillment is refused. ListEventsAsync returns bounded pagination and only normalized fields, never raw body/secret/payer description.
- [ ] Run SQL tests with forced member-insert failure, retry, unique-index races and stale rowversion; confirm payment/order/membership/event changes roll back together and retry applies once.

### Task 6: HTTP webhook and manager reconciliation endpoints

**Files:** Create `Api/Controllers/SePayWebhooksController.cs`, `Api/Filters/ProviderWebhookResponseAttribute.cs`; modify `Api/Controllers/PaymentsController.cs`, `Api/Controllers/PaymentProblemMapping.cs`, `Api/Filters/SuccessEnvelopeFilter.cs`, `Api/Program.cs`, relevant rate-limit/module mappings if required by tests; tests `SePayWebhookEndpointsTests.cs`, `SePayReconciliationEndpointsTests.cs`.

**Interfaces:** `POST /api/v1/webhooks/sepay` accepts only JSON, max raw body 65536 bytes; no user JWT required, mandatory provider HMAC. `GET /api/v1/payments/sepay-events` is CenterManager-only and returns the paginated DTO from Task 5. Webhook action has explicit metadata bypassing success-envelope transformations only for this provider route.

- [ ] Add HTTP tests for exact `{ "success": true }` response with Api:LegacyResponses=false, absent JWT with valid signature, valid JWT with invalid signature, missing config, malformed JSON, oversized body, unsupported content type, and service commit failure. Assert authentication runs before payload processing. No unauthenticated replay writes an event.
- [ ] Add reconciliation authorization tests: Manager sees normalized events; Receptionist/Member/anonymous are forbidden or unauthenticated as appropriate. Payment ownership checks remain on polling and creation. Bind a static route so `sepay-events` is not parsed as a payment GUID.
- [ ] Run targeted filters, implement bounded raw reading and Task 2 signature checking before deserialization. Map durable acceptance to exact HTTP 200 success:true; transient failure to 503; invalid auth 401; malformed body 400; unsupported media 415; oversized body 413. Add shared contract errors without changing existing Cash mappings.
- [ ] Run endpoint tests in production-envelope mode and existing Users/Payments/ApiContract/Security tests. Assert secrets/body signatures are not returned or logged, including error responses.

### Task 7: Reports, receipts and operational contract

**Files:** Modify `Infrastructure/Reports/ReportService.cs`, `Application/Contracts/Payments/ReceiptResponse.cs`, PaymentService receipt mapping, `README.md`; create `docs/api/sepay-payments.md`, `docs/sepay-operations.md`; modify `docs/database-lifecycle.md` as necessary; tests `SePayReportingTests.cs`, existing `ReportServiceTests.cs` and `PaymentsEndpointsTests.cs`.

**Interfaces:** Receipt adds nullable Provider and ProviderTransactionId; Cash fields remain intact. Reports accept Cash/BankTransfer and still count only Succeeded by PaidAt. API examples cover legacy responses and normal envelope mode; webhook always uses provider shape.

- [ ] Add reporting tests for mixed methods, correct grouping/filtering, bank PaidAt attribution, no cashier on online receipt and unapplied events excluded from membership revenue. Ensure existing Cash receipt/name and report tests remain valid.
- [ ] Run failures, then update report vocabulary/messages and receipt DTO/mapping. Do not count Pending, Expired or unmatched provider events as successful memberships.
- [ ] Document exact create/poll/webhook/event contracts and error status codes, 15-minute lifecycle, QR origin and owning-user access. Document setup using environment/user-secrets, HMAC JSON webhook, retry-on-non-2xx, clock synchronization, HTTPS and account/environment separation.
- [ ] Document expiry and reconciliation, on-time delayed webhooks, unsupported partial payments/refunds/online renewals, manual reconciliation responsibility and live-test prerequisites. Never instruct operators to settle online money via Cash Confirmation. Label signed-fixture tests as simulations.
- [ ] Run targeted reports/receipt tests and review documentation examples for secrets, invented provider claims or inconsistent field names.

### Task 8: Final integration evidence and delivery

**Files:** Create/update `tests/SportsCenterManagement.Tests/SqlSePayEndpointsTests.cs`, `SqlSePayMigrationTests.cs` and existing migration-readiness counts only if needed; generated TRX in existing TestResults folder. Update progress checkboxes in this plan.

- [ ] Review approved spec against implemented behavior and all five Review Focus items. Verify no FE file was modified and no live credentials/deployment/money transfer was performed. Resolve every implementation gap before marking tasks complete.
- [ ] Run `dotnet build SportsCenterManagement.sln` and require zero errors/warnings attributable to this change.
- [ ] Run `dotnet test SportsCenterManagement.sln --no-build --filter "Category!=SqlServer" --logger "trx;LogFileName=backend-sepay.trx"`; require all tests pass, including registration/check-in/availability/BR-04.
- [ ] Run `dotnet test SportsCenterManagement.sln --no-build --filter "Category=SqlServer" --logger "trx;LogFileName=sqlserver-sepay.trx"` on generated disposable SQL Server databases. Require passing migration, signature endpoint, concurrent settlement, rollback/retry and reconciliation tests. Investigate failures rather than weakening business assertions.
- [ ] Verify temporary database cleanup with a read-only sys.databases query scoped to the generated test prefixes. Confirm `dotnet ef migrations has-pending-model-changes` reports none. Do not apply migrations to the business database.
- [ ] Record actual test counts, remaining live-provider setup requirements, changed BE entry points and links to FE contract/operator guide. Do not claim live SePay end-to-end success without an authenticated delivery from a configured real provider environment.

## Self-review record

Spec coverage: configuration/persistence (1), protocol (2), checkout/expiry (3), Cash and fulfillment (4), settlement/journaling (5), HTTP/auth (6), reports/docs (7), SQL evidence (8). Review Focus items map to explicit tests. Interfaces use PaymentInstructionsResponse and SePayWebhookResult consistently. All timestamps in persistence are UTC; only provider transactionDate parsing uses bank-local time. No implementation, migration application, dependency installation or external write is performed by creating this plan.

## Execution review gate

Review this written plan before implementation. Proposed execution is inline in the current chat, using executing-plans task by task, preserving the BE-only scope. No Git operations, deployment, live bank access or transfers are authorized. Implementation begins after the user confirms this plan captures the intended work.


## Execution outcome (2026-12-07)

Implemented inline; see [execution ledger](2026-12-07-sepay-execution.md) for rulings, consolidated test-file mapping and verification evidence. All eight deliverables are implemented and reviewed. Individual planning checkboxes above are retained as the original prescribed steps rather than falsely asserting every initially named test-file/RED command was followed literally. Final evidence combines 430 passing non-SQL tests with 103 passing SQL cases; the 15 SQL-baseline cases were rerun after correcting their upgrade-script initialization failure. 30 real SQL cases specifically cover SePay. No FE change, business-database migration, external deployment or live financial action occurred.
