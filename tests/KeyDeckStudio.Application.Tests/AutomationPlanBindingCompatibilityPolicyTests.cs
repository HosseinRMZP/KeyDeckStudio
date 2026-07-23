using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Application.Tests;

public sealed class AutomationPlanBindingCompatibilityPolicyTests
{
    [Fact]
    public void ExistingPhase1ActionsRemainCompatible()
    {
        var sequence = new SequenceAction(
        [
            LaunchApplicationAction.CreateNotepad(),
            new DelayAction(100),
            new PlayAudioAction(@"C:\KeyDeckStudio\controlled\audio.wav"),
        ]);

        var result = AutomationPlanBindingCompatibilityPolicy.Classify(Binding(sequence));

        Assert.Equal(AutomationPlanBindingCompatibility.LivePhase1Compatible, result);
    }

    [Fact]
    public void ControlledVideoRequiresRuntimeUpgrade()
    {
        var result = AutomationPlanBindingCompatibilityPolicy.Classify(
            Binding(new PlayVideoAction($"vid_{new string('a', 32)}")));

        Assert.Equal(AutomationPlanBindingCompatibility.RequiresLocalMediaRuntimeUpgrade, result);
    }

    [Fact]
    public void CompletionAwareSequenceRequiresRuntimeUpgrade()
    {
        var sequence = new SequenceAction(
        [
            new PlayAudioAction(@"C:\KeyDeckStudio\controlled\audio.wav"),
            new WaitForMediaCompletionAction(30_000),
        ]);

        var result = AutomationPlanBindingCompatibilityPolicy.Classify(Binding(sequence));

        Assert.Equal(AutomationPlanBindingCompatibility.RequiresLocalMediaRuntimeUpgrade, result);
    }

    [Fact]
    public void UnrepresentableTopLevelLeafFailsClosed()
    {
        var result = AutomationPlanBindingCompatibilityPolicy.Classify(Binding(new DelayAction(100)));

        Assert.Equal(AutomationPlanBindingCompatibility.Unsupported, result);
    }

    private static KeyBinding Binding(BindingAction action) => new(
        Guid.NewGuid(),
        "kbd_compatibility",
        new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
        action);
}
