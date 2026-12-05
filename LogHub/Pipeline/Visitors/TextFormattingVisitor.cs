using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Visitors;

public class TextFormattingVisitor : ILogEntryVisitor
{
    public string FormattedText { get; private set; } = string.Empty;

    public void Visit(SimpleLogEntry entry)
    {
        FormattedText = $"{entry.Date:yyyy-MM-dd HH:mm:ss} [{entry.Severity}] [{entry.Unit}] {entry.Message}";
    }

    public void Visit(ExceptionLogEntry entry)
    {
        FormattedText = $"{entry.Date:yyyy-MM-dd HH:mm:ss} [{entry.Severity}] [{entry.Unit}] EXCEPTION: {entry.Message}\n{entry.StackTrace}";
    }

    public void Visit(MetricLogEntry entry)
    {
        FormattedText = $"{entry.Date:yyyy-MM-dd HH:mm:ss} [{entry.Severity}] [{entry.Unit}] METRIC {entry.MetricName}={entry.Value}";
    }
}