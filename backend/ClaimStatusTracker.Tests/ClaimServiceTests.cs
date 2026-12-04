using ClaimStatusTracker.Api.Models;
using ClaimStatusTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ClaimStatusTracker.Tests;

// Status-change rules, audit history and the customer view, run against a real (in-memory) SQLite database.
// Seed data: CLM-1001 Lodged v1, CLM-1002 UnderAssessment v2, CLM-1003 AwaitingDocuments v3.
public class ClaimServiceTests
{
    private static Task<StatusChangeResult> Change(
        ClaimService service, string claimNumber, string status, int expectedVersion, string? reason = null) =>
        service.ChangeStatusAsync(claimNumber, status, expectedVersion, reason, "alice", CancellationToken.None);

    [Fact]
    public async Task Valid_change_succeeds_bumps_version_and_records_who()
    {
        using var db = new TestDatabase();
        var service = db.CreateClaimService();

        var result = await Change(service, "CLM-1001", "UnderAssessment", expectedVersion: 1);

        Assert.Equal(StatusChangeOutcome.Success, result.Outcome);
        Assert.Equal("UnderAssessment", result.Claim!.Status);
        Assert.Equal(2, result.Claim.Version);
        Assert.Equal("alice", result.Claim.UpdatedBy);
    }

    [Fact]
    public async Task Valid_change_writes_an_audit_history_row()
    {
        using var db = new TestDatabase();
        var service = db.CreateClaimService();

        var result = await Change(service, "CLM-1001", "UnderAssessment", 1);

        var last = result.Claim!.History.Last();
        Assert.Equal("Lodged", last.FromStatus);
        Assert.Equal("UnderAssessment", last.ToStatus);
        Assert.Equal("alice", last.ChangedBy);
        Assert.Equal(2, last.ClaimVersion);
        Assert.True(last.ChangedAt > DateTime.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task Status_name_is_matched_ignoring_case()
    {
        using var db = new TestDatabase();

        var result = await Change(db.CreateClaimService(), "CLM-1001", "underassessment", 1);

        Assert.Equal(StatusChangeOutcome.Success, result.Outcome);
    }

    [Fact]
    public async Task Forbidden_transition_is_refused_and_nothing_is_saved()
    {
        using var db = new TestDatabase();

        // Lodged -> Approved is not allowed (it must go through Under Assessment).
        var result = await Change(db.CreateClaimService(), "CLM-1001", "Approved", 1);

        Assert.Equal(StatusChangeOutcome.InvalidTransition, result.Outcome);

        await using var check = db.CreateContext();
        var claim = await check.Claims.AsNoTracking().SingleAsync(c => c.ClaimNumber == "CLM-1001");
        Assert.Equal(1, claim.Version);
        Assert.Equal(ClaimStatus.Lodged, claim.Status);
    }

    [Fact]
    public async Task Closed_claim_cannot_be_changed()
    {
        using var db = new TestDatabase();
        var service = db.CreateClaimService();
        await Change(service, "CLM-1001", "Rejected", 1, "Not covered");

        var result = await Change(service, "CLM-1001", "UnderAssessment", 2);

        Assert.Equal(StatusChangeOutcome.InvalidTransition, result.Outcome);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Rejection_without_a_reason_is_refused(string? reason)
    {
        using var db = new TestDatabase();

        var result = await Change(db.CreateClaimService(), "CLM-1001", "Rejected", 1, reason);

        Assert.Equal(StatusChangeOutcome.ReasonRequired, result.Outcome);

        // Nothing must have been written: no history row, no outbox row.
        await using var check = db.CreateContext();
        Assert.Equal(1, (await check.Claims.AsNoTracking().SingleAsync(c => c.ClaimNumber == "CLM-1001")).Version);
    }

    [Fact]
    public async Task Rejection_with_a_reason_succeeds_and_keeps_the_reason()
    {
        using var db = new TestDatabase();

        var result = await Change(db.CreateClaimService(), "CLM-1001", "Rejected", 1, "  Policy lapsed  ");

        Assert.Equal(StatusChangeOutcome.Success, result.Outcome);
        Assert.Equal("Policy lapsed", result.Claim!.History.Last().Reason); // trimmed
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Awaiting_Documents_without_a_documents_note_is_refused(string? note)
    {
        using var db = new TestDatabase();

        // CLM-1002 is Under Assessment, so Awaiting Documents is a valid move; only the note is missing.
        var result = await Change(db.CreateClaimService(), "CLM-1002", "AwaitingDocuments", 2, note);

        Assert.Equal(StatusChangeOutcome.ReasonRequired, result.Outcome);
        Assert.Contains("documents needed", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Awaiting_Documents_with_a_note_succeeds_and_the_note_reaches_the_customer()
    {
        using var db = new TestDatabase();

        var result = await Change(db.CreateClaimService(), "CLM-1002", "AwaitingDocuments", 2,
            "Please send the repair estimate and photos.");

        Assert.Equal(StatusChangeOutcome.Success, result.Outcome);
        var view = await db.CreateClaimService().GetCustomerViewAsync("CLM-1002", CancellationToken.None);
        Assert.Equal("Please send the repair estimate and photos.", view!.Note);
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("1")]     // a number must not be accepted as an enum value
    [InlineData("99")]
    [InlineData("")]
    public async Task Unknown_status_text_is_a_bad_request(string status)
    {
        using var db = new TestDatabase();

        var result = await Change(db.CreateClaimService(), "CLM-1001", status, 1);

        Assert.Equal(StatusChangeOutcome.BadRequest, result.Outcome);
    }

    [Fact]
    public async Task Unknown_claim_is_not_found()
    {
        using var db = new TestDatabase();

        var result = await Change(db.CreateClaimService(), "CLM-9999", "UnderAssessment", 1);

        Assert.Equal(StatusChangeOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task Customer_view_of_a_rejected_claim_is_closed_and_shows_the_reason()
    {
        using var db = new TestDatabase();
        var service = db.CreateClaimService();
        await Change(service, "CLM-1001", "Rejected", 1, "Not covered by policy");

        var view = await service.GetCustomerViewAsync("CLM-1001", CancellationToken.None);

        Assert.NotNull(view);
        Assert.True(view!.IsClosed);
        Assert.Equal("Claim not approved", view.Title);
        Assert.Equal("Not covered by policy", view.Note);
        Assert.Equal(5, view.ProgressLabels.Count);
        Assert.Equal("Claim not approved", view.Timeline.Last().Title);
    }

    [Fact]
    public async Task Customer_view_of_an_open_claim_is_not_closed_and_has_no_note()
    {
        using var db = new TestDatabase();

        var view = await db.CreateClaimService().GetCustomerViewAsync("CLM-1002", CancellationToken.None);

        Assert.False(view!.IsClosed);
        Assert.Null(view.Note);
    }

    [Fact]
    public async Task Customer_view_for_an_unknown_claim_is_null()
    {
        using var db = new TestDatabase();

        Assert.Null(await db.CreateClaimService().GetCustomerViewAsync("CLM-9999", CancellationToken.None));
    }

    [Fact]
    public async Task Adjuster_view_offers_only_valid_next_statuses()
    {
        using var db = new TestDatabase();

        var view = await db.CreateClaimService().GetAdjusterViewAsync("CLM-1002", CancellationToken.None);

        Assert.Equal(
            new[] { "AwaitingDocuments", "Approved", "Rejected" },
            view!.AllowedNextStatuses.ToArray());
    }
}
