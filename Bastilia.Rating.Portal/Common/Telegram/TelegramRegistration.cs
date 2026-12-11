using Bastilia.Rating.Domain;
using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Portal.Common.Telegram;

public static class TelegramRegistration
{
    public static IServiceCollection AddTelegramNewsSender(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelegramBotOptions>().BindConfiguration("Telegram");
        // Логируем эффективную конфигурацию (прокси!, токен/пароль маскируем) —
        // иначе «приложение не видит прокси» неотличимо от «прокси не отвечает».
        services.AddSingleton<IPostConfigureOptions<TelegramBotOptions>, TelegramOptionsLogger>();
        // Десериализация Update из тела webhook (snake_case) средствами Telegram.Bot.
        services.ConfigureTelegramBot<Microsoft.AspNetCore.Http.Json.JsonOptions>(opt => opt.SerializerOptions);
        services.AddSingleton<TelegramBotApi>();
        services.AddSingleton<ITelegramBotApi>(sp => new LoggingTelegramBotApi(
            sp.GetRequiredService<TelegramBotApi>(),
            sp.GetRequiredService<ILogger<LoggingTelegramBotApi>>()));
        services.AddTransient<ITelegramNewsSender, TelegramNewsSender>();
        services.AddTransient<NewsMessageBuilder>();
        services.AddTransient<NewsHtmlRenderer>();
        services.AddTransient<IAchievementGrantedNotifier, AchievementGrantedNotifier>();
        services.AddTransient<AchievementMessageBuilder>();
        services.AddTransient<WelcomeMessageBuilder>();
        services.AddTransient<TelegramUpdateHandler>();
        services.AddHostedService<TelegramWebhookRegistrar>();
        services.AddHostedService<TelegramLongPollingService>();

        // Транспорт отправки из JoinRpg.Common.Telegram. Health check "Telegram client"
        // (без тега "ready") регистрирует AddJoinWebPlatform и проверяет именно его.
        services.AddJoinRpgTelegram(configuration);

        return services;
    }
}
