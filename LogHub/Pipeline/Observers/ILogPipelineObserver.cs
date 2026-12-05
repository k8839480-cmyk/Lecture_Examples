namespace LogHub.Pipeline.Observers;

public interface ILogPipelineObserver
{
    void OnEntryProcessed(PipelineNotification notification);
}