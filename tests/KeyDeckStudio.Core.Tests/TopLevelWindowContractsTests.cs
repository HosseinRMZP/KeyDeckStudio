using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Core.Tests;

public sealed class TopLevelWindowContractsTests
{
    private static readonly DateTimeOffset StartedAt =
        new(2026, 7, 23, 21, 0, 0, TimeSpan.Zero);
    private static readonly LaunchedProcessIdentity Process =
        new(Guid.Parse("7a2f963d-2e6d-4f58-81c8-af76f2034954"), 4242, StartedAt);

    [Fact]
    public void ExactVisibleUnownedWindowIsSelected()
    {
        var candidate = Candidate(
            "wnd_0123456789abcdef0123456789abcdef",
            processId: Process.ProcessId);

        var result = TopLevelWindowSelector.Select(Process, [candidate]);

        Assert.Equal(TopLevelWindowSelectionStatus.Found, result.Status);
        Assert.Same(candidate, result.Window);
    }

    [Fact]
    public void PidReuseDoesNotMatchDifferentStartInstant()
    {
        var reused = new TopLevelWindowCandidate(
            "wnd_0123456789abcdef0123456789abcdef",
            Process.ProcessId,
            StartedAt.AddSeconds(1),
            true,
            false,
            false,
            false);

        var result = TopLevelWindowSelector.Select(Process, [reused]);

        Assert.Equal(TopLevelWindowSelectionStatus.NotFound, result.Status);
        Assert.Null(result.Window);
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, true)]
    public void HiddenOwnedToolOrCloakedWindowsAreRejected(
        bool visible,
        bool owned,
        bool tool,
        bool cloaked)
    {
        var candidate = new TopLevelWindowCandidate(
            "wnd_0123456789abcdef0123456789abcdef",
            Process.ProcessId,
            StartedAt,
            visible,
            owned,
            tool,
            cloaked);

        var result = TopLevelWindowSelector.Select(Process, [candidate]);

        Assert.Equal(TopLevelWindowSelectionStatus.NotFound, result.Status);
    }

    [Fact]
    public void MultipleEligibleWindowsFailAsAmbiguous()
    {
        var first = Candidate("wnd_0123456789abcdef0123456789abcdef", Process.ProcessId);
        var second = Candidate("wnd_fedcba9876543210fedcba9876543210", Process.ProcessId);

        var result = TopLevelWindowSelector.Select(Process, [first, second]);

        Assert.Equal(TopLevelWindowSelectionStatus.Ambiguous, result.Status);
        Assert.Null(result.Window);
    }

    [Fact]
    public void RequestTimeoutIsStrictlyBounded()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TopLevelWindowDiscoveryRequest(Process, TimeSpan.FromMilliseconds(99)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TopLevelWindowDiscoveryRequest(Process, TimeSpan.FromSeconds(31)));
        var request = new TopLevelWindowDiscoveryRequest(Process, TimeSpan.FromSeconds(5));
        Assert.Equal(TimeSpan.FromSeconds(5), request.Timeout);
    }

    [Theory]
    [InlineData("")]
    [InlineData("wnd_0123456789ABCDEF0123456789abcdef")]
    [InlineData("wnd_0123")]
    public void WindowTokenIsOpaqueAndCanonical(string value)
    {
        Assert.False(EphemeralWindowTokenPolicy.Matches(value));
    }

    private static TopLevelWindowCandidate Candidate(string token, int processId) => new(
        token,
        processId,
        StartedAt,
        true,
        false,
        false,
        false);
}
