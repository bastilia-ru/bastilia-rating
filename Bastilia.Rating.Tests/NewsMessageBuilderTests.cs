using Bastilia.Rating.Portal.Common.Telegram;

namespace Bastilia.Rating.Tests;

public class NewsMessageBuilderTests
{
    private static ProjectNews CreateNews(int projectId = 2, string text = "**текст**") =>
        new(1, new BastiliaProjectId(projectId), new UserIdentification(3), "Имя Автора", DateTimeOffset.UtcNow, text, NewsSendStatus.NotSent, null);

    [Fact]
    public void WithSlug_BuildsHeaderHashtagBodyFooter()
    {
        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(CreateNews(), "Мой проект", "my-project", "rating.bastilia.ru").Contents;

        message.ShouldStartWith("<b>Мой проект</b> #my-project");
        message.ShouldContain("<strong>текст</strong>");
        message.ShouldEndWith("— Имя Автора &#183; <a href=\"https://rating.bastilia.ru/project/my-project\" target=\"_blank\" rel=\"nofollow\">rating.bastilia.ru/project/my-project</a>");
    }

    [Fact]
    public void WithoutSlug_UsesProjectIdInLinkAndOmitsHashtag()
    {
        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(CreateNews(), "Мой проект", null, "rating.bastilia.ru").Contents;

        message.ShouldStartWith("<b>Мой проект</b>\n\n");
        message.ShouldContain("https://rating.bastilia.ru/project/2");
    }

    [Fact]
    public void ProjectNameWithHtml_IsEscaped()
    {
        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(CreateNews(), "<b>x</b>", "my-project", "rating.bastilia.ru").Contents;

        message.ShouldContain("&lt;b&gt;x&lt;/b&gt;");
    }

    [Fact]
    public void JavascriptLinkInBody_HrefIsRemoved()
    {
        // Тело новости в сообщение попадает несанитизированным — санитизирует preparer
        // над всем сообщением; проверяем, что он действительно стоит на этом пути.
        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(CreateNews(text: "[клик](javascript:alert(1))"), "Мой проект", "my-project", "rating.bastilia.ru").Contents;

        message.ShouldNotContain("javascript:");
        message.ShouldContain("клик");
    }

    private const string ExpectedFooter = "\n\n— Имя Автора &#183; <a href=\"https://rating.bastilia.ru/project/my-project\" target=\"_blank\" rel=\"nofollow\">rating.bastilia.ru/project/my-project</a>";

    [Fact]
    public void LongNews_BodyIsTruncatedHeaderAndFooterKept()
    {
        // Раньше такой пост уходил целиком и Telegram отвечал 400 (message is too long).
        // Теперь сокращается только тело (с «...»), заголовок и footer со ссылкой остаются.
        var text = string.Join("\n\n", Enumerable.Range(1, 60).Select(i => $"Абзац {i}: **жирный** " + new string('х', 80)));

        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(CreateNews(text: text), "Мой проект", "my-project", "rating.bastilia.ru").Contents;

        message.ShouldStartWith("<b>Мой проект</b> #my-project\n\n");
        message.ShouldEndWith(ExpectedFooter);
        message[..^ExpectedFooter.Length].ShouldEndWith("...");
        message.ShouldNotContain("Абзац 60");
        Utf16VisibleLength(message).ShouldBeInRange(4000, 4096);
        CountOf(message, "<strong>").ShouldBe(CountOf(message, "</strong>"));
        CountOf(message, "<b>").ShouldBe(CountOf(message, "</b>"));
        CountOf(message, "<a ").ShouldBe(CountOf(message, "</a>"));
    }

    [Fact]
    public void LongNewsWithEmoji_FitsTelegramUtf16Limit()
    {
        // Telegram считает длину в UTF-16: эмодзи вне BMP занимает две единицы.
        var text = string.Concat(Enumerable.Repeat("😀", 3000)) + new string('a', 2000);

        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(CreateNews(text: text), "Мой проект", "my-project", "rating.bastilia.ru").Contents;

        message.ShouldStartWith("<b>Мой проект</b> #my-project\n\n");
        message.ShouldEndWith(ExpectedFooter);
        message[..^ExpectedFooter.Length].ShouldEndWith("...");
        Utf16VisibleLength(message).ShouldBeInRange(4000, 4096);
    }

    [Theory]
    [InlineData("")]
    [InlineData("- пункт\n\n")]
    [InlineData("> цитата\n\n")]
    [InlineData("| а | б |\n|---|---|\n| 1 | 2 |\n\n")]
    public void NewsAtLimit_IsTruncatedOnlyWhenOverLimit(string prefix)
    {
        // Тело, занимающее лимит ровно, не сокращается; на символ длиннее — сокращается,
        // и footer остаётся целым, с какого бы блока новость ни начиналась.
        string Build(int length) => TelegramTestFactory.CreateMessageBuilder()
            .BuildMessage(CreateNews(text: prefix + new string('a', length)), "Мой проект", "my-project", "rating.bastilia.ru").Contents;
        var fits = NewsMessageBuilder.TelegramMessageLimit - Utf16VisibleLength(Build(1)) + 1;

        var exact = Build(fits);
        Utf16VisibleLength(exact).ShouldBe(NewsMessageBuilder.TelegramMessageLimit);
        exact.ShouldEndWith("a" + ExpectedFooter);

        var over = Build(fits + 1);
        Utf16VisibleLength(over).ShouldBeLessThanOrEqualTo(NewsMessageBuilder.TelegramMessageLimit);
        over.ShouldEndWith("..." + ExpectedFooter);
    }

    [Theory]
    [InlineData("> ", "")]
    [InlineData("```\n", "\n```")]
    [InlineData("- > ", "")]
    public void LongNews_CutInsideBlock_KeepsFooter(string prefix, string suffix)
    {
        // «...» после </blockquote> или </pre> финальный Prepare отделяет пустой строкой —
        // это не должно вытеснять footer за лимит.
        var text = prefix + new string('a', 5000) + suffix;

        var message = TelegramTestFactory.CreateMessageBuilder().BuildMessage(CreateNews(text: text), "Мой проект", "my-project", "rating.bastilia.ru").Contents;

        message.ShouldEndWith("..." + ExpectedFooter);
        Utf16VisibleLength(message).ShouldBeInRange(4090, NewsMessageBuilder.TelegramMessageLimit);
    }

    [Fact]
    public void Preparer_CountsLimitInUtf16()
    {
        // TruncateBody полагается на то, что preparer считает лимит в UTF-16, как Telegram
        // (с JoinRpg.Common.Telegram 2026.9.911; раньше считал в code points).
        var text = string.Concat(Enumerable.Repeat("😀", 3000)) + new string('a', 2000);

        var prepared = TelegramTestFactory.CreateHtmlPreparer().Prepare(text).Contents;

        prepared.ShouldEndWith("...");
        Utf16VisibleLength(prepared).ShouldBeInRange(4090, 4096);
    }

    private static int Utf16VisibleLength(string html)
        => System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]*>", string.Empty)).Length;

    private static int CountOf(string text, string value)
        => (text.Length - text.Replace(value, string.Empty).Length) / value.Length;
}
