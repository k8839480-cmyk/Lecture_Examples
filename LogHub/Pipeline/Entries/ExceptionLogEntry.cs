using LogHub.Pipeline.Visitors;

namespace LogHub.Pipeline.Entries;

public sealed class ExceptionLogEntry : PipelineLogEntry
{
    public string StackTrace { get; init; } = string.Empty;

    public override void Accept(ILogEntryVisitor visitor) => visitor.Visit(this);
}