using System;
using LogHub.Pipeline.Visitors;

namespace LogHub.Pipeline.Entries;

public abstract class PipelineLogEntry
{
    public DateTime Date { get; init; } = DateTime.UtcNow;
    public string Severity { get; init; } = "Info";
    public string Unit { get; init; } = "Система";
    public string Message { get; init; } = string.Empty;

    public abstract void Accept(ILogEntryVisitor visitor);
}