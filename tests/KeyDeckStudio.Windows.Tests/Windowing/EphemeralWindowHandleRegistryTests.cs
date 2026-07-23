using KeyDeckStudio.Windows.Windowing;

namespace KeyDeckStudio.Windows.Tests.Windowing;

public sealed class EphemeralWindowHandleRegistryTests
{
    private static readonly DateTimeOffset StartedAt =
        new(2026, 7, 24, 1, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FourTokensRemainIndependentAndOneUse()
    {
        var registry = new EphemeralWindowHandleRegistry(() => StartedAt);
        var tokens = Enumerable.Range(1, 4).Select(Token).ToArray();
        for (var index = 0; index < tokens.Length; index++)
        {
            registry.Register(tokens[index], new nint(index + 1));
        }

        Assert.All(tokens, token => Assert.True(registry.TryResolve(token, out _)));
        Assert.True(registry.TryTake(tokens[1], out var handle));
        Assert.Equal(new nint(2), handle);
        Assert.False(registry.TryTake(tokens[1], out _));
        Assert.True(registry.TryResolve(tokens[0], out _));
        Assert.True(registry.TryResolve(tokens[2], out _));
        Assert.True(registry.TryResolve(tokens[3], out _));
    }

    [Fact]
    public void FifthTokenEvictsOnlyOldestLease()
    {
        var now = StartedAt;
        var registry = new EphemeralWindowHandleRegistry(() => now);
        for (var index = 1; index <= 4; index++)
        {
            registry.Register(Token(index), new nint(index));
            now = now.AddMilliseconds(1);
        }

        registry.Register(Token(5), new nint(5));

        Assert.False(registry.TryResolve(Token(1), out _));
        for (var index = 2; index <= 5; index++)
        {
            Assert.True(registry.TryResolve(Token(index), out _));
        }
    }

    [Fact]
    public void ExpiredTokenCannotResolveOrReplay()
    {
        var now = StartedAt;
        var registry = new EphemeralWindowHandleRegistry(() => now);
        registry.Register(Token(1), new nint(1));

        now += EphemeralWindowHandleRegistry.EntryLifetime;

        Assert.False(registry.TryResolve(Token(1), out _));
        Assert.False(registry.TryTake(Token(1), out _));
    }

    private static string Token(int value) => $"wnd_{value:x32}";
}
