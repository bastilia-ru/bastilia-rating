using JoinRpg.Common.Telegram;

namespace Bastilia.Rating.Tests;

/// <summary>
/// Фейк фабрики JoinRpg.Common.Telegram: отдаёт единственный <see cref="FakeTelegramSender" />.
/// </summary>
internal sealed class FakeTelegramServiceFactory : ITelegramServiceFactory
{
    public FakeTelegramSender Sender { get; } = new();

    /// <summary>Ключи, с которыми запрашивали sender (null — default-бот).</summary>
    public List<TelegramBotKey?> RequestedBotKeys { get; } = [];

    public ITelegramSender GetSender(TelegramBotKey? botKey = null)
    {
        RequestedBotKeys.Add(botKey);
        return Sender;
    }

    public ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null) => throw new NotSupportedException();
}

/// <summary>
/// Записывает отправленные сообщения и возвращает заданный результат. Как и настоящий sender,
/// при отменённом токене бросает <see cref="OperationCanceledException" />.
/// </summary>
internal sealed class FakeTelegramSender : ITelegramSender
{
    public List<TelegramOutgoingMessage> Messages { get; } = [];

    public TelegramSendResult Result { get; set; } = new TelegramSendSucceeded(1);

    /// <summary>Вызывается при каждой отправке — например, чтобы записать порядок вызовов.</summary>
    public Action<TelegramOutgoingMessage>? OnSend { get; set; }

    public Task<TelegramSendResult> SendAsync(TelegramOutgoingMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Messages.Add(message);
        OnSend?.Invoke(message);
        return Task.FromResult(Result);
    }

    public static TelegramSendFailed Failed(TelegramErrorKind kind, string description) =>
        new(new TelegramError(kind, HttpStatusCode: null, TelegramErrorCode: null, description, RetryAfter: null));
}

/// <summary>
/// Фабрика, бросающая неожиданное исключение при получении sender'а (например, кривой адрес proxy).
/// </summary>
internal sealed class ThrowingTelegramServiceFactory(Exception exception) : ITelegramServiceFactory
{
    public ITelegramSender GetSender(TelegramBotKey? botKey = null) => throw exception;

    public ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null) => throw new NotSupportedException();
}
