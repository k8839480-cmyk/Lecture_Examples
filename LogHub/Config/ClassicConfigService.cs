namespace LogHub.Config;

public class ClassicConfigService : IConfigService
{
    private static volatile ClassicConfigService? _instance;
    private static readonly object _lock = new();
    private readonly Dictionary<string, string> _settings = new();

    private ClassicConfigService() { }

    public static ClassicConfigService Instance()
    {
        if (_instance is null)
        {
            lock (_lock)
            {
                _instance ??= new ClassicConfigService();
            }
        }
        return _instance;
    }

    public string? GetValue(string key) => _settings.TryGetValue(key, out var val) ? val : null;
    public void SetValue(string key, string value) => _settings[key] = value;
}
