namespace Bastilia.Rating.Tests;

/// <summary>
/// JoinRpg.Common.Telegram вызывает Telegram.Bot той версии, против которой собран, а Telegram.Bot
/// ломает бинарную совместимость в патч-версиях (22.10.5: GetMe возвращает BotFullInfo вместо User).
/// Другая версия в приложении даёт MissingMethodException в рантайме — сборка его не ловит.
/// </summary>
public class TelegramBotVersionTests
{
    [Fact]
    public void TelegramBot_MatchesVersionJoinRpgCommonTelegramIsBuiltAgainst()
    {
        // Registration (AddJoinRpgTelegram) — из сборки реализации, которая и вызывает Telegram.Bot.
        var expected = typeof(JoinRpg.Common.Telegram.Registration).Assembly.GetReferencedAssemblies()
            .Single(a => a.Name == "Telegram.Bot").Version;

        var actual = typeof(global::Telegram.Bot.TelegramBotClient).Assembly.GetName().Version;

        actual.ShouldBe(expected);
    }
}
