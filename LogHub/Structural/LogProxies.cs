using System;
using System.Collections.Generic;
using LogHub.Interfaces;
using LogHub.Models;

namespace LogHub.Structural;

public interface IDbConnectionSession
{
    bool IsOpen { get; }
    void Open();
    void Insert(LogRecord record);
}

// 1. Виртуальный заместитель: откладывает открытие соединения с БД до первой записи
public sealed class LazyDbSinkProxy : ILogSink
{
    private readonly Func<IDbConnectionSession> _connectionFactory;
    private IDbConnectionSession? _session;

    public LazyDbSinkProxy(Func<IDbConnectionSession> connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public bool IsConnectionInitialized => _session is not null && _session.IsOpen;

    public void Emit(LogRecord record)
    {
        if (_session is null)
        {
            _session = _connectionFactory();
            _session.Open();
        }

        _session.Insert(record);
    }
}

// 2. Кэширующий заместитель для чтения справочника юнитов
public interface IUnitMetadataCatalog
{
    string GetUnitDescription(string unitName);
}

public sealed class CachingUnitCatalogProxy : IUnitMetadataCatalog
{
    private readonly IUnitMetadataCatalog _realCatalog;
    private readonly Dictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase);

    public CachingUnitCatalogProxy(IUnitMetadataCatalog realCatalog)
    {
        _realCatalog = realCatalog ?? throw new ArgumentNullException(nameof(realCatalog));
    }

    public string GetUnitDescription(string unitName)
    {
        if (_cache.TryGetValue(unitName, out var cached))
            return cached;

        var description = _realCatalog.GetUnitDescription(unitName);
        _cache[unitName] = description;
        return description;
    }
}