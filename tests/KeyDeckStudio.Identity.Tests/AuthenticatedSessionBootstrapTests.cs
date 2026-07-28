namespace KeyDeckStudio.Identity.Tests;

public sealed class AuthenticatedSessionBootstrapTests
{
    private const string Hash =
        "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ActiveExactAccountCreatesSessionAndHashedRecordTogether()
    {
        var account = Account();
        var source = new MaterialSource(Material());
        var writer = new AtomicWriter(account);

        var result = await Coordinator(source, writer).CreateAsync(
            Request(account),
            CancellationToken.None);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Created, result.Status);
        Assert.Equal(source.Material!.SessionId, result.SessionId);
        Assert.Equal(source.Material.TokenFamilyId, result.TokenFamilyId);
        Assert.Equal(1, writer.SessionCount);
        Assert.Equal(1, writer.RefreshRecordCount);
        Assert.Equal(Hash, writer.RefreshRecord!.TokenHash);
    }

    [Fact]
    public async Task ExactReplayIsIdempotent()
    {
        var account = Account();
        var material = Material();
        var writer = new AtomicWriter(account);

        var first = await Coordinator(
            new MaterialSource(material),
            writer).CreateAsync(Request(account), CancellationToken.None);
        var replay = await Coordinator(
            new MaterialSource(material),
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Created, first.Status);
        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied,
            replay.Status);
        Assert.Equal(1, writer.SessionCount);
        Assert.Equal(1, writer.RefreshRecordCount);
    }

    [Fact]
    public async Task ConcurrentExactReplayHasOneMutationWinner()
    {
        var account = Account();
        var material = Material();
        var writer = new AtomicWriter(account);
        var tasks = Enumerable.Range(0, 24)
            .Select(_ => Coordinator(
                new MaterialSource(material),
                writer).CreateAsync(
                    Request(account),
                    CancellationToken.None).AsTask())
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result => result.Status ==
                AuthenticatedSessionBootstrapWriteStatus.Created);
        Assert.Equal(
            23,
            results.Count(result => result.Status ==
                AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied));
        Assert.Equal(1, writer.SessionCount);
        Assert.Equal(1, writer.RefreshRecordCount);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public async Task InactiveAccountSkipsMaterialAndWriter(UserAccountStatus status)
    {
        var account = Account() with { Status = status };
        var source = new MaterialSource(Material());
        var writer = new AtomicWriter(account);

        var result = await Coordinator(source, writer).CreateAsync(
            Request(account),
            CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable,
            result.Status);
        Assert.Equal(0, source.CreateCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task ChangedAccountSnapshotLeavesNoSession()
    {
        var account = Account();
        var writer = new AtomicWriter(account with { UpdatedAt = Now });

        var result = await Coordinator(
            new MaterialSource(Material()),
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable,
            result.Status);
        Assert.Equal(0, writer.SessionCount);
        Assert.Equal(0, writer.RefreshRecordCount);
    }

    [Fact]
    public async Task MalformedPreHashedMaterialSkipsWriter()
    {
        var account = Account();
        var source = new MaterialSource(Material() with { RefreshTokenHash = "short" });
        var writer = new AtomicWriter(account);

        var result = await Coordinator(source, writer).CreateAsync(
            Request(account),
            CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.Unavailable,
            result.Status);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task IdCollisionIsRejectedBeforeWriter()
    {
        var account = Account();
        var material = Material();
        var source = new MaterialSource(
            material with { TokenFamilyId = material.SessionId });
        var writer = new AtomicWriter(account);

        var result = await Coordinator(source, writer).CreateAsync(
            Request(account),
            CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.Unavailable,
            result.Status);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public async Task InjectedWriterFailureLeavesNeitherRecord()
    {
        var account = Account();
        var writer = new AtomicWriter(account) { FailBeforeCommit = true };

        var result = await Coordinator(
            new MaterialSource(Material()),
            writer).CreateAsync(Request(account), CancellationToken.None);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.Unavailable,
            result.Status);
        Assert.Equal(0, writer.SessionCount);
        Assert.Equal(0, writer.RefreshRecordCount);
    }

    [Fact]
    public async Task PreCancellationSkipsDependencies()
    {
        var account = Account();
        var source = new MaterialSource(Material());
        var writer = new AtomicWriter(account);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(source, writer).CreateAsync(
                Request(account),
                cancellation.Token));

        Assert.Equal(0, source.CreateCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    [Fact]
    public void DiagnosticsAndContractsDoNotExposeRefreshCredential()
    {
        var material = Material();
        var result = new AuthenticatedSessionBootstrapResult(
            AuthenticatedSessionBootstrapWriteStatus.Created,
            material.SessionId,
            material.TokenFamilyId);
        var propertyNames = new[]
        {
            typeof(AuthenticatedSessionBootstrapRequest),
            typeof(AuthenticatedSessionBootstrapCommand),
            typeof(AuthenticatedSessionBootstrapResult),
        }.SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain("RefreshToken", propertyNames);
        Assert.DoesNotContain(Hash, material.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            material.SessionId.ToString(),
            result.ToString(),
            StringComparison.Ordinal);
    }

    private static AuthenticatedSessionBootstrapCoordinator Coordinator(
        IAuthenticatedSessionBootstrapMaterialSource source,
        IAuthenticatedSessionBootstrapWriter writer) =>
        new(source, writer);

    private static AuthenticatedSessionBootstrapRequest Request(UserAccount account) =>
        new(1, account, Now);

    private static UserAccount Account() =>
        new(
            1,
            Guid.Parse("09c9f8f1-643d-4590-af35-c90bca331225"),
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private static AuthenticatedSessionBootstrapMaterial Material() =>
        new(
            1,
            Guid.Parse("5b2a0d51-11a6-4680-afcb-e03603d4c8ae"),
            Guid.Parse("44fabba3-dcff-437e-8a22-4019fae50735"),
            Guid.Parse("07c69435-6e61-4e94-80ec-352158b3f30c"),
            Hash,
            Now.AddDays(30),
            Now.AddDays(29));

    private sealed class MaterialSource(
        AuthenticatedSessionBootstrapMaterial? material) :
        IAuthenticatedSessionBootstrapMaterialSource
    {
        public AuthenticatedSessionBootstrapMaterial? Material => material;
        public int CreateCalls { get; private set; }

        public ValueTask<AuthenticatedSessionBootstrapMaterial?> CreateAsync(
            Guid userAccountId,
            DateTimeOffset authenticatedAt,
            CancellationToken cancellationToken)
        {
            CreateCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(material);
        }
    }

    private sealed class AtomicWriter(UserAccount account) :
        IAuthenticatedSessionBootstrapWriter
    {
        private readonly Lock sync = new();
        private UserSession? session;
        private RefreshTokenRecord? refreshRecord;

        public bool FailBeforeCommit { get; init; }
        public int WriteCalls { get; private set; }
        public int SessionCount => session is null ? 0 : 1;
        public int RefreshRecordCount => refreshRecord is null ? 0 : 1;
        public RefreshTokenRecord? RefreshRecord => refreshRecord;

        public ValueTask<AuthenticatedSessionBootstrapWriteStatus> CreateAsync(
            AuthenticatedSessionBootstrapCommand command,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AuthenticatedSessionBootstrapPolicy.Validate(command);
            lock (sync)
            {
                WriteCalls++;
                if (FailBeforeCommit)
                {
                    throw new InvalidOperationException("injected failure");
                }

                if (account != command.ExpectedAccount)
                {
                    return ValueTask.FromResult(
                        AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable);
                }

                if (session is not null || refreshRecord is not null)
                {
                    return ValueTask.FromResult(
                        session == command.ProposedSession &&
                        refreshRecord == command.ProposedRefreshToken
                            ? AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied
                            : AuthenticatedSessionBootstrapWriteStatus.Conflict);
                }

                session = command.ProposedSession;
                refreshRecord = command.ProposedRefreshToken;
                return ValueTask.FromResult(
                    AuthenticatedSessionBootstrapWriteStatus.Created);
            }
        }
    }
}
