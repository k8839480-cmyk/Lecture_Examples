using System.Collections.Generic;
using LogHub.Models;

namespace LogHub.Import;

public abstract class BaseLogImporter : ILogImporter
{
    public abstract string SourceName { get; }

    // Шаблонный метод — строго невиртуальный
    public IReadOnlyList<LogRecord> Import()
    {
        OpenSource();
        try
        {
            var rawEntries = ReadRawEntries();
            var records = new List<LogRecord>();

            foreach (var raw in rawEntries)
            {
                if (TryParseEntry(raw, out var record) && record is not null && ValidateRecord(record))
                {
                    records.Add(record);
                }
            }

            return records;
        }
        finally
        {
            CloseSource();
            ReleaseResources();
        }
    }

    protected virtual void OpenSource() { }

    protected abstract IEnumerable<string> ReadRawEntries();

    protected abstract bool TryParseEntry(string rawEntry, out LogRecord? record);

    // Хук с реализацией по умолчанию: пропускает все разобранные записи
    protected virtual bool ValidateRecord(LogRecord record) => true;

    protected virtual void CloseSource() { }

    protected virtual void ReleaseResources() { }
}