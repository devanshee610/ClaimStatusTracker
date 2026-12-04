# Claim Status Tracker

A thin vertical slice for InsureTech Digital: an adjuster portal that moves claims through their lifecycle, reliable customer notifications through a transactional outbox, and a customer claim tracker.

## Structure

```
backend/
  ClaimStatusTracker.Api/     ASP.NET Core Web API (controllers, services, entities, DTOs, vendor stub)
  ClaimStatusTracker.Tests/   xUnit tests (real SQLite, fake and canned vendor clients)
frontend/
  claim-tracker-ui/           Angular: adjuster portal (/adjuster) and customer tracker (/track)
docs/
  01-scoping-note.md          What is in and out of scope, and the assumptions
  02-data-model.md            Tables, outbox, concurrency
  03-decisions.md             ADRs: polling, outbox, versioning, SQLite, server-side rules
  04-api-contract.md          Endpoints, status codes, lifecycle
  ai-working-journal.md       How AI was used, what I accepted, challenged and verified
```

## Run it

Needs .NET 10 SDK, Node.js and npm.

**1. API** (one `cmd` window, leave it open):

```
cd "C:\Users\DevansheeSolanki\OneDrive - IBM\Devanshee Resume\Chubb Project\ClaimStatusTracker\backend\ClaimStatusTracker.Api"
dotnet run --launch-profile http
```

Wait for `Now listening on: http://localhost:5080`. On first start the app creates `claims.db` and seeds three claims. Swagger: `http://localhost:5080/swagger`.

**2. Angular** (second `cmd` window):

```
cd "C:\Users\DevansheeSolanki\OneDrive - IBM\Devanshee Resume\Chubb Project\ClaimStatusTracker\frontend\claim-tracker-ui"
npm install
npm start
```

Open `http://localhost:4200`. Adjuster portal at `/adjuster`, customer tracker at `/track`.

Always use the `http` profile. The IIS Express profile uses a different port and breaks the vendor URL.

## Test it

Backend (112 tests):

```
cd "C:\Users\DevansheeSolanki\OneDrive - IBM\Devanshee Resume\Chubb Project\ClaimStatusTracker\backend"
dotnet test
```

Frontend (21 tests):

```
cd "C:\Users\DevansheeSolanki\OneDrive - IBM\Devanshee Resume\Chubb Project\ClaimStatusTracker\frontend\claim-tracker-ui"
npm test -- --watch=false
```

The backend build shows 38 warnings. They are known package vulnerability notices (NU1902/NU1903) for transitive packages such as `System.Security.Cryptography.Xml`. See Known gaps.

## Seed data

| Claim | Customer | Status | Contact | What a notifying change produces |
|---|---|---|---|---|
| CLM-1001 | Priya N. | Lodged | Email and SMS opted in | One email and one SMS |
| CLM-1002 | Marcus T. | Under Assessment | Email only | One email |
| CLM-1003 | Elena R. | Awaiting Documents | No valid contact | One `Failed` row with `NoValidContact`, and no vendor call. The seed data already contains one. |

Moving to Under Assessment never notifies, so CLM-1001 needs two steps (for example Under Assessment, then Approved) before its notifications appear.

Adjuster identity is sent in the `X-Adjuster-Id` header (for example `alice`). There is no login.

## Try the main flows

1. Adjuster: search `CLM-1002`, choose Approved, press Save. The history gains a row, and an email is queued and sent within a few seconds. Notifications show `Sent`.
2. Adjuster: open a claim at version 2 in two tabs, change it in one, then try the other. The second gets a 409 and the latest claim.
3. Vendor failure: `POST /vendor-stub/config` with a high `failureRate`, then change a claim. Notifications show retries, then `Sent` once the stub recovers.
4. Customer: open `/track`, enter `CLM-1002`. The page refreshes every 60 seconds and stops once the claim is closed.

## Key decisions

Full reasoning is in `docs/03-decisions.md`. In short:

- **Transactional outbox.** The status change, history and notification rows commit together. A background worker sends them, so the adjuster never waits for the vendor.
- **Application-managed `Version` for concurrency.** A stale save returns 409 with the latest claim.
- **Lifecycle rules only on the server.** Angular shows only the `allowedNextStatuses` it receives.
- **Customer page polls every 60 seconds.** Push was rejected as disproportionate for this slice.
- **SQLite.** Zero setup for a reviewer. Its single-writer limit is handled by mapping busy errors to 409.

## Logging and privacy

Every response carries an `X-Correlation-Id` header (reused if sent, otherwise generated). Logs record the claim number, the adjuster ID, the new status and the outcome. They never record the customer's name, email, phone or any free-text note.

## Known gaps

- **Vendor stub state is in memory.** A restart forgets idempotency keys and resets its settings to `appsettings.json`. The stub must not be deployed.
- **A 429 counts as a send attempt**, so rate limiting uses up a retry.
- **SQLite allows one writer.** Heavy concurrent writes return 409 rather than queueing. Production would use SQL Server or PostgreSQL.
- **Single API instance.** The worker assumes it is the only sender. Two instances could send duplicates, though the idempotency key limits the damage on the vendor side.
- **No authentication.** Anyone can change a status by sending a header, and anyone with a claim number can read the customer tracker.
- **No controller tests.** HTTP status codes are checked through the service and vendor tests, not by automated HTTP tests.
- **Customer polling is up to 60 seconds behind.** See ADR-1.
- **Package warnings (NU1902/NU1903).** Some transitive packages have published advisories. I have not assessed each one, so I am not claiming they are harmless. They should be reviewed and upgraded before production.
- **Local paths and OneDrive.** The project sits in a OneDrive-synced folder. Its `node_modules` and `.git` folders can hit file locks during sync.
- **Email check is a shape check**, not a deliverability check.

## Next steps

- Authentication and adjuster roles.
- Replace SQLite with SQL Server or PostgreSQL.
- Controller-level HTTP tests.
- Push updates to the customer page (SignalR) if real-time status becomes a requirement.
- Vendor delivery webhooks, to record `Delivered` and `Bounced` rather than only `Sent`.
- A real retry-failed-notification action for adjusters.
