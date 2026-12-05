using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Visitors;

public interface ILogEntryVisitor
{
    void Visit(SimpleLogEntry entry);
    void Visit(ExceptionLogEntry entry);
    void Visit(MetricLogEntry entry);
}