using System;
using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Filters;

public class AgeFilterHandler : LogFilterHandlerBase
{
    private readonly TimeSpan _maxAge;
    private readonly Func<DateTime> _nowProvider;

    public AgeFilterHandler(TimeSpan maxAge, Func<DateTime>? nowProvider = null)
    {
        _maxAge = maxAge;
        _nowProvider = nowProvider ?? (() => DateTime.UtcNow);
    }

    protected override bool ShouldPass(PipelineLogEntry entry)
        => (_nowProvider() - entry.Date) <= _maxAge;
}