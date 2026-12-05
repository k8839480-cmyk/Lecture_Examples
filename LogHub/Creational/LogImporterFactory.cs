using System;
using System.Collections.Generic;
using LogHub.Import;
using LogHub.Models;

namespace LogHub.Creational;

public abstract class LogImporterFactory
{
    public abstract ILogImporter CreateImporter();
}

public sealed class JournaldImporterFactory : LogImporterFactory
{
    private readonly Func<string> _contentProvider;

    public JournaldImporterFactory(Func<string> contentProvider)
    {
        _contentProvider = contentProvider ?? throw new ArgumentNullException(nameof(contentProvider));
    }

    public override ILogImporter CreateImporter() => new JournaldLogImporter(_contentProvider);
}

public sealed class PlainTextImporterFactory : LogImporterFactory
{
    private readonly Func<IEnumerable<string>> _linesProvider;

    public PlainTextImporterFactory(Func<IEnumerable<string>> linesProvider)
    {
        _linesProvider = linesProvider ?? throw new ArgumentNullException(nameof(linesProvider));
    }

    public override ILogImporter CreateImporter() => new PlainTextLogImporter(_linesProvider);
}

public sealed class InMemoryImporterFactory : LogImporterFactory
{
    private readonly IEnumerable<LogRecord> _records;

    public InMemoryImporterFactory(IEnumerable<LogRecord> records)
    {
        _records = records ?? throw new ArgumentNullException(nameof(records));
    }

    public override ILogImporter CreateImporter() => new InMemoryLogImporter(_records);
}

public static class ImporterFactorySelector
{
    public static LogImporterFactory GetFactory(
        string sourceType,
        Func<string>? rawTextProvider = null,
        IEnumerable<LogRecord>? memoryRecords = null)
    {
        return sourceType.Trim().ToLowerInvariant() switch
        {
            "journald" => new JournaldImporterFactory(rawTextProvider ?? (() => string.Empty)),
            "plaintext" => new PlainTextImporterFactory(() =>
                (rawTextProvider?.Invoke() ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries)),
            "inmemory" => new InMemoryImporterFactory(memoryRecords ?? Array.Empty<LogRecord>()),
            _ => throw new ArgumentException($"Неизвестный тип источника: {sourceType}")
        };
    }
}