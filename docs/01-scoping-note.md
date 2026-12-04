# Scoping Note: Claim Status Tracker

Author: Devanshee Solanki | Date: 2026-12-04 | Time box: 3–4 h target, 5 h hard cap

## What I will build
A thin vertical slice, working end to end:
- **Adjuster portal:** find a claim by number, see its status, history and notification delivery state, and change its status. Only valid next statuses are offered.
- **Server-side lifecycle rules (Appendix A):** invalid transitions are rejected by the API. Rejecting needs a reason, and moving to Awaiting Documents needs a "documents needed" note.
- **Audit trail:** who, what, when, from and to, for every change.
- **Concurrency safety:** an application-managed `Version` number, incremented on every successful update. A stale update gets HTTP 409, and the response includes the latest claim so the UI can show what changed.
- **Reliable notifications:** the status change, audit row and outbox rows are committed in one database transaction. A `BackgroundService` sends them to the vendor stub, retrying on 503, 429 (honouring Retry-After), network errors and timeouts. A stable idempotency key per notification prevents duplicates. Pending, Processing, Sent and Failed states are visible.
- **Replaceable vendor:** a local stub behind `IMessagingVendorClient`, with configurable failure rate and delays so tests are deterministic.
- **Customer tracker:** plain-language status, progress steps and timeline, with accessibility basics.
- **Docs and quality:** automated tests, OpenAPI contract, data model, ADRs, design review, README, AI journal.

## What I will deliberately not build
Authentication; creating or editing claims; reopening rejected claims; vendor delivery webhooks (stretch goal); real-time push (SignalR); a production message broker; running more than one API instance; a separate Customers table; a manual "retry failed notification" button; browser end-to-end tests.

## Assumptions
1. Adjuster identity arrives in the `X-Adjuster-Id` header. It is trusted, not verified, and any adjuster may change any claim.
2. A customer is notified when a claim *enters* a status marked "Yes" in Appendix A. Entering Under Assessment never notifies. The Lodged acknowledgement is not triggered by a transition because claims are seeded, not created.
3. Settled and Rejected are terminal. Reopening is out of scope.
4. "No valid contact" means no opted-in channel with a well-formed address. The status change still succeeds. A Failed notification is recorded with the reason `NoValidContact`, the vendor is never called, and the adjuster sees it.
5. The customer page is reached by claim number only (no login), so it exposes customer-safe data only: no adjuster names, no contact details, no internal notes.
6. **Customer page refreshes every 60 seconds.** Claims change over hours or days, and customers are also notified by email or SMS, so the page is a reference view, not a live feed. A 60-second poll costs at most one small request a minute per open tab, and the data is never more than a minute stale, which is far better than phoning the call centre. Polling pauses when the tab is hidden, and a Refresh button covers impatient users. Push was rejected as disproportionate. The full reasoning goes in an ADR.
7. One API instance on SQLite. All timestamps are UTC.
