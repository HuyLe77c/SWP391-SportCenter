# SePay payments: BE contract

Implemented method: `BankTransfer`, provider: `SePay`. This integration is bank transfer with VietQR instructions and authenticated bank-transaction webhooks. It is not a card/MoMo/VNPay gateway. Cash remains supported. Online renewal/refunds/partial-payment aggregation are not supported in this release.

## Create and poll

For low-latency checkout updates, use authenticated `GET /api/v1/payments/{id}/changes`.
It returns the normal payment response immediately for terminal statuses, or holds a
pending request for up to 20 seconds. After a verified SePay settlement commits on
the same API instance, waiting requests wake immediately and read the committed
status. The endpoint checks ownership before waiting and sends `Cache-Control: no-store`.
It also rechecks the database every second for expiry or settlement on another API
instance. Reconnect after a pending response; cancel the request when checkout closes.
If long polling fails (including an older backend or proxy timeout), the frontend
falls back to ordinary `GET /api/v1/payments/{id}` polling with error backoff.
Provider delivery latency still depends on the bank and SePay.

Authenticated member checkout:

```http
POST /api/v1/memberships/purchase
Authorization: Bearer <member access token>
Idempotency-Key: <unique checkout operation key>
Content-Type: application/json

{"planId":"<plan UUID>","paymentMethod":"BankTransfer"}
```

Alternatively, use an existing payable Membership order:

```http
POST /api/v1/payments
Authorization: Bearer <owner or authorized staff access token>
Content-Type: application/json

{"orderId":"<order UUID>","method":"BankTransfer","provider":"SePay"}
```

Provider defaults to SePay for BankTransfer. The backend calculates amount from the order, snapshots the recipient and plan fulfillment fields, generates a unique transfer reference, and sets an expiry 15 minutes after creation. Amount must be a positive integer VND. PTService orders cannot use SePay. Cash with provider SePay is rejected.

Payment response adds these fields to the existing PaymentResponse:

```json
{
  "method": "BankTransfer",
  "provider": "SePay",
  "isTest": false,
  "status": "Pending",
  "expiresAt": "2026-12-07T05:15:00Z",
  "providerTransactionId": null,
  "receivedByEmployeeId": null,
  "paymentInstructions": {
    "bankCode": "VCB",
    "accountNumber": "<configured recipient account>",
    "accountHolder": "<configured recipient name>",
    "amount": 100000,
    "currency": "VND",
    "transferContent": "SPORT<32 uppercase hex characters>",
    "qrUrl": "https://vietqr.app/img?acc=...&bank=...&amount=100000&des=SPORT...&template=compact"
  }
}
```

The normal API success envelope wraps this DTO in `data`. Legacy-response mode returns the DTO directly. The webhook response below never uses the application envelope. QR URLs contain the configured recipient account, amount and random reference only, never a member name or secret. FE must show the returned instructions rather than calculate prices or references itself. QR is an external image service; rendering it discloses the recipient/amount/reference parameters to that service.

Poll `GET /api/v1/payments/{paymentId}` with the owner's or staff token, approximately every 3–5 seconds while checkout is pending. Only persisted `status: Succeeded` means the purchase was fulfilled. A redirect, QR render or client-side assertion is not evidence of payment. Expired and settled responses have `paymentInstructions: null`. A true idempotency replay refreshes online payment status rather than inviting payment using an expired instruction. Starting a fresh checkout after expiry requires a fresh Idempotency-Key; reusing a key continues to identify the original operation.

An unexpired pending payment is reused for the same method/provider/environment. Switching method while it exists returns 409 `PAYMENT_PENDING_METHOD_CONFLICT`; wait for expiry or resolve the original order. BankTransfer cannot be confirmed with `/payments/{id}/cash-confirmation` (422 `PAYMENT_METHOD_UNSUPPORTED`). Direct cash membership purchase and cash renewal remain cash-only with BR-04 collector identity checks.

## Provider webhook

Configure SePay to POST JSON to the public HTTPS equivalent of `/api/v1/webhooks/sepay`, using HMAC-SHA256. No member JWT is required or accepted as substitute authentication.

Headers:

```http
Content-Type: application/json
X-SePay-Timestamp: <Unix seconds>
X-SePay-Signature: sha256=<64 hex characters>
```

Signature is HMAC-SHA256(secret, UTF8(timestamp + '.') + original body bytes). Do not parse/reformat the body before signing. Timestamp skew must be no more than 300 seconds. The endpoint accepts at most 65536 bytes, rejects duplicate JSON property names and requires the provider fields id, gateway, transactionDate, accountNumber, transferType and transferAmount. `transactionDate` uses `yyyy-MM-dd HH:mm:ss` in Asia/Ho_Chi_Minh; other API timestamps are UTC. Optional matching fields: code, content, subAccount, referenceCode. Do not add an environment field to the body; environment comes from server configuration and isolated credentials/accounts.

Successful durable receipt returns exactly HTTP 200:

```json
{"success":true}
```

This acknowledges receipt, not necessarily successful purchase. Authenticated wrong amounts/accounts, outgoing transfers, unmatched/ambiguous references, late payments and fulfillment conflicts are durably journaled and acknowledged. They never activate membership. Duplicates are acknowledged without duplicate credits; changed data under the same provider transaction ID increments conflict evidence without overwriting the first event. Invalid signatures/timestamps return 401; malformed JSON/required data returns 400; excessive size 413; unsupported content type 415; disabled integration or retryable persistence failure 503.

BE matches a single complete generated reference, destination bank/account/subaccount, exact amount and bank transaction window. It uses a stored recipient/plan snapshot, so subsequent configuration/catalog edits do not alter the original checkout. Bank account aliases implemented for matching: VCB/Vietcombank/970436, MB/MBB/MBBank/970422, ACB/970416, BIDV/970418, TCB/Techcombank/970407, ICB/VietinBank/970415, VPB/VPBank/970432, TPB/TPBank/970423. This release validates configuration against these eight supported banks; other bank codes require an explicit reviewed mapping before enabling.

A bank transfer made in time may settle after webhook delivery delay and after BE has marked the payment Expired, provided the order remains payable. A bank transfer after the deadline requires reconciliation. Membership starts at fulfillment time; revenue PaidAt uses the bank transaction time. The payment, order, membership, mandatory audit and provider event are committed together. Online payments have no fabricated cash receiver.

## Manager reconciliation

`GET /api/v1/payments/sepay-events?page=1&pageSize=20&disposition=AmountMismatch&paymentId=<optional UUID>` is CenterManager-only. Page size is at most 100. Items include transactionId, isTest, gateway, accountNumber, amount, direction, transferReference, referenceCode, paymentId, transactionAt, receivedAt, disposition, reason and payloadConflictCount. They exclude raw payer descriptions, body and secrets.

Dispositions: Applied, IgnoredOutgoing, Unmatched, WrongAccount, AmountMismatch, LatePayment, OrderUnavailable, FulfillmentConflict, AlreadySettled. Manager review does not automatically refund or manually settle anything; no manual event-settlement API is included. Standard revenue only counts Succeeded payments, separates Cash/BankTransfer, and excludes unapplied events. Standard receipt includes provider/providerTransactionId with no cashier for online payments.

## Sources

- https://docs.sepay.vn/tich-hop-webhooks.html
- https://developer.sepay.vn/vi/sepay-webhooks/xac-thuc
- https://docs.sepay.vn/tao-qr-code-vietqr-dong.html
