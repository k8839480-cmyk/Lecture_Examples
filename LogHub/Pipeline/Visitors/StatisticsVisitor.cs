using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Visitors;

public class StatisticsVisitor : ILogEntryVisitor
{
    public int SimpleCount { get; private set; }
    public int ExceptionCount { get; private set; }
    public int MetricCount { get; private set; }
    public int TotalCount => SimpleCount + ExceptionCount + MetricCount;

    public void Visit(SimpleLogEntry entry) => SimpleCount++;

    public void Visit(ExceptionLogEntry entry) => ExceptionCount++;

    public void Visit(MetricLogEntry entry) => MetricCount++;
}