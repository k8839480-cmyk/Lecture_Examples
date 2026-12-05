using System;
using System.Collections.Generic;
using LogHub.Models;

namespace LogHub.Import;

public class PlainTextLogImporter : BaseLogImporter
{
    private readonly Func<IEnumerable<string>> _linesProvider;

    public PlainTextLogImporter(Func<IEnumerable<string>> linesProvider)
    {
        _linesProvider = linesProvider ?? throw new ArgumentNullException(nameof(linesProvider));
    }

    public override string SourceName => "PlainText";

    protected override IEnumerable<string> ReadRawEntries() => _linesProvider();

    protected override bool TryParseEntry(string rawEntry, out LogRecord? record)
    {
        record = null;
        // Формат: [2026-11-15T10:00:00Z] [Error] [nginx.service] Upstream timeout
        var parts = rawEntry.Split(']', 4, StringSplitOptions.TrimEntries);
        if (parts.Length < 4)
            return false;

        var datePart = parts[0].TrimStart('[');
        var severityPart = parts[1].TrimStart('[');
        var unitPart = parts[2].TrimStart('[');
        var messagePart = parts[3];

        if (!DateTime.TryParse(datePart, out var date))
            return false;

        record = new LogRecord
        {
            Date = date,
            Severity = severityPart,
            Unit = unitPart,
            Message = messagePart
        };
        return true;
    }
}