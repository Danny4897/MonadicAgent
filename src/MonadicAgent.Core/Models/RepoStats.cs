namespace MonadicAgent.Core.Models;

public sealed record RepoStats(
    string Name,
    int Stars,
    string? LastRelease,
    DateTimeOffset UpdatedAt,
    bool CiPassing = true,
    int GreenScore = 100
);
