using System.Collections.Generic;
using LogHub.Models;

namespace LogHub.Import;

public interface ILogImporter
{
    string SourceName { get; }
    IReadOnlyList<LogRecord> Import();
}