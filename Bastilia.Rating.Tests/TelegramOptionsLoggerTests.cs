using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Tests;

public class TelegramOptionsLoggerTests
{
    private static TelegramOptionsLogger CreateLogger(ListLogger logger, BastiliaTelegramOptions? ours = null)
        => new(logger, Options.Create(ours ?? new BastiliaTelegramOptions()));

    [Fact]
    public void PostConfigure_LogsEffectiveOptionsAndMasksSecrets()
    {
        var logger = new ListLogger();
        var options = new TelegramBotOptions
        {
            BotId = new TelegramChatId(42),
            BotSecret = "super-secret-token",
            Proxy = new TelegramProxyOptions
            {
                Address = "https://proxy.example:8443",
                Username = "proxy-user",
                Password = "proxy-password",
            },
        };
        var postConfigure = CreateLogger(logger, new BastiliaTelegramOptions { ChatId = new TelegramChatId(-100), Transport = TelegramTransport.Webhook });

        postConfigure.PostConfigure(name: null, options);

        var message = logger.Messages.ShouldHaveSingleItem();
        message.ShouldContain("enabled=True");
        message.ShouldContain("botId=42");
        message.ShouldContain("chatId=-100");
        message.ShouldContain("transport=Webhook");
        message.ShouldContain("https://proxy.example:8443");
        // Секреты не попадают в лог — только их наличие.
        message.ShouldNotContain("super-secret-token");
        message.ShouldNotContain("proxy-password");
        message.ShouldContain("user=задан");
        message.ShouldContain("password=задан");
    }

    [Fact]
    public void PostConfigure_WithoutProxy_LogsDisabledAndDirectConnection()
    {
        var logger = new ListLogger();
        var postConfigure = CreateLogger(logger);

        postConfigure.PostConfigure(name: null, new TelegramBotOptions());

        var message = logger.Messages.ShouldHaveSingleItem();
        message.ShouldContain("enabled=False");
        message.ShouldContain("прямое подключение");
    }

    [Fact]
    public void PostConfigure_NamedOptions_NotLogged()
    {
        var logger = new ListLogger();
        var postConfigure = CreateLogger(logger);

        postConfigure.PostConfigure(name: "named", new TelegramBotOptions { BotId = new TelegramChatId(42), BotSecret = "x" });

        logger.Messages.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("http://[bad")] // битый URI
    [InlineData("proxy.local:8080")] // схема не указана — TryCreate парсит scheme="proxy.local"
    public void PostConfigure_MalformedProxyAddress_LoggedAsInvalidWithoutThrowing(string address)
    {
        var logger = new ListLogger();
        var options = new TelegramBotOptions
        {
            BotId = new TelegramChatId(42),
            BotSecret = "x",
            Proxy = new TelegramProxyOptions { Address = address },
        };
        var postConfigure = CreateLogger(logger);

        Should.NotThrow(() => postConfigure.PostConfigure(name: null, options));

        logger.Messages.ShouldHaveSingleItem().ShouldContain("некорректный");
    }

    [Fact]
    public async Task Registration_LogsOnceWhenBotOptionsResolved()
    {
        // Регистрация: одна строка лога на обе части секции Telegram (бот из пакета + наши поля).
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Telegram:BotId"] = "42",
                ["Telegram:BotSecret"] = "secret",
                ["Telegram:ChatId"] = "-100",
                ["Telegram:Transport"] = "Webhook",
            })
            .Build();
        var logger = new ListLogger();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddTelegramNewsSender(configuration);
        services.AddSingleton<ILogger<TelegramOptionsLogger>>(logger);
        using var provider = services.BuildServiceProvider();

        _ = provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value;
        _ = provider.GetRequiredService<IOptions<BastiliaTelegramOptions>>().Value;
        // ValidateOnStart и IOptions держат разные кеши опций — PostConfigure вызывается на каждый.
        await provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync();
        _ = provider.GetRequiredService<IOptionsMonitor<TelegramBotOptions>>().CurrentValue;

        var message = logger.Messages.ShouldHaveSingleItem();
        message.ShouldContain("enabled=True");
        message.ShouldContain("botId=42");
        message.ShouldContain("chatId=-100");
        message.ShouldContain("transport=Webhook");
    }

    private sealed class ListLogger : ILogger<TelegramOptionsLogger>
    {
        public List<string> Messages { get; } = [];

        IDisposable? ILogger.BeginScope<TState>(TState state) => null;

        bool ILogger.IsEnabled(LogLevel logLevel) => true;

        void ILogger.Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
