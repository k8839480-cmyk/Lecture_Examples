using LogHub.Config;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LogHub.Tests;

public class ConfigServiceTests
{
    [Fact]
    public void ClassicSingleton_SetsValue_PollutesGlobalState()
    {
        var config = ClassicConfigService.Instance();
        config.SetValue("Profile", "file");

        Assert.Equal("file", config.GetValue("Profile"));
    }

    // Этот тест проходит, если запустить его одного:
    // dotnet test --filter "FullyQualifiedName~ClassicSingleton_ExpectsCleanState_FailsAfterOtherTest"
    // Но падает в общем наборе, так как состояние "Profile" осталось от предыдущего теста.
    [Fact(Skip = "Намеренно проблемный тест: классический Singleton сохраняет состояние между тестами и зависит от порядка запуска")]
    public void ClassicSingleton_ExpectsCleanState_FailsAfterOtherTest()
    {
        var config = ClassicConfigService.Instance();

        // Ожидаем null (чистое состояние), но там уже лежит "file"
        Assert.Null(config.GetValue("Profile"));
    }

    [Fact]
    public void LazySingleton_ReturnsSameInstance()
    {
        var first = LazyConfigService.Instance();
        var second = LazyConfigService.Instance();

        Assert.Same(first, second);
    }

    [Fact]
    public void DiSingleton_EachTestHasIsolatedContainer_NoStateLeak()
    {
        // Первый тест — свой контейнер
        var services1 = new ServiceCollection();
        services1.AddSingleton<IConfigService, ConfigService>();
        using var provider1 = services1.BuildServiceProvider();

        var config1 = provider1.GetRequiredService<IConfigService>();
        config1.SetValue("Profile", "file");

        // Второй тест — новый изолированный контейнер
        var services2 = new ServiceCollection();
        services2.AddSingleton<IConfigService, ConfigService>();
        using var provider2 = services2.BuildServiceProvider();

        var config2 = provider2.GetRequiredService<IConfigService>();

        // Состояние не утекло, здесь чисто
        Assert.Null(config2.GetValue("Profile"));
    }
}