using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateMediaUploadAdmissionTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 21, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DisabledDefaultsAuthorizeNothing()
    {
        var account = Account(UserAccountStatus.Active);
        var intent = Intent(account.Id, MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 1024);

        var result = PrivateMediaUploadAdmissionPolicy.Evaluate(
            PrivateMediaUploadCapabilities.Disabled, Owner(account.Id), account, intent);

        Assert.False(result.Allowed);
        Assert.Equal(PrivateMediaUploadStopReason.AccountsDisabled, result.StopReason);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Accounts]);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Uploads]);
    }

    [Theory]
    [InlineData(MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 1024L)]
    [InlineData(MediaAssetType.SoundClip, ".ogg", "audio/ogg", 2048L)]
    [InlineData(MediaAssetType.SoundClip, ".wav", "audio/wav", 4096L)]
    [InlineData(MediaAssetType.VideoMeme, ".mp4", "video/mp4", 8192L)]
    [InlineData(MediaAssetType.VideoMeme, ".webm", "video/webm", 16384L)]
    public void ActiveOwnerPrivateAllowlistedDeclarationIsAdmitted(
        MediaAssetType type,
        string extension,
        string mime,
        long size)
    {
        var account = Account(UserAccountStatus.Active);

        var result = PrivateMediaUploadAdmissionPolicy.Evaluate(
            Enabled(), Owner(account.Id), account, Intent(account.Id, type, extension, mime, size));

        Assert.True(result.Allowed);
        Assert.Equal(PrivateMediaUploadStopReason.None, result.StopReason);
    }

    [Fact]
    public void AnonymousNonOwnerAndMismatchedAccountAreDenied()
    {
        var account = Account(UserAccountStatus.Active);
        var intent = Intent(account.Id, MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 1024);
        var anonymous = new PrivateMediaUploadOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);

        Assert.Equal(PrivateMediaUploadStopReason.NotOwner,
            PrivateMediaUploadAdmissionPolicy.Evaluate(Enabled(), anonymous, account, intent).StopReason);
        Assert.Equal(PrivateMediaUploadStopReason.NotOwner,
            PrivateMediaUploadAdmissionPolicy.Evaluate(Enabled(), Owner(Guid.NewGuid()), account, intent).StopReason);
        Assert.Equal(PrivateMediaUploadStopReason.NotOwner,
            PrivateMediaUploadAdmissionPolicy.Evaluate(
                Enabled(), Owner(account.Id), account with { Id = Guid.NewGuid() }, intent).StopReason);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public void UnavailableAccountCannotRequestUpload(UserAccountStatus status)
    {
        var account = Account(status);
        var result = PrivateMediaUploadAdmissionPolicy.Evaluate(
            Enabled(),
            Owner(account.Id),
            account,
            Intent(account.Id, MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 1024));

        Assert.False(result.Allowed);
        Assert.Equal(PrivateMediaUploadStopReason.AccountUnavailable, result.StopReason);
    }

    [Theory]
    [InlineData(ContentVisibility.Unlisted)]
    [InlineData(ContentVisibility.Public)]
    [InlineData(ContentVisibility.Removed)]
    public void AdmissionCannotRequestNonPrivateVisibility(ContentVisibility visibility)
    {
        var account = Account(UserAccountStatus.Active);
        var intent = Intent(account.Id, MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 1024) with
        {
            InitialVisibility = visibility,
        };

        var result = PrivateMediaUploadAdmissionPolicy.Evaluate(Enabled(), Owner(account.Id), account, intent);

        Assert.Equal(PrivateMediaUploadStopReason.VisibilityNotPrivate, result.StopReason);
    }

    [Theory]
    [InlineData(MediaAssetType.ImageMeme)]
    [InlineData(MediaAssetType.CameraEffect)]
    [InlineData(MediaAssetType.ObsPreset)]
    [InlineData(MediaAssetType.OverlayPreset)]
    [InlineData(MediaAssetType.ActionPack)]
    [InlineData(MediaAssetType.IconPack)]
    public void InitialAdmissionRejectsUnsupportedAssetTypes(MediaAssetType type)
    {
        var account = Account(UserAccountStatus.Active);
        var result = PrivateMediaUploadAdmissionPolicy.Evaluate(
            Enabled(), Owner(account.Id), account, Intent(account.Id, type, ".mp4", "video/mp4", 1024));

        Assert.Equal(PrivateMediaUploadStopReason.UnsupportedAssetType, result.StopReason);
    }

    [Theory]
    [InlineData(MediaAssetType.SoundClip, ".mp3", "audio/wav", 1024L, (int)PrivateMediaUploadStopReason.UnsupportedDeclaredFormat)]
    [InlineData(MediaAssetType.VideoMeme, ".exe", "video/mp4", 1024L, (int)PrivateMediaUploadStopReason.UnsupportedDeclaredFormat)]
    [InlineData(MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 0L, (int)PrivateMediaUploadStopReason.DeclaredSizeOutOfRange)]
    [InlineData(MediaAssetType.SoundClip, ".mp3", "audio/mpeg", PrivateMediaUploadLimits.MaximumAudioBytes + 1, (int)PrivateMediaUploadStopReason.DeclaredSizeOutOfRange)]
    [InlineData(MediaAssetType.VideoMeme, ".mp4", "video/mp4", PrivateMediaUploadLimits.MaximumVideoBytes + 1, (int)PrivateMediaUploadStopReason.DeclaredSizeOutOfRange)]
    public void FormatAndSizeClaimsFailClosed(
        MediaAssetType type,
        string extension,
        string mime,
        long size,
        int expectedValue)
    {
        var account = Account(UserAccountStatus.Active);

        var result = PrivateMediaUploadAdmissionPolicy.Evaluate(
            Enabled(), Owner(account.Id), account, Intent(account.Id, type, extension, mime, size));

        Assert.Equal((PrivateMediaUploadStopReason)expectedValue, result.StopReason);
    }

    [Fact]
    public void DenialsMapToOneGenericPublicResult()
    {
        var account = Account(UserAccountStatus.Active);
        var intent = Intent(account.Id, MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 1024);
        var decisions = new[]
        {
            PrivateMediaUploadAdmissionPolicy.Evaluate(
                PrivateMediaUploadCapabilities.Disabled, Owner(account.Id), account, intent),
            PrivateMediaUploadAdmissionPolicy.Evaluate(
                Enabled(), Owner(Guid.NewGuid()), account, intent),
            PrivateMediaUploadAdmissionPolicy.Evaluate(
                Enabled(), Owner(account.Id), account with { Status = UserAccountStatus.Deleted }, intent),
        };

        var results = decisions.Select(decision => decision.ToPublicResult(intent.RequestId)).ToArray();
        Assert.All(results, result =>
        {
            Assert.Equal(IdentityPublicOutcome.Rejected, result.Outcome);
            Assert.Equal(IdentityPublicErrorCode.RequestRejected, result.ErrorCode);
        });
        Assert.Single(results.Distinct());
    }

    [Fact]
    public void IntentContainsNoFilePathUrlBytesOrObjectKeyAndDiagnosticsRedactClaims()
    {
        var account = Account(UserAccountStatus.Active);
        var intent = Intent(account.Id, MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 1024);
        var names = typeof(PrivateMediaUploadIntent).GetProperties().Select(property => property.Name).ToArray();

        Assert.DoesNotContain(names, name =>
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Bytes", StringComparison.OrdinalIgnoreCase) && name != nameof(PrivateMediaUploadIntent.DeclaredSizeBytes) ||
            name.Contains("ObjectKey", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("FileName", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(account.Id.ToString(), intent.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(intent.DeclaredMimeType, intent.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(intent.DeclaredFileExtension, intent.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void MalformedContextMimeExtensionAndTimestampAreRejected()
    {
        var account = Account(UserAccountStatus.Active);
        var intent = Intent(account.Id, MediaAssetType.SoundClip, ".mp3", "audio/mpeg", 1024);

        Assert.Throws<ArgumentException>(() => PrivateMediaUploadAdmissionPolicy.Evaluate(
            Enabled(),
            new PrivateMediaUploadOwnerContext(1, CreatorProfileViewerKind.Anonymous, account.Id),
            account,
            intent));
        Assert.Throws<ArgumentException>(() => PrivateMediaUploadAdmissionPolicy.Evaluate(
            Enabled(), Owner(account.Id), account, intent with { DeclaredMimeType = "Audio/MPEG" }));
        Assert.Throws<ArgumentException>(() => PrivateMediaUploadAdmissionPolicy.Evaluate(
            Enabled(), Owner(account.Id), account, intent with { DeclaredFileExtension = "mp3" }));
        Assert.Throws<ArgumentException>(() => PrivateMediaUploadAdmissionPolicy.Evaluate(
            Enabled(), Owner(account.Id), account, intent with { RequestedAt = Now.ToOffset(TimeSpan.FromHours(3, 30)) }));
    }

    private static PrivateMediaUploadCapabilities Enabled() =>
        new(1, AccountsEnabled: true, UploadsEnabled: true);

    private static PrivateMediaUploadOwnerContext Owner(Guid accountId) =>
        new(1, CreatorProfileViewerKind.Authenticated, accountId);

    private static UserAccount Account(UserAccountStatus status) =>
        new(1, Guid.NewGuid(), status, Now.AddDays(-30), Now.AddDays(-1));

    private static PrivateMediaUploadIntent Intent(
        Guid accountId,
        MediaAssetType type,
        string extension,
        string mime,
        long size) =>
        new(
            1,
            Guid.NewGuid(),
            accountId,
            type,
            ContentVisibility.Private,
            size,
            mime,
            extension,
            Now);
}
