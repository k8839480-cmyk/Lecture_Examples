using System.Collections.Generic;
using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Filters;

public class DuplicateFilterHandler : LogFilterHandlerBase
{
    private readonly HashSet<string> _seen = new();

    protected override bool ShouldPass(PipelineLogEntry entry)
    {
        var key = $"{entry.Unit}|{entry.Severity}|{entry.Message}";
        return _seen.Add(key);
    }
}