using System;

namespace LogHub.Pipeline.Mediator;

public interface IPipelineMediator
{
    void NotifyOverload(object sender, int batchSize);
    void NotifyNormalLoad(object sender);
}

public interface IPausableImporter
{
    bool IsPaused { get; }
    void Pause();
    void Resume();
}

public class BackpressureMediator : IPipelineMediator
{
    private readonly IPausableImporter _importer;
    private readonly int _threshold;

    public BackpressureMediator(IPausableImporter importer, int threshold)
    {
        _importer = importer ?? throw new ArgumentNullException(nameof(importer));
        _threshold = threshold;
    }

    public void NotifyOverload(object sender, int batchSize)
    {
        if (batchSize >= _threshold && !_importer.IsPaused)
            _importer.Pause();
    }

    public void NotifyNormalLoad(object sender)
    {
        if (_importer.IsPaused)
            _importer.Resume();
    }
}