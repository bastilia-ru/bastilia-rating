using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Portal.Common.Telegram;

/// <summary>
/// Логирует эффективную конфигурацию Telegram при первом обращении к опциям бота:
/// видно, что реально увидело приложение, а не что лежит в секрете кластера.
/// Секция <c>Telegram</c> читается двумя классами опций — ботом (<see cref="TelegramBotOptions" />
/// пакета JoinRpg.Common.Telegram) и нашими (<see cref="BastiliaTelegramOptions" />); подписываемся
/// на опции бота (их читают на старте long polling/webhook и health check) и дочитываем наши,
/// чтобы вся конфигурация была в одной строке.
/// Секреты (BotSecret, пароль прокси) не логируются — только их наличие.
/// Никогда не бросает исключений из-за proxy: кривой адрес — это диагноз в логе,
/// а не повод ронять хост на старте.
/// </summary>
internal class TelegramOptionsLogger(
    ILogger<TelegramOptionsLogger> logger,
    IOptions<BastiliaTelegramOptions> bastiliaOptions) : IPostConfigureOptions<TelegramBotOptions>
{
    private static readonly string[] KnownProxySchemes = ["http", "https", "socks4", "socks4a", "socks5", "socks5h"];

    private int logged;

    public void PostConfigure(string? name, TelegramBotOptions options)
    {
        // Именованные (если вдруг появятся) пропускаем, чтобы не плодить строки.
        if (!string.IsNullOrEmpty(name))
        {
            return;
        }

        // Безымянные опции кешируются раздельно в IOptions и IOptionsMonitor (его читает
        // ValidateOnStart), так что PostConfigure вызывается не один раз — логируем только первый.
        if (Interlocked.Exchange(ref logged, 1) == 1)
        {
            return;
        }

        var ours = bastiliaOptions.Value;
        logger.LogInformation(
            "Telegram сконфигурирован: enabled={Enabled}, botId={BotId}, chatId={ChatId}, transport={Transport}, proxy={Proxy}",
            options.IsEnabled,
            options.BotId?.Value,
            ours.ChatId?.Value,
            ours.Transport,
            FormatProxy(options.Proxy));
    }

    private static string FormatProxy(TelegramProxyOptions? proxy)
    {
        if (proxy is null)
        {
            return "не задан (прямое подключение)";
        }

        // Адрес без схемы ("proxy.local:8080") Uri.TryCreate парсит как scheme="proxy.local" —
        // обязательно проверяем схему по белому списку.
        if (!Uri.TryCreate(proxy.Address, UriKind.Absolute, out var uri)
            || Array.IndexOf(KnownProxySchemes, uri.Scheme) < 0)
        {
            return $"задан, но адрес некорректный: '{proxy.Address}' (ожидается http://, https:// или socks5://host:port)";
        }

        return $"{uri.Scheme}://{uri.Host}:{uri.Port}, user={(string.IsNullOrEmpty(proxy.Username) ? "не задан" : "задан")}, password={(string.IsNullOrEmpty(proxy.Password) ? "не задан" : "задан")}";
    }
}
