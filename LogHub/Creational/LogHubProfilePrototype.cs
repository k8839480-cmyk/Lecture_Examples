using System.Collections.Generic;

namespace LogHub.Creational;

public sealed class FilterSettings
{
    public string MinSeverity { get; set; } = "Info";
    public List<string> AllowedUnits { get; set; } = new();
}

public sealed class LogHubProfile
{
    public string ProfileName { get; set; } = "Default";
    public string SourceType { get; set; } = "journald";
    public FilterSettings Filter { get; set; } = new();

    // Поверхностное копирование: копируется ссылка на общий вложенный FilterSettings
    public LogHubProfile ShallowClone() => (LogHubProfile)MemberwiseClone();

    // Глубокое копирование: создаётся независимая копия вложенных объектов и коллекций
    public LogHubProfile DeepClone()
    {
        return new LogHubProfile
        {
            ProfileName = ProfileName,
            SourceType = SourceType,
            Filter = new FilterSettings
            {
                MinSeverity = Filter.MinSeverity,
                AllowedUnits = new List<string>(Filter.AllowedUnits)
            }
        };
    }
}