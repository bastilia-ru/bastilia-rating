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
}
