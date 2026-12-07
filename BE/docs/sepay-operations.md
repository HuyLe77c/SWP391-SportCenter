# SePay setup and operations

The code defaults to SePay disabled. Development delivery does not connect a real bank, publish an endpoint or transfer money. Signed fixture tests exercise the BE contract; they are not proof of Live provider delivery.

## Database preparation

For an EF-managed database, review/apply the new AddSePayPayments migration through the project's normal migration workflow. For the legacy SQL-only baseline, review `database/SePayPayments.sql` and run it against the intended database as an additive patch. The SQL-only patch does not insert EF migration history: do not then apply the same migration with EF without explicitly reconciling schema/history. Back up the database first. The migration preserves Cash rows and changes the paid-state constraint to allow online payments without ReceivedBy.

Down migration refuses while any BankTransfer payments or SePay event records exist. Financial history must be reconciled/migrated explicitly before any schema downgrade. Do not bypass the guard to discard transactions. This task does not apply the migration to the existing business database.

## Configuration

Use environment variables (or `dotnet user-secrets` against `src/SportsCenterManagement.Api` in local development):

```text
SePay__Enabled=true
SePay__BankCode=VCB
SePay__BankAccountNumber=<recipient account>
SePay__AccountHolder=<recipient holder>
SePay__WebhookSecret=<secret of at least 32 characters>
SePay__TransferPrefix=SPORT
SePay__PaymentLifetimeMinutes=15
SePay__AllowedTimestampSkewSeconds=300
SePay__TestMode=true
```

Optional `SePay__BankSubAccount` binds an expected virtual/subaccount; the QR then targets it while webhook matching still checks the main account plus subaccount. Leave it unset for a normal main-account integration. Validate provider payload and bank support before using subaccounts in Live.

This release accepts VCB, MB, ACB, BIDV, TCB, ICB, VPB and TPB aliases/BINs. Other banks fail configuration validation until their mapping is explicitly added and tested.

Keep actual secrets outside source/control logs/chat. Never send a secret to the QR image URL or FE. Enabled configuration is validated at startup. Keep TestMode and Live in separate deployments/databases or isolated accounts and webhook credentials; do not reuse a TestMode secret/account to settle Live purchases. The endpoint does not trust a client-supplied environment flag. Changing deployment TestMode does not reinterpret an existing payment; its environment is snapshotted.

## Provider setup after development review

1. In SePay choose a linked bank account supporting transaction webhooks. Static NAPAS QR receipts do not generate the webhook used here; verify the selected SePay product/account.
2. Supply a publicly reachable HTTPS webhook URL ending `/api/v1/webhooks/sepay`. Configure JSON and HMAC-SHA256, and store the same secret in BE configuration. Do not configure a member Bearer token or Cash Confirmation URL.
3. Configure the payment reference prefix to recognize the BE-generated SPORT plus 32 uppercase hex characters (or your reviewed configured prefix). Full reference must survive the bank transfer content. Keep server clock synchronized.
4. Enable SePay retry when the server returns non-2xx and monitor webhook delivery logs. HTTP 200 must contain success:true; receipt acknowledgment is distinct from financial Applied status.
5. Use provider Test mode/signed fixtures to verify accountNumber, gateway and optional subAccount shape. A real production transfer must be explicitly initiated by an authorized human. Do not claim Live verification from a fabricated local payload.

## Daily reconciliation and incidents

Use the manager-only event list to inspect every non-Applied inbound event and payloadConflictCount > 0. Compare normalized transaction IDs/reference codes with SePay/bank records through authorized provider access. Missing reference, wrong amount/destination, late payment, blocked member or current-membership conflicts require a human decision; no automatic aggregation/refund is performed. Never use Cash Confirmation to resolve online money.

Transient SQL failures return 503 without consuming the event or committing a partial membership. Provider retry can safely replay it. If retry delivery is exhausted, an operator must investigate provider logs and re-deliver/reconcile the verified provider event; no periodic provider API pull is configured. Preserve event/payment history. Do not delete events to make a retry appear new.

The one-minute expiry worker expires up to 500 overdue pending online payments per pass. Creation/polling also enforce expiry. QR itself remains scannable after checkout expiry; late bank transfers are journaled for review. Repeated webhook after Applied can repair a missed notification using the existing deduplication key.

Keep application/SQL request logging free of provider body and secrets. Monitor structured expiry failures and non-2xx provider delivery. Standard reports include successful Cash and BankTransfer by bank/cash PaidAt; non-Applied received money is tracked in the reconciliation journal, not presented as fulfilled membership revenue.
