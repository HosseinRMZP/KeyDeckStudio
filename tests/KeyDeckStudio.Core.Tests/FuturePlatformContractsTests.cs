using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Core.Tests;

public sealed class FuturePlatformContractsTests
{
    [Fact]
    public void EveryFutureFeatureDefaultsToDisabled()
    {
        var features = Enum.GetValues<FutureProductFeature>();

        Assert.Equal(features.Length, FutureFeatureDefaults.Values.Count);
        Assert.All(features, feature => Assert.False(FutureFeatureDefaults.Values[feature]));
    }

    [Theory]
    [InlineData(FutureProductFeature.Accounts, "AccountsEnabled")]
    [InlineData(FutureProductFeature.SnapCameraKit, "SnapCameraKitEnabled")]
    [InlineData(FutureProductFeature.CloudSync, "CloudSyncEnabled")]
    [InlineData(FutureProductFeature.AutomationComposerPreview, "AutomationComposerPreviewEnabled")]
    [InlineData(FutureProductFeature.LocalMediaPlayback, "LocalMediaPlaybackEnabled")]
    [InlineData(FutureProductFeature.LocalAutomationWorkflow, "LocalAutomationWorkflowEnabled")]
    [InlineData(FutureProductFeature.MultiMonitorAutomation, "MultiMonitorAutomationEnabled")]
    public void FeatureConfigurationNamesAreStable(FutureProductFeature feature, string expected)
    {
        Assert.Equal(expected, FutureFeatureDefaults.GetConfigurationName(feature));
    }

    [Fact]
    public void UnknownFeatureHasNoConfigurationName()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FutureFeatureDefaults.GetConfigurationName((FutureProductFeature)int.MaxValue));
    }

    [Fact]
    public void ProfileKindsRemainExplicitlySeparated()
    {
        Assert.NotEqual(ProfileKind.AutomationProfile, ProfileKind.CreatorProfile);
    }
}
