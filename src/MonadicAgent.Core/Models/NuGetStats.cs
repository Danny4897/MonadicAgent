namespace MonadicAgent.Core.Models;

public sealed record NuGetStats(
    string PackageId,
    long TotalDownloads,
    string LatestVersion
);
