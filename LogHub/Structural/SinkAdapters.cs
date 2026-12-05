using System;
using System.Collections.Generic;
using System.Text.Json;
using LogHub.Interfaces;
using LogHub.Models;

namespace LogHub.Structural;

// Внешний приёмник №1: SQL-стиль
public class LegacySqlWriter
{
    public List<(DateTime Date, int SeverityCode, string Message)> Rows { get; } = new();

    public virtual void Save(DateTime date, int severity, string message)
    {
        Rows.Add((date, severity, message));
    }
}

// Внешний приёмник №2: Документный JSON-приёмник
public class JsonDocumentPushClient
{
    public List<string> PushedPayloads { get; } = new();

    public virtual void Push(JsonDocument doc)
    {
        PushedPayloads.Add(doc.RootElement.GetRawText());
    }
}

// 1. Адаптер ОБЪЕКТА (композиция) для LegacySqlWriter
public sealed class SqlSinkObjectAdapter : ILogSink
{
    private readonly LegacySqlWriter _sqlWriter;

    public SqlSinkObjectAdapter(LegacySqlWriter sqlWriter)
    {
        _sqlWriter = sqlWriter ?? throw new ArgumentNullException(nameof(sqlWriter));
    }

    public void Emit(LogRecord record)
    {
        int code = record.Severity.ToLowerInvariant() switch
        {
            "critical" => 2,
            "error" => 3,
            "warning" => 4,
            "info" => 6,
            _ => 7
        };
        _sqlWriter.Save(record.Date, code, $"[{record.Unit}] {record.Message}");
    }
}

// 2. Адаптер КЛАССА (наследование) для LegacySqlWriter
public sealed class SqlSinkClassAdapter : LegacySqlWriter, ILogSink
{
    public void Emit(LogRecord record)
    {
        int code = record.Severity.ToLowerInvariant() switch
        {
            "critical" => 2,
            "error" => 3,
            "warning" => 4,
            "info" => 6,
            _ => 7
        };
        Save(record.Date, code, $"[{record.Unit}] {record.Message}");
    }
}

// 3. Адаптер ОБЪЕКТА (композиция) для JsonDocumentPushClient
public sealed class JsonSinkObjectAdapter : ILogSink
{
    private readonly JsonDocumentPushClient _client;

    public JsonSinkObjectAdapter(JsonDocumentPushClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    public void Emit(LogRecord record)
    {
        var json = JsonSerializer.Serialize(new
        {
            date = record.Date.ToString("O"),
            severity = record.Severity,
            unit = record.Unit,
            message = record.Message
        });
        using var doc = JsonDocument.Parse(json);
        _client.Push(doc);
    }
}

// 4. Адаптер КЛАССА (наследование) для JsonDocumentPushClient
public sealed class JsonSinkClassAdapter : JsonDocumentPushClient, ILogSink
{
    public void Emit(LogRecord record)
    {
        var json = JsonSerializer.Serialize(new
        {
            date = record.Date.ToString("O"),
            severity = record.Severity,
            unit = record.Unit,
            message = record.Message
        });
        using var doc = JsonDocument.Parse(json);
        Push(doc);
    }
}