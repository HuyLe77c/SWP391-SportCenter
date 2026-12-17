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

`IEmailSender` is implemented by `LoggingEmailSender` for development: messages are written to `%TEMP%\sportscenter-emails` and the log records only the recipient and file name, so reset tokens never reach the API log. Reset links use `PasswordReset:ResetUrl` and expire after `PasswordReset:TokenMinutes` (30).

## Email delivery in deployed environments

Render free web services block outbound traffic on ports 25, 465 and 587, so Gmail/SMTP delivery times out there. The API therefore sends mail over HTTPS when an API key is configured, and falls back to SMTP, then to the logging sender:

| Setting | Meaning |
|---|---|
| `Email:MailjetApiKey` (`Email__MailjetApiKey`) and `Email:MailjetSecretKey` (`Email__MailjetSecretKey`) | Mailjet API key and secret. When both are set, registration and reset codes are sent with `MailjetEmailSender` over HTTPS. |
| `Email:FromEmail` (`Email__FromEmail`) | Sender address verified in the Mailjet account. |
| `Email:FromName` (`Email__FromName`) | Display name, `SportHub` by default. |
| `Smtp:Host` (`Smtp__Host`) | SMTP fallback, used only when no HTTPS provider is set. |
| `PasswordReset:ResetUrl` (`PasswordReset__ResetUrl`) | Public reset page, for example `https://swp-391-sport-center.vercel.app/reset-password`. The 6-digit code works without the link. |

Create a free Mailjet account, verify one sender address, then set `Email__MailjetApiKey`, `Email__MailjetSecretKey`, `Email__FromEmail` and `PasswordReset__ResetUrl` in the Render service environment. The free plan allows 6,000 emails per month and 200 per day. A test send to a verified sender returns 200 and a `success` status.

A revoked or rotated refresh token cannot restore a session. Access tokens are stateless, so an already issued access token stays valid until it expires; this is the behaviour the specification accepts without a denylist.

## Account administration

`api/v1/users` requires an authenticated caller; its mutation endpoints are limited to the `CenterManager` role through the `AccountAdministration` policy.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/users/{id}/lock` | Sets `AccountStatus` to `Locked`, revokes refresh tokens and writes an audit row with the reason. |
| `POST /api/v1/users/{id}/unlock` | Restores `Active` and clears the lockout end and failed attempt count. |
| `PUT /api/v1/users/{id}/roles` | Replaces the roles with a subset of the four approved roles and revokes refresh tokens. |
| `POST /api/v1/users/{id}/revoke-sessions` | Allowed for `CenterManager` or the account owner. |

An administrator cannot lock their own account or change their own roles (403 `AUTH_SELF_OPERATION_FORBIDDEN`), and every `CenterManager` target is protected from locking and role changes (403 `AUTH_FORBIDDEN`). Assigning `CenterManager` through the role API is also forbidden. Unknown accounts return 404 `AUTH_ACCOUNT_NOT_FOUND`. Every change writes `ChangeHistory` with the actor, target record, reason and client address.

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

Phone numbers are normalized to `0xxxxxxxxx`; `+84` prefixes are converted. Member status changes do not remove memberships, payments or attendance, and also lock/unlock the linked login account in the same database save. Blocking revokes refresh tokens. Linked Center Manager accounts are protected (403).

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
| `GET /api/v1/members/{id}/entitlement?benefitType=GroupClass` | Staff, or the linked member. Single place for Booking/PT to check the active membership, its validity window, the requested benefit and (for a limited benefit) the remaining allowance derived from confirmed bookings or non-cancelled PT sessions. |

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

## Exercises

`api/v1/exercises` implements the Exercise catalog used by workout plans (Chapter 9 / Chapter 13). Exercises are stored as `Activities` rows with `ActivityType = 'Exercise'`; the same code uniqueness rule as sports applies.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/exercises` | Authenticated. Paginated, filters `search`, `isActive`, whitelisted sorting by `name`, `code` or `createdAt`. |
| `GET /api/v1/exercises/{id}` | Authenticated. |
| `POST /api/v1/exercises` | Center Manager only. Name is required and up to 100 characters; description up to 1000; code is optional and must use 2–30 letters, digits, `-` or `_`, otherwise one is generated (`EX-XXXXXX`). Rejects duplicate code. |
| `PATCH /api/v1/exercises/{id}` | Center Manager only. Name and/or description. Code never changes. |
| `POST /api/v1/exercises/{id}/activate` | Center Manager only. |
| `POST /api/v1/exercises/{id}/deactivate` | Center Manager only. Existing plans and results are unaffected. |

Every create/update/activate/deactivate writes `ChangeHistory` with the actor, reason, client address and JSON snapshots.

| Error code | Status | Situation |
|---|---|---|
| `EXERCISE_NOT_FOUND` | 404 | Unknown identifier. |
| `EXERCISE_ALREADY_EXISTS` | 409 | Duplicate code, or a concurrency conflict on update. |
| `AUTH_FORBIDDEN` | 403 | Non-manager mutating an exercise. |
| `VALIDATION_ERROR` | 400 | Missing or malformed input. |

## Workout plans

`api/v1/workout-plans` implements WORK-001: a coach (an employee holding the `Coach` role) creates a workout plan for a member. Plans are stored in `WorkoutPlans`; the exercise configuration is stored as JSON in `ExercisesAndResultsJson` and is validated on create.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/workout-plans` | Coach only (policy `WorkoutPlanAdministration`). Creates a plan; `coachId` is resolved from the signed-in account through the employee record. `itemsJson` is optional and must be valid JSON (defaults to `[]`). Status is `Draft` unless `active` is true, in which case it is `Active`. |
| `GET /api/v1/workout-plans/{id}` | Coach only. Returns the plan owned by the coach. |
| `PATCH /api/v1/workout-plans/{id}` | Coach only. Partially updates the plan; archived plans cannot be edited and items that already have a result cannot be removed. |
| `POST /api/v1/workout-plans/{id}/archive` | Coach only. Marks the plan as `Archived`. |
| `POST /api/v1/workout-plans/{id}/evaluate` | Coach only. Records a member evaluation (completion level, progress, improvement areas, next goal, notes). |

Rules: name is required and at most 150 characters; goal at most 500; notes at most 2000; `itemsJson` must be valid JSON; `endDate` cannot precede `startDate`; the member and the coach employee must exist.

Every create writes `ChangeHistory` with the actor, client address and JSON snapshots.

`POST /api/v1/workout-results` records a workout result for a plan: coach only, links `workoutPlanId`, optional `workoutPlanItemId`/`exerciseId`, `ptSessionId`, status `Complete`/`Partial`/`Skipped`, actual sets/reps/weight/duration, rating and notes. Writes `ChangeHistory`.

| Error code | Status | Situation |
|---|---|---|
| `WORKOUT_PLAN_NOT_FOUND` | 404 | Unknown workout plan. |
| `COACH_NOT_AN_EMPLOYEE` | 404 | The signed-in account has no employee record. |
| `MEMBER_NOT_FOUND` | 404 | Unknown member. |
| `COACH_NOT_FOUND` | 404 | The coach employee record no longer exists. |
| `PT_SESSION_NOT_FOUND` | 404 | Unknown PT session. |
| `AUTH_FORBIDDEN` | 403 | Non-coach recording a result. |
| `VALIDATION_ERROR` | 400 | Missing or malformed input. |

## Class booking

`api/v1/bookings` implements BOOK-001..005 for group classes. The member identity always comes from the signed-in account; `membershipId` is optional and the current active membership is used when it is omitted.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/bookings` | Any authenticated member account. Rejects a session that is cancelled, not `Open`, already started or full; rejects a member whose profile is not `Active`; validates the membership window, the `GroupClass` benefit, its remaining allowance (confirmed bookings on that membership, ignoring sessions the centre cancelled) and the sport scope; rejects a duplicate booking (`BOOKING_DUPLICATE`) and an overlapping confirmed booking (`BOOKING_TIME_CONFLICT`). |
| `GET /api/v1/bookings/my` | The caller's own bookings, paginated, optional `status`, `from`, `to`. |
| `GET /api/v1/bookings/{id}` | The owner or staff. |
| `POST /api/v1/bookings/{id}/cancel` | The owner or staff. A member needs to cancel at least `classCancelBeforeHours` (12 by default, read from the `bookingPolicy` setting) before the session; staff may cancel later as a documented exception. |
| `GET /api/v1/class-sessions/{id}/bookings` | Staff, or the coach currently assigned to the session. |
| `GET /api/v1/class-sessions/{id}/availability` | Any authenticated caller: capacity, confirmed count, remaining seats and whether the session is bookable. |

Capacity is counted inside a `Serializable` transaction, with the filtered unique index `UX_Bookings_Confirmed` as the second line of defence, so two simultaneous requests cannot take the same last seat. A session becomes `Full` when its last seat is taken and returns to `Open` when a booking is cancelled. Cancellation never deletes a row: it stores the actor, timestamp and reason, and leaves attendance untouched. The centre cancelling a session leaves the confirmed bookings in place as history; the session status excludes them from reports and from attendance.

`GroupClass` entitlement uses the same benefits snapshot and parser as the entitlement endpoint. When the plan carries `SportAccess` benefits, the session's sport must match one of them by code or name; a plan with no `SportAccess` benefit is not restricted by sport. A retry for a session the member already holds returns the duplicate conflict even when the allowance is used up, so a retried request never looks like a new consumption. A limited `GroupClass` benefit is enforced by counting the confirmed bookings on that membership and ignoring sessions the centre cancelled, so cancelling a place releases it again; a limited PT benefit works the same way from non-cancelled PT rows. The 19.8 ledger therefore stores the `Consume` row at PT completion, while `Reserve`/`Release` are represented by the booking and session rows instead of duplicate ledger entries, so no credit can be counted twice.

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
| `POST /api/v1/pt/sessions/{id}/complete` | PT-004. The assigned coach or staff, body `{ status?, checkInAt?, checkOutAt?, notes? }`. Records the PT attendance (`Present` default, or `Late`), sets the session to `Completed` and consumes one PT credit for a limited benefit. |
| `POST /api/v1/pt/sessions/{id}/noshow` | PT-005. The assigned coach or staff, body `{ reason? }`. Records the missed session as attendance `NoShow`, sets the session to `NoShow` and consumes one PT credit unless `ptNoShowConsumesCredit` is `false`. |
| `POST /api/v1/pt/sessions/{id}/attendance/lock` | ATT-003 (PT). The assigned coach or staff, optional `{ reason }`. Sets `IsLocked` on the single PT attendance row; a PT session has no session-level lock column. |
| `POST /api/v1/pt/sessions/{id}/attendance/unlock` | ATT-003 (PT). Center Manager only, `{ reason }` required. Clears `IsLocked` on the PT attendance row and writes `UnlockPtAttendance` to `ChangeHistory`. |

Duration defaults to 60 minutes and is limited to 15–240. A limited `PersonalTraining` benefit (`value = N`) counts the sessions already held on that membership (anything not cancelled); completion also writes the `Consume` row of the 19.8 ledger through the single `CreditLedger` helper, whose unique effect index makes a second consume for the same PT session impossible. The approved schema has no `Requested` status and seeds `ptAutoConfirm: true`, so a booking is created `Confirmed`; a coach-confirmation step would need a schema change.

The member and the coach may cancel up to `ptCancelBeforeHours` (24 by default, read from the same `bookingPolicy` setting) before the session; staff may still cancel later as a documented exception, but nobody can cancel once the session has started. A cancellation by staff or by the coach must carry a reason (`VALIDATION_ERROR` otherwise); only a member cancelling their own booking may omit it. A cancelled PT session is kept as history — it frees the allowance and the coach's slot instead of being deleted.

| Error code | Status | Situation |
|---|---|---|
| `PT_SESSION_NOT_FOUND`, `COACH_NOT_FOUND`, `MEMBERSHIP_NOT_FOUND` | 404 | Unknown identifier. |
| `COACH_NOT_AVAILABLE`, `COACH_TIME_CONFLICT`, `PT_TIME_CONFLICT`, `PT_SLOT_UNAVAILABLE` | 409 | The coach is inactive, not a coach, or already busy, the member is already booked in that slot, or the slot is outside 06:00–22:00 Asia/Ho_Chi_Minh. |
| `AUTH_FORBIDDEN`, `MEMBER_BLOCKED` | 403 | Wrong owner or a non-active member. |
| `PT_SESSION_IN_PAST`, `MEMBERSHIP_EXPIRED`, `MEMBERSHIP_SUSPENDED`, `MEMBERSHIP_CANCELLED`, `MEMBERSHIP_BENEFIT_INVALID`, `MEMBERSHIP_INSUFFICIENT_CREDIT` | 422 | The slot or the membership refuses the booking. |
| `PT_SESSION_ALREADY_CANCELLED`, `PT_SESSION_ALREADY_COMPLETED`, `PT_SESSION_STARTED`, `PT_SESSION_NOT_STARTED`, `PT_CANCELLATION_EXPIRED` | 422 | The session state refuses the operation, or completion was attempted before the start time. |
| `VALIDATION_ERROR` | 400 | Malformed request or a duration outside 15–240 minutes. |

Completion only records an attended session: `Present` or `Late`, and anything else is refused with `VALIDATION_ERROR`. It requires the session to have started, refuses a cancelled one and refuses a second completion (`PT_SESSION_ALREADY_COMPLETED`), so the credit is consumed exactly once; a `Completed` session can no longer be cancelled. The attendance row, the status change and the ledger row are saved together, and `GET` returns `attendanceId`/`attendanceStatus` so the frontend can show the result. Workout results (Chapter 13) are not part of this step.

A no-show (PT-005) reuses the same attendance row and the same `CreditLedger` helper as completion: it needs the session to have started, refuses a cancelled, completed or already marked session, and stores the reason on the attendance row. `attendanceRecordedBy`/`attendanceRecordedAt` on the response identify who confirmed the absence and when. The centre decides whether a missed session costs a credit — `bookingPolicy` key `ptNoShowConsumesCredit` (`true` by default, also accepts `1`/`0`) — and the caller can never pass an amount, so a coach cannot adjust a balance by hand.

## Attendance

Chapter 12 keeps Booking and Attendance as independent facts: a booking says the member registered, an attendance row says what actually happened. `api/v1/class-sessions/{id}/attendance` implements ATT-001 for group classes.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/class-sessions/{id}/attendance` | Staff, or the coach currently assigned to the session. Returns the roster of `Confirmed` bookings with the attendance row when it exists (`status` is null until the member is marked). |
| `POST /api/v1/class-sessions/{id}/attendance` | Same callers. Body `{ entries: [{ bookingId, status, checkInAt?, checkOutAt?, notes? }] }`; writes one row per booking, stamps `recordedBy` from the token and `recordedAt` from the server. |
| `PATCH /api/v1/attendances/{id}` | Same callers (ATT-002). Body `{ status, checkInAt?, checkOutAt?, notes?, reason }`; changes the status, times and notes only. |
| `POST /api/v1/class-sessions/{id}/attendance/lock` | Staff or the assigned coach (ATT-003), optional `{ reason }`. Sets `attendanceLockedAt` and flags every existing row, so both recording and editing stop. |
| `POST /api/v1/class-sessions/{id}/attendance/unlock` | Center Manager only, `{ reason }` required. Clears the session flag and every row flag and writes the unlock to `ChangeHistory`. |

Rules: the session must exist, not be cancelled, not be locked (`attendanceLockedAt`) and already have started; every entry must be a `Confirmed` booking of that same session; status is one of `Present`, `Absent`, `Late`, `Excused`, `NoShow`; `checkOutAt` requires `checkInAt` and cannot precede it; notes are capped at 500 characters. The batch is validated before anything is written and saved in one transaction, so one bad row never leaves the session half marked.

Editing (ATT-002) needs the same permission as recording and is refused once the session is locked or the individual row is locked. A `reason` is always required, and the change is written to `ChangeHistory` with `UpdateAttendance`, the before and after state, the actor, the moment and the reason. `recordedBy` and `recordedAt` keep pointing at whoever first recorded the row, so a caller cannot pass them in and claim someone else's work. The roster keeps a row whose booking was cancelled after it was marked, so the history never disappears from the session. Each record exposes `isLocked`, so the client can see which rows are frozen.

PT attendance (ATT-002/ATT-003, PT branch) reuses the same `Attendance` row and the same `UpdateAttendance`/`ChangeHistory` path, but resolves permission and locking differently: the row carries `PTSessionId` instead of `BookingId`/`SessionId`; only staff or the coach assigned to that PT session may edit or lock it, and only a `CenterManager` may unlock it. A PT session has no session-level `attendanceLockedAt` column, so locking is carried only by the single attendance row's `IsLocked` flag; locking is idempotent and writes `LockPtAttendance`, unlocking writes `UnlockPtAttendance`.

Locking (ATT-003) is idempotent: repeating it returns the current roster without a second audit row, and the same holds for unlocking an unlocked session. Unlocking needs a `reason` from a `CenterManager`, is written as `UnlockAttendance` with the before/after state, and afterwards ordinary editing is allowed again through ATT-002 with its own audit entry — every change made after an unlock is still audited.

| Error code | Status | Situation |
|---|---|---|
| `CLASS_SESSION_NOT_FOUND`, `BOOKING_NOT_FOUND`, `ATTENDANCE_NOT_FOUND`, `PT_SESSION_NOT_FOUND` | 404 | Unknown session, a booking that does not belong to it, an attendance id that does not exist, or a PT session that does not exist / has no attendance row. |
| `ATTENDANCE_DUPLICATE` | 409 | Attendance already exists for that booking (also enforced by the unique index). |
| `AUTH_FORBIDDEN` | 403 | Member, a coach who is not assigned to the session, a coach who is not assigned to the PT session, or a non-manager trying to unlock. |
| `CLASS_SESSION_CANCELLED`, `CLASS_SESSION_CLOSED`, `BOOKING_CANCELLED`, `ATTENDANCE_LOCKED` | 422 | The session or booking state refuses the write, or attendance is locked. |
| `VALIDATION_ERROR` | 400 | Empty batch, duplicate booking in the batch, unknown status, a bad check-out time, notes over 500 characters, an edit without a reason, or an unlock without a reason. |

Attendance never changes `Booking.Status` and never deletes rows: cancelling a session leaves the recorded attendance in place. Credit consumption per 12.7 is deliberately not wired yet — it belongs to the single credit ledger of 12.7/19.8, which also serves PT-004/PT-005.

## Orders, payments and receipts

`api/v1/orders`, `api/v1/payments` and `api/v1/receipts` implement Chapter 14: PAY-001 (order and pending payment), PAY-002 (cash confirmation), PAY-005 (internal receipt) and PAY-006 (reconciliation). The order total is always computed by the backend from the plan catalogue; `CreateOrderRequest` carries no amount, discount or status.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/orders` | Authenticated. `{ memberId?, orderType?, planId }`. Staff may order for any member; a member account may omit `memberId` and order for itself. `orderType` defaults to `Membership`; `PTService` is refused (`ORDER_TYPE_UNSUPPORTED`) because the approved schema has no PT price catalogue. Rejects a non-active member, an unknown or off-sale plan, a zero plan price, and a member who already holds an `Active`/`Suspended` membership. Honors `Idempotency-Key`. |
| `GET /api/v1/orders/{id}` | Staff, or the owner. Returns the computed `totalAmount`, the status and the successful payment id when there is one. |
| `POST /api/v1/payments` | Authenticated (owner or staff). `{ orderId, method? }`; `Cash` only, because `CK_Payments_Method` stores no online method yet. Refuses a `Paid` (`ORDER_ALREADY_PAID`) or `Cancelled` order, reuses an existing `Pending` cash payment instead of creating a duplicate, and honors `Idempotency-Key`. |
| `GET /api/v1/payments` | Staff see every payment, a member sees only their own. Filters `createdFrom`, `createdTo`, `paidFrom`, `paidTo`, `method`, `status`, `receivedByEmployeeId`, `memberId`, `orderId`, `search` (payment number, receipt code, order number, member name) and whitelisted `sortBy` (`createdAt`, `paidAt`, `amount`). Returns `totalCollectedAmount` from Succeeded rows only, plus the Succeeded/Pending/Failed counts. |
| `GET /api/v1/payments/{id}` | Staff, or the owner. |
| `POST /api/v1/payments/{id}/cash-confirmation` | Receptionist or Manager (`PaymentOperations`). `{ receivedByEmployeeId?, amount? }`; the amount must equal the pending payment and the receiver defaults to the signed-in employee. Sets `Succeeded`, `PaidAt` and `ReceivedBy`, stamps a unique receipt code, marks the order `Paid` and activates the membership of a membership order in one transaction. Repeating the call returns the first result. |
| `GET /api/v1/receipts/{id}` | `id` is the payment id. Staff, or the owner. Only a `Succeeded` payment has a receipt; the document is labelled `InternalReceipt` and states that it is not a valid electronic invoice. |

Money rules: a payment amount is the backend-computed order total, never a client value; a received amount that differs is refused (`PAYMENT_AMOUNT_MISMATCH`, 422) before anything is written; the partial unique index `UX_Payments_OneSuccessPerOrder` and the `Succeeded` early return make a duplicate confirmation impossible; `Pending` and `Failed` payments never count as collected revenue; the receiver must be an `Active` employee, so a member can never receive their own cash. `POST /orders` and `POST /payments` store the `Idempotency-Key`, the user, the endpoint, a SHA-256 of the payload and the answer in `RequestKeys`: a retry with the same key and payload replays the first answer, the same key with a different payload is refused (`IDEMPOTENCY_KEY_REUSED`).

| Error code | Status | Situation |
|---|---|---|
| `ORDER_NOT_FOUND`, `PAYMENT_NOT_FOUND`, `MEMBER_NOT_FOUND`, `PLAN_NOT_FOUND`, `PAYMENT_RECEIVER_NOT_FOUND` | 404 | Unknown identifier. |
| `AUTH_FORBIDDEN` | 403 | A member reading or paying another member's order, or a non-staff cash confirmation. |
| `ORDER_ALREADY_PAID`, `MEMBER_INACTIVE`, `PLAN_INACTIVE`, `MEMBERSHIP_ALREADY_ACTIVE`, `IDEMPOTENCY_KEY_REUSED`, `CONCURRENCY_CONFLICT` | 409 | The order or membership state refuses the operation. |
| `ORDER_CANCELLED`, `ORDER_TYPE_UNSUPPORTED`, `PAYMENT_INVALID_STATUS`, `PAYMENT_AMOUNT_MISMATCH`, `PAYMENT_METHOD_UNSUPPORTED`, `RECEIPT_NOT_AVAILABLE`, `IDEMPOTENCY_IN_PROGRESS` | 422 | The payment cannot be created or confirmed as requested. |
| `VALIDATION_ERROR`, `PAYMENT_AMOUNT_INVALID`, `PAYMENT_RECEIVER_REQUIRED` | 400 | Missing or out-of-range input. |

Not in this step, because section 2.2 keeps them out of the core scope: PAY-003 gateway callbacks (`POST /payments/webhook/{provider}`) and PAY-004 gateway failures need a selected provider and a signature secret; e-invoicing needs an e-invoice provider. Cash confirmation covers the MVP `Cash` path, and a failed gateway payment therefore cannot activate a membership or add revenue by construction.

The membership purchase endpoint (`POST /members/{id}/memberships`) still records its own paid order, payment and receipt directly; both paths write the same `Orders`/`Payments`/`Memberships` rows and keep the one-success-per-order rule.

## Reports and dashboard

`api/v1/reports` implements Chapter 15: the manager dashboard and REPORT-001..005. Every figure is aggregated from the business tables at request time; the API stores no summary rows and accepts no client-supplied numbers. All six endpoints take `from` and `to` as inclusive **local calendar dates** (`yyyy-MM-dd`, Asia/Ho_Chi_Minh, UTC+7) and convert them to one UTC half-open interval, so a payment at 00:30 local time belongs to that local date even though it happened on the previous UTC day. Both parameters are optional and default to the current local month; a reversed window is refused.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/reports/dashboard` | Center Manager only. The seven groups of section 15.2: members, memberships, revenue, classes, bookings, PT and coaches for the period. |
| `GET /api/v1/reports/revenue` | Center Manager only. REPORT-001. Filters `method`, `status`, `receivedByEmployeeId`, `memberId` and `orderType`. `collectedAmount` is the cash flow by `PaidAt`; `salesAmount` is the same money grouped by the order date, so the cash-flow and service-sales reports can differ. `rows` holds one row per active local day; `byMethod` and `byOrderType` group the collected money. |
| `GET /api/v1/reports/members` | Center Manager only. REPORT-002. New members use `Members.CreatedAt`, never the account date. `renewalRate` is the share of terms that ended in the period and were followed by a renewal. |
| `GET /api/v1/reports/memberships` | Center Manager only. REPORT-003. Sold counts and `totalSoldValue` come from `Memberships.PriceAtPurchase`, the purchase snapshot, not the current plan price. Status counts are a snapshot of today; sold and renewed counts use the period. |
| `GET /api/v1/reports/classes` | Center Manager only. REPORT-004. Optional `classId` and `sportId`. Occupancy is confirmed bookings over the capacity of sessions that were not cancelled, attendance is `Present + Late` over those bookings; both are percentages capped at 100. `byClass` groups the same numbers per class. |
| `GET /api/v1/reports/coaches` | Center Manager, or a Coach reading their own report. REPORT-005. A manager may pass `coachId`; a coach always gets their own employee record and any other id is refused (403). Coaching time counts completed sessions, and utilization compares assigned, non-cancelled session minutes with the 06:00–22:00 opening window over the period. The report is not a payroll input. |

Revenue follows one rule everywhere: only `Succeeded` payments are money, and they are counted by `PaidAt`. `Pending` and `Failed` payments are reported as their own counts and amounts so reconciliation can see them, and they can never add to `collectedAmount` or `salesAmount`. Cancelled sessions and cancelled bookings stay in the tables as history but are excluded from occupancy and attendance; cancelled bookings are still counted in `cancelledBookings`. The approved schema has no waitlist status, so `waitlistedBookings` is always 0. Filtering a status the schema does not know, or a method other than `Cash`, is refused instead of silently returning zero.

| Error code | Status | Situation |
|---|---|---|
| `AUTH_FORBIDDEN` | 403 | A member or non-owner coach reads an administrative report. |
| `COACH_NOT_FOUND` | 404 | A manager named a coach employee id that does not exist. |
| `REPORT_PERIOD_INVALID`, `REPORT_FILTER_INVALID` | 400 | `from` is later than `to`, or a filter names an unknown status, method or service group. |

Export to Excel/PDF and stored reports (with creation time and author) are not part of this step: section 15.8 only sets the permission rule for them.

## Notifications and support requests

`api/v1/notifications` and `api/v1/support-requests` implement Chapter 16. Both use the approved `Messages` table: a notification, a support request and a support reply are the three `MessageType` values of that table, so the chapter adds no table and no client-supplied state.

### Notifications (16.1)

A notification always belongs to one `RecipientUserId`; every read and mark-read call is filtered by the signed-in user, so a manager or coach sees only their own notifications. The body is written by the server from business data and never contains a password, token or claim. Related business objects are stored in `RelatedType`/`RelatedId`, which is also the duplicate guard: the same recipient, type and related object is written at most once, so a retried request or a repeated background run does not duplicate a message. Marking a notification read only changes `IsRead`/`ReadAt`.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/notifications` | Authenticated. The signed-in user's notifications, newest first. `unreadOnly`, `type` (`NOTI-001`..`NOTI-013`, unknown values are refused) and `page`/`pageSize` (max 100). Returns `unreadCount` with the page. |
| `GET /api/v1/notifications/unread-count` | Authenticated. The unread total for the signed-in user. |
| `POST /api/v1/notifications/{id}/read` | Marks one own notification read; repeating the call keeps the first read moment. Another user's notification is 403, an unknown id is 404. |
| `POST /api/v1/notifications/read-all` | Marks every unread notification of the signed-in user read in one save. |

| Code | Emitted when |
|---|---|
| `NOTI-001` | An account is created: when the employee service creates a new login (next to the password-setup email) and when a member finishes self-registration verification. Linking an existing account does not repeat it. |
| `NOTI-002`, `NOTI-011` | A cash payment is confirmed; `NOTI-011` goes to the member and to the receiving employee, and `NOTI-002` follows when the membership is activated in the same confirmation. The same two codes are emitted on a renewal (cash recorded immediately; `NOTI-002` only when the term starts right away, otherwise the background worker sends it when the scheduled term starts). |
| `NOTI-003`, `NOTI-004` | The membership expiry run finds a term ending within 7 days (`NOTI-003`) or marks a due term `Expired` (`NOTI-004`). The related-membership guard keeps each warning to one per term. |
| `NOTI-005`, `NOTI-006` | A class booking is created or cancelled. |
| `NOTI-007`, `NOTI-008` | A class session is rescheduled (confirmed bookers) or cancelled (confirmed bookers and assigned coaches). |
| `NOTI-009`, `NOTI-010` | A PT session is booked or cancelled; both the member and the coach are told. |
| `NOTI-012` | A support request is created; active reception/management employees are told once. Later assignment, replies and status changes stay in the request thread, because section 16.1 defines NOTI-012 only for a new request. |

Reply senders are labelled by thread ownership rather than by their profile rows: the member who owns the request is `Member` (even when the account also has an employee profile), everyone else is `Staff`.
| `NOTI-013` | A coach makes a workout plan visible to its member for the first time. |

`NOTI-001` is written in two places: when the employee service creates a new account (next to the password-setup email it already sends) and when a member finishes self-registration verification. Linking an existing account in either flow does not repeat it. Notification writes never turn a completed business action into an error: a failed notification is logged and the booking, payment or session result still succeeds. The dedupe key is the recipient plus type plus related object, so a retried cash confirmation, duplicate booking attempt or repeated expiry run cannot add a second row; a real second event has its own related id.

### Support requests (16.2)

A member sends a request; reception or a manager lists it, assigns a handler, replies and moves the status, and the member can answer back. The documented flow is enforced by the service, not by trusting the request body: the status only moves through the transitions below, a handled request is never deleted, every reply stores its sender and moment, and a request about a payment must carry `relatedType: "Payment"` with `relatedId`, checked against the member's own payment, instead of free text alone.

| Endpoint | Behaviour |
|---|---|
| `POST /api/v1/support-requests` | Member only. `{ category, subject, description, relatedType?, relatedId? }`; `category` is one of `Account`, `Membership`, `Booking`, `Payment`, `Training`, `Technical`, `Other`; subject 5–200 and description 10–4000 characters. Creates an `Open` request with a unique `SUP-yyyyMMdd-XXXXXX` code and notifies the handlers. |
| `GET /api/v1/support-requests` | A member sees only their own requests; reception and management see every request. Filters `status`, `category`, `memberId`, `assignedToMe` (staff) and `search` (code or subject). |
| `GET /api/v1/support-requests/{id}` | The owner, reception or management. Includes the reply thread with each sender's name and kind. |
| `POST /api/v1/support-requests/{id}/assign` | Reception or Manager (`SupportRequestStaff`). `{ employeeId }`. The assignee must be an active reception/management employee; a receptionist may take a request themselves, only a manager may hand it to someone else. Moves `Open` to `InProgress`. |
| `POST /api/v1/support-requests/{id}/replies` | The owner, the assigned handler or a manager. `{ body }`. A staff reply moves `Open` to `InProgress`; a member reply to a `Resolved` request reopens it (`InProgress`, `ResolvedAt` cleared). |
| `POST /api/v1/support-requests/{id}/status` | `{ status }` of `InProgress`, `Resolved` or `Closed`. `Resolved`/`InProgress` come from the assigned handler or a manager; `Closed` from a manager, or from the member confirming a `Resolved` request. Repeating the current status is a no-op, and a `Closed` request refuses further replies and status changes. |

| Error code | Status | Situation |
|---|---|---|
| `NOTIFICATION_NOT_FOUND`, `SUPPORT_REQUEST_NOT_FOUND`, `SUPPORT_ASSIGNEE_NOT_FOUND` | 404 | Unknown identifier. |
| `NOTIFICATION_FORBIDDEN`, `SUPPORT_FORBIDDEN` | 403 | Reading or marking another user's notification, or replying/updating outside the member/assignment scope. |
| `SUPPORT_REQUEST_CLOSED`, `SUPPORT_STATUS_INVALID`, `SUPPORT_RELATED_RESOURCE_INVALID`, `SUPPORT_VALIDATION_ERROR` | 400 | A closed request, an unknown or unreachable status, a payment link that is missing or not the member's, or out-of-range text. |
| `NOTIFICATION_FILTER_INVALID` | 400 | `type` is not a known `NOTI-` code. |
| `SUPPORT_CONCURRENCY_CONFLICT` | 409 | Two handlers changed the same request at once; reload it and try again. |

## Audit log

`api/v1/audit-logs` implements the read side of Chapter 22.6: section 3.2.2 and the permission matrix let a Center Manager read the audit trail. The endpoint is manager-only; no endpoint edits or deletes an entry, because the specification forbids it.

| Endpoint | Behaviour |
|---|---|
| `GET /api/v1/audit-logs` | Center Manager only (`AuditLogRead` policy). Reads `ChangeHistory` newest first, paged (`page`, default 20 per page, max 100). Filters `recordType`, `recordId`, `action`, `actorUserId`, `from`/`to` (UTC instants) and `search` (action, record type or reason). Returns `actorEmail` when the account still exists, and the recorded `beforeJson`/`afterJson` unchanged. |

Every business service writes its entries through `AuditWriter`, so the read side shows the same rows the services already record: account lock/unlock and role changes, member block/activate, employee termination, membership pause/resume/cancel, attendance edits and unlocks, cash confirmation and credit adjustments. A missing `from`/`to` reads the whole history; a reversed range is a `400`. A member or coach calling the endpoint receives `403`.

Next small steps: Exercise catalog (Chapter 9), Workout Plan creation (WORK-001, Chapter 13), Workout Plan update/archive (WORK-002, Chapter 13), Workout Result recording (WORK-003, Chapter 13) and member evaluation (WORK-004, Chapter 13) are complete; Payment (Chapter 14) is complete for the cash path; the dashboard and REPORT-001..005 (Chapter 15) are complete; Notification and Support Request (Chapter 16) are complete. The remaining chapters define system-wide business rules, state machines and data design rather than new modules, and gateway callbacks (PAY-003/PAY-004) still wait for a selected provider.

The SDK is selected through `global.json`. Current state: the solution builds, `SportsCenterDbContext` maps the approved 26-table schema, and the authentication, account, member, employee, membership, sport/class/schedule, class booking, PT booking, completion and no-show, class attendance (ATT-001..ATT-003), PT attendance (ATT-002/ATT-003 PT branch: edit, lock, unlock by assigned coach or staff, center-manager-only unlock), Exercise catalog (Chapter 9), Workout Plan creation (WORK-001, Chapter 13), Workout Plan update/archive (WORK-002, Chapter 13), Workout Result recording (WORK-003, Chapter 13), member evaluation (WORK-004, Chapter 13) and the cash payment path with orders, receipts and reconciliation (PAY-001, PAY-002, PAY-005, PAY-006, Chapter 14) are complete. Gateway callbacks and failures (PAY-003/PAY-004) stay out until a provider is selected; the dashboard and REPORT-001..005 (Chapter 15), Notification and Support Request (Chapter 16) and the manager audit log reader (Chapter 22.6) are complete.

## QA testing toolkit (Codex Testing Kit)

The repository bundles [Anh Tester's Codex Testing Kit](https://github.com/anhtester/codex-testing-kit) (MIT) so coding agents can support both manual and automation testing for this project. The kit is self-contained and does not add build dependencies:

| Path | Contents |
|---|---|
| `.agents/rules/` | Seven mandatory QA rule sets: shared automation conventions, API/OWASP checks, locator strategy, Playwright, Selenium, Appium and the delivery checklist. |
| `.agents/skills/` | 76 skills loaded on demand, invoked with `$skill-name`: 26 from the Codex Testing Kit plus 50 from `petrkindlmann/qa-skills`. |
| `plans/` | Six-step deep workflows for manual AI-RBT, automation and cross-module testing, each with a `QUICK_START.md`. |
| `prompt_templates/` | Ready-to-use prompts for common single tasks. |
| `AGENTS.md` | Repository-level guidance: when to load the skills and rules, locator and test-data expectations, and safe Git practice. |
| `.agents/qa-project-context.md` | This project's QA context (stack, test commands, environments, quality goals, risk areas) read by the `qa-skills` library before it asks discovery questions. |
| `.agents/codex-testing-kit.json` | Upstream revision, the 26 kit skills and project adaptations. |
| `.agents/licenses/codex-testing-kit.MIT.txt` | The kit's original MIT license. |

Tích hợp đã đối chiếu với commit `5364b92ff91ee904ba9bb1b058355f71d26f80f5`
của Codex Testing Kit. Cả hai thư viện đọc chung `.agents/qa-project-context.md`;
skill `$qa-automation-engineer` được cấu hình cho C#/.NET 10, xUnit và
`TestApiFactory` hiện có. Các ví dụ Java/TypeScript trong kit được điều chỉnh theo
stack này khi sinh automation cho backend.

Typical entry points for this backend:

```text
$generate-testcases-from-requirements       # test cases from a spec chapter
$generate-manual-testcases-rbt              # full AI-RBT process
$generate-api-tests-from-swagger            # API tests from the OpenAPI document
$generate-test-data                         # traceable, deterministic test data
```

The second library, [`petrkindlmann/qa-skills`](https://github.com/petrkindlmann/qa-skills) (MIT, 50 skills), adds strategy and delivery skills such as `test-strategy`, `risk-based-testing`, `api-testing`, `unit-testing`, `playwright-automation`, `security-testing`, `payment-testing`, `coverage-analysis`, `release-readiness` and `bug-reproduction`. Its index is `.agents/skills_index.json`. These skills reference Node and Python tooling, but nothing is installed into the solution; for this backend the verification command stays `dotnet build` plus `dotnet test`.

Workflow documents and exports go under `requirements/`, `testcases/`, `reports/` and `exports/`. Backend automation extends `tests/SportsCenterManagement.Tests` using the existing .NET dependencies. The current `dotnet test SportsCenterManagement.sln` output is the source of truth for regression results.

Ví dụ dùng ngay trong Codex:

```text
$qa-automation-engineer
Phân tích các rủi ro kiểm thử API của project theo README.md và các test xUnit hiện có.
```

```text
$generate-testcases-from-requirements
Sinh test cases cho luồng đặt lịch lớp và PT theo README.md; lưu tại testcases/booking.md.
```

Sau khi thay đổi skill, có thể gọi bằng `$skill-name` ở lượt chat tiếp theo.


## Admin account creation and linked-account synchronization

`POST /api/v1/employees` accepts only `Coach` or `Receptionist` (omitted role defaults to `Receptionist`). Creating or linking a Center Manager through this endpoint is forbidden. Terminating a Center Manager employee is forbidden even if other managers exist.

Both employee creation and `POST /api/v1/members/{id}/account` accept an optional `password` (8-256 characters, also subject to the configured Identity password policy). Only a Center Manager may supply a member's initial password. Example member account request:

```json
{ "password": "<admin-entered-password>" }
```

With a supplied password, the new account is Active and email-confirmed, and no password-setup email is sent. The password is never returned or written to the audit payload. Omit `password` or send null to keep the existing password-setup email flow. The member account endpoint also continues accepting an empty body or `{}`. Member registration remains a profile-only operation; use the account endpoint after creating the profile. A supplied password cannot reset or replace a pre-existing account's password; employee linking with both `userId` and `password` is rejected.

Updating a linked member or employee contact synchronizes `Email`, `NormalizedEmail`, `UserName`, `NormalizedUserName` and `PhoneNumber`. Identity validation and duplicate email/username checks run before profile changes are saved. Profile and account updates share one `SaveChanges` transaction.

Member block/activate and employee terminate/activate synchronize the linked `Users.AccountStatus` to Locked/Active and update lockout fields. Locking removes refresh tokens in the same save. Repeating these calls repairs an existing profile/account status mismatch. Activation explicitly unlocks the account. Existing access tokens retain their normal expiry behavior. No database migration is needed for these changes.


## Check-in membership revalidation

`POST /api/v1/check-ins` revalidates the exact membership referenced by the confirmed booking at arrival time. The member must be Active, the membership must belong to that member, be Active and within its StartAt/EndAt, and its purchase snapshot must include GroupClass and cover the session sport. Another active package does not replace an invalid booked package.

A confirmed booking already reserves a class allowance. Check-in therefore permits committed usage equal to the allowance and does not write another credit entry. Missing/zero allowances or usage exceeding the allowance are rejected. Rejection does not create attendance or modify existing attendance. Cancelled class sessions are rejected as well.

Errors use ProblemDetails with `code`: HTTP 403 `CHECKIN_MEMBER_BLOCKED`; HTTP 422 `MEMBERSHIP_NOT_FOUND`, `MEMBERSHIP_SUSPENDED`, `MEMBERSHIP_CANCELLED`, `MEMBERSHIP_EXPIRED` (also covers not-yet-valid packages), `CHECKIN_BENEFIT_INVALID`, `CHECKIN_INSUFFICIENT_CREDIT`, or `CHECKIN_SESSION_CANCELLED`. Existing booking/window/attendance-lock errors keep their existing mapping.

SQL Server check-in acquires the same scheduling mutation lock as membership pause/resume/cancel and booking operations before resolving eligibility and writing attendance. Check-in timestamps use millisecond precision to match the database column and remain stable on retries. No schema migration or FE change is required.


## Deferred public registration

`POST /api/v1/auth/register` validates the profile and Identity password policy, then stores a pending record in `Settings` using a SHA-256-derived key (`pending_registration:<email digest>`). It stores only an Identity password hash and an OTP hash, with a 10-minute expiration. It does not insert Users, Members, UserRoles or welcome notifications. Pending records survive API restarts. The existing 201 response shape is retained; userId/memberId/memberNumber are reserved identifiers, not existing accounts or profiles.

`POST /api/v1/auth/register/verify` checks the code, expiration, maximum five incorrect attempts, current email/username and phone conflicts. It creates an Active, email-confirmed User, an Active Member and the Member role link, and deletes the pending record in one SaveChanges transaction. Passwords are not rehashed as if the hash were a plaintext password. Failed inserts roll back every change and preserve the pending record for a valid retry. Successful verification is single-use and issues the normal welcome notification; repeated verification returns REGISTER_ALREADY_VERIFIED.

`POST /api/v1/auth/register/resend` operates on pending records, replaces the code, resets attempts and starts a fresh 10-minute window. Expired records cannot be revived through resend: register again. Expiration is enforced at every verify/resend and expired records are deleted when accessed; this is logical TTL, not a background physical-deletion job. Re-registering replaces the existing pending record and its code. Confirmation email failures leave no Users or Members. A failed initial email removes the pending record; a failed resend restores the previously valid record.

The API routes, request fields and success statuses remain unchanged. No database migration or FE edits are required. Previously persisted unverified accounts from the old flow are not automatically deleted or migrated; the new flow applies to new pending registrations.


## Session availability semantics

`GET /api/v1/class-sessions/{sessionId}/availability` returns `isBookable = true` only when the session is Open, StartAt is still in the future, its Class exists and is Published, and the number of Confirmed bookings is below Capacity. `remainingSeats` is `max(0, Capacity - ConfirmedCount)`; cancelled bookings do not consume seats. A session whose status is still Open but has no remaining seats is not bookable.

Availability and booking creation share the same session, class and capacity rules. Availability is a general snapshot: it does not evaluate a particular member's membership, benefit allowance, duplicate reservation or schedule conflicts. A true value does not reserve a seat. Booking creation remains authoritative and counts capacity again inside its transaction. The response shape and endpoint remain unchanged; no FE changes or database migration are required.


## BR-04: cash receiver identity

Cash confirmation, direct membership purchase and membership renewal use one cash receiver resolver. The receiver must be the Active Employee linked to the authenticated actorUserId. Omitting receivedByEmployeeId lets the BE resolve that employee; supplying it only confirms the same employee ID. Specifying any other ID returns HTTP 403 AUTH_FORBIDDEN for both Receptionist and CenterManager. There is no delegation permission or fallback to another active employee. If no Active Employee profile exists for the caller and no explicit ID is supplied, the API returns HTTP 400 PAYMENT_RECEIVER_REQUIRED.

Payment.ReceivedBy records the resolved employee; the audit records the authenticated user ID. Rejected requests do not create orders, payments, memberships, receipts or success audits and do not settle existing orders. Cash confirmation checks the receiver even when a payment has already succeeded; retries never replace the original receiver. FE clients should omit receivedByEmployeeId unless confirming their own employee ID. No FE edits or schema migration are included.

## Cash membership amount and retry contract

Direct cash membership purchase and renewal now require `receivedAmount` and the `Idempotency-Key` header. BE compares the confirmed amount with its current plan price; a mismatch returns 409 without collecting cash. Successful retries with the same authenticated user, endpoint, key and original data return the original transaction. Cached result and financial rows commit together. This is a contract change for API callers; FE files are not edited. See [cash membership integrity contract](docs/api/cash-membership-integrity.md) for request examples, exact errors, retention rules and transaction guarantees.


## SePay bank-transfer payments

BankTransfer/SePay is implemented alongside Cash and disabled by default. See [API contract](docs/api/sepay-payments.md) and [setup/reconciliation](docs/sepay-operations.md). Only authenticated, matching bank-transfer webhooks settle online payments and activate memberships; Cash Confirmation cannot settle them. Review the AddSePayPayments migration before enabling. Existing Cash-only descriptions above refer to the legacy baseline, which this additive upgrade extends. No online renewal or automated refund is provided in this release.

## Cập nhật hợp đồng và kiểm thử tháng 12/2026

- Với DB do EF quản lý, đặt SPORTS_MIGRATION_SQL trỏ đến SQL Server QA riêng. Từ BE chạy `dotnet ef database update --project src/SportsCenterManagement.Infrastructure --startup-project src/SportsCenterManagement.Api`. Kiểm tra DB đích trước khi chạy. Hai migration cuối bổ sung RegistrationType và Priority.
- Với DB tạo bằng SQL, xem [hướng dẫn tương thích](../QA-FIX-REPORT/DATABASE-CHANGES.md). ApprovedSchema là mốc lịch sử. CloudDeploySchema dành cho DB trống.
- GroupClass có thêm weeklyLimit tùy chọn, độc lập với value của toàn kỳ. Tuần bắt đầu thứ Hai theo giờ Việt Nam. POST /api/v1/bookings/course/{classId} kiểm tra mọi tuần trước khi ghi. Không suy diễn hạn mức tuần cho hợp đồng cũ.
- Tại quầy, Receptionist hoặc CenterManager dùng `POST /api/v1/members/{memberId}/bookings/course/{classId}` không cần body để đặt hộ cả khóa. Áp dụng cho FullCourse và Both. Hệ thống giữ các buổi đã đặt, bỏ qua buổi đã hủy hoặc đã bắt đầu và kiểm tra toàn bộ buổi còn lại trước khi ghi. Kết quả trả về `createdCount` và `alreadyBookedCount`. Nếu bất kỳ buổi mới nào không hợp lệ, không đặt thêm buổi nào.
- NOTI-015 báo cho chủ phiếu khi nhân viên phản hồi, theo từng mã phản hồi. Không chép nội dung trao đổi vào thông báo.
- Mặc định test so sánh OpenAPI với docs/api/openapi.json. Chỉ khi đổi hợp đồng có chủ đích, đặt SPORTS_EXPORT_OPENAPI=1 cho test SwaggerSnapshotIsExportedFromRunningApi rồi bỏ biến và kiểm tra diff. Để kiểm thử SQL, đặt SPORTS_AUDIT_SQL trỏ đến instance QA riêng có quyền tạo DB kiểm thử, chạy `dotnet test SportsCenterManagement.sln --collect:"XPlat Code Coverage"`.
