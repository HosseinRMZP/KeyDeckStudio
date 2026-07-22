using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Automation;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Core.Tests;

public sealed class AutomationProfileTests
{
    [Fact]
    public void SwitchLayerChangesOnlyActiveLayerAndRevision()
    {
        var primary = Layer("Primary", Binding(deviceId: "kbd_one", scanCode: 0x4F));
        var gaming = Layer("Gaming", Binding(deviceId: "kbd_one", scanCode: 0x4F));
        var profile = Profile([primary, gaming], primary.Id, primary.Id, revision: 7);

        var result = profile.SwitchLayer(gaming.Id, expectedRevision: 7);

        Assert.Equal(AutomationLayerSwitchStatus.Switched, result.Status);
        Assert.Equal(gaming.Id, result.Snapshot.ActiveLayerId);
        Assert.Equal(8, result.Snapshot.Revision);
        Assert.Equal(profile.Id, result.Snapshot.Id);
        Assert.Equal(profile.Layers, result.Snapshot.Layers);
        Assert.Same(primary, result.Snapshot.Layers[0]);
        Assert.Same(gaming, result.Snapshot.Layers[1]);
        Assert.Equal(primary.Id, result.Snapshot.DefaultLayerId);
    }

    [Fact]
    public void StaleRevisionFailsClosedWithoutChangingSnapshot()
    {
        var primary = Layer("Primary");
        var gaming = Layer("Gaming");
        var profile = Profile([primary, gaming], primary.Id, primary.Id, revision: 3);

        var result = profile.SwitchLayer(gaming.Id, expectedRevision: 2);

        Assert.Equal(AutomationLayerSwitchStatus.RevisionConflict, result.Status);
        Assert.Same(profile, result.Snapshot);
    }

    [Fact]
    public void UnknownDisabledAndCurrentLayersDoNotMutateSnapshot()
    {
        var primary = Layer("Primary");
        var disabled = Layer("Disabled", isEnabled: false);
        var profile = Profile([primary, disabled], primary.Id, primary.Id);

        var unknown = profile.SwitchLayer(Guid.NewGuid(), profile.Revision);
        var unavailable = profile.SwitchLayer(disabled.Id, profile.Revision);
        var unchanged = profile.SwitchLayer(primary.Id, profile.Revision);

        Assert.Equal(AutomationLayerSwitchStatus.UnknownLayer, unknown.Status);
        Assert.Equal(AutomationLayerSwitchStatus.DisabledLayer, unavailable.Status);
        Assert.Equal(AutomationLayerSwitchStatus.Unchanged, unchanged.Status);
        Assert.Same(profile, unknown.Snapshot);
        Assert.Same(profile, unavailable.Snapshot);
        Assert.Same(profile, unchanged.Snapshot);
    }

    [Fact]
    public void DuplicatePhysicalKeyWithinLayerIsRejected()
    {
        var first = Binding(deviceId: "kbd_one", scanCode: 0x4F);
        var replacement = Binding(deviceId: "kbd_one", scanCode: 0x4F);

        Assert.Throws<ArgumentException>(() => Layer("Duplicate", first, replacement));
    }

    [Fact]
    public void SamePhysicalKeyMayDifferAcrossLayers()
    {
        var primary = Layer("Primary", Binding(deviceId: "kbd_one", scanCode: 0x4F));
        var gaming = Layer("Gaming", Binding(deviceId: "kbd_one", scanCode: 0x4F));

        var profile = Profile([primary, gaming], primary.Id, primary.Id);

        Assert.Equal(2, profile.Layers.Count);
    }

    [Fact]
    public void BindingIdentifierCannotBelongToTwoLayers()
    {
        var binding = Binding(deviceId: "kbd_one", scanCode: 0x4F);
        var primary = Layer("Primary", binding);
        var gaming = Layer("Gaming", binding);

        Assert.Throws<ArgumentException>(() => Profile([primary, gaming], primary.Id, primary.Id));
    }

    [Fact]
    public void LayerNamesAreUniqueWithoutRegardToCase()
    {
        var primary = Layer("Gaming");
        var duplicate = Layer("gaming");

        Assert.Throws<ArgumentException>(() => Profile([primary, duplicate], primary.Id, primary.Id));
    }

    [Fact]
    public void DefaultAndActiveLayersMustExistAndBeEnabled()
    {
        var enabled = Layer("Enabled");
        var disabled = Layer("Disabled", isEnabled: false);

        Assert.Throws<ArgumentException>(() => Profile([enabled], Guid.NewGuid(), enabled.Id));
        Assert.Throws<ArgumentException>(() => Profile([enabled, disabled], enabled.Id, disabled.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" leading")]
    [InlineData("trailing ")]
    [InlineData("line\nbreak")]
    public void InvalidNamesAreRejected(string name)
    {
        Assert.Throws<ArgumentException>(() => Layer(name));
    }

    [Fact]
    public void ConstructorSnapshotsMutableLayerInput()
    {
        var primary = Layer("Primary");
        var source = new List<AutomationLayer> { primary };
        var profile = Profile(source, primary.Id, primary.Id);

        source.Clear();

        Assert.Single(profile.Layers);
    }

    private static AutomationProfile Profile(
        IEnumerable<AutomationLayer> layers,
        Guid defaultLayerId,
        Guid activeLayerId,
        long revision = 1) =>
        new(AutomationProfile.CurrentVersion, Guid.NewGuid(), "Local setup", layers, defaultLayerId, activeLayerId, revision);

    private static AutomationLayer Layer(string name, params KeyBinding[] bindings) =>
        new(Guid.NewGuid(), name, bindings);

    private static AutomationLayer Layer(string name, bool isEnabled) =>
        new(Guid.NewGuid(), name, [], isEnabled);

    private static KeyBinding Binding(string deviceId, ushort scanCode) =>
        new(
            Guid.NewGuid(),
            deviceId,
            new KeyTrigger(scanCode, 0x61, false, KeyTransition.Down, KeyModifiers.None),
            LaunchApplicationAction.CreateNotepad());
}
