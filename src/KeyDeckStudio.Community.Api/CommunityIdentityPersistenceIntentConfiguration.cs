using System.Globalization;
using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.Community.Api;

/// <summary>The only reviewed future Community Identity database provider.</summary>
public enum CommunityIdentityPersistenceProvider
{
    /// <summary>A future PostgreSQL adapter; no provider is currently installed or registered.</summary>
    PostgreSql = 0,
}

/// <summary>Non-secret deployment intent for the future Community Identity repository.</summary>
/// <param name="Version">The configuration schema version.</param>
/// <param name="Provider">The fixed reviewed provider.</param>
/// <param name="ConnectionReference">An opaque protected reference, never a connection string.</param>
/// <param name="CommandTimeoutSeconds">The bounded future command timeout.</param>
/// <param name="MaximumPoolSize">The bounded future maximum connection pool size.</param>
public sealed record CommunityIdentityPersistenceIntentConfiguration(
    int Version,
    CommunityIdentityPersistenceProvider Provider,
    ProtectedConfigurationReference? ConnectionReference,
    int CommandTimeoutSeconds,
    int MaximumPoolSize)
{
    /// <summary>The valid unconfigured state used when the section is absent or invalid.</summary>
    public static CommunityIdentityPersistenceIntentConfiguration Disabled { get; } = new(
        Version: CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion,
        Provider: CommunityIdentityPersistenceProvider.PostgreSql,
        ConnectionReference: null,
        CommandTimeoutSeconds: CommunityIdentityPersistenceIntentConfigurationLoader.DefaultCommandTimeoutSeconds,
        MaximumPoolSize: CommunityIdentityPersistenceIntentConfigurationLoader.DefaultMaximumPoolSize);

    /// <summary>Whether an opaque protected connection reference is present.</summary>
    public bool IsConfigured => ConnectionReference is not null;

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityIdentityPersistenceIntentConfiguration)} {{ " +
        $"Provider = {Provider}, ConnectionReference = {(IsConfigured ? "[PRESENT]" : "[MISSING]")}, " +
        $"CommandTimeoutSeconds = {CommandTimeoutSeconds}, MaximumPoolSize = {MaximumPoolSize} }}";
}

/// <summary>The closed result of loading future persistence deployment intent.</summary>
/// <param name="IsValid">Whether every provided value passed strict validation.</param>
/// <param name="Configuration">The validated intent, or the unconfigured default.</param>
public sealed record CommunityIdentityPersistenceIntentLoadResult(
    bool IsValid,
    CommunityIdentityPersistenceIntentConfiguration Configuration);

/// <summary>Loads only non-secret, bounded future PostgreSQL deployment intent.</summary>
public static class CommunityIdentityPersistenceIntentConfigurationLoader
{
    private const string SectionName = "KeyDeckStudio:IdentityPersistence";

    /// <summary>The current deployment-intent configuration version.</summary>
    public const int CurrentVersion = 1;

    /// <summary>The future command timeout used when the optional setting is absent.</summary>
    public const int DefaultCommandTimeoutSeconds = 5;

    /// <summary>The future maximum pool size used when the optional setting is absent.</summary>
    public const int DefaultMaximumPoolSize = 20;

    private static readonly HashSet<string> AllowedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Version",
        "Provider",
        "ConnectionReferenceKind",
        "ConnectionReferenceId",
        "CommandTimeoutSeconds",
        "MaximumPoolSize",
    };

    /// <summary>
    /// Loads strict deployment intent without resolving a reference, loading a provider or opening a connection.
    /// </summary>
    /// <param name="configuration">The untrusted host configuration.</param>
    /// <returns>A closed result. Invalid input returns the unconfigured default.</returns>
    public static CommunityIdentityPersistenceIntentLoadResult Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var children = section.GetChildren().ToArray();
        if (children.Length == 0)
        {
            return Valid(CommunityIdentityPersistenceIntentConfiguration.Disabled);
        }

        if (children.Any(child => !AllowedKeys.Contains(child.Key)) ||
            !string.Equals(section["Version"], "1", StringComparison.Ordinal) ||
            !Enum.TryParse<CommunityIdentityPersistenceProvider>(
                section["Provider"],
                ignoreCase: false,
                out var provider) ||
            !Enum.IsDefined(provider) ||
            !TryReadReference(
                section["ConnectionReferenceKind"],
                section["ConnectionReferenceId"],
                out var connectionReference) ||
            !TryReadBoundedInteger(
                section["CommandTimeoutSeconds"],
                DefaultCommandTimeoutSeconds,
                minimum: 1,
                maximum: 30,
                out var commandTimeoutSeconds) ||
            !TryReadBoundedInteger(
                section["MaximumPoolSize"],
                DefaultMaximumPoolSize,
                minimum: 1,
                maximum: 100,
                out var maximumPoolSize))
        {
            return Invalid();
        }

        return Valid(new CommunityIdentityPersistenceIntentConfiguration(
            CurrentVersion,
            provider,
            connectionReference,
            commandTimeoutSeconds,
            maximumPoolSize));
    }

    private static bool TryReadReference(
        string? kindValue,
        string? referenceId,
        out ProtectedConfigurationReference reference)
    {
        reference = null!;
        if (kindValue is null ||
            referenceId is null ||
            !Enum.TryParse<ProtectedConfigurationReferenceKind>(
                kindValue,
                ignoreCase: false,
                out var kind) ||
            !Enum.IsDefined(kind))
        {
            return false;
        }

        var candidate = new ProtectedConfigurationReference(CurrentVersion, kind, referenceId);
        try
        {
            IdentityStartupGate.Validate(
                IdentityCapabilityConfiguration.Disabled with
                {
                    SigningKeyReference = candidate,
                });
            reference = candidate;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool TryReadBoundedInteger(
        string? value,
        int defaultValue,
        int minimum,
        int maximum,
        out int result)
    {
        if (value is null)
        {
            result = defaultValue;
            return true;
        }

        return int.TryParse(
                value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out result) &&
            result >= minimum &&
            result <= maximum;
    }

    private static CommunityIdentityPersistenceIntentLoadResult Valid(
        CommunityIdentityPersistenceIntentConfiguration configuration) =>
        new(true, configuration);

    private static CommunityIdentityPersistenceIntentLoadResult Invalid() =>
        new(false, CommunityIdentityPersistenceIntentConfiguration.Disabled);
}

internal static class CommunityIdentityPersistenceIntentValidator
{
    public static bool IsValid(CommunityIdentityPersistenceIntentConfiguration intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.Version != CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion ||
            intent.Provider != CommunityIdentityPersistenceProvider.PostgreSql ||
            intent.ConnectionReference is null ||
            intent.CommandTimeoutSeconds is < 1 or > 30 ||
            intent.MaximumPoolSize is < 1 or > 100)
        {
            return false;
        }

        try
        {
            IdentityStartupGate.Validate(
                IdentityCapabilityConfiguration.Disabled with
                {
                    SigningKeyReference = intent.ConnectionReference,
                });
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
