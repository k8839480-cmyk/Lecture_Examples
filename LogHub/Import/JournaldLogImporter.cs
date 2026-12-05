using System;
using System.Collections.Generic;
using System.Linq;
using LogHub.Models;

namespace LogHub.Import;

public class JournaldLogImporter : BaseLogImporter
{
    private readonly Func<string> _contentProvider;

    public JournaldLogImporter(Func<string> contentProvider)
    {
        _contentProvider = contentProvider ?? throw new ArgumentNullException(nameof(contentProvider));
    }

    public override string SourceName => "JournaldExport";

    protected override IEnumerable<string> ReadRawEntries()
    {
        var content = _contentProvider();
        if (string.IsNullOrWhiteSpace(content))
            return Enumerable.Empty<string>();

        return content
            .Replace("\r\n", "\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    protected override bool TryParseEntry(string rawEntry, out LogRecord? record)
    {
        record = null;
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in rawEntry.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = line.IndexOf('=');
            if (idx <= 0)
                return false; // Повреждённая строка без пары КЛЮЧ=ЗНАЧЕНИЕ

            var key = line[..idx].Trim();
            var value = line[(idx + 1)..].Trim();
            fields[key] = value;
        }

        if (!fields.TryGetValue("MESSAGE", out var message))
            return false;

        var severity = "Info";
        if (fields.TryGetValue("PRIORITY", out var prioStr))
        {
            if (!int.TryParse(prioStr, out var prio) || prio < 0 || prio > 7)
                return false;

            severity = prio switch
            {
                0 or 1 or 2 => "Critical",
                3 => "Error",
                4 => "Warning",
                5 or 6 => "Info",
                _ => "Debug"
            };
        }

        fields.TryGetValue("_SYSTEMD_UNIT", out var unit);

        var date = DateTime.UtcNow;
        if (fields.TryGetValue("__REALTIME_TIMESTAMP", out var tsStr) && long.TryParse(tsStr, out var usec))
        {
            date = DateTimeOffset.FromUnixTimeMilliseconds(usec / 1000).UtcDateTime;
        }

        record = new LogRecord
        {
            Date = date,
            Severity = severity,
            Unit = unit ?? string.Empty,
            Message = message
        };
        return true;
    }

    // Переопределение хука: отсекаем записи без юнита или с пустым сообщением
    protected override bool ValidateRecord(LogRecord record)
    {
        return !string.IsNullOrWhiteSpace(record.Unit)
               && !string.IsNullOrWhiteSpace(record.Message);
    }
}