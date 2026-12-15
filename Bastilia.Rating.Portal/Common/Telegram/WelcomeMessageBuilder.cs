using System.Net;
using Bastilia.Rating.Domain;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;

namespace Bastilia.Rating.Portal.Common.Telegram;

public class WelcomeMessageBuilder(ITelegramHtmlPreparer htmlPreparer)
{
    private const string Greeting =
        "Привет! Я надзиратель бастильской тюрьмы. Я буду уведомлять тебя, если случилось что-то интересное — например, ты получил ачивку в рейтинге.";

    public TelegramHtmlString BuildMessage(BastiliaMember? member, string ratingHost)
    {
        if (member is null)
        {
            var unknown = "К сожалению, я пока не узнаю тебя. Убедись, что у тебя указан телеграмм в твоем профиле в joinrpg.ru. Потом перезайди на сайт rating.bastilia.ru и напиши мне снова.";
            return htmlPreparer.Prepare(string.Join("\n\n", Greeting, unknown));
        }

        var profileLink = member.Slug ?? member.JoinrpgUserId.Value.ToString();
        var greeting = $"Здравствуйте, <b>{WebUtility.HtmlEncode(member.UserName)}</b>!";
        var profile = $"<a href=\"https://{ratingHost}/member/{profileLink}\">Твой профиль в рейтинге</a>";

        return htmlPreparer.Prepare(string.Join("\n\n", greeting, Greeting, profile));
    }
}
