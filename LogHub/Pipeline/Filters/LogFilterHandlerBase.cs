using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Filters;

public abstract class LogFilterHandlerBase : ILogFilterHandler
{
    private ILogFilterHandler? _next;

    public ILogFilterHandler SetNext(ILogFilterHandler next)
    {
        _next = next;
        return next;
    }

    public bool Handle(PipelineLogEntry entry)
    {
        if (!ShouldPass(entry))
            return false;

        return _next is null || _next.Handle(entry);
    }

    protected abstract bool ShouldPass(PipelineLogEntry entry);
}