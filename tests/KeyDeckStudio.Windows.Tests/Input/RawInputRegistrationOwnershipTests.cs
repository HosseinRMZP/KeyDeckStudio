using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Windows.Tests.Input;

public sealed class RawInputRegistrationOwnershipTests
{
    [Fact]
    public void AcquireRejectsSecondOwnerUntilFirstReleases()
    {
        var first = new object();
        var second = new object();
        RawInputRegistrationOwnership.Acquire(first);

        try
        {
            var error = Assert.Throws<InvalidOperationException>(
                () => RawInputRegistrationOwnership.Acquire(second));
            Assert.Contains("one Raw Input keyboard source", error.Message, StringComparison.Ordinal);
        }
        finally
        {
            RawInputRegistrationOwnership.Release(first);
        }

        RawInputRegistrationOwnership.Acquire(second);
        RawInputRegistrationOwnership.Release(second);
    }
}
