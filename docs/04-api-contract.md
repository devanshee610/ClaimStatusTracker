# API Contract

The live, machine-readable contract is Swagger: run the API and open `http://localhost:5080/swagger`. The raw OpenAPI document is at `http://localhost:5080/swagger/v1/swagger.json`. This page is the human summary.

Base URL: `http://localhost:5080`. Errors use the standard `application/problem+json` shape (`title`, `detail`, `status`). Every response carries an `X-Correlation-Id` header. Send your own and it is reused, otherwise one is generated.

## Adjuster

### `GET /api/claims/{claimNumber}`
Returns the claim with current status, `version`, `allowedNextStatuses`, `history` and `notifications` (delivery state).

| Code | Meaning |
|---|---|
| 200 | Claim found. |
| 404 | No such claim. |

### `POST /api/claims/{claimNumber}/status`
Headers: `X-Adjuster-Id` (required), `Content-Type: application/json`.

```json
{ "newStatus": "Rejected", "expectedVersion": 2, "reason": "Policy lapsed" }
```

`reason` is required for `Rejected` (rejection reason) and `AwaitingDocuments` (documents needed). Up to 500 characters.

| Code | Meaning |
|---|---|
| 200 | Saved. Body is the updated claim. |
| 400 | Missing `X-Adjuster-Id`, missing `expectedVersion`, or unknown status name. |
| 404 | No such claim. |
| 409 | `expectedVersion` is stale, or SQLite was busy. Nothing saved. Body includes `latestClaim`. |
| 422 | Transition not allowed by the lifecycle, or a required `reason` is missing. |

## Customer

### `GET /api/track/{claimNumber}`
Customer-safe view: plain-language `title` and `description`, `progressLabels`, `currentProgressStep`, `isClosed`, `note`, and a `timeline`. It contains **no** email, phone, version, adjuster name or notification details.

| Code | Meaning |
|---|---|
| 200 | Found. |
| 404 | No such claim. |

## Vendor stub (local only, not part of the product API)

| Endpoint | Behaviour |
|---|---|
| `POST /vendor-stub/messages` | 202 with `{ "messageId": "..." }`. Honours the `Idempotency-Key` header: a repeat returns 202 with the same ID and `X-Duplicate: true`. Randomly returns 503. Returns 429 with `Retry-After` above the rate limit. Adds a 200 to 3000 ms delay. |
| `GET /vendor-stub/config` | Current failure rate, delays and rate limit. |
| `POST /vendor-stub/config` | Change them while running, to demonstrate 503 and 429 on demand. |

## Lifecycle (Appendix A)

| From | Allowed next |
|---|---|
| Lodged | Under Assessment, Rejected |
| Under Assessment | Awaiting Documents, Approved, Rejected |
| Awaiting Documents | Under Assessment |
| Approved | Repair in Progress, Settled |
| Repair in Progress | Settled |
| Settled, Rejected | none |

Customer is notified on entering: Awaiting Documents, Approved, Repair in Progress, Settled, Rejected. Entering Under Assessment does not notify.
