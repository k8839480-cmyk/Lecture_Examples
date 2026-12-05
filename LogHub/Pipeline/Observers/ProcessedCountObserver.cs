namespace LogHub.Pipeline.Observers;

public class ProcessedCountObserver : ILogPipelineObserver
{
    public int Count { get; private set; }

    public void OnEntryProcessed(PipelineNotification notification)
    {
        if (notification.Mode == NotificationMode.Pull)
            Count = notification.Source.AcceptedCount;
        else
            Count++;
    }
}