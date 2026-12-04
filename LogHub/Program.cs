using System.Text.Json;
using LogHub;
using LogHub.Config;
using LogHub.Interfaces;
using LogHub.Parsers;
using LogHub.Sinks;
using Microsoft.Extensions.DependencyInjection;

// 1. Читаем настройки из внешнего файла (можно менять без перекомпиляции)
var configPath = Path.Combine(AppContext.BaseDirectory, "config.json");
var json = File.ReadAllText(configPath);
var rawConfig = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();

var profile = rawConfig.GetValueOrDefault("Profile", "console");
var minSeverity = rawConfig.GetValueOrDefault("MinSeverity", "Info");
var dbPath = rawConfig.GetValueOrDefault("DbPath", "logs.db");

// 2. Композиционный корень (DI-контейнер)
var services = new ServiceCollection();

services.AddSingleton<IConfigService>(_ =>
{
    var config = new ConfigService();
    foreach (var kv in rawConfig)
        config.SetValue(kv.Key, kv.Value);
    return config;
});

services.AddTransient<ILogParser, JournaldParser>();

// Переключение профиля без перекомпиляции: "console" или "file" (SQLite)
if (profile.Equals("file", StringComparison.OrdinalIgnoreCase))
{
    services.AddTransient<ILogSink>(_ => new SqliteSink(dbPath));
}
else
{
    services.AddTransient<ILogSink, ConsoleSink>();
}

services.AddTransient<LogProcessor>();

// 3. Единственное обращение к IServiceProvider в точке входа
using var provider = services.BuildServiceProvider();
var processor = provider.GetRequiredService<LogProcessor>();

Console.WriteLine($"[LogHub] Активный профиль: {profile}");

// Тестовые строки для демонстрации работы
var sampleLines = new[]
{
    "PRIORITY=6 _SYSTEMD_UNIT=nginx.service MESSAGE=Server started",
    "PRIORITY=3 _SYSTEMD_UNIT=sshd.service MESSAGE=Failed password",
    "broken line without format"
};

processor.ProcessLogs(sampleLines, minSeverity);