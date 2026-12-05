using LogHub.Pipeline.Visitors;

namespace LogHub.Pipeline.Entries;

public sealed class MetricLogEntry : PipelineLogEntry
{
    public string MetricName { get; init; } = string.Empty;
    public double Value { get; init; }

    public override void Accept(ILogEntryVisitor visitor) => visitor.Visit(this);
}