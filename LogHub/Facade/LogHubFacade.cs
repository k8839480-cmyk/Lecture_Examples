using System;
using System.Collections.Generic;
using LogHub.Creational;
using LogHub.Interfaces;
using LogHub.Models;
using LogHub.Pipeline.Entries;
using LogHub.Structural;

namespace LogHub;

public sealed class LogHubRunConfig
{
    public string SourceType { get; init; } = "journald";
    public string RawInput { get; init; } = string.Empty;
    public IEnumerable<LogRecord>? MemoryRecords { get; init; }
    public string MinSeverity { get; init; } = "Info";
    public string? ExcludeKeyword { get; init; }
    public ILogSink? CustomSink { get; init; }
}

public sealed class LogHubRunSummary
{
    public int ImportedCount { get; init; }
    public int ProcessedCount { get; init; }
    public IReadOnlyList<LogRecord> AcceptedRecords { get; init; } = Array.Empty<LogRecord>();
}

// Фасад — единственная точка входа в систему LogHub
public static class LogHubRunner
{
    public static LogHubRunSummary Run(LogHubRunConfig? config = null)
    {
        config ??= new LogHubRunConfig();

        var factory = ImporterFactorySelector.GetFactory(
            config.SourceType,
            () => config.RawInput,
            config.MemoryRecords);
        var importer = factory.CreateImporter();

        var envFactory = new DevelopmentFactory();
        var storage = envFactory.CreateStorage();
        var formatter = envFactory.CreateFormatter();
        var sink = config.CustomSink ?? envFactory.CreateSink(formatter, storage);

        var bundle = new FluentPipelineBuilder()
            .FromMemory(importer.Import())
            .FilterBySeverity(config.MinSeverity)
            .WriteTo(sink)
            .Build();

        ILogFilterRule rule = new SeverityAtLeast(config.MinSeverity);
        if (!string.IsNullOrWhiteSpace(config.ExcludeKeyword))
            rule = new AndRule(rule, new NotRule(new MessageContains(config.ExcludeKeyword)));

        var imported = bundle.Importer.Import();
        var accepted = new List<LogRecord>();

        foreach (var rec in imported)
        {
            if (!rule.IsMatch(rec))
                continue;

            var entry = new SimpleLogEntry
            {
                Date = rec.Date,
                Severity = rec.Severity,
                Unit = rec.Unit,
                Message = rec.Message
            };

            if (bundle.Pipeline.Process(entry))
            {
                foreach (var s in bundle.Sinks)
                    s.Emit(rec);
                accepted.Add(rec);
            }
        }

        return new LogHubRunSummary
        {
            ImportedCount = imported.Count,
            ProcessedCount = accepted.Count,
            AcceptedRecords = accepted.AsReadOnly()
        };
    }
}