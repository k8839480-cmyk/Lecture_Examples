using System;
using System.Collections.Generic;
using LogHub.Interfaces;
using LogHub.Models;
using LogHub.Sinks;

namespace LogHub.Creational;

public enum EnvironmentKind
{
    Development,
    Production
}

public interface ILogFormatterStrategy
{
    EnvironmentKind TargetEnvironment { get; }
    string Format(LogRecord record);
}

public interface ILogStorage
{
    EnvironmentKind TargetEnvironment { get; }
    void Save(string formattedRecord);
    IReadOnlyList<string> ReadAll();
}

public interface IEnvironmentSink : ILogSink
{
    EnvironmentKind TargetEnvironment { get; }
}

public sealed class DetailedDevFormatter : ILogFormatterStrategy
{
    public EnvironmentKind TargetEnvironment => EnvironmentKind.Development;

    public string Format(LogRecord record)
        => $"[DEV] {record.Date:yyyy-MM-dd HH:mm:ss.fff} | SEV={record.Severity} | UNIT={record.Unit} | MSG={record.Message}";
}

public sealed class CompactProdFormatter : ILogFormatterStrategy
{
    public EnvironmentKind TargetEnvironment => EnvironmentKind.Production;

    public string Format(LogRecord record)
        => $"{record.Date:O}|{record.Severity}|{record.Unit}|{record.Message}";
}

public sealed class InMemoryDevStorage : ILogStorage
{
    private readonly List<string> _items = new();
    public EnvironmentKind TargetEnvironment => EnvironmentKind.Development;

    public void Save(string formattedRecord) => _items.Add(formattedRecord);
    public IReadOnlyList<string> ReadAll() => _items.AsReadOnly();
}

public sealed class PersistentProdStorage : ILogStorage
{
    private readonly List<string> _dbRows = new();
    public EnvironmentKind TargetEnvironment => EnvironmentKind.Production;

    public void Save(string formattedRecord) => _dbRows.Add($"DB_ROW:{formattedRecord}");
    public IReadOnlyList<string> ReadAll() => _dbRows.AsReadOnly();
}

public sealed class DevConsoleEnvironmentSink : IEnvironmentSink
{
    private readonly ILogFormatterStrategy _formatter;
    private readonly ILogStorage _storage;
    private readonly Action<string> _consoleWriter;

    public DevConsoleEnvironmentSink(
        ILogFormatterStrategy formatter,
        ILogStorage storage,
        Action<string>? consoleWriter = null)
    {
        if (formatter.TargetEnvironment != EnvironmentKind.Development || storage.TargetEnvironment != EnvironmentKind.Development)
            throw new InvalidOperationException("Несовместимые компоненты для среды Development.");

        _formatter = formatter;
        _storage = storage;
        _consoleWriter = consoleWriter ?? (_ => { });
    }

    public EnvironmentKind TargetEnvironment => EnvironmentKind.Development;

    public void Emit(LogRecord record)
    {
        var line = _formatter.Format(record);
        _storage.Save(line);
        _consoleWriter(line);
    }
}

public sealed class ProdFileDbEnvironmentSink : IEnvironmentSink
{
    private readonly ILogFormatterStrategy _formatter;
    private readonly ILogStorage _storage;

    public ProdFileDbEnvironmentSink(ILogFormatterStrategy formatter, ILogStorage storage)
    {
        if (formatter.TargetEnvironment != EnvironmentKind.Production || storage.TargetEnvironment != EnvironmentKind.Production)
            throw new InvalidOperationException("Несовместимые компоненты для среды Production.");

        _formatter = formatter;
        _storage = storage;
    }

    public EnvironmentKind TargetEnvironment => EnvironmentKind.Production;

    public void Emit(LogRecord record)
    {
        var line = _formatter.Format(record);
        _storage.Save(line);
    }
}

public interface ILogEnvironmentFactory
{
    IEnvironmentSink CreateSink(ILogFormatterStrategy formatter, ILogStorage storage);
    ILogStorage CreateStorage();
    ILogFormatterStrategy CreateFormatter();
}

public sealed class DevelopmentFactory : ILogEnvironmentFactory
{
    private readonly Action<string>? _writer;

    public DevelopmentFactory(Action<string>? writer = null)
    {
        _writer = writer;
    }

    public ILogFormatterStrategy CreateFormatter() => new DetailedDevFormatter();
    public ILogStorage CreateStorage() => new InMemoryDevStorage();
    public IEnvironmentSink CreateSink(ILogFormatterStrategy formatter, ILogStorage storage)
        => new DevConsoleEnvironmentSink(formatter, storage, _writer);
}

public sealed class ProductionFactory : ILogEnvironmentFactory
{
    public ILogFormatterStrategy CreateFormatter() => new CompactProdFormatter();
    public ILogStorage CreateStorage() => new PersistentProdStorage();
    public IEnvironmentSink CreateSink(ILogFormatterStrategy formatter, ILogStorage storage)
        => new ProdFileDbEnvironmentSink(formatter, storage);
}