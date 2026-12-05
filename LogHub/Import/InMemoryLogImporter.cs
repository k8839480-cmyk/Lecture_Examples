using System;
using System.Collections.Generic;
using System.Linq;
using LogHub.Models;

namespace LogHub.Import;

public class InMemoryLogImporter : BaseLogImporter
{
    private readonly IEnumerable<LogRecord> _sourceRecords;

    public InMemoryLogImporter(IEnumerable<LogRecord> sourceRecords)
    {
        _sourceRecords = sourceRecords ?? throw new ArgumentNullException(nameof(sourceRecords));
    }

    public override string SourceName => "InMemory";

    protected override IEnumerable<string> ReadRawEntries()
    {
        return _sourceRecords.Select(r => $"{r.Date:O}|{r.Severity}|{r.Unit}|{r.Message}");
    }

    protected override bool TryParseEntry(string rawEntry, out LogRecord? record)
    {
        record = null;
        var parts = rawEntry.Split('|', 4);
        if (parts.Length < 4 || !DateTime.TryParse(parts[0], out var date))
            return false;

        record = new LogRecord
        {
            Date = date,
            Severity = parts[1],
            Unit = parts[2],
            Message = parts[3]
        };
        return true;
    }
}