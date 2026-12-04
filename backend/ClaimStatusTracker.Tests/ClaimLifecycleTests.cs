using ClaimStatusTracker.Api.Models;
using ClaimStatusTracker.Api.Services;

namespace ClaimStatusTracker.Tests;

// Pure rule tests: no database, no HTTP. They pin down Appendix A exactly.
public class ClaimLifecycleTests
{
    // The complete, expected rule table, written independently of the production dictionary.
    // If someone edits the rules by mistake, the matching test below fails.
    private static readonly Dictionary<ClaimStatus, ClaimStatus[]> Expected = new()
    {
        [ClaimStatus.Lodged] = new[] { ClaimStatus.UnderAssessment, ClaimStatus.Rejected },
        [ClaimStatus.UnderAssessment] = new[] { ClaimStatus.AwaitingDocuments, ClaimStatus.Approved, ClaimStatus.Rejected },
        [ClaimStatus.AwaitingDocuments] = new[] { ClaimStatus.UnderAssessment },
        [ClaimStatus.Approved] = new[] { ClaimStatus.RepairInProgress, ClaimStatus.Settled },
        [ClaimStatus.RepairInProgress] = new[] { ClaimStatus.Settled },
        [ClaimStatus.Settled] = Array.Empty<ClaimStatus>(),
        [ClaimStatus.Rejected] = Array.Empty<ClaimStatus>()
    };

    // Every one of the 7 x 7 = 49 combinations is checked, so a forbidden move cannot slip through.
    public static IEnumerable<object[]> AllPairs()
    {
        foreach (var from in Enum.GetValues<ClaimStatus>())
            foreach (var to in Enum.GetValues<ClaimStatus>())
                yield return new object[] { from, to };
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    public void CanTransition_matches_the_appendix_A_table(ClaimStatus from, ClaimStatus to)
    {
        var shouldBeAllowed = Expected[from].Contains(to);

        Assert.Equal(shouldBeAllowed, ClaimLifecycle.CanTransition(from, to));
    }

    [Theory]
    [InlineData(ClaimStatus.Settled)]
    [InlineData(ClaimStatus.Rejected)]
    public void Closed_statuses_have_no_next_status(ClaimStatus closed)
    {
        Assert.Empty(ClaimLifecycle.AllowedNextFrom(closed));
    }

    [Theory]
    [InlineData(ClaimStatus.Lodged, false)]
    [InlineData(ClaimStatus.UnderAssessment, false)]   // Appendix A: no notification
    [InlineData(ClaimStatus.AwaitingDocuments, true)]
    [InlineData(ClaimStatus.Approved, true)]
    [InlineData(ClaimStatus.RepairInProgress, true)]
    [InlineData(ClaimStatus.Settled, true)]
    [InlineData(ClaimStatus.Rejected, true)]
    public void ShouldNotify_matches_the_appendix_A_notify_column(ClaimStatus to, bool expected)
    {
        Assert.Equal(expected, ClaimLifecycle.ShouldNotify(to));
    }

    [Fact]
    public void Customer_text_exists_for_every_status_and_progress_is_in_range()
    {
        foreach (var status in Enum.GetValues<ClaimStatus>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CustomerStatusText.Title(status)), $"Title missing for {status}");
            Assert.False(string.IsNullOrWhiteSpace(CustomerStatusText.Description(status)), $"Description missing for {status}");

            var step = CustomerStatusText.ProgressStep(status);
            Assert.InRange(step, 0, CustomerStatusText.ProgressLabels.Length - 1);
        }
    }

    [Fact]
    public void Template_names_are_kebab_case()
    {
        Assert.Equal("claim-awaiting-documents", CustomerStatusText.TemplateName(ClaimStatus.AwaitingDocuments));
        Assert.Equal("claim-rejected", CustomerStatusText.TemplateName(ClaimStatus.Rejected));
    }
}
