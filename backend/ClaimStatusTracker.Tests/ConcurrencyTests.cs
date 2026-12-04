using ClaimStatusTracker.Api.Models;
using ClaimStatusTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ClaimStatusTracker.Tests;

// Optimistic concurrency: two adjusters must never silently overwrite each other.
// There are two layers, and each has its own test:
//   1. The version check in ClaimService (the normal case: a stale screen).
//   2. The [ConcurrencyCheck] safety net in the database UPDATE (two requests at the same instant).
public class ConcurrencyTests
{
    [Fact]
    public async Task Stale_version_is_refused_with_the_latest_claim_and_changes_nothing()
    {
        using var db = new TestDatabase();

        // Adjuster A and adjuster B both opened CLM-1002 at version 2.
        // A saves first (version becomes 3).
        var first = await db.CreateClaimService()
            .ChangeStatusAsync("CLM-1002", "Approved", 2, null, "alice", CancellationToken.None);
        Assert.Equal(StatusChangeOutcome.Success, first.Outcome);

        // B still holds version 2 and tries to reject the claim.
        var second = await db.CreateClaimService()
            .ChangeStatusAsync("CLM-1002", "Rejected", 2, "Duplicate claim", "bob", CancellationToken.None);

        Assert.Equal(StatusChangeOutcome.VersionConflict, second.Outcome);
        Assert.Equal("Approved", second.Claim!.Status);   // B is shown what A did
        Assert.Equal(3, second.Claim.Version);

        // B's change must not have been saved anywhere.
        await using var check = db.CreateContext();
        var claim = await check.Claims.AsNoTracking().SingleAsync(c => c.ClaimNumber == "CLM-1002");
        Assert.Equal(ClaimStatus.Approved, claim.Status);
        Assert.Equal("alice", claim.UpdatedBy);
        Assert.DoesNotContain(
            await check.StatusHistories.AsNoTracking().Where(h => h.ClaimId == claim.Id).ToListAsync(),
            h => h.ChangedBy == "bob");
    }

    [Fact]
    public async Task Database_update_itself_refuses_a_write_based_on_an_old_version()
    {
        using var db = new TestDatabase();

        // Two separate DbContexts = two separate web requests.
        // Both load the claim while it is still at version 2.
        await using var requestA = db.CreateContext();
        await using var requestB = db.CreateContext();
        var claimSeenByA = await requestA.Claims.SingleAsync(c => c.ClaimNumber == "CLM-1002");
        var claimSeenByB = await requestB.Claims.SingleAsync(c => c.ClaimNumber == "CLM-1002");

        // A saves first. The UPDATE ... WHERE Version = 2 matches one row.
        claimSeenByA.Status = ClaimStatus.Approved;
        claimSeenByA.Version += 1;
        await requestA.SaveChangesAsync();

        // B now saves based on the same old version 2. The WHERE clause matches zero rows,
        // so EF Core throws instead of overwriting A's change.
        claimSeenByB.Status = ClaimStatus.Rejected;
        claimSeenByB.Version += 1;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => requestB.SaveChangesAsync());

        await using var check = db.CreateContext();
        var stored = await check.Claims.AsNoTracking().SingleAsync(c => c.ClaimNumber == "CLM-1002");
        Assert.Equal(ClaimStatus.Approved, stored.Status);   // A's change survived
        Assert.Equal(3, stored.Version);
    }
}
