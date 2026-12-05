using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Observers;

public enum NotificationMode
{
    Push,
    Pull
}

public interface IPipelineStateReader
{
    PipelineLogEntry? LastAcceptedEntry { get; }
    string LastFormattedText { get; }
    int AcceptedCount { get; }
}

public sealed record PipelineNotification(
    NotificationMode Mode,
    PipelineLogEntry? Entry,
    string? FormattedText,
    IPipelineStateReader Source);