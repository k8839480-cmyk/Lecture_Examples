using System;
using System.Collections.Generic;
using System.Diagnostics;
using LogHub.Interfaces;
using LogHub.Models;

namespace LogHub.Structural;

public abstract class LogSinkDecoratorBase : ILogSink, IDisposable
{
    protected readonly ILogSink InnerSink;

    protected LogSinkDecoratorBase(ILogSink innerSink)
    {
        InnerSink = innerSink ?? throw new ArgumentNullException(nameof(innerSink));
    }

    public abstract void Emit(LogRecord record);

    public virtual void Dispose()
    {
        if (InnerSink is IDisposable disposable)
            disposable.Dispose();
    }
}

// 1. Замер времени записи
public sealed class TimingSinkDecorator : LogSinkDecoratorBase
{
    private readonly List<string>? _traceLog;
    public List<TimeSpan> RecordedDurations { get; } = new();

    public TimingSinkDecorator(ILogSink innerSink, List<string>? traceLog = null)
        : base(innerSink)
    {
        _traceLog = traceLog;
    }

    public override void Emit(LogRecord record)
    {
        _traceLog?.Add("Timing:Start");
        var sw = Stopwatch.StartNew();
        try
        {
            InnerSink.Emit(record);
        }
        finally
        {
            sw.Stop();
            RecordedDurations.Add(sw.Elapsed);
            _traceLog?.Add("Timing:End");
        }
    }
}

// 2. Повтор при ошибке
public sealed class RetrySinkDecorator : LogSinkDecoratorBase
{
    private readonly int _maxAttempts;
    private readonly List<string>? _traceLog;
    public int RetryCount { get; private set; }

    public RetrySinkDecorator(ILogSink innerSink, int maxAttempts = 3, List<string>? traceLog = null)
        : base(innerSink)
    {
        _maxAttempts = maxAttempts;
        _traceLog = traceLog;
    }

    public override void Emit(LogRecord record)
    {
        for (int attempt = 1; attempt <= _maxAttempts; attempt++)
        {
            try
            {
                _traceLog?.Add($"Retry:Attempt{attempt}");
                InnerSink.Emit(record);
                return;
            }
            catch when (attempt < _maxAttempts)
            {
                RetryCount++;
            }
        }
    }
}

// 3. Буферизация с обязательным сбросом неполной порции при Flush / Dispose
public sealed class BufferingSinkDecorator : LogSinkDecoratorBase
{
    private readonly int _batchSize;
    private readonly List<LogRecord> _buffer = new();
    private readonly List<string>? _traceLog;

    public BufferingSinkDecorator(ILogSink innerSink, int batchSize, List<string>? traceLog = null)
        : base(innerSink)
    {
        _batchSize = batchSize > 0 ? batchSize : throw new ArgumentOutOfRangeException(nameof(batchSize));
        _traceLog = traceLog;
    }

    public int BufferedCount => _buffer.Count;

    public override void Emit(LogRecord record)
    {
        _traceLog?.Add("Buffer:Add");
        _buffer.Add(record);
        if (_buffer.Count >= _batchSize)
            Flush();
    }

    public void Flush()
    {
        if (_buffer.Count == 0) return;

        _traceLog?.Add($"Buffer:Flush({_buffer.Count})");
        foreach (var item in _buffer)
        {
            InnerSink.Emit(item);
        }
        _buffer.Clear();
    }

    public override void Dispose()
    {
        Flush();
        base.Dispose();
    }
}