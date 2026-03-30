namespace MonadicAgent.Core.Models;

public sealed record ReleaseContext(
    string RepoPath,
    string RepoName,
    string CurrentVersion,
    string? NewVersion = null,
    bool DryRun = false,
    bool SkipTests = false
)
{
    public ReleaseContext WithNewVersion(string version) => this with { NewVersion = version };
}

public sealed record StatusReport(
    DateTimeOffset GeneratedAt,
    IReadOnlyList<RepoStats> Repos,
    IReadOnlyList<NuGetStats> NuGetPackages,
    int AverageGreenScore,
    bool AllCiPassing,
    bool McpOnline,
    bool IsMockData = false
);
