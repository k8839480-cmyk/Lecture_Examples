namespace LogHub.Config;

public class ConfigService : IConfigService
{
    private readonly Dictionary<string, string> _settings = new();

    public string? GetValue(string key) => _settings.TryGetValue(key, out var val) ? val : null;
    public void SetValue(string key, string value) => _settings[key] = value;
}