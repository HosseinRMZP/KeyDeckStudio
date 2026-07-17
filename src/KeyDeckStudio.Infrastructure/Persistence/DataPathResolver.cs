namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Resolves KeyDeck Studio's private local data paths.</summary>
public sealed class DataPathResolver
{
    private readonly string? configuredRoot;

    /// <summary>The environment override used by tests and portable development runs.</summary>
    public const string DataRootEnvironmentVariable = "KEYDECKSTUDIO_DATA_ROOT";

    /// <summary>Captures the process-local data-root configuration.</summary>
    public DataPathResolver()
    {
        var candidate = Environment.GetEnvironmentVariable(DataRootEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(candidate))
        {
            configuredRoot = null;
            return;
        }

        candidate = candidate.Trim();
        if (!Path.IsPathFullyQualified(candidate))
        {
            throw new InvalidOperationException(
                $"{DataRootEnvironmentVariable} must be an absolute path.");
        }

        configuredRoot = Path.GetFullPath(candidate);
    }

    /// <summary>Gets the root data directory, creating it when needed.</summary>
    public string GetDataRoot()
    {
        var root = string.IsNullOrWhiteSpace(configuredRoot)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "KeyDeckStudio")
            : configuredRoot;

        Directory.CreateDirectory(root);
        return root;
    }

    /// <summary>Gets the SQLite database path.</summary>
    public string GetDatabasePath() => Path.Combine(GetDataRoot(), "keydeckstudio.db");

    /// <summary>Gets the rolling log directory.</summary>
    public string GetLogDirectory()
    {
        var path = Path.Combine(GetDataRoot(), "logs");
        Directory.CreateDirectory(path);
        return path;
    }
}
