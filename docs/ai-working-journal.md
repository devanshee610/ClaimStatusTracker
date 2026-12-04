# AI Working Journal

Running log of significant AI interactions. Updated after every phase.
AI tool: Claude (desktop app, mentoring mode). Time cap: 5 h; target 3–4 h.

**How to read an entry:** Asked = my request. Produced = what AI gave back.
Accepted / Challenged / Overrode = my decisions, with reasoning. Verified = how I checked it.

## Entry template (copy for each new entry)
### Entry N: <title> (Phase X, <date>)
- **Asked:**
- **AI produced:**
- **Accepted:**
- **Challenged:**
- **Overrode (and why):**
- **Verified by:**
- **Impact on pace/quality:**

---

### Entry 1: Reading the brief against my project instructions (Phase 0, 2026-12-04)
- **Asked:** Review the full assessment and my instructions before any code. Explain the architecture, folders, phases, tables, and the main risks.
- **AI produced:** An architecture plan, and a list of things in the brief that my instructions omitted: the mandatory journal, Appendix A's "notify only on some transitions", header-based adjuster identity, and frontend tests.
- **Accepted:** The sync/async boundary (status change is synchronous, notification is asynchronous), the outbox idea, the folder layout.
- **Challenged:** (fill in) Whether to keep the vendor stub inside the API project.
- **Overrode:** (fill in)
- **Verified by:** Opened the brief .docx myself. Found that **Appendix C is missing from the file**, so I must request it from CECI.
- **Impact:** Caught scope gaps before writing code.

### Entry 2: Architecture plan v1, then v2 (Phase 0, 2026-12-04)
- **Asked:** Revise the plan with ten specific changes (single transaction, app-managed Version, stable idempotency key, BackgroundService, 503/429/timeouts, CLM-1003, configurable stub, how the worker reaches the stub, exact Appendix A notification rules, correct phase numbering).
- **AI produced:** Revised plan v2.
- **AI errors found while revising:**
  1. v1 proposed the idempotency key `{HistoryId}-{Channel}`, but SQLite assigns the history `Id` only on save, so the key cannot exist when the outbox row is built. v2 uses `{ClaimNumber}-v{NewVersion}-{Channel}`.
  2. v1 would never show CLM-1003's failure in a demo, because its only next status (Under Assessment) does not notify. v2 seeds its history and the failed notification.
  3. v1's phase numbering was inconsistent with the deliverables list.
- **Accepted:** v2. **Overrode:** (fill in anything you changed yourself)
- **Verified by:** Walked each of the 9 transitions against Appendix A: 7 notify, 2 do not.
- **Impact:** Three design defects found on paper, not mid-build.

### Entry 3: Phase 1 scoping note and repo setup (Phase 1, 2026-12-04)
- **Asked:** Draft the scoping note, journal template and Git commands before creating files. Then do the first step.
- **AI produced:** A draft scoping note, the journal template, and the Git plan (scoping note as the first commit, then .gitignore, README stub and journal as a second).
- **Accepted:** Scoping note first, as the brief requires. Lightweight commit message convention (`docs:`, `chore:`, `feat:`, `test:`, `fix:`).
- **Challenged:** The plan put the repository inside OneDrive. I raised the risk of sync conflicts with `.git` and `node_modules`. (Decision: fill in.)
- **Overrode:** (fill in: edited scoping note wording, your choice of repository location)
- **Verified by:** Ran `git log` and `git ls-files` after the first commit. Found a stale `.git/index.lock` left by the OneDrive-synced folder, which I removed after granting file-delete permission. Checked that the lock was empty and that no Git process was running before removing it.
- **Impact on pace/quality:** The lock issue cost about 5 minutes. It's a real, documented risk of storing Git repositories in synced folders.

---

### Entry 4: Project setup, package conflicts and config (Phases 2–3, 2026-12-04)
- **Asked:** Create the solution and projects with commands I could run myself, then add Swagger-only API documentation and the configuration files.
- **AI produced:** cmd commands for solution, projects and packages; then `Program.cs`, `AppDbContext`, `appsettings.json`, `appsettings.Development.json` and `launchSettings.json`.
- **Accepted:** Swagger only (Swashbuckle), one fixed port (5080), CORS limited to the Angular dev origin, and the vendor URL held in configuration.
- **Challenged:** (fill in) Mixing the built-in .NET OpenAPI package with Swashbuckle.
- **Overrode:** I chose Swagger only over the .NET 10 built-in OpenAPI support, because the brief and my instructions name Swagger.
- **AI errors I caught (or that you caught):**
  1. The AI gave a Swashbuckle 11.x command that conflicted with the .NET 10 template's Microsoft.OpenApi version (NU1107). Fix: Swashbuckle 10.0.0.
  2. The AI's `mkdir` step ran from the wrong folder, so five empty folders were created at the repository root. Caught from the screenshot and removed.
  3. The AI said the EF Core packages were added, but the project file showed they were not. The earlier restore failure had stopped that step, and the AI did not re-check the `.csproj` before saying the step was done. Fix: added the references directly and verified the file.
  4. Visual Studio regenerated `launchSettings.json` and set F5 to IIS Express on port 44308, which conflicts with the 5080 vendor URL. Open item: always start with the http profile.
- **Verified by:** Error List counts after each step; Swagger page loaded at `https://localhost:44308/swagger` showing the API title and OpenAPI 3.0.
- **Impact on pace/quality:** About 40 minutes lost to package and folder mistakes. Checking the project file after each step would have avoided most of it.

### Entry 5: Entities, DbContext and seed data (Phases 4–5, 2026-12-04)
- **Asked:** Build the three entities and DbContext from the agreed design, then the seed data and first migration.
- **AI produced:** `Claim`, `ClaimStatusHistory`, `Notification`, enums, `AppDbContext` rules (unique indexes, restricted deletes, enums as text), then `SeedData` and a startup `Migrate()` call.
- **Accepted:** App-managed `[ConcurrencyCheck]` Version, restricted deletes so the audit trail cannot be removed, enums stored as text.
- **Challenged:** (fill in)
- **Overrode:** (fill in)
- **AI slip to note:** After Phase 4 the AI's message described the seed data in the future tense, and I read it as already done. It was not in the project yet. I asked where the data was and the AI confirmed none existed.
- **Verified by:** Phase 4 built with 0 errors in Visual Studio. Phase 5: the app created `claims.db` and applied `InitialCreate`. I checked the SQLite file directly: 3 claims, 6 history rows, 1 Failed notification (NoValidContact), and the migration history table holds one entry.
- **Impact on pace/quality:** (fill in)

### Entry 6: Claim retrieval APIs (Phase 6, 2026-12-04)
- **Asked:** Build the two read endpoints: the adjuster view and the customer tracking view.
- **AI produced:** `ClaimLifecycle` (Appendix A rules, no database), `CustomerStatusText`, `ClaimService`, two DTO files, `ClaimsController` (`GET api/claims/{n}`) and `TrackingController` (`GET api/track/{n}`), plus the `AddScoped<ClaimService>()` registration in `Program.cs`.
- **Accepted:** Separate DTOs for adjuster and customer, so the customer response never contains contact details or notification internals. Lifecycle rules in one static class that can be unit tested.
- **Challenged:** (fill in)
- **Overrode:** (fill in)
- **AI slip to note:** The service registration was missing from `Program.cs` when the controllers were first written. I caught it by re-reading `Program.cs` before the first run.
- **Verified by:** `GET /api/claims/CLM-9999` returned 404 as `application/problem+json` (screenshot). (fill in: results for CLM-1001, CLM-1002, CLM-1003 and /api/track/CLM-1003)
- **Impact on pace/quality:** (fill in)

### Entry 7: Status change API with validation (Phase 7, 2026-12-04)
- **Asked:** Build `POST /api/claims/{n}/status` with server-side validation and the 400/404/409/422 responses.
- **AI produced:** `UpdateStatusRequest` (DTO with `[Required]` on `expectedVersion`), `StatusChangeResult` and `StatusChangeOutcome` (outcomes separate from HTTP codes), `ClaimService.ChangeStatusAsync` (all checks, then `Version` + 1 in one `SaveChanges`), and a controller that maps each outcome to a status code. The 409 response carries `latestClaim`.
- **Accepted:** All lifecycle validation on the server. The service returns outcomes and the controller maps them to HTTP codes, so the service stays free of HTTP details.
- **Challenged:** (fill in)
- **Overrode:** (fill in)
- **Known limit, recorded not fixed:** The version check is a read-then-write, so two requests arriving at the same instant can both pass it. Phase 9 closes this with a conditional update.
- **Verified by:** Success path: `UnderAssessment` with `expectedVersion` 1 returned 200, `version` 2, `updatedBy` "alice", and the allowed next statuses recalculated (screenshot). I then ran the five error cases against CLM-1001 (now at version 2) in Swagger, and all matched the expected responses: stale `expectedVersion` 1 gave 409 with `latestClaim`, `Settled` gave 422 with the allowed statuses, `Rejected` without a reason gave 422, `Banana` gave 400, and a missing `X-Adjuster-Id` header gave 400.
- **Also hit:** The `http` launch profile did not open a browser. I added `launchBrowser` and `launchUrl: swagger` to it. IIS Express also failed to start for me once; I switched to the `http` profile (port 5080) instead of debugging it. (fill in the actual IIS Express error if you want it on record)
- **Impact on pace/quality:** (fill in)

### Entry 8: Audit history and concurrency safety net (Phases 8–9, 2026-12-04)
- **Asked:** Write a history row for every status change in the same transaction as the claim update, then catch concurrent writes and return 409.
- **AI produced:** A `ClaimStatusHistory` row added to the same `DbContext` before `SaveChangesAsync`, and a `try/catch` for `DbUpdateConcurrencyException` that returns the same 409 outcome with the latest claim.
- **Accepted:** One `SaveChanges` for claim and history, so they commit or roll back together. The rejection reason is stored in history, not dropped.
- **Challenged:** (fill in)
- **Overrode:** (fill in)
- **Known limit:** SQLite allows one writer at a time. Two truly simultaneous writes can hit the database lock and return a 500 instead of a 409. Recorded as a known gap for Phase 17.
- **Verified by:** Build with 0 errors (fill in count if different). Rejected CLM-1002 with a reason: 200, version 3, history entry with the reason, and `GET /api/track` showed "Claim not approved" with `isClosed` true. A further change on the closed claim returned 422. A normal change on CLM-1003 returned 200 and version 4. I did not reproduce the race through Swagger, because each call finishes before the next starts. The race path is covered by a planned unit test in Phase 14.
- **Impact on pace/quality:** (fill in)

### Entry 9: Notification outbox and background worker (Phase 10, 2026-12-04)
- **Asked:** Add a database-backed outbox written in the same transaction as the status change, and a `BackgroundService` that sends the rows without blocking the adjuster's request.
- **AI produced:** `IMessagingVendorClient` (interface and result types), `HttpMessagingVendorClient` (503/429/5xx and timeouts retryable, other 4xx permanent), `NotificationSender` (Pending to Processing to Sent/Failed, exponential backoff, 5 attempts, recovery of stuck rows), `NotificationWorker` (2-second loop, new scope per cycle), and outbox creation inside `ClaimService.ChangeStatusAsync`. The idempotency key is `{claim}-v{newVersion}-{channel}`.
- **Accepted:** The vendor behind an interface. Writing "Processing" before calling the vendor. A `Failed` row with `NoValidContact` written at request time, with no vendor call.
- **Challenged:** (fill in)
- **Overrode:** (fill in)
- **Known limits:** The vendor stub does not exist yet, so nothing can reach `Sent` until Phase 11. A 429 currently counts as an attempt. The email check is a simple shape check, not full validation.
- **Verified by:** CLM-1002 to Approved (email only): 200, then a notification row with `Failed`, `VendorRejected`, `attemptCount` 1 and `lastError` "Vendor returned HTTP 404". This shows the worker picked the row up and called the vendor URL. CLM-1003 to Approved (malformed email, no phone): 200, and the claim's notifications list shows a new row with `Failed`, `NoValidContact` and `attemptCount` 0, so no vendor call. CLM-1003's move to UnderAssessment created no notification. History for both claims has the expected entries. (fill in: Error List count at build)
- **Slip to note:** I re-sent `expectedVersion` 4 on CLM-1003 after it had already been approved, and got a 409 that said the latest version was 5. That was the concurrency check working, not a bug.
- **Impact on pace/quality:** (fill in)

### Entry 10: Local vendor stub with runtime controls (Phase 11, 2026-12-04)
- **Asked:** A fake vendor the worker can call over real HTTP, with 503, 429, delays and idempotency, plus a way to change its behaviour while the app runs.
- **AI produced:** `VendorStubSettings` (values from `appsettings.json`), `VendorStubState` (singleton holding accepted idempotency keys and recent call times, behind a lock), `VendorStubController` (`POST /vendor-stub/messages` in the order duplicate, rate limit, delay, outage, accept; plus `GET` and `POST /vendor-stub/config`).
- **Accepted:** Runtime config endpoint, so the 503 and 429 paths can be demonstrated on demand. The stub lives in its own folder so it stays visibly separate from production code.
- **Challenged:** (fill in)
- **Overrode:** (fill in)
- **Known limits:** Stub state is in memory, so a restart forgets idempotency keys and resets the config to `appsettings.json`. A 429 counts as a send attempt. The stub is local-only and must not be deployed.
- **Verified by:** I ran the four test scenarios (successful sends, 503 retries, 429 rate limiting, idempotency) and reported all four as working. (fill in: the `notifications` output from CLM-1001 showing both rows `Sent`, and the two matching `messageId` values from the idempotency test, if you want them on record.)
- **Impact on pace/quality:** (fill in)

### Entry 11: Angular adjuster portal (Phase 12, 2026-12-04)
- **Asked:** A screen where an adjuster searches a claim, sees its details, changes status only to valid next statuses, and sees notification delivery and history.
- **AI produced:** `ClaimService` (HttpClient wrapper, sends `X-Adjuster-Id`), TypeScript models that mirror the API DTOs, `AdjusterPortal` component (signals for state, `selectStatus` then `confirm` so nothing saves on a single click), `app.routes.ts` and a shell with `<router-outlet>`, and `utc-date.ts` to fix the missing "Z" on API timestamps.
- **Accepted:** Buttons are built from the server's `allowedNextStatuses`, so the screen holds no copy of the lifecycle rules. A 409 shows the latest claim returned by the server and asks the adjuster to decide again.
- **Challenged:** (fill in)
- **Overrode:** (fill in)
- **Known limits:** Adjuster ID is typed in, with no login. The conflict check uses the version the screen loaded, so a second tab can show stale data until Refresh. Notifications only update on Refresh. The API URL is hard-coded in `environment.ts`.
- **Verified by:** I tested the search, valid-status buttons, Rejected requiring a reason, the Approved change on CLM-1002 (now version 3), and the conflict case across two tabs. All passed. (fill in: whether the Angular build printed any warnings.)
- **Impact on pace/quality:** (fill in)

### Entry 12: Angular customer tracker (Phase 13, 2026-12-04)
- **Asked:** A read-only page where a customer enters a claim number and sees plain-language status, progress, and a timeline, refreshed every 60 seconds.
- **AI produced:** `TrackingService` (calls `GET /api/track/{claimNumber}`), `CustomerTracker` component (search, 60-second polling via `setInterval`, pauses when the tab is hidden, stops for closed claims, cleans up on destroy), `CustomerTracking` model that mirrors the smaller C# DTO, and a `/track` route with a nav link.
- **Accepted:** All wording comes from the server (`CustomerStatusText`), so the page only displays it. The response leaves out email, phone and version. Progress steps carry text labels and hidden screen-reader text, not just colour.
- **Challenged:** (fill in)
- **Overrode:** (fill in)
- **Known limits:** No login, so anyone with a claim number can read its status. Polling means a change can take up to 60 seconds to appear unless the customer presses Refresh. A failed background refresh keeps the last good data on screen. `app.spec.ts` is still the generated placeholder.
- **Verified by:** I ran the customer-tracker test plan (valid search, lowercase input, unknown claim, adjuster-to-customer status cross-check, closed claim, and tab-hidden polling pause). The user reported all tests working.
- **Impact on pace/quality:** (fill in)

### Entry 13: Automated tests (Phase 14, 2026-12-04)
- **Asked:** xUnit tests for the lifecycle rules, status-change validation, concurrency, outbox creation and notification retry logic, plus replacing the generated Angular tests.
- **AI produced:** `TestHelpers.cs` (`TestDatabase` on in-memory SQLite, `FakeVendorClient`), `ClaimLifecycleTests` (all 49 status pairs against Appendix A), `ClaimServiceTests`, `ConcurrencyTests`, `OutboxTests`, `NotificationSenderTests`. Angular: `app.spec.ts` replaced, plus `utc-date.spec.ts` and `adjuster-portal.spec.ts`.
- **Accepted:** Real SQLite instead of EF Core's InMemory provider, because InMemory ignores unique indexes and concurrency tokens, which are exactly what these tests must prove. Two DbContexts on one connection stand in for two adjusters.
- **Challenged:** (fill in: the first draft had a meaningless assertion in `ConcurrencyTests` and a leftover call in `OutboxTests`. I caught both on re-read and removed them.)
- **Overrode:** (fill in)
- **Known limits:** No controller tests (HTTP status codes are not automated). `HttpMessagingVendorClient` (503, 429, timeout mapping) is not tested. The customer tracker component has no test. Backoff timing is checked by comparison, not exact values.
- **Verified by:** `dotnet test` in the backend: 99 total, 99 passed, 0 failed. The build reported 38 warnings, which are the known NU1902/NU1903 package vulnerability warnings from the Known gaps list. Frontend `ng test --watch=false`: 3 test files, 12 of 12 tests passed (utc-date, app, adjuster-portal).
- **Impact on pace/quality:** (fill in)

### Entry 14: Closing brief gaps found by re-reading the brief (Phase 14, 2026-12-04)
- **Asked:** Is the controller and vendor-client testing required by the Chubb brief? Then, after I listed three gaps, "yes" to fixing them.
- **AI produced:** The stub now returns 202 Accepted (Appendix B says 202). The vendor client reads Retry-After on 429 and 503, and the sender waits for that time, capped at 5 minutes. The Awaiting Documents note is required in both the API (422) and the portal. New tests: `HttpMessagingVendorClientTests` (202, idempotency header, 503, 429 with Retry-After, 400, 500, timeout, network failure), two sender tests (Retry-After wait and cap), two service tests (documents note), and one portal test.
- **Accepted:** Using the brief's exact wording as the standard, not my own scoping note. Capping Retry-After, because an unbounded vendor hint could stall a notification for hours.
- **Challenged:** My first answer said controller tests were required. I was wrong: the brief names vendor 503, 429 and duplicate-delivery tests under Exceptional, not controller tests. I skipped controller tests.
- **Overrode:** (fill in: whether you chose to enforce the note or change the scoping note)
- **AI slips caught:** The sender ignored Retry-After even though the scoping note said it honoured it. The stub returned 200 where the brief specifies 202. Both were in the code but not in the tests, so the tests passed while the brief was not met.
- **Verified by:** `dotnet test`: 112 total, 112 passed, 0 failed, 38 warnings (unchanged NU190x). `ng test --watch=false`: 3 files, 13 of 13 passed. Both suites ran on my machine, not the sandbox.
- **Impact on pace/quality:** About 25 minutes. Re-reading the brief found three real gaps that the earlier tests missed. Passing tests do not prove the code meets the brief.

### Entry 15: Logging, customer tracker tests, SQLite lock, docs (Phases 14–17, 2026-12-04)
- **Asked:** "Let's fix all this one by one": correlation IDs with no PII in logs, tests for the customer tracker, the SQLite lock case, then the documentation.
- **AI produced:** Correlation-ID middleware (reuse the caller's `X-Correlation-Id` or generate one, echo it, expose it through CORS) and one PII-free log line per status change. `customer-tracker.spec.ts` (8 tests). A catch for SQLite busy/locked errors that returns the same 409 as a version conflict. `02-data-model.md`, `03-decisions.md` (five ADRs), `04-api-contract.md` and the full README.
- **Accepted:** 409 rather than 503 for the SQLite lock, because the screen already handles 409 and nothing is saved. Logging only claim number, adjuster ID, new status and outcome.
- **Challenged:** The AI first said the Development EF Core command logging would leak personal data. That was wrong: EF Core shows parameters as `'?'` unless sensitive-data logging is switched on, and it is not.
- **Overrode:** (fill in)
- **AI slips caught:** The first customer-tracker spec used Jasmine's `jasmine.clock()`, but this project runs Vitest, so it was rewritten with `vi` fake timers. The first run then failed 8 tests because timers from earlier tests kept firing. Fix: destroy the component after each test. Also, the `UpdateStatusRequest` comment still said the Awaiting Documents note was optional, and the README draft said `npm test`, which stays in watch mode.
- **Verified by:** `dotnet test`: 112 of 112 passed after the lock change. `ng test`: 21 of 21 passed (4 files). Correlation ID: Swagger showed a generated `x-correlation-id`, and `curl` showed my own `demo-12345`, `demo-67890` and `demo-11111` echoed back. CLM-1001 went Lodged to Settled with both notifications `Sent`. **Not verified:** the console log line itself. I could not find it in the Visual Studio Output window, so the "no PII in the log line" claim rests on reading the code, not on seeing the output. The lock-to-409 path has no automated test, because forcing a real SQLite lock in a test is fragile.
- **Impact on pace/quality:** (fill in)

## Time and pace tracker
| Phase | Planned | Actual | Notes |
|---|---|---|---|
| 1 Repo and scoping | 15 min | (you fill in) | |
| 2 Solution and packages | 20 min | (you fill in) | NU1107 conflict, folder mix-up, missing EF packages |
| 3 Config and Swagger | 20 min | (you fill in) | IIS Express vs port 5080 |
| 4 Entities and DbContext | 30 min | (you fill in) | |

---

## Reflection (complete at the end)
- Where did AI save the most time?
- Where was AI wrong, and how did I catch it?
- What did I override, and was I right?
- What would I do differently next time?
