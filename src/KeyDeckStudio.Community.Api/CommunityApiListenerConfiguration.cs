using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.Community.Api;

/// <summary>The strict loopback listener configuration result.</summary>
/// <param name="IsValid">Whether every provided setting was accepted.</param>
/// <param name="Port">The single IPv4 loopback port.</param>
public sealed record CommunityApiListenerConfiguration(bool IsValid, int Port);

/// <summary>Loads one versioned port without accepting an address or URL.</summary>
public static class CommunityApiListenerConfigurationLoader
{
    private const string SectionName = "KeyDeckStudio:CommunityApi";

    /// <summary>The repository default for manual health-host execution.</summary>
    public const int DefaultPort = 5080;

    private static readonly HashSet<string> AllowedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Version",
        "ListenPort",
    };

    /// <summary>Loads one bounded port; malformed or unknown input fails closed.</summary>
    /// <param name="configuration">The untrusted host configuration.</param>
    /// <returns>The closed load result.</returns>
    public static CommunityApiListenerConfiguration Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var children = section.GetChildren().ToArray();
        if (children.Length == 0)
        {
            return new CommunityApiListenerConfiguration(true, DefaultPort);
        }

        if (children.Any(child => !AllowedKeys.Contains(child.Key)) ||
            !string.Equals(section["Version"], "1", StringComparison.Ordinal) ||
            !TryReadPort(section["ListenPort"], out var port))
        {
            return new CommunityApiListenerConfiguration(false, DefaultPort);
        }

        return new CommunityApiListenerConfiguration(true, port);
    }

    private static bool TryReadPort(string? value, out int port)
    {
        if (value is null)
        {
            port = DefaultPort;
            return true;
        }

        return int.TryParse(
                value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out port) &&
            port is >= 1024 and <= ushort.MaxValue;
    }
}
