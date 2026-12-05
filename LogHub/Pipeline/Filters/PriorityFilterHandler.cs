using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Filters;

public class PriorityFilterHandler : LogFilterHandlerBase
{
    private readonly int _minRank;

    public PriorityFilterHandler(string minSeverity)
    {
        _minRank = GetSeverityRank(minSeverity);
    }

    protected override bool ShouldPass(PipelineLogEntry entry)
        => GetSeverityRank(entry.Severity) >= _minRank;

    private static int GetSeverityRank(string severity) => severity.ToLowerInvariant() switch
    {
        "debug" => 0,
        "info" or "notice" => 1,
        "warning" => 2,
        "error" => 3,
        "critical" or "alert" or "emergency" => 4,
        _ => 0
    };
}