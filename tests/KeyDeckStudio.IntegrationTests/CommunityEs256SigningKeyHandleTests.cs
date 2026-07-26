using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityEs256SigningKeyHandleTests
{
    [Fact]
    public void ExactKeySignsFixedWidthP1363AndOwnsImportedKey()
    {
        using var original = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var secret = Secret(original.ExportPkcs8PrivateKey());
        var result = CommunityEs256SigningKeyHandle.Create(secret);
        secret.Dispose();
        using var handle = Assert.IsType<CommunityEs256SigningKeyHandle>(result.Handle);
        var input = Encoding.ASCII.GetBytes("header.payload");
        var signature = new byte[CommunityEs256SigningKeyHandle.SignatureSizeBytes];

        var written = handle.Sign(input, signature);

        Assert.True(result.IsValid);
        Assert.Equal(CommunityEs256SigningKeyBuildFailure.None, result.Failure);
        Assert.Equal(64, written);
        Assert.True(original.VerifyData(
            input,
            signature,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        Assert.True(handle.Verify(input, signature));
        signature[0] ^= 0x01;
        Assert.False(handle.Verify(input, signature));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(16385)]
    public void UnboundedSigningInputIsRejected(int length)
    {
        using var handle = ValidHandle();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            handle.Sign(
                new byte[length],
                new byte[CommunityEs256SigningKeyHandle.SignatureSizeBytes]));
    }

    [Fact]
    public void ShortDestinationIsRejectedBeforeSigning()
    {
        using var handle = ValidHandle();

        Assert.Throws<ArgumentException>(() =>
            handle.Sign("input"u8, new byte[63]));
    }

    [Fact]
    public void VerificationRequiresBoundedInputAndExactSignatureWidth()
    {
        using var handle = ValidHandle();

        Assert.False(handle.Verify("input"u8, new byte[63]));
        Assert.False(handle.Verify("input"u8, new byte[65]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            handle.Verify([], new byte[64]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            handle.Verify(new byte[16385], new byte[64]));
    }

    [Fact]
    public void OtherCurveMalformedAndDisposedPayloadsFailClosed()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        using var otherSecret = Secret(other.ExportPkcs8PrivateKey());
        using var malformed = Secret("not-a-key"u8.ToArray());
        var disposed = Secret("disposed"u8.ToArray());
        disposed.Dispose();

        AssertInvalid(otherSecret);
        AssertInvalid(malformed);
        AssertInvalid(disposed);
    }

    [Fact]
    public void DisposedHandleRejectsUseAndDiagnosticsRemainNonSecret()
    {
        var handle = ValidHandle();
        handle.Dispose();

        Assert.True(handle.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() =>
            handle.Sign(
                "input"u8,
                new byte[CommunityEs256SigningKeyHandle.SignatureSizeBytes]));
        Assert.Contains("Disposed", handle.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Private", handle.ToString(), StringComparison.Ordinal);
    }

    private static CommunityEs256SigningKeyHandle ValidHandle()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var secret = Secret(key.ExportPkcs8PrivateKey());
        return Assert.IsType<CommunityEs256SigningKeyHandle>(
            CommunityEs256SigningKeyHandle.Create(secret).Handle);
    }

    private static ProtectedConfigurationSecret Secret(byte[] payload)
    {
        try
        {
            return ProtectedConfigurationSecret.Create(payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    private static void AssertInvalid(ProtectedConfigurationSecret secret)
    {
        var result = CommunityEs256SigningKeyHandle.Create(secret);
        Assert.False(result.IsValid);
        Assert.Equal(
            CommunityEs256SigningKeyBuildFailure.InvalidPayload,
            result.Failure);
        Assert.Null(result.Handle);
        Assert.Contains("[MISSING]", result.ToString(), StringComparison.Ordinal);
    }
}
