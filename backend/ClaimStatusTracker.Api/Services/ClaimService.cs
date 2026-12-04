using ClaimStatusTracker.Api.Data;
using ClaimStatusTracker.Api.DTOs;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClaimStatusTracker.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClaimStatusTracker.Api.Services;

// Business logic for reading claims. Phase 7 adds the status change method here.
// Controllers call this class; this class calls the database through AppDbContext.
public class ClaimService
{
    private readonly AppDbContext _db;

    public ClaimService(AppDbContext db)
    {
        _db = db;
    }

    // Adjuster view: everything the adjuster screen needs in one call.
    // Returns null when the claim number does not exist.
    public async Task<AdjusterClaimResponse?> GetAdjusterViewAsync(string claimNumber, CancellationToken ct)
    {
        var claim = await LoadClaimAsync(claimNumber, ct);
        if (claim is null)
        {
            return null;
        }

        return new AdjusterClaimResponse
        {
            ClaimNumber = claim.ClaimNumber,
            CustomerName = claim.CustomerName,
            Email = claim.Email,
            Phone = claim.Phone,
            EmailOptIn = claim.EmailOptIn,
            SmsOptIn = claim.SmsOptIn,
            Status = claim.Status.ToString(),
            Version = claim.Version,
            // The rules decide which buttons the adjuster sees. The server checks them again in Phase 7.
            AllowedNextStatuses = ClaimLifecycle.AllowedNextFrom(claim.Status)
                .Select(s => s.ToString())
                .ToList(),
            UpdatedAt = claim.UpdatedAt,
            UpdatedBy = claim.UpdatedBy,
            History = claim.StatusHistory
                .OrderBy(h => h.ChangedAt)
                .ThenBy(h => h.Id)
                .Select(h => new HistoryItem
                {
                    FromStatus = h.FromStatus?.ToString(),
                    ToStatus = h.ToStatus.ToString(),
                    ChangedBy = h.ChangedBy,
                    ChangedAt = h.ChangedAt,
                    Reason = h.Reason,
                    ClaimVersion = h.ClaimVersion
                })
                .ToList(),
            Notifications = claim.Notifications
                .OrderBy(n => n.Id)
                .Select(n => new NotificationItem
                {
                    Id = n.Id,
                    Channel = n.Channel.ToString(),
                    TemplateName = n.TemplateName,
                    Status = n.Status.ToString(),
                    FailureReason = n.FailureReason?.ToString(),
                    LastError = n.LastError,
                    AttemptCount = n.AttemptCount,
                    CreatedAt = n.CreatedAt,
                    SentAt = n.SentAt
                })
                .ToList()
        };
    }

    // Customer view: friendly, customer-safe data only.
    // No adjuster names, no contact details, no notification internals.
    public async Task<CustomerTrackingResponse?> GetCustomerViewAsync(string claimNumber, CancellationToken ct)
    {
        var claim = await LoadClaimAsync(claimNumber, ct);
        if (claim is null)
        {
            return null;
        }

        var history = claim.StatusHistory
            .OrderBy(h => h.ChangedAt)
            .ThenBy(h => h.Id)
            .ToList();

        // Show the "what we need" or "why it was rejected" text only for the two statuses that need it.
        var currentNote = claim.Status is ClaimStatus.AwaitingDocuments or ClaimStatus.Rejected
            ? history.LastOrDefault()?.Reason
            : null;

        return new CustomerTrackingResponse
        {
            ClaimNumber = claim.ClaimNumber,
            CustomerName = claim.CustomerName,
            Status = claim.Status.ToString(),
            Title = CustomerStatusText.Title(claim.Status),
            Description = CustomerStatusText.Description(claim.Status),
            ProgressLabels = CustomerStatusText.ProgressLabels.ToList(),
            CurrentProgressStep = CustomerStatusText.ProgressStep(claim.Status),
            IsClosed = claim.Status is ClaimStatus.Settled or ClaimStatus.Rejected,
            Note = currentNote,
            LastUpdatedAt = claim.UpdatedAt,
            Timeline = history.Select(h => new TimelineItem
            {
                Title = CustomerStatusText.Title(h.ToStatus),
                ChangedAt = h.ChangedAt,
                Note = h.ToStatus is ClaimStatus.AwaitingDocuments or ClaimStatus.Rejected ? h.Reason : null
            }).ToList()
        };
    }

    // Changes a claim's status. ALL lifecycle validation lives here, on the server,
    // so it cannot be bypassed by calling the API directly (Swagger, curl, another client).
    // Checks run in this order: 400 bad status name, 404 not found, 409 stale version,
    // 422 lifecycle rules, 422 missing rejection reason.
    public async Task<StatusChangeResult> ChangeStatusAsync(
        string claimNumber,
        string newStatusText,
        int expectedVersion,
        string? reason,
        string adjusterId,
        CancellationToken ct)
    {
        // 1. Is the status name one we know? Match by name only, so "1" or "99" are rejected.
        var matchedName = Enum.GetNames<ClaimStatus>()
            .FirstOrDefault(n => string.Equals(n, newStatusText, StringComparison.OrdinalIgnoreCase));

        if (matchedName is null)
        {
            return new StatusChangeResult
            {
                Outcome = StatusChangeOutcome.BadRequest,
                Message = $"'{newStatusText}' is not a valid status. Valid values: {string.Join(", ", Enum.GetNames<ClaimStatus>())}."
            };
        }

        var newStatus = Enum.Parse<ClaimStatus>(matchedName);

        // 2. Load the claim WITH tracking (no AsNoTracking) because we are about to change it.
        //    EF Core remembers the original values and writes only what changed.
        var claim = await _db.Claims.FirstOrDefaultAsync(c => c.ClaimNumber == claimNumber, ct);

        if (claim is null)
        {
            return new StatusChangeResult
            {
                Outcome = StatusChangeOutcome.NotFound,
                Message = $"No claim with number '{claimNumber}' exists."
            };
        }

        // 3. Stale screen? If the version differs, someone else changed the claim after this
        //    adjuster loaded it. Return the latest data so the UI can refresh. (Phase 9 adds the
        //    safety net for two requests that pass this check at the same instant.)
        if (claim.Version != expectedVersion)
        {
            return new StatusChangeResult
            {
                Outcome = StatusChangeOutcome.VersionConflict,
                Message = $"This claim was changed by someone else. You had version {expectedVersion}; the latest is version {claim.Version}.",
                Claim = await GetAdjusterViewAsync(claimNumber, ct)
            };
        }

        // 4. Lifecycle rule from Appendix A.
        if (!ClaimLifecycle.CanTransition(claim.Status, newStatus))
        {
            var allowed = ClaimLifecycle.AllowedNextFrom(claim.Status);
            var allowedText = allowed.Count == 0
                ? "none (this claim is closed)"
                : string.Join(", ", allowed);

            return new StatusChangeResult
            {
                Outcome = StatusChangeOutcome.InvalidTransition,
                Message = $"A claim in status {claim.Status} cannot move to {newStatus}. Allowed next statuses: {allowedText}."
            };
        }

        // 5. A rejection must be explained to the customer.
        if (newStatus == ClaimStatus.Rejected && string.IsNullOrWhiteSpace(reason))
        {
            return new StatusChangeResult
            {
                Outcome = StatusChangeOutcome.ReasonRequired,
                Message = "A reason is required when rejecting a claim."
            };
        }

        // 5b. Asking the customer for documents must say which ones, otherwise the notification is useless.
        if (newStatus == ClaimStatus.AwaitingDocuments && string.IsNullOrWhiteSpace(reason))
        {
            return new StatusChangeResult
            {
                Outcome = StatusChangeOutcome.ReasonRequired,
                Message = "A note listing the documents needed is required when moving a claim to Awaiting Documents."
            };
        }

        // 6. Apply the change. Version goes up by one on every successful update.
        var previousStatus = claim.Status;
        var now = DateTime.UtcNow;

        claim.Status = newStatus;
        claim.Version += 1;
        claim.UpdatedAt = now;
        claim.UpdatedBy = adjusterId;

        // 7. Audit history: who changed what, from which status to which, and when.
        //    Adding it to the SAME DbContext means the next SaveChanges writes the claim UPDATE
        //    and this INSERT inside ONE database transaction. Either both are saved or neither is,
        //    so a claim can never change without its history entry.
        //    Phase 10 adds the notification outbox rows here as well.
        var history = new ClaimStatusHistory
        {
            ClaimId = claim.Id,
            FromStatus = previousStatus,
            ToStatus = newStatus,
            ChangedBy = adjusterId,
            ChangedAt = now,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            ClaimVersion = claim.Version
        };
        _db.StatusHistories.Add(history);

        // Outbox: only the Appendix A "notify" statuses create messages.
        // The rows are saved in this same SaveChanges, so they exist only if the claim change does.
        if (ClaimLifecycle.ShouldNotify(newStatus))
        {
            AddOutboxRows(claim, history, newStatus, now);
        }

        try
        {
            // The UPDATE is: ... WHERE Id = @id AND Version = @loadedVersion.
            // If another request changed the row after we loaded it, zero rows match
            // and EF Core throws DbUpdateConcurrencyException. The transaction is rolled back,
            // so neither the claim change nor the history row is saved.
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Two requests passed the step 3 check at the same moment. The second one lands here.
            // Return the latest claim so the adjuster can see what the other person changed.
            return new StatusChangeResult
            {
                Outcome = StatusChangeOutcome.VersionConflict,
                Message = "This claim was changed by someone else while you were saving. Review the latest version and try again.",
                Claim = await GetAdjusterViewAsync(claimNumber, ct)
            };
        }

        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 5 or 6 })
        {
            // SQLite allows ONE writer at a time. Error 5 (SQLITE_BUSY) or 6 (SQLITE_LOCKED) means another
            // write (for example the notification worker) held the lock longer than the wait limit.
            // Nothing was saved. This is a clash between two writers, so it gets the same 409 response
            // as a version conflict: the screen shows the latest claim and the adjuster tries again.
            // (DbUpdateConcurrencyException is a subclass of DbUpdateException, so it is caught above first.)
            return new StatusChangeResult
            {
                Outcome = StatusChangeOutcome.VersionConflict,
                Message = "The database was busy with another update, so nothing was saved. Review the latest claim and try again.",
                Claim = await GetAdjusterViewAsync(claimNumber, ct)
            };
        }

        return new StatusChangeResult
        {
            Outcome = StatusChangeOutcome.Success,
            Claim = await GetAdjusterViewAsync(claimNumber, ct)
        };
    }

    // Creates the outbox rows for one status change: one per valid channel, or one Failed row
    // when the customer has no valid contact (the CLM-1003 case). The vendor is not called here.
    private static void AddOutboxRows(Claim claim, ClaimStatusHistory history, ClaimStatus newStatus, DateTime now)
    {
        var templateName = CustomerStatusText.TemplateName(newStatus);
        var payload = JsonSerializer.Serialize(new
        {
            claimNumber = claim.ClaimNumber,
            customerName = claim.CustomerName,
            status = newStatus.ToString(),
            title = CustomerStatusText.Title(newStatus),
            note = history.Reason
        });

        var sendEmail = claim.EmailOptIn && IsValidEmail(claim.Email);
        var sendSms = claim.SmsOptIn && !string.IsNullOrWhiteSpace(claim.Phone);

        if (sendEmail)
        {
            history.Notifications.Add(NewOutboxRow(claim, NotificationChannel.Email, claim.Email, templateName, payload, now));
        }

        if (sendSms)
        {
            history.Notifications.Add(NewOutboxRow(claim, NotificationChannel.Sms, claim.Phone, templateName, payload, now));
        }

        if (!sendEmail && !sendSms)
        {
            // Nothing can be sent. Record it as Failed right away so support can see it,
            // and never call the vendor for it.
            history.Notifications.Add(new Notification
            {
                ClaimId = claim.Id,
                Channel = NotificationChannel.None,
                Recipient = null,
                TemplateName = templateName,
                PayloadJson = payload,
                IdempotencyKey = $"{claim.ClaimNumber}-v{claim.Version}-None",
                Status = NotificationStatus.Failed,
                FailureReason = NotificationFailureReason.NoValidContact,
                AttemptCount = 0,
                NextAttemptAt = now,
                LastError = "No valid email or phone number for this customer.",
                CreatedAt = now
            });
        }
    }

    private static Notification NewOutboxRow(
        Claim claim, NotificationChannel channel, string? recipient, string templateName, string payload, DateTime now) => new()
    {
        ClaimId = claim.Id,
        Channel = channel,
        Recipient = recipient,
        TemplateName = templateName,
        PayloadJson = payload,
        // Built from the claim number and the NEW version, so one status change makes at most one key per channel.
        // The unique index on this column stops a duplicate row from ever being saved.
        IdempotencyKey = $"{claim.ClaimNumber}-v{claim.Version}-{channel}",
        Status = NotificationStatus.Pending,
        AttemptCount = 0,
        NextAttemptAt = now,
        CreatedAt = now
    };

    // Simple shape check. Catches values like "elena.r@ malformed" from the seed data.
    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");

    private static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && EmailPattern.IsMatch(email);

    // Loads one claim with its history and notifications.
    // AsNoTracking: read-only, so EF Core does not keep the objects in its change tracker.
    // Include: tells EF Core to also load the related rows in the same query (a JOIN).
    private Task<Claim?> LoadClaimAsync(string claimNumber, CancellationToken ct) =>
        _db.Claims
            .AsNoTracking()
            .Include(c => c.StatusHistory)
            .Include(c => c.Notifications)
            .FirstOrDefaultAsync(c => c.ClaimNumber == claimNumber, ct);
}
