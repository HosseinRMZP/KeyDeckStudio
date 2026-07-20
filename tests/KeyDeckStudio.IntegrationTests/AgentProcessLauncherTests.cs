using KeyDeckStudio.App.Services;

namespace KeyDeckStudio.IntegrationTests;

public sealed class AgentProcessLauncherTests
{
    [Fact]
    public void LocateAgentExecutableFindsColocatedPortableAgent()
    {
        var fixtureRoot = Path.Combine(AppContext.BaseDirectory, "launcher-fixtures", Guid.NewGuid().ToString("N"));
        var expectedAgent = Path.Combine(fixtureRoot, "KeyDeckStudio.Agent.exe");

        try
        {
            Directory.CreateDirectory(fixtureRoot);
            File.WriteAllText(expectedAgent, string.Empty);

            var actual = AgentProcessLauncher.LocateAgentExecutable(fixtureRoot);

            Assert.Equal(expectedAgent, actual);
        }
        finally
        {
            if (Directory.Exists(fixtureRoot))
            {
                Directory.Delete(fixtureRoot, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LocateAgentExecutableMirrorsAppOutputPath(bool includesPlatformDirectory)
    {
        var fixtureRoot = Path.Combine(AppContext.BaseDirectory, "launcher-fixtures", Guid.NewGuid().ToString("N"));
        var relativeOutput = includesPlatformDirectory
            ? Path.Combine("x64", "Release", "net10.0-windows")
            : Path.Combine("Release", "net10.0-windows");
        var appDirectory = Path.Combine(fixtureRoot, "KeyDeckStudio.App", relativeOutput);
        var expectedAgent = Path.Combine(
            fixtureRoot,
            "KeyDeckStudio.Agent",
            relativeOutput,
            "KeyDeckStudio.Agent.exe");

        try
        {
            Directory.CreateDirectory(appDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(expectedAgent)!);
            File.WriteAllText(expectedAgent, string.Empty);

            var actual = AgentProcessLauncher.LocateAgentExecutable(appDirectory);

            Assert.Equal(expectedAgent, actual);
        }
        finally
        {
            if (Directory.Exists(fixtureRoot))
            {
                Directory.Delete(fixtureRoot, recursive: true);
            }
        }
    }
}
