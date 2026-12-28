using Bastilia.Rating.Domain;
using Bastilia.Rating.Domain.DomainServices;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Portal.Common.Telegram;

internal class NewsReminderSender(
    IOptions<JoinRpgHostNamesOptions> hostNames,
    ITelegramServiceFactory telegramServiceFactory,
    NewsReminderMessageBuilder builder,
    ILogger<NewsReminderSender> logger)
{
    private const string MetricKind = "news-reminder";

    /// <summary>Ошибки не бросает: остальные получатели не должны пострадать.</summary>
    public async Task<NewsReminderResult> SendAsync(
        BastiliaMember recipient, NewsReminderKind kind, IReadOnlyCollection<BastiliaProject> projects, DateOnly today,
        CancellationToken cancellationToken)
    {
        if (recipient.Telegram?.ChatId is not { } chatId)
        {
            TelegramMetrics.SendSkipped(MetricKind, "нет привязки Telegram");
            return NewsReminderResult.RecipientUnreachable;
        }

        TelegramSendResult result;
        try
        {
            var message = builder.BuildMessage(recipient.UserName, kind, projects, hostNames.Value.RatingHost, today);
            result = await telegramServiceFactory.GetSender().SendAsync(
                new TelegramOutgoingMessage(chatId, message.Contents, TelegramTextFormat.Html),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            TelegramMetrics.SendFailed(MetricKind, "UnexpectedException", retryable: false);
            logger.LogError(exception, "Неожиданная ошибка при отправке напоминания о новостях пользователю {UserId}", recipient.JoinrpgUserId);
            return NewsReminderResult.Failed;
        }

        switch (result)
        {
            case TelegramSendSucceeded:
                TelegramMetrics.SendSucceeded(MetricKind);
                return NewsReminderResult.Delivered;
            case TelegramSendFailed { Error: var error }:
                TelegramMetrics.SendFailed(MetricKind, error.Kind.ToString(), error.IsRetryable);
                logger.LogWarning("Не удалось отправить напоминание о новостях пользователю {UserId}: {ErrorKind} (повторяемая ошибка: {Retryable}): {ErrorDescription}",
                    recipient.JoinrpgUserId, error.Kind, error.IsRetryable, error.Description);
                return error.Kind is TelegramErrorKind.RecipientBlocked or TelegramErrorKind.ChatNotFound or TelegramErrorKind.Forbidden
                    ? NewsReminderResult.RecipientUnreachable
                    : NewsReminderResult.Failed;
            default:
                logger.LogInformation("Telegram не настроен, напоминание о новостях не отправлено");
                TelegramMetrics.SendSkipped(MetricKind, "Telegram не настроен");
                return NewsReminderResult.Failed;
        }
    }
}

internal enum NewsReminderResult
{
    Delivered,
    /// <summary>Не удалось сейчас, завтра может получиться.</summary>
    Failed,
    /// <summary>Этому человеку бот писать не может: например, бот заблокирован.</summary>
    RecipientUnreachable,
}
