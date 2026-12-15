using Bastilia.Rating.Domain;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Portal.Common.Telegram;

internal class AchievementGrantedNotifier(
    IOptions<JoinRpgHostNamesOptions> hostNames,
    ITelegramServiceFactory telegramServiceFactory,
    AchievementMessageBuilder builder,
    ILogger<AchievementGrantedNotifier> logger) : IAchievementGrantedNotifier
{
    public async Task NotifyAchievementGrantedAsync(BastiliaMember member, AchievementTemplate template, string projectName, string projectSlug, CancellationToken cancellationToken = default)
    {
        // ChatId есть только у привязанного через ExternalLogin Telegram: по отображаемому
        // имени (legacy-контакт) слать сообщения нельзя.
        if (member.Telegram?.ChatId is not { } chatId)
        {
            logger.LogInformation("У пользователя {UserName} нет привязки Telegram, личное уведомление о выдаче ачивки не отправлено", member.UserName);
            TelegramMetrics.SendSkipped("achievement", "нет привязки Telegram");
            return;
        }

        var message = builder.BuildMessage(member.UserName, template, projectName, projectSlug, hostNames.Value.RatingHost, member.ParticipateInRating);

        TelegramSendResult result;
        try
        {
            result = await telegramServiceFactory.GetSender().SendAsync(
                new TelegramOutgoingMessage(chatId, message.Contents, TelegramTextFormat.Html),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Ошибки Bot API и сети пакет возвращает результатом; сюда попадают только
            // неожиданные исключения (например, некорректный адрес proxy в конфигурации).
            // Уведомление — побочный эффект уже сохранённой выдачи: падение здесь прервало бы
            // выдачу ачивки остальным выбранным участникам, поэтому логируем как Error и не бросаем.
            TelegramMetrics.SendFailed("achievement", "UnexpectedException", retryable: false);
            logger.LogError(exception, "Неожиданная ошибка при отправке личного уведомления о выдаче ачивки в Telegram");
            return;
        }

        switch (result)
        {
            case TelegramSendSucceeded:
                TelegramMetrics.SendSucceeded("achievement");
                break;
            case TelegramSendDisabled:
                logger.LogInformation("Telegram не настроен, личное уведомление о выдаче ачивки не отправлено");
                TelegramMetrics.SendSkipped("achievement", "Telegram не настроен");
                break;
            case TelegramSendFailed { Error: var error }:
                TelegramMetrics.SendFailed("achievement", error.Kind.ToString(), error.IsRetryable);
                logger.LogWarning("Не удалось отправить личное уведомление о выдаче ачивки в Telegram: {ErrorKind} (повторяемая ошибка: {Retryable}): {ErrorDescription}",
                    error.Kind, error.IsRetryable, error.Description);
                break;
        }
    }
}
