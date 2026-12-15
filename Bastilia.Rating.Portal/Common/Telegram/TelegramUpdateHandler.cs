using Bastilia.Rating.Domain;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;
using Telegram.Bot.Types;

namespace Bastilia.Rating.Portal.Common.Telegram;

internal class TelegramUpdateHandler(
    IBastiliaMemberRepository memberRepository,
    ITelegramServiceFactory telegramServiceFactory,
    WelcomeMessageBuilder welcomeMessageBuilder,
    IOptions<JoinRpgHostNamesOptions> hostNames,
    ILogger<TelegramUpdateHandler> logger)
{
    public async Task HandleStartCommandAsync(Update update, CancellationToken cancellationToken = default)
    {
        var text = update.Message?.Text;
        if (text is null || (text != "/start" && !text.StartsWith("/start@") && !text.StartsWith("/start ")))
        {
            logger.LogDebug("Апдейт Telegram не содержит команду /start, игнорируем");
            TelegramMetrics.WebhookSkipped("not_start_command");
            return;
        }

        var chatId = update.Message!.Chat.Id;
        var member = await memberRepository.GetByTelegramChatIdAsync(new TelegramChatId(chatId));
        logger.LogInformation("Команда /start из Telegram: chatId={ChatId}, username=@{TelegramUsername}, найден член клуба: {MemberDescription}",
            chatId,
            update.Message.From?.Username,
            member is null ? "нет (пользователь не привязан)" : $"{member.JoinrpgUserId} ({member.UserName})");
        var message = welcomeMessageBuilder.BuildMessage(member, hostNames.Value.RatingHost);

        // Ошибки Bot API и сети пакет возвращает результатом, отмену и неожиданные
        // исключения — пробрасывает: их обрабатывают webhook-эндпоинт и long polling.
        var result = await telegramServiceFactory.GetSender().SendAsync(
            new TelegramOutgoingMessage(new TelegramChatId(chatId), message.Contents, TelegramTextFormat.Html),
            cancellationToken);

        switch (result)
        {
            case TelegramSendSucceeded:
                TelegramMetrics.SendSucceeded("welcome");
                break;
            case TelegramSendDisabled:
                logger.LogInformation("Telegram не настроен, приветствие на /start не отправлено");
                TelegramMetrics.SendSkipped("welcome", "Telegram не настроен");
                break;
            case TelegramSendFailed { Error: var error }:
                TelegramMetrics.SendFailed("welcome", error.Kind.ToString(), error.IsRetryable);
                logger.LogWarning("Не удалось отправить приветствие на /start в Telegram: {ErrorKind} (повторяемая ошибка: {Retryable}): {ErrorDescription}",
                    error.Kind, error.IsRetryable, error.Description);
                break;
        }
    }
}
