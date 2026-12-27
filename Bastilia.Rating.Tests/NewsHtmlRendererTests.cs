using System.Text.RegularExpressions;
using Bastilia.Rating.Portal.Common.Telegram;

namespace Bastilia.Rating.Tests;

public class NewsHtmlRendererTests
{
    private readonly NewsHtmlRenderer renderer = TelegramTestFactory.CreateHtmlRenderer();

    private string Render(string markdown) => renderer.RenderMarkdownToTelegramHtml(markdown).Contents;

    [Fact]
    public void BoldMarkdown_BecomesStrong()
    {
        var result = Render("**жирный**");

        result.ShouldContain("<strong>жирный</strong>");
    }

    [Fact]
    public void LinkMarkdown_BecomesAnchorWithHref()
    {
        var result = Render("[текст](https://example.com)");

        result.ShouldContain("<a href=\"https://example.com/\" target=\"_blank\" rel=\"nofollow\">текст</a>");
    }

    [Fact]
    public void ScriptTag_IsStripped()
    {
        var result = Render("<script>alert(1)</script>привет");

        result.ShouldNotContain("<script");
        result.ShouldNotContain("</script");
        result.ShouldContain("привет");
    }

    [Fact]
    public void JavascriptLink_HrefIsRemoved()
    {
        var result = Render("[клик](javascript:alert(1))");

        result.ShouldNotContain("javascript:");
        result.ShouldContain("клик");
    }

    [Fact]
    public void MailtoLink_HrefPassesThrough()
    {
        var result = Render("[почта](mailto:test@example.com)");

        result.ShouldContain("<a href=\"mailto:test@example.com\" target=\"_blank\" rel=\"nofollow\">почта</a>");
    }

    [Fact]
    public void TwoParagraphs_SeparatedByNewline()
    {
        var result = Render("один\n\nдва");

        Regex.IsMatch(result, "один\n+два").ShouldBeTrue();
    }

    [Fact]
    public void ListItems_SeparatedBySingleNewlineWithBullets()
    {
        var result = Render("- один\n- два");

        result.ShouldBe("• один\n• два");
    }

    [Fact]
    public void ParagraphAndList_SeparatedByEmptyLines()
    {
        var result = Render("абзац\n\n- один\n- два\n\nпосле");

        result.ShouldBe("абзац\n\n• один\n• два\n\nпосле");
    }

    [Fact]
    public void OrderedList_NumberedFromStart()
    {
        var result = Render("3. три\n4. четыре");

        result.ShouldBe("3. три\n4. четыре");
    }

    [Fact]
    public void LooseList_ItemsSeparatedBySingleNewline()
    {
        var result = Render("- один\n\n- два");

        result.ShouldBe("• один\n• два");
    }

    [Fact]
    public void CodeBlock_KeepsEmptyLines()
    {
        var result = Render("```\nа\n\n\n\nб\n```");

        result.ShouldContain("а\n\n\n\nб");
    }

    [Fact]
    public void TwoParagraphs_SeparatedByEmptyLine()
    {
        var result = Render("один\n\nдва");

        result.ShouldBe("один\n\nдва");
    }

    [Fact]
    public void HardLineBreak_BecomesSingleNewline()
    {
        var result = Render("один  \nдва");

        result.ShouldBe("один\nдва");
    }

    private const string Link = "<a href=\"https://example.com/\" target=\"_blank\" rel=\"nofollow\">набор</a>";

    [Theory]
    [InlineData("# Открыт набор", "<b>Открыт набор</b>")]
    [InlineData("###### Открыт набор", "<b>Открыт набор</b>")]
    [InlineData("Открыт набор\n===", "<b>Открыт набор</b>")]
    [InlineData("до\n\n## Открыт набор\nпосле", "до\n\n<b>Открыт набор</b>\n\nпосле")]
    [InlineData("# Открыт [набор](https://example.com)", "<b>Открыт " + Link + "</b>")]
    [InlineData("# Открыт [**набор**](https://example.com)", "<b>Открыт " + Link + "</b>")]
    [InlineData("# Открыт **большой** набор", "<b>Открыт большой набор</b>")]
    [InlineData("# Открыт *большой* набор", "<b>Открыт <em>большой</em> набор</b>")]
    [InlineData("# Мест < 5 & <b>всё</b>", "<b>Мест &lt; 5 &amp; &lt;b&gt;всё&lt;/b&gt;</b>")]
    [InlineData("# набор {onclick=alert(1)}", "<b>набор</b>")]
    [InlineData("# [клик](javascript:alert(1))", "<b>клик</b>")]
    [InlineData("- # набор\n- два", "• <b>набор</b>\n• два")]
    [InlineData("до\n\n#\n\nпосле", "до\n\nпосле")]
    public void Heading_BecomesBoldParagraph(string markdown, string expected)
        => Render(markdown).ShouldBe(expected);

    [Theory]
    [InlineData("| а | б |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |", "<b>а | б</b>\n1 | 2\n3 | 4")]
    [InlineData("до\n\n| а | б |\n|---|---|\n| 1 | 2 |\n\nпосле", "до\n\n<b>а | б</b>\n1 | 2\n\nпосле")]
    [InlineData("| **а** | б |\n|---|---|\n| **1** | [набор](https://example.com) |", "<b>а | б</b>\n<strong>1</strong> | " + Link)]
    [InlineData("| а | б | в |\n|---|---|---|\n| 1 |  | 3 |", "<b>а | б | в</b>\n1 | – | 3")]
    [InlineData("| | |\n|---|---|\n| 1 | 2 |", "1 | 2")] // таблица без шапки
    [InlineData("| а |\n|---|\n| 5 < 6 & <i>7</i> |", "<b>а</b>\n5 &lt; 6 &amp; &lt;i&gt;7&lt;/i&gt;")]
    [InlineData("+---+---+\n| а | - б |\n| в | - г |\n+---+---+", "а в | б г")] // ячейки из нескольких строк
    public void Table_BecomesLinesOfText(string markdown, string expected)
        => Render(markdown).ShouldBe(expected);
}
