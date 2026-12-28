using System.Globalization;
using System.Net;
using Bastilia.Rating.Domain;
using Bastilia.Rating.Domain.DomainServices;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;

namespace Bastilia.Rating.Portal.Common.Telegram;

public class NewsReminderMessageBuilder(ITelegramHtmlPreparer htmlPreparer)
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    private const string ChangeCadence =
        "Если новости нужны реже или напоминать вообще не надо, поменяй это в настройках проекта.";

    public TelegramHtmlString BuildMessage(
        string recipientName, NewsReminderKind kind, IReadOnlyCollection<BastiliaProject> projects, string ratingHost, DateOnly today)
    {
        var greeting = $"Привет, <b>{WebUtility.HtmlEncode(recipientName)}</b>!";
        var list = string.Join("\n", projects.Select(p => BuildProjectLine(p, kind, ratingHost, today)));

        return htmlPreparer.Prepare(string.Join("\n\n", greeting, BuildHeader(kind, projects.Count), list, BuildAdvice(kind)));
    }

    private static string BuildHeader(NewsReminderKind kind, int projectsCount) => (kind, projectsCount) switch
    {
        (NewsReminderKind.Coordinator, 1) => "📰 В твоём проекте давно не было новостей:",
        (NewsReminderKind.Coordinator, _) => "📰 В твоих проектах давно не было новостей:",
        (NewsReminderKind.President, 1) => "📰 Давно не было новостей в проекте, где некому напомнить:",
        (NewsReminderKind.President, _) => "📰 Давно не было новостей в проектах, где некому напомнить:",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private static string BuildAdvice(NewsReminderKind kind) => kind switch
    {
        NewsReminderKind.Coordinator =>
            "Расскажи, как идут дела: хватит и пары строк. Если не знаешь что писать — вот какие варианты: "
            + "что произошло в проекте? что тебя беспокоит? чем могут помочь тебе одноклубники? "
            + $"Нажми на название проекта, чтобы написать новость. {ChangeCadence}",
        NewsReminderKind.President =>
            $"Назначь координатора или напиши новость за него: нажми на название проекта. {ChangeCadence}",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private static string BuildProjectLine(BastiliaProject project, NewsReminderKind kind, string ratingHost, DateOnly today)
    {
        var linkTarget = project.Slug ?? project.BastiliaProjectId.Value.ToString(CultureInfo.InvariantCulture);
        var link = $"<a href=\"https://{ratingHost}/project/{linkTarget}/news\">{WebUtility.HtmlEncode(project.ProjectName)}</a>";

        var lastNews = "новостей ещё не было";
        if (project.LastNewsDate is not null)
        {
            var days = today.DayNumber - project.LastNewsOrCreateDate.DayNumber;
            lastNews = $"последняя новость {project.LastNewsOrCreateDate.ToString("d MMMM yyyy", Russian)} ({days} {GetDaysWord(days)} назад)";
        }

        var reason = (kind, project.Coordinators.Count) switch
        {
            (NewsReminderKind.Coordinator, _) => "",
            (_, 0) => ", нет координатора",
            // Telegram не привязан или бот заблокирован
            (_, 1) => ", координатору не получается написать в Telegram",
            _ => ", координаторам не получается написать в Telegram",
        };

        return $"• {link}: {lastNews}{reason}";
    }

    internal static string GetDaysWord(int days) => (days % 100, days % 10) switch
    {
        ( >= 11 and <= 14, _) => "дней",
        (_, 1) => "день",
        (_, >= 2 and <= 4) => "дня",
        _ => "дней",
    };
}
