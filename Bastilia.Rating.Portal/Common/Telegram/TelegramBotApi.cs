using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Bastilia.Rating.Portal.Common.Telegram;

/// <summary>
/// Управляющий клиент Telegram.Bot для webhook и long polling. Токен и proxy берёт из
/// <see cref="TelegramBotOptions" /> пакета JoinRpg.Common.Telegram — той же секции
/// <c>Telegram</c>, что и транспорт отправки.
/// </summary>
internal class TelegramBotApi(IOptions<TelegramBotOptions> options) : ITelegramBotApi
{
    private readonly Lazy<TelegramBotClient> client = new(() =>
        new TelegramBotClient($"{options.Value.BotId?.Value}:{options.Value.BotSecret}",
            TelegramHttpClientFactory.Create(options.Value.Proxy)));

    public async Task SetWebhookAsync(string url, string secret, CancellationToken cancellationToken = default)
        => await client.Value.SetWebhook(
            url,
            secretToken: secret,
            allowedUpdates: [UpdateType.Message],
            cancellationToken: cancellationToken);

    public async Task DeleteWebhookAsync(CancellationToken cancellationToken = default)
        => await client.Value.DeleteWebhook(dropPendingUpdates: true, cancellationToken: cancellationToken);

    // Bot API принимает таймаут в целых секундах, округляем вверх.
    public async Task<IReadOnlyList<Update>> GetUpdatesAsync(int offset, TimeSpan timeout, CancellationToken cancellationToken = default)
        => await client.Value.GetUpdates(offset, timeout: (int)Math.Ceiling(timeout.TotalSeconds), allowedUpdates: [UpdateType.Message], cancellationToken: cancellationToken);
}
