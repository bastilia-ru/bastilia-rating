using Bastilia.Rating.Portal.Common.Telegram;
using VerifyXunit;

namespace Bastilia.Rating.Tests;

public class NewsMessageSnapshotTests : VerifyBase
{
    public NewsMessageSnapshotTests() : base()
    {
    }

    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);

    private const string Markdown = """
        **Важная новость!**

        Первый абзац с [ссылкой](https://example.com).

        Второй абзац со *курсивом*.
        """;

    [Fact]
    public Task BuildMessage_ProducesStableTelegramPost()
    {
        var news = new ProjectNews(1, new BastiliaProjectId(2), new UserIdentification(3), "Имя Автора", CreatedAt, Markdown, NewsSendStatus.NotSent, null);

        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(news, "Мой проект", "my-project", "rating.bastilia.ru");

        return Verify(message.Contents);
    }

    private const string MarkdownWithLists = """
        Что взять с собой:

        - спальник
        - **фонарик**

        Порядок заезда:

        1. регистрация
        2. расселение

        До встречи!
        """;

    [Fact]
    public Task BuildMessage_WithLists_ProducesStableTelegramPost()
    {
        var news = new ProjectNews(1, new BastiliaProjectId(2), new UserIdentification(3), "Имя Автора", CreatedAt, MarkdownWithLists, NewsSendStatus.NotSent, null);

        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(news, "Мой проект", "my-project", "rating.bastilia.ru");

        return Verify(message.Contents);
    }

    private const string MarkdownWithHeadingsAndTable = """
        # Открыт набор

        Программа готова, приезжайте!

        ## Как записаться: [правила](https://example.com/rules)

        Напишите координатору.

        | День | Тема |
        |---|---|
        | Суббота | **Допуски** |
        | Воскресенье | Разбор <полётов> |

        До встречи!
        """;

    [Fact]
    public Task BuildMessage_WithHeadingsAndTable_ProducesStableTelegramPost()
    {
        var news = new ProjectNews(1, new BastiliaProjectId(2), new UserIdentification(3), "Имя Автора", CreatedAt, MarkdownWithHeadingsAndTable, NewsSendStatus.NotSent, null);

        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(news, "Мой проект", "my-project", "rating.bastilia.ru");

        return Verify(message.Contents);
    }

    private const string MarkdownWithRareMarkup = """
        Площадь лагеря 10^2^ м, воды (H~2~O) ==нет==.

        ![Схема лагеря](https://example.com/map.png)

        ^^^
        | День | Тема |
        |---|---|
        | Суббота | Допуски |
        ^^^ Расписание

        До встречи!
        """;

    [Fact]
    public Task BuildMessage_WithRareMarkup_ProducesStableTelegramPost()
    {
        var news = new ProjectNews(1, new BastiliaProjectId(2), new UserIdentification(3), "Имя Автора", CreatedAt, MarkdownWithRareMarkup, NewsSendStatus.NotSent, null);

        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(news, "Мой проект", "my-project", "rating.bastilia.ru");

        return Verify(message.Contents);
    }

    [Fact]
    public Task RenderMarkdownToTelegramHtml_ProducesStableOutput()
    {
        var html = TelegramTestFactory.CreateHtmlRenderer().RenderMarkdownToTelegramHtml(Markdown);

        return Verify(html.Contents);
    }
}
