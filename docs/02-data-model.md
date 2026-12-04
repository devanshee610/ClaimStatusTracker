# Data Model

SQLite database, one file (`claims.db`), created and migrated automatically when the API starts. Three tables. All timestamps are UTC.

```
Claims 1 ──── * ClaimStatusHistory 1 ──── * Notifications
   │                                            ▲
   └────────────────────────────────────────────┘  (Notifications also point at their Claim)
```

## Claims
One row per insurance claim. The current state.

| Column | Notes |
|---|---|
| Id | Primary key, auto-increment. Internal only. |
| ClaimNumber | Business ID such as `CLM-1001`. Unique index. This is what users search by. |
| CustomerName, Email, Phone | Email and phone are nullable. |
| EmailOptIn, SmsOptIn | Customer consent per channel. A channel is used only if opted in and the address is valid. |
| Status | One of seven statuses, stored as text (`UnderAssessment`), not a number, so the database is readable. |
| **Version** | Integer, `[ConcurrencyCheck]`. Our code adds 1 on every successful update. See "Concurrency". |
| CreatedAt, UpdatedAt, UpdatedBy | `UpdatedBy` is the adjuster ID from the `X-Adjuster-Id` header. |

## ClaimStatusHistory
The audit trail. One row per successful status change. **Insert only**: the code never updates or deletes these rows, and deletes are restricted by foreign keys so a claim cannot be removed together with its history.

| Column | Notes |
|---|---|
| ClaimId | Foreign key to Claims. |
| FromStatus | Null for the first record (the seeded Lodged entry). |
| ToStatus, ChangedBy, ChangedAt | Who, what and when. |
| Reason | Rejection reason or documents needed. Free text, up to 500 characters. |
| ClaimVersion | The claim's Version after this change. Links history to the version the adjuster saw. |

## Notifications (the outbox)
One row per message, per channel. Written in the same database transaction as the status change.

| Column | Notes |
|---|---|
| ClaimId, StatusHistoryId | Which claim, and which status change caused the message. |
| Channel | `Email` or `Sms`. |
| Recipient | Address copied at creation, so a later edit to the claim cannot redirect a queued message. Never logged. |
| TemplateName, PayloadJson | What to send. The payload holds the claim number, customer name, status title and note. |
| **IdempotencyKey** | `{ClaimNumber}-v{NewVersion}-{Channel}`, e.g. `CLM-1001-v2-Email`. Unique index. Created once and reused on every retry. |
| Status | `Pending` → `Processing` → `Sent`, or `Failed`. |
| AttemptCount, NextAttemptAt, LastAttemptAt | Retry bookkeeping. The worker only picks rows whose `NextAttemptAt` has passed. |
| LastError, FailureReason | `NoValidContact`, `VendorRejected` or `MaxAttemptsExceeded`. Shown to the adjuster. |
| VendorMessageId, SentAt | Set on success. |

## Why this shape
- **Current state and history are separate tables.** `Claims` answers "where is it now" with one row read. `ClaimStatusHistory` answers "how did it get there" and is never edited.
- **No Customers table.** Out of scope for this slice (see the scoping note). Contact details live on the claim.
- **Why the idempotency key does not use the history row ID.** SQLite assigns that ID only on save, so it does not exist when the outbox row is built. The claim number plus the new version is known up front and is unique per status change.

## Concurrency
Two adjusters open the same claim at version 2. The first saves, and the claim becomes version 3. The second still sends `expectedVersion: 2`.

1. The service compares `expectedVersion` with the loaded claim's Version. A mismatch returns 409 immediately.
2. If two requests pass that check at the same instant, EF Core's UPDATE contains `WHERE Id = @id AND Version = @loaded`. The slower one matches 0 rows, EF throws `DbUpdateConcurrencyException`, the whole transaction rolls back, and the service returns the same 409.
3. If SQLite itself is busy (its single-writer lock), that error is also mapped to 409. Nothing is saved, so a retry is safe.

The 409 response includes `latestClaim`, so the screen can show what changed without a second request.

## Contract ownership and change
The JSON shapes live in `DTOs\` and are never the entity classes, so a table change does not silently change the API. The Angular `models\claim.models.ts` mirrors them by hand. Adding a field is safe (old screens ignore it). Renaming or removing one needs the API and Angular changed together, which is acceptable for one team shipping both. If a second consumer appeared, the next step would be a versioned route (`/api/v2/...`) and generating the TypeScript types from the OpenAPI document instead of copying them by hand.
