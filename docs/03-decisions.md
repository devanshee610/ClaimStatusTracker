# Architecture Decision Records

Each record: the decision, why, and what I rejected. Short on purpose.

---

## ADR-1: Customer page refreshes by polling every 60 seconds

**Status:** Accepted

**Context.** A claim changes over hours or days, and the customer is also told by email or SMS. The page is a reference view, not a live feed.

**Decision.** The Angular page calls `GET /api/track/{claimNumber}` every 60 seconds while the claim is open. Polling pauses when the browser tab is hidden and does one immediate refresh when the tab returns. It stops for closed claims (Settled, Rejected). A Refresh button covers impatient users.

**Rejected: SignalR / WebSockets (push).** It gives instant updates, but needs a persistent connection per open tab, hub code, reconnect handling and (with more than one API instance) a backplane. That is a lot of moving parts to save a customer at most 60 seconds on a status that changes a few times over days. Disproportionate for this slice.

**Rejected: refreshing every few seconds.** Faster, but multiplies request load for no real benefit to the customer.

**Consequences.** A change can take up to 60 seconds to appear. Load is at most one small request per minute per visible tab. **Revisit when** customers expect real-time results (for example a live payment status) or traffic makes polling costly. Then move to push, keeping the same endpoint for the first load.

---

## ADR-2: Transactional outbox plus a background worker for notifications

**Status:** Accepted

**Context.** The brief requires reliable notifications that do not block the adjuster, with a vendor that fails (503) and rate-limits (429).

**Decision.** The status change, its history row and the notification rows are saved in one database transaction. A `BackgroundService` polls for due rows every 2 seconds and sends them. The API request never waits for the vendor.

**Rejected: call the vendor inside the request.** A slow or failing vendor would slow or fail the adjuster's save, and a crash between "saved" and "sent" would lose the message.

**Rejected: send first, then save.** If the save then fails, the customer has been told about a change that did not happen.

**Rejected: an in-memory queue.** Messages vanish on restart. The database is already there and already transactional.

**Consequences.** Delivery is at-least-once, so the vendor must not send twice. That is what the idempotency key is for. A rare crash after the vendor accepts but before we record `Sent` leads to a resend, which the vendor ignores because the key is unchanged. **Revisit when** throughput outgrows polling a table (move to a real broker) or when running more than one API instance (claim rows with a lock so two workers cannot take the same row).

---

## ADR-3: Optimistic concurrency with an application-managed Version

**Status:** Accepted

**Decision.** `Claims.Version` is an integer our code increments, marked `[ConcurrencyCheck]`. The client sends the version it saw. A mismatch returns 409 with the latest claim.

**Rejected: pessimistic locking (lock the claim while someone edits).** Needs lock timeouts and cleanup when a browser tab is abandoned. Poor fit for a web form.

**Rejected: SQLite row version column.** SQLite has no automatic row-version type like SQL Server's `rowversion`, so the value has to be managed by the application anyway. An integer is also easier to read in history and in tests.

**Rejected: last write wins.** Silently overwrites someone else's decision, which the brief forbids.

---

## ADR-4: SQLite

**Status:** Accepted for this assessment.

**Decision.** SQLite: no install, one file, and the app creates and seeds it on start, so a reviewer runs one command.

**Limits, stated plainly.** One writer at a time, one API instance. Under heavy writes two requests can collide on the file lock, which the service maps to 409 so the adjuster retries. Production would use SQL Server or PostgreSQL. The code uses EF Core and LINQ only, with no SQLite-specific SQL, so the move is a provider change plus regenerated migrations.

---

## ADR-5: Lifecycle rules live only on the server

**Status:** Accepted

**Decision.** `ClaimLifecycle` is the one place that knows the allowed transitions. The API returns `allowedNextStatuses` and the screen builds its buttons from that list, so Angular holds no copy of the rules. Every status change is re-validated on the server, so a hand-built request cannot skip a step.

**Rejected: duplicating the rules in Angular.** Two copies drift apart. The server must validate anyway, so the second copy adds risk and no safety.
