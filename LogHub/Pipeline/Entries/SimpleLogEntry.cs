using LogHub.Pipeline.Visitors;

namespace LogHub.Pipeline.Entries;

public sealed class SimpleLogEntry : PipelineLogEntry
{
    public override void Accept(ILogEntryVisitor visitor) => visitor.Visit(this);
}