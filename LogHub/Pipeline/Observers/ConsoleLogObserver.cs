using System;

namespace LogHub.Pipeline.Observers;

public class ConsoleLogObserver : ILogPipelineObserver
{
    private readonly Action<string> _output;

    public ConsoleLogObserver(Action<string>? output = null)
    {
        _output = output ?? Console.WriteLine;
    }

    public void OnEntryProcessed(PipelineNotification notification)
    {
        var text = notification.Mode == NotificationMode.Push
            ? notification.FormattedText
            : notification.Source.LastFormattedText;

        if (!string.IsNullOrEmpty(text))
            _output(text);
    }
}