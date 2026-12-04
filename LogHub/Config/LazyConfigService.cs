namespace LogHub.Config;

public class LazyConfigService : IConfigService
{
    private static readonly Lazy<LazyConfigService> _lazy = new(() => new LazyConfigService());
    private readonly Dictionary<string, string> _settings = new();

    private LazyConfigService() { }

    public static LazyConfigService Instance() => _lazy.Value;

    public string? GetValue(string key) => _settings.TryGetValue(key, out var val) ? val : null;
    public void SetValue(string key, string value) => _settings[key] = value;
}