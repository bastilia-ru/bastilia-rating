using JoinRpg.Common.PrimitiveTypes;

namespace Bastilia.Rating.Portal.Common.Telegram;

/// <summary>
/// Настройки Telegram, специфичные для рейтинга (секция <c>Telegram</c>). Сам бот (BotId,
/// BotSecret, Enabled, Proxy) настраивается в той же секции, но читается пакетом
/// JoinRpg.Common.Telegram — см. <see cref="JoinRpg.Common.Telegram.TelegramBotOptions" />.
/// </summary>
public class BastiliaTelegramOptions
{
    /// <summary>Канал/чат, куда публикуются новости проектов; null — не настроен.</summary>
    public TelegramChatId? ChatId { get; set; }
    public string WebhookSecret { get; set; } = "";
    public TelegramTransport Transport { get; set; } = TelegramTransport.LongPolling;
}

/// <summary>
/// Как приложение получает апдейты Telegram. Webhook требует входящей связности
/// (Telegram → наш хостинг); long polling работает через исходящее соединение
/// и не зависит от того, достучивается ли Telegram до сервера.
/// </summary>
public enum TelegramTransport
{
    Webhook,
    LongPolling,
}
