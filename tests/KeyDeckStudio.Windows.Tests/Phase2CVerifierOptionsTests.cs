using KeyDeckStudio.Core.Windowing;
using KeyDeckStudio.Phase2C.Verifier;

namespace KeyDeckStudio.Windows.Tests;

public sealed class Phase2CVerifierOptionsTests
{
    [Fact]
    public void DefaultsToPreviewOnlySequentialPlan()
    {
        var options = VerificationOptions.Parse([]);

        Assert.False(options.ExecuteReviewedPlan);
        Assert.Equal(MultiMonitorBrowserExecutionPolicy.Sequential, options.Policy);
        Assert.Null(options.BrowserPath);
    }

    [Fact]
    public void ExplicitExecutionParallelAndBrowserAreParsedSeparately()
    {
        var options = VerificationOptions.Parse(
            ["--execute-reviewed-plan", "--parallel", "--browser", @"C:\Browser\chrome.exe"]);

        Assert.True(options.ExecuteReviewedPlan);
        Assert.Equal(MultiMonitorBrowserExecutionPolicy.Parallel, options.Policy);
        Assert.Equal(@"C:\Browser\chrome.exe", options.BrowserPath);
    }

    [Fact]
    public void MissingBrowserValueIsRejected()
    {
        Assert.Throws<ArgumentException>(() => VerificationOptions.Parse(["--browser"]));
    }

    [Fact]
    public void UnknownArgumentIsRejected()
    {
        Assert.Throws<ArgumentException>(() => VerificationOptions.Parse(["--unknown"]));
    }
}
