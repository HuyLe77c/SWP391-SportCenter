# Cash membership amount validation and idempotency

Applies to:

- `POST /api/v1/members/{memberId}/memberships`
- `POST /api/v1/memberships/{membershipId}/renew`

Both remain staff cash operations. This change does not affect the SePay checkout/webhook flow and does not edit FE. No database migration is required: the existing `RequestKeys` table stores the committed result.

## Required request contract

```http
Authorization: Bearer <Receptionist or CenterManager token>
Idempotency-Key: <unique identifier for this specific collection operation>
Content-Type: application/json
```

```json
{
  "planId": "<plan UUID>",
  "receivedAmount": 100000,
  "receivedByEmployeeId": "<optional signed-in employee UUID>"
}
```

`receivedAmount` is mandatory and represents the amount the cashier confirmed they received. It is not a client-selected price. BE compares it exactly with the selected plan price read for this operation. The amount must be nonnegative, at most 9999999999999999.99 VND, with no more than two significant decimal places. Zero is accepted only when the plan price is also zero, preserving existing free-plan behavior. A mismatch returns HTTP 409 `PAYMENT_AMOUNT_MISMATCH`; no order, payment, membership, successful audit or idempotency result is committed. BE does not silently substitute a changed price or record a different amount from what the cashier confirmed.

`Idempotency-Key` is mandatory, 1–100 characters, nonblank and without control characters. Use a new random UUID for each intended cash collection. Reuse that same key and original body after a timeout, lost response, page reload or retry. Never generate a new key merely because the first request's result is unknown.

BR-04 remains enforced: BE resolves the Active Employee linked to the authenticated user. Omit `receivedByEmployeeId` or supply that employee's ID. Another employee's ID returns HTTP 403 `AUTH_FORBIDDEN`, including retries. An account without an Active Employee profile cannot collect cash. Idempotency never grants a new role or bypasses authorization.

## Retry semantics

The key is scoped to authenticated user plus canonical endpoint URL (including target member/membership UUID). Plan ID, numeric amount and optional receiver ID form the request fingerprint. JSON field ordering and numerically equivalent amounts such as 100000 and 100000.00 produce the same fingerprint. Changing the optional receiver from omitted to explicit is a changed request; retain the original body during retry.

- Same actor + endpoint + key + fingerprint after success: HTTP 201, same original membership DTO, PaymentId and Location. The result remains the original snapshot even if the plan price/status or membership status later changes.
- Same key/scope with a different plan/amount: HTTP 409 `IDEMPOTENCY_KEY_REUSED`, no additional transaction.
- Same key/scope and unfinished legacy record: HTTP 409 `IDEMPOTENCY_IN_PROGRESS`.
- Concurrent identical calls on SQL Server serialize and return the same successful result. Concurrent differing valid requests under one key cannot both collect cash.
- Failed validation or rolled-back operation does not consume a key. After a definite validation failure, the cashier can correct the amount and retry that key. A result that is unknown must first be retried with its original data.
- Financial results on these two routes are never automatically reclaimed after `RequestKeys.ExpiresAt`; the cached result remains replayable as long as the record is retained. Do not purge these records as ordinary short-lived request caches. Other APIs retain their existing idempotency policy.
- Using different keys expresses different business operations. Idempotency cannot identify accidental duplicate cash collection across arbitrary new keys; membership rules still apply.

The response is the usual MembershipResponse. In standard envelope mode it is returned under `data`; legacy mode returns the DTO directly. HTTP 201 and Location are consistent for first success and replay.

## Errors

| HTTP | Code | Meaning |
|---|---|---|
| 400 | VALIDATION_ERROR | Missing/invalid DTO amount or header model validation |
| 400 | IDEMPOTENCY_KEY_REQUIRED | Invalid key rejected by the cash service |
| 400 | VALIDATION_ERROR | Amount has invalid precision/bounds |
| 400 | PAYMENT_RECEIVER_REQUIRED | Caller lacks an Active Employee profile |
| 403 | AUTH_FORBIDDEN | Caller cannot perform operation or selected a foreign receiver |
| 409 | PAYMENT_AMOUNT_MISMATCH | Confirmed cash differs from current BE plan price |
| 409 | IDEMPOTENCY_KEY_REUSED | Same scoped key with different request |
| 409 | IDEMPOTENCY_IN_PROGRESS | Scoped key already processing |
| 409 | CONCURRENCY_CONFLICT | Financial operation failed to commit; retry original key/body |

Existing not-found, inactive-plan/member and membership-state errors remain applicable.

## Transaction and price guarantees

Public cash routes use `ICashMembershipOperations` / `CashMembershipOperations`. `IMembershipService` supplies internal business steps, which participate in the outer transaction instead of committing one independently. New public entry points must use the orchestrator rather than calling the internal purchase/renew methods directly.

SQL Server uses the existing centre mutation lock, a Serializable transaction and the unique scoped RequestKeys index. The plan read lock prevents its price from changing between validation and commit. Order, Payment, Membership and the Completed idempotency result commit together; service audit/notifications run inside this outer transaction as well. A persistence failure in the result cache rolls the entire collection back, so retry cannot create a second transaction after an uncached success.

The shared mutation-lock SQL commands attach to an existing EF transaction, permitting safe nested service operations. Automated tests use generated disposable databases; no business database is reset or migrated for this task.
