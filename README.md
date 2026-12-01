<<<<<<< HEAD
# SWP391-SportCenter
=======
# Sports Center Management — solution foundation

This is **step 1** of the project setup: a .NET 10 solution with separate API, application, domain, infrastructure and test projects. The database design is in the sibling SQL and DBML files one directory above this solution.

| Project | Responsibility | Direct project references |
|---|---|
| `SportsCenterManagement.Domain` | Business entities and rules | None |
| `SportsCenterManagement.Application` | Use cases and service contracts | Domain |
| `SportsCenterManagement.Infrastructure` | Database and external service implementations | Application, Domain |
| `SportsCenterManagement.Api` | HTTP entry point and composition | Application, Infrastructure |
| `SportsCenterManagement.Tests` | Unit and integration tests | Api, Application, Domain, Infrastructure |

Run from this folder:

```powershell
dotnet restore SportsCenterManagement.sln
dotnet build SportsCenterManagement.sln --no-restore
dotnet run --launch-profile https --project src/SportsCenterManagement.Api
```

## Local security configuration

The Development profile connects to the local `SportsCenterManagement` SQL Server database with Windows authentication. Set the JWT signing key through User Secrets; never place it in `appsettings.json`:

```powershell
dotnet user-secrets set "Jwt:SigningKey" "a-random-value-with-at-least-32-bytes" --project src/SportsCenterManagement.Api
```

For deployed environments, provide `ConnectionStrings__SportsCenterManagement` and `Jwt__SigningKey` as configuration environment variables. The API rejects missing or short signing keys at startup.

## Seeding the first administrator

The Development profile sets `Seed:Enabled` to `true`. On startup the API then creates any missing role (`CenterManager`, `Coach`, `Member`, `Receptionist`) and one Center Manager account. Seeding is idempotent: roles and the account are created only when missing, and an existing account's password, status and profile are never modified. The credentials are read from configuration, never from source code:

```powershell
dotnet user-secrets set "Seed:AdminEmail" "admin@sportscenter.local" --project src/SportsCenterManagement.Api
dotnet user-secrets set "Seed:AdminPassword" "<a-strong-password>" --project src/SportsCenterManagement.Api
dotnet user-secrets list --project src/SportsCenterManagement.Api
```

`Seed:Enabled` stays unset (false) in `appsettings.json`, so deployed environments never create accounts unless explicitly configured; when it is true, missing `Seed:AdminEmail` or `Seed:AdminPassword` stops startup with a clear error.

Sign in with `POST /api/v1/auth/login` using that email and password, then send the returned `accessToken` as `Authorization: Bearer <token>` to `GET /api/v1/auth/me`.

Access tokens live 60 minutes (`Jwt:AccessTokenMinutes`). The refresh token lives 7 days by default (`Jwt:RefreshTokenDays`) and is stored as a SHA-256 hash in the Identity `UserTokens` table, so the raw value is returned to the client only once.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/auth/refresh` | Rotates the refresh token: the old value stops working immediately. |
| `POST /api/v1/auth/logout` | Revokes the refresh token in the body when it belongs to the caller. |
| `POST /api/v1/auth/change-password` | Changes the password and revokes every refresh token of the account. |
| `POST /api/v1/auth/forgot-password` | Always answers 202; sends a single-use reset link only when an active account matches the email. |
| `POST /api/v1/auth/reset-password` | Accepts a reset token once, revokes refresh tokens and writes an audit entry. |

Rate limiting uses a fixed window per client address. `RateLimiting` sets `LoginPermitLimit` (10), `RefreshPermitLimit` (30), `RecoveryPermitLimit` (5) and `WindowSeconds` (60); exceeding a limit returns 429 with a ProblemDetails body.

`IEmailSender` is implemented by `LoggingEmailSender` for development: messages are written to `%TEMP%\sportscenter-emails` and the log records only the recipient and file name, so reset tokens never reach the API log. Replace the registration with a real provider before deployment. Reset links use `PasswordReset:ResetUrl` and expire after `PasswordReset:TokenMinutes` (30).

A revoked or rotated refresh token cannot restore a session. Access tokens are stateless, so an already issued access token stays valid until it expires; this is the behaviour the specification accepts without a denylist.

## Account administration

`api/v1/users` requires an authenticated caller; its mutation endpoints are limited to the `CenterManager` role through the `AccountAdministration` policy.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/users/{id}/lock` | Sets `AccountStatus` to `Locked`, revokes refresh tokens and writes an audit row with the reason. |
| `POST /api/v1/users/{id}/unlock` | Restores `Active` and clears the lockout end and failed attempt count. |
| `PUT /api/v1/users/{id}/roles` | Replaces the roles with a subset of the four approved roles and revokes refresh tokens. |
| `POST /api/v1/users/{id}/revoke-sessions` | Allowed for `CenterManager` or the account owner. |

An administrator cannot lock their own account or change their own roles (403 `AUTH_SELF_OPERATION_FORBIDDEN`), and the last active `CenterManager` cannot be locked or lose the role. Unknown accounts return 404 `AUTH_ACCOUNT_NOT_FOUND`. Every change writes `ChangeHistory` with the actor, target record, reason and client address.

## Members

`api/v1/members` implements MEMBER-001..004. The member number (`MB-yyyymmdd-XXXXXX`) is generated by the backend and never accepted from the client; new profiles are always `Active`.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/members` | Manager/Receptionist only. Paginated (`page`, default 20 per page, max 100), filters `search` (name, member number, phone, email), `status`, `sortBy` (`createdAt`, `fullName`, `memberNumber`) and `sortDirection` (`asc`/`desc`). |
| `POST /api/v1/members` | Manager/Receptionist only. Normalizes phone and email, rejects duplicate phone numbers, validates an optional `userId` link. |
| `GET /api/v1/members/{id}` | Staff, or the account linked to that profile. |
| `PATCH /api/v1/members/{id}` | Staff update the profile; a linked member can change only the address. Notes are Manager-only. |
| `POST /api/v1/members/{id}/block` | Manager only, requires a reason, writes the audit row and keeps every history row. |
| `POST /api/v1/members/{id}/activate` | Manager only. |

Phone numbers are normalized to `0xxxxxxxxx`; `+84` prefixes are converted. Member status changes do not remove memberships, payments or attendance, and the optional linked account lock stays an explicit `/api/v1/users/{id}/lock` operation.

## Employees and coaches

`api/v1/employees` implements EMP-001..003. The employee number (`EMP-yyyymmdd-XXXXXX`) is generated by the backend; the coach profile uses the coach columns of the same `Employees` row (`Biography`, `Specialization`, `YearsOfExperience`, `Certification`, `IsPublic`).

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/employees` | Center Manager only. Paginated (default 20, max 100), filters `search`, `status`, `position`, whitelisted sorting. |
| `POST /api/v1/employees` | Center Manager only. Creates an account with a random password and emails a password setup link, or links an existing account through `userId`. A `Coach` role stores the coach profile and assigns the role; without `role` the employee becomes a `Receptionist`. |
| `GET /api/v1/employees/{id}` | Center Manager, or the account linked to that employee. |
| `PATCH /api/v1/employees/{id}` | Center Manager only. Updates the profile and coach fields; changing the email also updates the login account. |
| `POST /api/v1/employees/{id}/terminate` | Center Manager only. Requires a reason and `Inactive`/`Terminated`, returns the future class sessions and PT sessions that need a replacement, and keeps all history. |
| `POST /api/v1/employees/{id}/activate` | Center Manager only. |

When the employee row cannot be saved after its account was created, the account is deleted again so no orphan login remains. Coach assignment with conflict checking (EMP-004) is implemented by the class session endpoints below.

## Membership plans and purchases

`api/v1/plans` and `api/v1/members/{id}/memberships` implement the plan and purchase part of MEMB-001.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/plans` | Authenticated. Paginated, searchable, filter `isActive`, whitelisted sorting. |
| `POST /api/v1/plans` | Center Manager only. Generates `PLAN-XXXXXX` when no code is sent, validates price, duration unit, effective window and benefit types, and stores benefits as JSON. |
| `PATCH /api/v1/plans/{id}` | Center Manager only. Changes apply to new purchases; bought memberships keep their snapshot. |
| `POST /api/v1/memberships/{id}/renew` | Center Manager or Receptionist. Creates the next order, cash payment and membership, starting after the current end date (`Scheduled`) or now when the previous term already expired. |
| `POST /api/v1/memberships/{id}/pause` | Center Manager or Receptionist. Requires a pause window of at most 30 days and a reason; sets `Suspended` and records the approver. |
| `POST /api/v1/memberships/{id}/resume` | Center Manager or Receptionist. Returns the membership to `Active` and clears the pause window. |
| `POST /api/v1/memberships/{id}/cancel` | Center Manager only. Stores the reason and timestamp; payments and history stay untouched. |
| `POST /api/v1/members/{id}/memberships` | Center Manager or Receptionist. Creates the order, the cash payment and the membership in one transaction, snapshots the plan name, price and benefits, and computes `EndAt` from the plan duration. Requires the employee who received the cash (`receivedByEmployeeId`, defaulting to the caller's employee profile). |
| `GET /api/v1/members/{id}/memberships` | Staff, or the linked member. |
| `GET /api/v1/memberships/{id}` | Staff, or the linked member. |
| `GET /api/v1/members/{id}/entitlement?benefitType=GroupClass` | Staff, or the linked member. Single place for Booking/PT to check the active membership, its validity window and the requested benefit. |

A member can hold only one current membership at a time (database filtered unique index); renewal creates a new row linked through `RenewedFromId` instead of editing the old term. Memberships store no borrowed data: `PlanNameAtPurchase`, `PriceAtPurchase` and `BenefitsAtPurchaseJson` are snapshots.

A background worker runs every 15 minutes: it moves due `Active` memberships to `Expired` and activates `Scheduled` renewals whose start time has arrived, once per membership, so repeated runs write no duplicate history.

## Sports, classes and class sessions

`api/v1/sports`, `api/v1/classes` and `api/v1/class-sessions` implement Chapter 9 and EMP-004. A Sport is the `Activities` row with `ActivityType = 'Sport'`; a Class is the reusable programme, and a ClassSession is the single bookable occurrence with its own time, capacity, status and coach assignment.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/sports` | Authenticated. Paginated, `search`, `isActive`, whitelisted sorting; each row reports how many classes use the sport. |
| `POST /api/v1/sports` | Center Manager only. Unique code (`SPT-XXXXXX` when absent) and unique name; a sport is always created active. |
| `PATCH /api/v1/sports/{id}` | Center Manager only. Name and description. The code never changes. |
| `POST /api/v1/sports/{id}/deactivate` | Center Manager only. Stops new classes; existing classes and their history stay. Sports are never hard deleted. |
| `POST /api/v1/sports/{id}/activate` | Center Manager only. |
| `GET /api/v1/classes` | Authenticated. Paginated, `search`, `sportId`, `status`, `level`, whitelisted sorting. |
| `POST /api/v1/classes` | Center Manager only. Requires an existing, active sport; generates `CLS-yyyymmdd-XXXXXX`; capacity and duration must be greater than 0; the class starts as `Draft`. |
| `PATCH /api/v1/classes/{id}` | Center Manager only. Editing is refused once the class is `Archived`; the sport can only change before the class has sessions. Existing sessions keep their own capacity, duration and history. |
| `POST /api/v1/classes/{id}/publish` | Center Manager only. Needs an active sport, a name, capacity and duration; future `Scheduled` sessions become `Open`. Idempotent. |
| `POST /api/v1/classes/{id}/pause` | Center Manager only. Published only; future `Open` sessions go back to `Scheduled` so bookings stop. |
| `POST /api/v1/classes/{id}/archive` | Center Manager only. Keeps sessions and history; an archived class cannot be edited, published or given new sessions. |
| `GET /api/v1/class-sessions` | Read scope depends on the caller: staff see every session, a Coach sees only sessions currently assigned to them, a Member sees only future `Open`/`Full` sessions of a `Published` class. Filters `classId`, `sportId`, `coachId`, `status`, `from`, `to`; pages of 20 by default, sorted by `startAt` ascending unless `sortBy=createdAt`. |
| `POST /api/v1/class-sessions` | Center Manager only. Rejects a start time in the past, `EndAt <= StartAt`, and a capacity outside 1..class default capacity (defaults to the class capacity and duration). Status is `Open` for a published class and `Scheduled` otherwise. |
| `GET /api/v1/class-sessions/{id}` | Staff, the coach currently assigned to that session, or a member when the session is a published, upcoming one. |
| `PATCH /api/v1/class-sessions/{id}` | Center Manager only. Capacity, location and notes; refuses cancelled or already started/completed sessions and a capacity below the confirmed bookings. |
| `POST /api/v1/class-sessions/{id}/reschedule` | Center Manager only. Requires a reason, refuses sessions that already started, and re-checks the new window against every currently assigned coach. Before/after snapshots go to `ChangeHistory`. |
| `POST /api/v1/class-sessions/{id}/cancel` | Center Manager only. Requires a reason, keeps bookings and attendance, and closes the current coach assignments with that reason instead of deleting them. |
| `POST /api/v1/class-sessions/{id}/assign-coach` | Center Manager only. EMP-004. Replaces the current coach by ending the old assignment with a reason. |

Coach assignment (EMP-004) refuses an unknown employee, an employee whose status is not `Active`, an employee without the `Coach` role, a session that is cancelled or has already started, and a duplicate assignment of the same coach. Overlap uses half-open intervals (`existing.StartAt < new.EndAt && existing.EndAt > new.StartAt`), so a 18:00–19:00 session and a 19:00–20:00 session do not conflict; it is checked against the coach's other current class assignments (cancelled sessions ignored) and against `Confirmed`/`InProgress` PT sessions. The same window rules run on session creation, on coach assignment and on reschedule.

Schedule changes keep history: sessions are never deleted, and every create/update/reschedule/cancel/assign-coach writes `ChangeHistory` with the actor, reason, client address and JSON snapshots. Request times are ISO 8601 with an offset and are stored in UTC.

| Error code | Status | Situation |
|---|---|---|
| `SPORT_NOT_FOUND`, `CLASS_NOT_FOUND`, `CLASS_SESSION_NOT_FOUND`, `COACH_NOT_FOUND` | 404 | Unknown identifier. |
| `SPORT_ALREADY_EXISTS`, `CLASS_ALREADY_EXISTS` | 409 | Duplicate code or sport name. |
| `SPORT_INACTIVE`, `CLASS_ARCHIVED`, `CLASS_INVALID_STATUS_TRANSITION` | 409 | The sport or class no longer accepts that operation. |
| `COACH_NOT_AVAILABLE`, `COACH_TIME_CONFLICT`, `COACH_ALREADY_ASSIGNED`, `CLASS_SESSION_HAS_BOOKINGS` | 409 | Coach cannot take the session or the change would break existing bookings. |
| `CLASS_SESSION_CANCELLED`, `CLASS_SESSION_CLOSED`, `CLASS_SESSION_IN_PAST`, `CLASS_INCOMPLETE` | 422 | State or timing refuses the operation. |
| `CLASS_SESSION_INVALID_TIME`, `CLASS_SESSION_CAPACITY_INVALID`, `VALIDATION_ERROR` | 400 | Malformed or out-of-range input. |

Time guards run in one place: editing, rescheduling and coach replacement all require the session to be not yet started (`GuardBeforeStart`), while cancelling follows the state rule only (`GuardCancellable`) and therefore stays possible for a session that started but is not yet `InProgress`/`Completed`.

## Class booking

`api/v1/bookings` implements BOOK-001..005 for group classes. The member identity always comes from the signed-in account; `membershipId` is optional and the current active membership is used when it is omitted.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/bookings` | Any authenticated member account. Rejects a session that is cancelled, not `Open`, already started or full; rejects a member whose profile is not `Active`; validates the membership window, the `GroupClass` benefit and the sport scope; rejects a duplicate booking (`BOOKING_DUPLICATE`) and an overlapping confirmed booking (`BOOKING_TIME_CONFLICT`). |
| `GET /api/v1/bookings/my` | The caller's own bookings, paginated, optional `status`, `from`, `to`. |
| `GET /api/v1/bookings/{id}` | The owner or staff. |
| `POST /api/v1/bookings/{id}/cancel` | The owner or staff. A member needs to cancel at least `classCancelBeforeHours` (12 by default, read from the `bookingPolicy` setting) before the session; staff may cancel later as a documented exception. |
| `GET /api/v1/class-sessions/{id}/bookings` | Staff, or the coach currently assigned to the session. |
| `GET /api/v1/class-sessions/{id}/availability` | Any authenticated caller: capacity, confirmed count, remaining seats and whether the session is bookable. |

Capacity is counted inside a `Serializable` transaction, with the filtered unique index `UX_Bookings_Confirmed` as the second line of defence, so two simultaneous requests cannot take the same last seat. A session becomes `Full` when its last seat is taken and returns to `Open` when a booking is cancelled. Cancellation never deletes a row: it stores the actor, timestamp and reason, and leaves attendance untouched. The centre cancelling a session leaves the confirmed bookings in place as history; the session status excludes them from reports and from attendance.

`GroupClass` entitlement uses the same benefits snapshot and parser as the entitlement endpoint. When the plan carries `SportAccess` benefits, the session's sport must match one of them by code or name; a plan with no `SportAccess` benefit is not restricted by sport. Credit reservation/consumption is deliberately not part of this step: the specification requires one credit ledger service (12.7), which arrives with attendance.

| Error code | Status | Situation |
|---|---|---|
| `BOOKING_NOT_FOUND`, `CLASS_SESSION_NOT_FOUND`, `CLASS_NOT_FOUND`, `MEMBERSHIP_NOT_FOUND` | 404 | Unknown identifier. |
| `BOOKING_DUPLICATE`, `BOOKING_TIME_CONFLICT`, `CLASS_SESSION_FULL` | 409 | The seat cannot be given to this member. |
| `AUTH_FORBIDDEN`, `MEMBER_BLOCKED` | 403 | Wrong owner, no member profile, or a non-active member. |
| `BOOKING_CANCELLED`, `BOOKING_CANCELLATION_EXPIRED`, `CLASS_SESSION_CANCELLED`, `CLASS_SESSION_CLOSED` | 422 | The booking or session state refuses the operation. |
| `MEMBERSHIP_EXPIRED`, `MEMBERSHIP_SUSPENDED`, `MEMBERSHIP_CANCELLED`, `MEMBERSHIP_BENEFIT_INVALID`, `MEMBERSHIP_INSUFFICIENT_CREDIT` | 422 | The membership does not authorise this class. |
| `VALIDATION_ERROR` | 400 | Malformed request. |

Not in this step: the waitlist (the core flow rejects a full session instead), member notifications for session changes, and credit ledger entries. They belong to Chapters 12, 16 and 17 in that order.

## PT scheduling

`api/v1/pt/sessions` implements PT-001: a member books a slot with a coach. A coach is an employee who is `Active` and holds the `Coach` role; availability is derived from the commitments already stored (class assignments plus confirmed/in-progress PT sessions), because the approved schema has no availability table.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/pt/sessions` | Any authenticated member account, body `{ coachId, startAt, durationMinutes?, location?, notes?, membershipId? }`. Rejects a past start, a slot outside the opening window, an inactive or non-coach employee, a coach or member conflict, a membership that is not valid at the time, a plan without the `PersonalTraining` benefit and a membership whose PT allowance is used up. |
| `GET /api/v1/pt/sessions/my` | The caller's own PT sessions, paginated, optional `status`, `from`, `to`. |
| `GET /api/v1/pt/sessions/{id}` | The member, the assigned coach, or staff. |
| `GET /api/v1/pt/availability?coachId=&date=&durationMinutes=` | Any authenticated caller. Returns the coach's slots for one local day (06:00–22:00 Asia/Ho_Chi_Minh) with `isAvailable` computed from class assignments and confirmed PT sessions. |
| `POST /api/v1/pt/sessions/{id}/cancel` | The member, the assigned coach, or staff. Stores actor, timestamp and reason; the PT allowance comes back because cancelled sessions are not counted. |

Duration defaults to 60 minutes and is limited to 15–240. A limited `PersonalTraining` benefit (`value = N`) counts the sessions already held on that membership (anything not cancelled); the append-only credit ledger of 12.7 replaces that count once attendance is implemented. The approved schema has no `Requested` status and seeds `ptAutoConfirm: true`, so a booking is created `Confirmed`; a coach-confirmation step would need a schema change.

The member and the coach may cancel up to `ptCancelBeforeHours` (24 by default, read from the same `bookingPolicy` setting) before the session; staff may still cancel later as a documented exception, but nobody can cancel once the session has started. A cancellation by staff or by the coach must carry a reason (`VALIDATION_ERROR` otherwise); only a member cancelling their own booking may omit it. A cancelled PT session is kept as history — it frees the allowance and the coach's slot instead of being deleted.

| Error code | Status | Situation |
|---|---|---|
| `PT_SESSION_NOT_FOUND`, `COACH_NOT_FOUND`, `MEMBERSHIP_NOT_FOUND` | 404 | Unknown identifier. |
| `COACH_NOT_AVAILABLE`, `COACH_TIME_CONFLICT`, `PT_TIME_CONFLICT`, `PT_SLOT_UNAVAILABLE` | 409 | The coach is inactive, not a coach, or already busy, the member is already booked in that slot, or the slot is outside 06:00–22:00 Asia/Ho_Chi_Minh. |
| `AUTH_FORBIDDEN`, `MEMBER_BLOCKED` | 403 | Wrong owner or a non-active member. |
| `PT_SESSION_IN_PAST`, `MEMBERSHIP_EXPIRED`, `MEMBERSHIP_SUSPENDED`, `MEMBERSHIP_CANCELLED`, `MEMBERSHIP_BENEFIT_INVALID`, `MEMBERSHIP_INSUFFICIENT_CREDIT` | 422 | The slot or the membership refuses the booking. |
| `PT_SESSION_ALREADY_CANCELLED`, `PT_SESSION_ALREADY_COMPLETED`, `PT_SESSION_STARTED`, `PT_CANCELLATION_EXPIRED` | 422 | The session state or the cancellation window refuses the cancellation. |
| `VALIDATION_ERROR` | 400 | Malformed request or a duration outside 15–240 minutes. |

Still to come in Chapter 11: `PT-004` completion and `PT-005` no-show, which need the attendance module below to write the attendance row and consume the credit exactly once.

## Attendance

Chapter 12 keeps Booking and Attendance as independent facts: a booking says the member registered, an attendance row says what actually happened. `api/v1/class-sessions/{id}/attendance` implements ATT-001 for group classes.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/class-sessions/{id}/attendance` | Staff, or the coach currently assigned to the session. Returns the roster of `Confirmed` bookings with the attendance row when it exists (`status` is null until the member is marked). |
| `POST /api/v1/class-sessions/{id}/attendance` | Same callers. Body `{ entries: [{ bookingId, status, checkInAt?, checkOutAt?, notes? }] }`; writes one row per booking, stamps `recordedBy` from the token and `recordedAt` from the server. |

Rules: the session must exist, not be cancelled, not be locked (`attendanceLockedAt`) and already have started; every entry must be a `Confirmed` booking of that same session; status is one of `Present`, `Absent`, `Late`, `Excused`, `NoShow`; `checkOutAt` requires `checkInAt` and cannot precede it. The batch is validated before anything is written and saved in one transaction, so one bad row never leaves the session half marked.

| Error code | Status | Situation |
|---|---|---|
| `CLASS_SESSION_NOT_FOUND`, `BOOKING_NOT_FOUND` | 404 | Unknown session, or a booking that does not belong to it. |
| `ATTENDANCE_DUPLICATE` | 409 | Attendance already exists for that booking (also enforced by the unique index). |
| `AUTH_FORBIDDEN` | 403 | Member, or a coach who is not assigned to the session. |
| `CLASS_SESSION_CANCELLED`, `CLASS_SESSION_CLOSED`, `BOOKING_CANCELLED`, `ATTENDANCE_LOCKED` | 422 | The session or booking state refuses the write, or attendance is locked. |
| `VALIDATION_ERROR` | 400 | Empty batch, duplicate booking in the batch, unknown status, or a bad check-out time. |

Attendance never changes `Booking.Status` and never deletes rows: cancelling a session leaves the recorded attendance in place. Credit consumption per 12.7 is deliberately not wired yet — it belongs to the single credit ledger of 12.7/19.8, which also serves PT-004/PT-005.

Next small steps: ATT-002 `PATCH /api/v1/attendances/{id}` (edit with before/after audit), ATT-003 lock/unlock, then PT-004/PT-005 on top of these rows.

The SDK is selected through `global.json`. Current state: the solution builds, `SportsCenterDbContext` maps the approved 26-table schema, and the authentication, account, member, employee, membership, sport/class/schedule, class booking, PT booking and class attendance (ATT-001) modules are complete. Attendance editing/locking, workout, payment and report modules are the next steps in the specification order.
>>>>>>> 4afaadf (Initial commit)
