# SePay bank transfer payments — BE design

Date: 2026-12-07. Status: approved by user; BE implementation and automated SQL verification completed. Live provider setup remains operator work.

## Objective and approved constraints

Add real online payment support through SePay bank-transfer QR and authenticated webhooks, alongside Cash. Only BE files are in scope. Cash Confirmation must never settle an online payment. The agreed checkout lifetime is 15 minutes. The server owns prices, payment references, account details and transaction state. No production bank connection, deployment, money transfer or secret configuration is performed as part of writing this design.

Current implementation: Payment.Method is varchar(4) constrained to Cash; successful payments require PaidAt and ReceivedBy. PaymentService confirms cash and activates membership. MembershipPurchaseService composes OrderService and PaymentService. Reports reject non-Cash methods. SuccessEnvelopeFilter may wrap responses. These are implementation boundaries requiring explicit changes.

## Provider choice and scope

Use SePay bank-transaction webhooks with dynamic bank-transfer QR instructions. Use a bank account linked to SePay that supports those webhooks. SePay's static NAPAS QR product is not an interchangeable integration: its documentation states those receipts do not generate these webhooks.

Initial release supports online purchase of a new membership through the existing order/payment flow. Existing direct membership purchase and renewal endpoints remain cash collection operations with BR-04 identity checks. Online renewal, automatic refunds, split/partial payments, card payments, MoMo, VNPay, hosted gateway checkout and virtual-account provisioning are outside this initial release. Online renewal would need an explicit renewal order model and fulfillment rules; do not route it through the cash renewal endpoint.

Payment method is BankTransfer; provider is SePay. This keeps the financial method separate from the integration provider. API callers may specify provider SePay; for BankTransfer an omitted provider resolves to SePay. Other providers/methods are rejected. Cash cannot specify SePay.

## Configuration

Add strongly validated SePay configuration with Enabled (default false), BankCode, BankAccountNumber, AccountHolder, WebhookSecret, TransferPrefix (default SPORT), PaymentLifetimeMinutes (default 15), AllowedTimestampSkewSeconds (default 300), and an explicit TestMode switch.

Secrets belong in user-secrets/environment variables; never source, response DTOs, logs or QR URLs. Enabling SePay with incomplete configuration fails configuration validation. With integration disabled, creating BankTransfer payments returns a documented unavailable error and the webhook returns a non-success service-unavailable response. Cash stays usable. TestMode is distinct from Live in persisted provider events and must never settle a Live payment; use separate credentials, receiving accounts and environments.

QR generation uses a fixed provider URL configured by trusted application code, not an arbitrary client URL. The instructions disclose the configured receiving account, the amount and a generated payment reference only; no member name, email or internal secret is included in the transfer description. Monetary amounts are positive integer VND for BankTransfer; Cash keeps its existing validation.

## API contract

Existing routes and Cash request/response properties remain compatible. New fields are additive.

1. POST /api/v1/payments accepts `{ orderId, method: "BankTransfer", provider: "SePay" }`. Existing ownership and staff authorization continue to apply; the server reads the amount from the persisted order. Only Membership orders are supported for SePay in this release. Do not create an unusable online payment for a PTService order.
2. POST /api/v1/memberships/purchase accepts `{ planId, paymentMethod: "BankTransfer" }` and delegates to the same payment creation logic. Its order creation and payment creation remain transactional and honor Idempotency-Key.
3. PaymentResponse adds nullable provider, expiresAt and paymentInstructions. The latter contains bankCode, accountNumber, accountHolder, amount, currency, transferContent and qrUrl. Instructions are supplied for eligible Pending payments only; settled/expired/cancelled payments do not present an invitation to pay again. Existing identifiers, amount, status and paidAt retain their meanings.
4. GET /api/v1/payments/{id} remains the authenticated polling endpoint, restricted to owner/staff. FE may poll every 3–5 seconds during the checkout window. A true HTTP success on polling is not proof of payment; inspect the persisted status.
5. POST /api/v1/webhooks/sepay accepts SePay's JSON transaction body with X-SePay-Timestamp and X-SePay-Signature headers. It is independent of member JWT authentication, authenticated by the provider signature. Disable application success-envelope wrapping for this route. Return exactly HTTP 200 with `{ "success": true }` only after durable acceptance/processing, including an authenticated duplicate or a durably recorded reconciliation exception.
6. A manager-only GET /api/v1/payments/sepay-events provides a paginated reconciliation view: filter by disposition and paymentId, with transaction ID, reference, amount, receiving account, timestamps and reason. Do not return raw provider payloads, secrets or payer personal data. No endpoint manually marks these events paid in this initial release.

Errors: 400 for malformed business input, unsupported combinations or invalid webhook JSON; 401 for absent/invalid signature or timestamp; 403 for unauthorized payment/event access; 409 for conflicting pending method/provider or reused idempotency key with different payload; 503 when integration is disabled or processing cannot durably commit. Authenticated unmatched/wrong-amount/late transfers are accepted into the reconciliation journal with HTTP 200; this does not settle the payment.

## Payment and provider-event persistence

Extend Payment with nullable Provider, TransferReference, ExpiresAt, receiving-bank/account/holder snapshot fields, and provider transaction ID for the accepted settlement. Add FulfillmentSnapshotJson for BankTransfer membership payments, containing the approved plan ID, name, duration value/unit, benefits and order amount at checkout creation. Widen Method to varchar(20) and permit Cash/BankTransfer. Enforce valid provider/method combinations: Cash has no online fields; BankTransfer uses SePay and has a reference and expiry. Generate transfer references as unique uppercase ASCII alphanumeric values (prefix plus cryptographically random token), with a unique filtered index. References contain no names or other personal details and are not reused.

Change the paid-state constraint: every Succeeded payment requires PaidAt; Succeeded Cash additionally requires ReceivedBy; BankTransfer must not record a cashier. Preserve existing rows and the existing unique successful-payment-per-order constraint. Add a provider/transaction-ID uniqueness guarantee for settled transfers.

Add SePayPaymentEvents with a unique `(Environment, ProviderTransactionId)` key. Store normalized transaction ID, gateway, receiving account/subaccount, bank transaction time, amount, direction, extracted reference, referenceCode, received time, optional matched PaymentId, disposition and reason. Dispositions include Applied, IgnoredOutgoing, Unmatched, WrongAccount, AmountMismatch, LatePayment, OrderUnavailable, FulfillmentConflict and AlreadySettled. Store a digest of the authenticated raw body for collision/change detection; do not routinely store unbounded raw bank payloads or payer descriptions.

Different payloads reusing an existing provider transaction ID cannot change its original result or move its credit to another payment; record/log a structured conflict without leaking private payloads. A second distinct transfer for a settled order is retained as AlreadySettled for reconciliation, never as a second membership.

Provide an additive EF migration, snapshot update and SQL upgrade script consistent with project conventions. Update paymentPolicy methods and report validation to support BankTransfer. Down migration must refuse when online data exists rather than silently truncate methods/drop financial events; document that rollback requires an explicit data migration/reconciliation decision first.

## Creation, retry and expiration

Snapshot amount, plan fulfillment fields and recipient bank configuration when the Pending payment is created. Later configuration edits must not change existing instructions or matching criteria. Repeated identical creation reuses the same unexpired Pending payment/reference and instructions. A request for a different method/provider while the order has an unexpired pending payment returns conflict; do not return cash instructions for a SePay request or vice versa.

Persist ExpiresAt as UTC. QR itself does not prevent a bank transfer after expiry. An expiry service marks overdue BankTransfer Pending payments Expired; GET/creation/webhook paths also enforce the cutoff so correctness does not depend on the worker's timing. Expiration must not create a membership, receipt or payment-success notification. A retried checkout after expiration may create a fresh payment with a new reference for an otherwise payable order; the old payment and reference remain historical.

## Webhook authentication and validation

Read bounded raw request bytes before JSON parsing. Accept application/json only. Verify X-SePay-Timestamp is a valid Unix timestamp within the configured skew. Recompute HMAC-SHA256 over `<timestamp>.<raw_body>` with WebhookSecret and compare the sha256 hex signature in constant time. Verify the raw bytes, never reserialize JSON. Reject oversized requests and malformed required fields. Do not trust a browser's success page or an unauthenticated notification.

SePay payload fields used: id, gateway, transactionDate, accountNumber, subAccount, code, content, transferType, transferAmount and referenceCode. Accept only inbound direction for settlement; journal outgoing events without changing payments. Convert bank-local timestamps explicitly using Asia/Ho_Chi_Minh, never the host timezone. Validate the bank and destination account against the payment's stored recipient snapshot; a matching transfer reference alone is insufficient.

Prefer the exact configured code/reference field. If content fallback is needed, extract exactly one complete reference with token boundaries; reject ambiguous/multiple matches. Do not use loose substring matches. Amount must equal the full server-stored payment amount; no automatic aggregation, underpayment acceptance or overpayment success in this release.

## Atomic settlement and membership fulfillment

Use the existing scheduling mutation serialization and an explicit relational transaction for event processing, order/payment state and membership fulfillment. Place every write needed for settlement and event deduplication in the same transaction. A unique provider event ID and the existing unique successful-payment-per-order index remain database defenses against races.

A valid payable transaction sets Payment to Succeeded, PaidAt to the bank transaction time, Provider to SePay and provider transaction ID; sets Order to Paid; creates exactly one membership using the checkout fulfillment snapshot (even if the catalog price/benefits/duration changed afterward); records an online receipt/audit with provider identity and no fabricated employee; marks the event Applied. Reuse/extract membership fulfillment so cash and online cannot diverge, without exposing cash confirmation to the provider handler. Publish success notifications only after commit, using the project's existing notification deduplication.

Recheck member status, order status and existing current membership before fulfillment. If the member is blocked, the order was cancelled/already paid, or a current membership makes fulfillment invalid, persist the incoming-money event with an explicit reconciliation disposition. Do not fabricate a successful service purchase, discard the transaction or acknowledge success before journaling it.

Bank transaction time must lie between payment creation and expiry. A timely bank transaction whose webhook arrives after expiry can still settle the original payment if no other successful payment/order conflict exists. A transfer made after expiry is LatePayment and requires reconciliation. An event with an implausible future bank timestamp is also journaled for review. Do not use webhook arrival time alone to classify a delayed transfer as late.

Any transient SQL/commit failure must return a non-2xx response and leave no partly completed settlement; SePay retries can then safely process the same event. Durable business exceptions receive success:true to acknowledge receipt, not to declare the associated payment Succeeded. Configure SePay to retry non-2xx responses. Reconciliation remains necessary after retry exhaustion; do not promise that webhook delivery is infallible.

## Cash separation, reports and audit

Cash Confirmation explicitly checks Method == Cash before performing receipt or settlement work, including its idempotent-success branch. It rejects online payments regardless of caller role. BR-04 remains unchanged for cash, direct membership purchase and cash renewal.

Revenue continues to count Succeeded payments by PaidAt; method filtering/grouping supports Cash and BankTransfer. Unapplied bank events are visible in the reconciliation view, not silently added as successful membership revenue. Standard receipts show method/provider and bank transaction reference for online payments and no cashier name. Audit uses a documented provider/system identity or null actor with provider metadata; do not forge a user ID that violates Users foreign keys.

## Validation evidence required

- Existing Cash, identity, registration, check-in, booking and reporting regression tests pass.
- Owner/staff access to create/poll; other-member and non-manager event access rejected.
- Disabled or incomplete provider configuration, unsupported method/provider/order combinations.
- Server-calculated amount, immutable account snapshot, idempotent creation, method switching conflict and new reference after expiry.
- QR parameters and transfer references contain no secret/member personal data.
- Valid/invalid/missing HMAC, altered raw body, stale/future timestamp, malformed and oversized payload.
- Exact inbound amount/account/reference, outgoing, wrong account, unknown/ambiguous reference, under/overpayment and late transfer.
- Timely transfer with delayed delivery after expiry; future bank timestamp; blocked member and cancelled order; current membership fulfillment conflict.
- Duplicate webhook, concurrent duplicate webhook, second distinct transfer, duplicate transaction ID with changed content, competing Cash/SePay settlement.
- Forced failure during membership insert rolls back payment/order/event consumption; retry settles once.
- Cash Confirmation refuses BankTransfer, online PaidAt without ReceivedBy satisfies SQL constraints, reports separate methods, online receipts have no cashier.
- EF migration preserves Cash data, SQL constraints enforce new rules, rollback cannot lose online financial records.

Run build and targeted tests first, then BE regression tests and real SQL Server integration tests on generated disposable databases. Live end-to-end verification requires an actual SePay account, linked webhook-capable bank account, configured secret and a publicly reachable HTTPS webhook; simulated signed payload tests must be labeled as simulation, not live provider verification. A real money transfer requires a separate explicit human action and is not implied by development authorization.

## Sources verified on 2026-12-07

- https://docs.sepay.vn/tich-hop-webhooks.html — payload, success response, deduplication and conditional retries; static NAPAS QR limitations.
- https://developer.sepay.vn/vi/sepay-webhooks/xac-thuc — HMAC headers, timestamp/raw-body signing and replay window.
- https://docs.sepay.vn/tao-qr-code-vietqr-dong.html — QR instructions, bank/account/amount/description parameters.

## Delivery and review gate

Deliver BE implementation, migration/SQL, tests, configuration examples, operator setup/reconciliation notes and a precise FE API contract. Do not edit FE, publish the endpoint, enter live secrets, connect a bank account or initiate a transfer as part of implementation.

After the user approves this written design, produce the implementation plan using writing-plans. Execution method will be inline in this chat unless the user explicitly requests delegation. Repository guidance prohibits state-changing Git operations without explicit authorization; this checkout also has no Git metadata, so this design is saved without a commit.
