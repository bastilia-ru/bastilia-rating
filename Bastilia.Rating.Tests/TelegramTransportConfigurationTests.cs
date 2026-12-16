using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Tests;

/// <summary>
/// Регрессия на конфигурацию транспорта JoinRpg.Common.Telegram: секция Telegram из
/// appsettings.json по умолчанию (без BotId/BotSecret, Proxy = null) должна давать
/// выключенный бот, а не «частично заданные credentials» с ошибкой на старте хоста.
/// Прод задаёт BotId, BotSecret и Proxy секретами — эта конфигурация должна включать бота.
/// </summary>
public class TelegramTransportConfigurationTests
{
    [Fact]
    public async Task DefaultAppSettings_TransportDisabledWithoutError()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddJoinRpgTelegram(LoadDefaultAppSettings());
        using var provider = services.BuildServiceProvider();

        // Та же проверка, что хост выполняет при запуске (ValidateOnStart).
        await provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync();

        var options = provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value;
        options.IsEnabled.ShouldBeFalse();
        options.Proxy.ShouldBeNull();

        // Выключенный бот не ходит в сеть и отвечает Disabled.
        var result = await provider.GetRequiredService<ITelegramServiceFactory>()
            .GetSender()
            .SendAsync(new TelegramOutgoingMessage(new TelegramChatId(42), "текст", TelegramTextFormat.PlainText));
        result.ShouldBeOfType<TelegramSendDisabled>();
    }

    [Fact]
    public async Task ProdLikeSecrets_TransportEnabledWithProxy()
    {
        var configuration = new ConfigurationBuilder()
            .AddConfiguration(LoadDefaultAppSettings())
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Telegram:BotId"] = "42",
                ["Telegram:BotSecret"] = "secret",
                ["Telegram:Proxy:Address"] = "socks5://proxy.local:1080",
                ["Telegram:Proxy:Username"] = "user",
                ["Telegram:Proxy:Password"] = "password",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddJoinRpgTelegram(configuration);
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync();

        var options = provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value;
        options.IsEnabled.ShouldBeTrue();
        options.BotId.ShouldBe(new TelegramChatId(42));
        options.Proxy.ShouldNotBeNull().Address.ShouldBe("socks5://proxy.local:1080");
    }

    /// <summary>
    /// appsettings.json портала, скопированный в выходной каталог тестов
    /// вместе со ссылкой на проект Portal.
    /// </summary>
    internal static IConfiguration LoadDefaultAppSettings()
        => new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();
}
