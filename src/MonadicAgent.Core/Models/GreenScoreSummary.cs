namespace MonadicAgent.Core.Models;

public sealed record GreenScoreSummary(
    string RepoName,
    int Score,
    int ErrorCount,
    int WarningCount,
    int InfoCount
)
{
    public bool MeetsThreshold(int threshold = 85) => Score >= threshold;
}
