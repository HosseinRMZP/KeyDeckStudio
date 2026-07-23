using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.AutomationPlans;

namespace KeyDeckStudio.Application.Tests;

public sealed class ApprovedAutomationPlanCompilerTests
{
    [Fact]
    public async Task NotepadCompilesWithoutResolvingAResource()
    {
        var resolver = new StubResolver((_, _) => throw new InvalidOperationException());
        var plan = Plan(
            [Step(AutomationPlanActionType.OpenNotepad)],
            [AutomationPermissionRequirement.LaunchApplication]);

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            resolver,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsCompiled);
        Assert.Equal("kbd_test", result.Binding!.DeviceId);
        Assert.IsType<LaunchApplicationAction>(result.Binding.Action);
        Assert.Equal(0, resolver.CallCount);
    }

    [Fact]
    public async Task TextCompilesWithTriggerCharacterErasePolicy()
    {
        var plan = Plan(
            [Step(AutomationPlanActionType.InsertText, textValue: "hello")],
            [AutomationPermissionRequirement.InsertForegroundText]);

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            new StubResolver((_, _) => throw new InvalidOperationException()),
            TestContext.Current.CancellationToken);

        var action = Assert.IsType<InsertTextAction>(result.Binding!.Action);
        Assert.Equal("hello", action.Text);
        Assert.True(action.EraseTriggerCharacter);
    }

    [Fact]
    public async Task OpaqueAudioReferenceResolvesThroughTrustedBoundary()
    {
        var audioPath = Path.Combine(Path.GetTempPath(), "reviewed.wav");
        var resolver = new StubResolver((reference, kind) =>
        {
            Assert.Equal("media_01", reference);
            Assert.Equal(AutomationResourceKind.Audio, kind);
            return new AutomationResourceResolution(
                AutomationResourceResolutionStatus.Resolved,
                AutomationResourceKind.Audio,
                audioPath);
        });
        var plan = Plan(
            [Step(AutomationPlanActionType.PlayAudio, mediaReferenceId: "media_01")],
            [AutomationPermissionRequirement.ReadLocalAudio]);

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            resolver,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsCompiled);
        Assert.Equal(Path.GetFullPath(audioPath), Assert.IsType<PlayAudioAction>(result.Binding!.Action).FilePath);
        Assert.Equal(1, resolver.CallCount);
    }

    [Fact]
    public async Task OpaqueVideoReferenceCompilesWithoutPersistingResolvedPath()
    {
        var videoPath = Path.Combine(Path.GetTempPath(), "reviewed.mp4");
        var resolver = new StubResolver((reference, kind) =>
        {
            Assert.Equal("vid_11111111111111111111111111111111", reference);
            Assert.Equal(AutomationResourceKind.Video, kind);
            return new AutomationResourceResolution(
                AutomationResourceResolutionStatus.Resolved,
                AutomationResourceKind.Video,
                videoPath);
        });
        var plan = Plan(
            [Step(
                AutomationPlanActionType.PlayVideo,
                mediaReferenceId: "vid_11111111111111111111111111111111")],
            [AutomationPermissionRequirement.ReadLocalVideo]);

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            resolver,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsCompiled);
        Assert.Equal(
            "vid_11111111111111111111111111111111",
            Assert.IsType<PlayVideoAction>(result.Binding!.Action).MediaReferenceId);
        Assert.DoesNotContain(videoPath, result.Binding.Action.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AudioThenWaitCompilesToBoundedSequentialActions()
    {
        var audioPath = Path.Combine(Path.GetTempPath(), "reviewed.wav");
        var first = Step(AutomationPlanActionType.PlayAudio, mediaReferenceId: "media_01");
        var wait = Step(
            AutomationPlanActionType.WaitForMediaCompletion,
            dependsOn: [first.StepId]);
        var plan = Plan(
            [first, wait],
            [AutomationPermissionRequirement.ReadLocalAudio]);
        var resolver = new StubResolver((_, kind) => new AutomationResourceResolution(
            AutomationResourceResolutionStatus.Resolved,
            kind,
            audioPath));

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            resolver,
            TestContext.Current.CancellationToken);

        var sequence = Assert.IsType<SequenceAction>(result.Binding!.Action);
        Assert.IsType<PlayAudioAction>(sequence.Actions[0]);
        Assert.Equal(
            10_000,
            Assert.IsType<WaitForMediaCompletionAction>(sequence.Actions[1]).TimeoutMilliseconds);
    }

    [Fact]
    public async Task MediaWaitWithoutImmediatelyPrecedingAudioIsRejected()
    {
        var plan = Plan(
            [Step(AutomationPlanActionType.WaitForMediaCompletion)],
            []);

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            new StubResolver((_, _) => throw new InvalidOperationException()),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanCompileStatus.InvalidPlan, result.Status);
        Assert.Null(result.Binding);
    }

    [Fact]
    public async Task CommandInterpreterReturnedByResolverIsRejected()
    {
        var commandPath = Path.Combine(Path.GetTempPath(), "cmd.exe");
        var plan = Plan(
            [Step(AutomationPlanActionType.OpenApplication, applicationReferenceId: "app_01")],
            [AutomationPermissionRequirement.LaunchApplication]);
        var resolver = new StubResolver((_, _) => new AutomationResourceResolution(
            AutomationResourceResolutionStatus.Resolved,
            AutomationResourceKind.Application,
            commandPath));

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            resolver,
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanCompileStatus.ResourceInvalid, result.Status);
        Assert.Null(result.Binding);
    }

    [Theory]
    [InlineData(AutomationResourceResolutionStatus.NotFound)]
    [InlineData(AutomationResourceResolutionStatus.Stale)]
    [InlineData(AutomationResourceResolutionStatus.TypeMismatch)]
    public async Task UnavailableResourceFailsClosed(AutomationResourceResolutionStatus status)
    {
        var plan = Plan(
            [Step(AutomationPlanActionType.PlayAudio, mediaReferenceId: "media_01")],
            [AutomationPermissionRequirement.ReadLocalAudio]);
        var resolver = new StubResolver((_, _) => new AutomationResourceResolution(
            status,
            AutomationResourceKind.Audio));

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            resolver,
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanCompileStatus.ResourceUnavailable, result.Status);
        Assert.Null(result.Binding);
    }

    [Fact]
    public async Task HoldTriggerIsRejectedByCurrentCompiler()
    {
        var plan = Plan(
            [Step(AutomationPlanActionType.OpenNotepad)],
            [AutomationPermissionRequirement.LaunchApplication],
            AutomationPlanTriggerKind.Hold);

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            new StubResolver((_, _) => throw new InvalidOperationException()),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanCompileStatus.UnsupportedTrigger, result.Status);
        Assert.Null(result.Binding);
    }

    [Fact]
    public async Task MultipleStepsCompileToExistingFlatSequence()
    {
        var first = Step(AutomationPlanActionType.OpenNotepad);
        var second = Step(AutomationPlanActionType.OpenNotepad, dependsOn: [first.StepId]);
        var plan = Plan(
            [first, second],
            [AutomationPermissionRequirement.LaunchApplication]);

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            new StubResolver((_, _) => throw new InvalidOperationException()),
            TestContext.Current.CancellationToken);

        Assert.Equal(2, Assert.IsType<SequenceAction>(result.Binding!.Action).Actions.Count);
    }

    [Fact]
    public async Task UnrepresentableTextOrderFailsClosed()
    {
        var first = Step(AutomationPlanActionType.OpenNotepad);
        var second = Step(
            AutomationPlanActionType.InsertText,
            dependsOn: [first.StepId],
            textValue: "hello");
        var plan = Plan(
            [first, second],
            [
                AutomationPermissionRequirement.LaunchApplication,
                AutomationPermissionRequirement.InsertForegroundText,
            ]);

        var result = await ApprovedAutomationPlanCompiler.CompileAsync(
            plan,
            Guid.NewGuid(),
            new StubResolver((_, _) => throw new InvalidOperationException()),
            TestContext.Current.CancellationToken);

        Assert.Equal(AutomationPlanCompileStatus.UnsupportedSequence, result.Status);
        Assert.Null(result.Binding);
    }

    [Fact]
    public async Task CancellationStopsCompilationBeforeResourceResolution()
    {
        var resolver = new StubResolver((_, _) => throw new InvalidOperationException());
        var plan = Plan(
            [Step(AutomationPlanActionType.OpenApplication, applicationReferenceId: "app_01")],
            [AutomationPermissionRequirement.LaunchApplication]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ApprovedAutomationPlanCompiler.CompileAsync(
                plan,
                Guid.NewGuid(),
                resolver,
                cancellation.Token));
        Assert.Equal(0, resolver.CallCount);
    }

    private static ApprovedAutomationPlan Plan(
        IReadOnlyList<ApprovedAutomationPlanStep> steps,
        IReadOnlyList<AutomationPermissionRequirement> permissions,
        AutomationPlanTriggerKind triggerKind = AutomationPlanTriggerKind.Press) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ApprovedAutomationPlanTrigger(
                triggerKind,
                "kbd_test",
                0x4F,
                0x61,
                false),
            steps,
            AutomationExecutionPolicy.IgnoreWhileRunningAndStopOnFailure,
            permissions,
            [AutomationPlanWarning.ForegroundKeyNotSuppressed],
            new DateTimeOffset(2026, 7, 23, 14, 0, 0, TimeSpan.Zero));

    private static ApprovedAutomationPlanStep Step(
        AutomationPlanActionType actionType,
        IReadOnlyList<Guid>? dependsOn = null,
        string? textValue = null,
        string? applicationReferenceId = null,
        string? mediaReferenceId = null) =>
        new(
            Guid.NewGuid(),
            actionType,
            AutomationPlanRunMode.Sequential,
            10_000,
            dependsOn ?? [],
            textValue,
            applicationReferenceId,
            mediaReferenceId);

    private sealed class StubResolver(
        Func<string, AutomationResourceKind, AutomationResourceResolution> handler)
        : IAutomationResourceResolver
    {
        public int CallCount { get; private set; }

        public Task<AutomationResourceResolution> ResolveAsync(
            string referenceId,
            AutomationResourceKind expectedKind,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            return Task.FromResult(handler(referenceId, expectedKind));
        }
    }
}
