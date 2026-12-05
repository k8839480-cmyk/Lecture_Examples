using System.Collections.Generic;
using System.Linq;
using LogHub.Pipeline.Entries;
using LogHub.Pipeline.Filters;
using LogHub.Pipeline.Mediator;
using LogHub.Pipeline.Observers;
using LogHub.Pipeline.Visitors;

namespace LogHub.Pipeline;

public class LogProcessingPipeline : IPipelineStateReader
{
    private readonly ILogFilterHandler? _filterHead;
    private readonly List<ILogEntryVisitor> _visitors = new();
    private readonly List<ILogPipelineObserver> _observers = new();
    private readonly TextFormattingVisitor _formatter = new();
    private readonly NotificationMode _notificationMode;
    private readonly IPipelineMediator? _mediator;
    private readonly int _overloadLimit;

    public LogProcessingPipeline(
        ILogFilterHandler? filterHead = null,
        NotificationMode notificationMode = NotificationMode.Push,
        IPipelineMediator? mediator = null,
        int overloadLimit = 100)
    {
        _filterHead = filterHead;
        _notificationMode = notificationMode;
        _mediator = mediator;
        _overloadLimit = overloadLimit;
    }

    public PipelineLogEntry? LastAcceptedEntry { get; private set; }
    public string LastFormattedText { get; private set; } = string.Empty;
    public int AcceptedCount { get; private set; }

    public void AddVisitor(ILogEntryVisitor visitor) => _visitors.Add(visitor);

    public void Subscribe(ILogPipelineObserver observer)
    {
        if (!_observers.Contains(observer))
            _observers.Add(observer);
    }

    public void Unsubscribe(ILogPipelineObserver observer) => _observers.Remove(observer);

    public void ProcessBatch(IEnumerable<PipelineLogEntry> entries)
    {
        var batch = entries.ToList();
        if (batch.Count >= _overloadLimit)
            _mediator?.NotifyOverload(this, batch.Count);

        foreach (var entry in batch)
            Process(entry);

        if (batch.Count >= _overloadLimit)
            _mediator?.NotifyNormalLoad(this);
    }

    public bool Process(PipelineLogEntry entry)
    {
        // 1. Цепочка обязанностей (если null — цепочка пуста и пропускает все записи)
        if (_filterHead is not null && !_filterHead.Handle(entry))
            return false;

        // 2. Посетители (двойная диспетчеризация)
        entry.Accept(_formatter);
        foreach (var visitor in _visitors)
            entry.Accept(visitor);

        AcceptedCount++;
        LastAcceptedEntry = entry;
        LastFormattedText = _formatter.FormattedText;

        // 3. Наблюдатели (Push/Pull + изоляция исключений)
        var notification = _notificationMode == NotificationMode.Push
            ? new PipelineNotification(NotificationMode.Push, entry, LastFormattedText, this)
            : new PipelineNotification(NotificationMode.Pull, null, null, this);

        foreach (var observer in _observers.ToArray())
        {
            try
            {
                observer.OnEntryProcessed(notification);
            }
            catch
            {
                // Ошибка в одном подписчике не прерывает уведомление остальных
            }
        }

        return true;
    }
}