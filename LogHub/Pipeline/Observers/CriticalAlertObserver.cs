using System;
using System.Collections.Generic;
using LogHub.Pipeline.Entries;

namespace LogHub.Pipeline.Observers;

public class CriticalAlertObserver : ILogPipelineObserver
{
    public List<PipelineLogEntry> Alerts { get; } = new();

    public void OnEntryProcessed(PipelineNotification notification)
    {
        var entry = notification.Mode == NotificationMode.Push
            ? notification.Entry
            : notification.Source.LastAcceptedEntry;

        if (entry is not null && string.Equals(entry.Severity, "Critical", StringComparison.OrdinalIgnoreCase))
        {
            Alerts.Add(entry);
        }
    }
}