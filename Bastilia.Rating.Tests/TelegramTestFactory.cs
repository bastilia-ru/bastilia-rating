using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Common.WebInfrastructure.HtmlSanitize;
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

    public static NewsHtmlRenderer CreateHtmlRenderer() => new(CreateHtmlPreparer(), CreateSiteSanitizer());

    /// <summary>Настоящий санитайзер из JoinRpg.Common.WebInfrastructure, тот же, что на сайте.</summary>
    private static IJoinSimpleHtmlSanitizer CreateSiteSanitizer()
        => new ServiceCollection().AddJoinHtmlSanitizers().BuildServiceProvider().GetRequiredService<IJoinSimpleHtmlSanitizer>();

    public static NewsMessageBuilder CreateMessageBuilder() => new(CreateHtmlRenderer(), CreateHtmlPreparer());

    public static AchievementMessageBuilder CreateAchievementMessageBuilder() => new(CreateHtmlPreparer());

    public static WelcomeMessageBuilder CreateWelcomeMessageBuilder() => new(CreateHtmlPreparer());

    public static NewsReminderMessageBuilder CreateNewsReminderMessageBuilder() => new(CreateHtmlPreparer());
}
