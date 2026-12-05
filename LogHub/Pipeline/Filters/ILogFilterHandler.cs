using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Filters;

public interface ILogFilterHandler
{
    ILogFilterHandler SetNext(ILogFilterHandler next);
    bool Handle(PipelineLogEntry entry);
}