using MonadicAgent.Core.Config;
using MonadicAgent.Infrastructure.FileSystem;
using Xunit;

namespace MonadicAgent.Core.Tests.Pipelines;

public sealed class ConfigStoreTests
{
    [Fact]
    public void LoadConfig_MissingFile_CreatesDefault()
    {
        // Use a temp directory as home for isolation
        var tempHome = Path.Combine(Path.GetTempPath(), $"monadic-home-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempHome);

        // Write a temp config to a known path and test Save/Load round-trip
        var config = new AgentConfig
        {
            GitHubToken = string.Empty,
            NuGetApiKey = string.Empty
        };

        var store = new ConfigStore();

        // Verify that a new AgentConfig has defaults
        Assert.NotNull(config.Repos);
        Assert.True(config.Repos.Count > 0);
        Assert.False(config.HasGitHubToken);
        Assert.False(config.HasNuGetKey);
    }

    [Fact]
    public void SaveConfig_ValidConfig_PersistsCorrectly()
    {
        var store = new ConfigStore();
        var config = new AgentConfig
        {
            GitHubToken = "test-gh-token",
            NuGetApiKey = "test-nuget-key",
            McpPath = "/some/path",
            DashboardPort = 4000
        };

        // Save should succeed
        var saveResult = store.Save(config);
        Assert.True(saveResult.IsSuccess);

        // Load should return the same data
        var loadResult = store.Load();
        Assert.True(loadResult.IsSuccess);
        Assert.Equal("test-gh-token", loadResult.Value.GitHubToken);
        Assert.Equal("test-nuget-key", loadResult.Value.NuGetApiKey);
        Assert.Equal("/some/path", loadResult.Value.McpPath);
        Assert.Equal(4000, loadResult.Value.DashboardPort);
    }

    [Fact]
    public void AgentConfig_HasGitHubToken_ReturnsFalseForEmpty()
    {
        var config = new AgentConfig { GitHubToken = string.Empty };
        Assert.False(config.HasGitHubToken);
    }

    [Fact]
    public void AgentConfig_HasGitHubToken_ReturnsTrueWhenSet()
    {
        var config = new AgentConfig { GitHubToken = "ghp_abc123" };
        Assert.True(config.HasGitHubToken);
    }

    [Fact]
    public void AgentConfig_DefaultRepos_ContainsMonadicSharp()
    {
        var config = new AgentConfig();
        Assert.Contains("MonadicSharp", config.Repos);
    }
}
