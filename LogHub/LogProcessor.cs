using System;
using System.Collections.Generic;
using LogHub.Import;
using LogHub.Interfaces;
using LogHub.Models;

namespace LogHub;

public class LogProcessor
{
    private readonly ILogParser? _parser;
    private readonly IEnumerable<ILogSink> _sinks;
    private ILogImporter? _importer;

    public LogProcessor(ILogParser parser, IEnumerable<ILogSink> sinks)
    {
        _parser = parser;
        _sinks = sinks;
    }

    public LogProcessor(ILogImporter importer, IEnumerable<ILogSink> sinks)
    {
        _importer = importer ?? throw new ArgumentNullException(nameof(importer));
        _sinks = sinks ?? throw new ArgumentNullException(nameof(sinks));
    }

    public void SetImporter(ILogImporter importer)
    {
        _importer = importer ?? throw new ArgumentNullException(nameof(importer));
    }

    public IReadOnlyList<LogRecord> ImportAndProcess()
    {
        if (_importer is null)
            throw new InvalidOperationException("Источник импорта (ILogImporter) не задан.");

        var records = _importer.Import();
        foreach (var record in records)
        {
            foreach (var sink in _sinks)
            {
                sink.Emit(record);
            }
        }

        return records;
    }

    public void ProcessLogs(IEnumerable<string> lines, string minSeverity)
    {
        if (_parser is null)
            throw new InvalidOperationException("Парсер (ILogParser) не задан.");

        int written = 0, skipped = 0;
        foreach (var line in lines)
        {
            var record = _parser.Parse(line);
            if (record == null) { skipped++; continue; }

            foreach (var sink in _sinks)
            {
                sink.Emit(record);
            }
            written++;
        }

        Console.WriteLine($"\n[Система] Обработка завершена. Записано: {written}, пропущено: {skipped}");
    }
}