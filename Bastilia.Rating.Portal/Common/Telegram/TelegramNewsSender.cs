using Bastilia.Rating.Domain;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Portal.Common.Telegram;

internal class TelegramNewsSender(
    IOptions<BastiliaTelegramOptions> options,
    IOptions<JoinRpgHostNamesOptions> hostNames,
    ITelegramServiceFactory telegramServiceFactory,
    NewsMessageBuilder messageBuilder) : ITelegramNewsSender
{
    public async Task<NewsSendResult> Send(ProjectNews news, string projectName, string? projectSlug, CancellationToken cancellationToken = default)
    {
        if (options.Value.ChatId is not { } chatId)
        {
            TelegramMetrics.SendSkipped("news", "ChatId не настроен");
            return NewsSendResult.Skipped("ChatId не настроен");
        }

        var message = messageBuilder.BuildMessage(news, projectName, projectSlug, hostNames.Value.RatingHost);

        TelegramSendResult result;
        try
        {
            result = await telegramServiceFactory.GetSender().SendAsync(
                new TelegramOutgoingMessage(chatId, message.Contents, TelegramTextFormat.Html),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Например, некорректный адрес proxy: пакет бросает, а не возвращает Failed.
            // Новость уже сохранена — фиксируем ошибку в её статусе, а не роняем страницу.
            TelegramMetrics.SendFailed("news", "UnexpectedException", retryable: false);
            return NewsSendResult.Failure(exception.Message, retryable: false);
        }

        return result switch
        {
            TelegramSendSucceeded => Succeeded(),
            TelegramSendDisabled => Disabled(),
            TelegramSendFailed { Error: var error } => Failed(error),
        };
    }

    private static NewsSendResult Succeeded()
    {
        TelegramMetrics.SendSucceeded("news");
        return NewsSendResult.Success;
    }

    private static NewsSendResult Disabled()
    {
        TelegramMetrics.SendSkipped("news", "Telegram не настроен");
        return NewsSendResult.Skipped("Telegram не настроен");
    }

    private static NewsSendResult Failed(TelegramError error)
    {
        TelegramMetrics.SendFailed("news", error.Kind.ToString(), error.IsRetryable);
        return NewsSendResult.Failure(error.Description ?? error.Kind.ToString(), error.IsRetryable);
    }
}
