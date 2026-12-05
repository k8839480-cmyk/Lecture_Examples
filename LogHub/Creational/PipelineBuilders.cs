using System;
using System.Collections.Generic;
using LogHub.Import;
using LogHub.Interfaces;
using LogHub.Models;
using LogHub.Pipeline;
using LogHub.Pipeline.Filters;

namespace LogHub.Creational;

public sealed class BuiltPipelineBundle
{
    public required ILogImporter Importer { get; init; }
    public required LogProcessingPipeline Pipeline { get; init; }
    public required IReadOnlyList<ILogSink> Sinks { get; init; }
    public string MinSeverity { get; init; } = "Info";
}

// 1. Классический строитель + Директор
public interface IPipelineBuilder
{
    void SetSource(ILogImporter importer);
    void SetSeverityFilter(string minSeverity);
    void AddSink(ILogSink sink);
    BuiltPipelineBundle GetResult();
}

public sealed class StandardPipelineBuilder : IPipelineBuilder
{
    private ILogImporter? _importer;
    private string? _minSeverity;
    private readonly List<ILogSink> _sinks = new();

    public void SetSource(ILogImporter importer) => _importer = importer;
    public void SetSeverityFilter(string minSeverity) => _minSeverity = minSeverity;
    public void AddSink(ILogSink sink) => _sinks.Add(sink);

    public BuiltPipelineBundle GetResult()
    {
        if (_importer is null)
            throw new InvalidOperationException("Не задан обязательный шаг сборки: источник логов (Importer).");
        if (_sinks.Count == 0)
            throw new InvalidOperationException("Не задан обязательный шаг сборки: ни одного приёмника (Sink).");

        var severity = _minSeverity ?? "Info";
        var filter = new PriorityFilterHandler(severity);
        var pipeline = new LogProcessingPipeline(filter);

        return new BuiltPipelineBundle
        {
            Importer = _importer,
            Pipeline = pipeline,
            Sinks = _sinks.AsReadOnly(),
            MinSeverity = severity
        };
    }
}

public sealed class PipelineDirector
{
    private readonly IPipelineBuilder _builder;

    public PipelineDirector(IPipelineBuilder builder)
    {
        _builder = builder ?? throw new ArgumentNullException(nameof(builder));
    }

    public BuiltPipelineBundle BuildDefault(ILogImporter importer, ILogSink defaultSink)
    {
        _builder.SetSource(importer);
        _builder.SetSeverityFilter("Warning");
        _builder.AddSink(defaultSink);
        return _builder.GetResult();
    }
}

// 2. Fluent-строитель
public sealed class FluentPipelineBuilder
{
    private ILogImporter? _importer;
    private string? _minSeverity;
    private readonly List<ILogSink> _sinks = new();

    public FluentPipelineBuilder FromJournald(Func<string> provider)
    {
        _importer = new JournaldLogImporter(provider);
        return this;
    }

    public FluentPipelineBuilder FromMemory(IEnumerable<LogRecord> records)
    {
        _importer = new InMemoryLogImporter(records);
        return this;
    }

    public FluentPipelineBuilder FilterBySeverity(string minSeverity)
    {
        _minSeverity = minSeverity;
        return this;
    }

    public FluentPipelineBuilder WriteTo(ILogSink sink)
    {
        _sinks.Add(sink ?? throw new ArgumentNullException(nameof(sink)));
        return this;
    }

    public BuiltPipelineBundle Build()
    {
        if (_importer is null)
            throw new InvalidOperationException("Невозможно собрать конвейер: не указан источник логов.");
        if (_sinks.Count == 0)
            throw new InvalidOperationException("Невозможно собрать конвейер: не добавлен ни один приёмник.");

        var severity = _minSeverity ?? "Info";
        var filter = new PriorityFilterHandler(severity);
        var pipeline = new LogProcessingPipeline(filter);

        return new BuiltPipelineBundle
        {
            Importer = _importer,
            Pipeline = pipeline,
            Sinks = _sinks.AsReadOnly(),
            MinSeverity = severity
        };
    }
}