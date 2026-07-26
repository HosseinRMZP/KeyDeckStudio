using System.Runtime.InteropServices;
using System.Security.Cryptography;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Resolves only namespaced generic credentials owned by the current Windows user.
/// </summary>
public sealed class WindowsCredentialManagerProtectedReferenceResolver :
    IProtectedConfigurationReferenceResolver
{
    private const string TargetPrefix = "KeyDeckStudio/";
    private readonly IWindowsCredentialSecretReader reader;

    /// <summary>Creates a read-only resolver over Windows Credential Manager.</summary>
    public WindowsCredentialManagerProtectedReferenceResolver()
        : this(WindowsCredentialSecretReader.Instance)
    {
    }

    internal WindowsCredentialManagerProtectedReferenceResolver(
        IWindowsCredentialSecretReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        this.reader = reader;
    }

    /// <inheritdoc />
    public ValueTask<ProtectedConfigurationSecret?> ResolveAsync(
        ProtectedConfigurationReference reference,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ValidateReference(reference);
        cancellationToken.ThrowIfCancellationRequested();
        if (reference.Kind is not ProtectedConfigurationReferenceKind.ManagedSecretStore ||
            !OperatingSystem.IsWindows())
        {
            return ValueTask.FromResult<ProtectedConfigurationSecret?>(null);
        }

        var temporary = reader.ReadGenericCredential(TargetPrefix + reference.ReferenceId);
        if (temporary is null)
        {
            return ValueTask.FromResult<ProtectedConfigurationSecret?>(null);
        }

        try
        {
            ProtectedConfigurationSecret? secret;
            try
            {
                secret = ProtectedConfigurationSecret.Create(temporary);
            }
            catch (ArgumentOutOfRangeException)
            {
                secret = null;
            }

            return ValueTask.FromResult(secret);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
        }
    }

    private static void ValidateReference(ProtectedConfigurationReference reference)
    {
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = reference,
            });
    }
}

internal interface IWindowsCredentialSecretReader
{
    byte[]? ReadGenericCredential(string targetName);
}

internal sealed class WindowsCredentialSecretReader : IWindowsCredentialSecretReader
{
    private const uint GenericCredentialType = 1;

    private WindowsCredentialSecretReader()
    {
    }

    public static WindowsCredentialSecretReader Instance { get; } = new();

    public byte[]? ReadGenericCredential(string targetName)
    {
        if (!CredRead(targetName, GenericCredentialType, 0, out var credentialPointer))
        {
            return null;
        }

        try
        {
            var credential = Marshal.PtrToStructure<NativeCredential>(credentialPointer);
            if (credential.CredentialBlob == IntPtr.Zero ||
                credential.CredentialBlobSize is 0 or > 4096)
            {
                return null;
            }

            var result = new byte[credential.CredentialBlobSize];
            Marshal.Copy(credential.CredentialBlob, result, 0, result.Length);
            return result;
        }
        finally
        {
            CredFree(credentialPointer);
        }
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(
        string target,
        uint type,
        uint flags,
        out IntPtr credential);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr credential);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeCredential
    {
        public uint Flags;
        public uint Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }
}
