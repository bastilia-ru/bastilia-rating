using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bastilia.Rating.Tests;

internal static class TelegramTestFactory
{
    /// <summary>
    /// Настоящий preparer из JoinRpg.Common.Telegram: тесты должны фиксировать ровно тот HTML,
    /// что уходит в Telegram. Пустая конфигурация — бот выключен, сеть не нужна.
    /// </summary>
    public static ITelegramHtmlPreparer CreateHtmlPreparer()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddJoinRpgTelegram(new ConfigurationBuilder().Build());
        return services.BuildServiceProvider().GetRequiredService<ITelegramHtmlPreparer>();
    }

    public static NewsHtmlRenderer CreateHtmlRenderer() => new(CreateHtmlPreparer());

    public static NewsMessageBuilder CreateMessageBuilder() => new(CreateHtmlRenderer(), CreateHtmlPreparer());

    public static AchievementMessageBuilder CreateAchievementMessageBuilder() => new(CreateHtmlPreparer());

    public static WelcomeMessageBuilder CreateWelcomeMessageBuilder() => new(CreateHtmlPreparer());
}
