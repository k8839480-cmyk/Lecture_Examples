using System;
using LogHub.Models;

namespace LogHub.Structural;

public interface ILogFilterRule
{
    bool IsMatch(LogRecord record);
}

// Листья (простые правила)
public sealed class SeverityAtLeast : ILogFilterRule
{
    private readonly int _minRank;

    public SeverityAtLeast(string minSeverity)
    {
        _minRank = Rank(minSeverity);
    }

    public bool IsMatch(LogRecord record) => Rank(record.Severity) >= _minRank;

    private static int Rank(string s) => s.ToLowerInvariant() switch
    {
        "debug" => 0,
        "info" or "notice" => 1,
        "warning" => 2,
        "error" => 3,
        "critical" or "alert" or "emergency" => 4,
        _ => 0
    };
}

public sealed class MessageContains : ILogFilterRule
{
    private readonly string _substring;

    public MessageContains(string substring)
    {
        _substring = substring ?? throw new ArgumentNullException(nameof(substring));
    }

    public bool IsMatch(LogRecord record)
        => record.Message.Contains(_substring, StringComparison.OrdinalIgnoreCase);
}

// Составные узлы (Компоновщик)
public sealed class AndRule : ILogFilterRule
{
    private readonly ILogFilterRule _left;
    private readonly ILogFilterRule _right;

    public AndRule(ILogFilterRule left, ILogFilterRule right)
    {
        _left = left ?? throw new ArgumentNullException(nameof(left));
        _right = right ?? throw new ArgumentNullException(nameof(right));
    }

    public bool IsMatch(LogRecord record) => _left.IsMatch(record) && _right.IsMatch(record);
}

public sealed class OrRule : ILogFilterRule
{
    private readonly ILogFilterRule _left;
    private readonly ILogFilterRule _right;

    public OrRule(ILogFilterRule left, ILogFilterRule right)
    {
        _left = left ?? throw new ArgumentNullException(nameof(left));
        _right = right ?? throw new ArgumentNullException(nameof(right));
    }

    public bool IsMatch(LogRecord record) => _left.IsMatch(record) || _right.IsMatch(record);
}

public sealed class NotRule : ILogFilterRule
{
    private readonly ILogFilterRule _inner;

    public NotRule(ILogFilterRule inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public bool IsMatch(LogRecord record) => !_inner.IsMatch(record);
}