using Telegram.Bot.Types;

namespace Bastilia.Rating.Portal.Common.Telegram;

/// <summary>
/// Управляющий клиент Bot API для получения апдейтов (webhook и long polling): их
/// JoinRpg.Common.Telegram не поддерживает. Сообщения отправляются через
/// <see cref="JoinRpg.Common.Telegram.ITelegramServiceFactory" />.
/// </summary>
internal interface ITelegramBotApi
{
    Task SetWebhookAsync(string url, string secret, CancellationToken cancellationToken = default);
    Task DeleteWebhookAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Update>> GetUpdatesAsync(int offset, TimeSpan timeout, CancellationToken cancellationToken = default);
}
