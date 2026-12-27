using Bastilia.Rating.Portal.Common.Telegram;

namespace Bastilia.Rating.Tests;

/// <summary>Показ новости на сайте: разметка сохраняется, опасный HTML вырезается.</summary>
public class NewsSiteHtmlTests : VerifyBase
{
    private readonly NewsHtmlRenderer renderer = TelegramTestFactory.CreateHtmlRenderer();

    public NewsSiteHtmlTests() : base()
    {
    }

    private string Render(string markdown) => renderer.RenderMarkdownToSiteHtml(markdown).Value.Trim();

    [Fact]
    public Task RenderMarkdownToSiteHtml_KeepsBlocks()
        => Verify(Render("""
            # Открыт набор

            Программа готова. **Главное:**

            - лекции;
            - мастерская *по допускам*.

            ## Как записаться

            1. Прочитать [правила](https://example.com/rules).
            2. Написать координатору.

            > Спасибо всем!

            Задания лежат в `tasks`, ~~в декабре~~ в январе.

            | День | Тема |
            |---|---|
            | Суббота | Допуски |

            ```
            строка 1
              строка 2
            ```
            """));

    [Theory]
    [InlineData("один\n\nдва", "<p>один</p>\n<p>два</p>")]
    [InlineData("- один\n- два", "<ul>\n<li>один</li>\n<li>два</li>\n</ul>")]
    [InlineData("3. три\n4. четыре", "<ol start=\"3\">\n<li>три</li>\n<li>четыре</li>\n</ol>")]
    [InlineData("### Итоги", "<h3>Итоги</h3>")]
    [InlineData("[текст](https://example.com)", "<p><a href=\"https://example.com/\" target=\"_blank\" rel=\"nofollow\">текст</a></p>")]
    public void Formatting_IsKept(string markdown, string expected)
        => Render(markdown).ReplaceLineEndings("\n").ShouldBe(expected);

    [Theory]
    [InlineData("~~текст~~", "<s>текст</s>")]
    [InlineData("###### текст", "<h5>текст</h5>")]
    [InlineData("++текст++", "<span>текст</span>")]
    [InlineData("==текст==", "<span>текст</span>")]
    [InlineData("^^ текст", "<p>текст</p>")]
    [InlineData("10^2^", "10<span>^2</span>")]
    [InlineData("~текст~", "<span>текст</span>")]
    [InlineData("\"\"текст\"\"", "<span>текст</span>")]
    [InlineData("слово\n: текст", "<p>текст</p>")]
    [InlineData("*[текст]: пояснение\n\nтекст", "<span>текст</span>")]
    [InlineData("^^^\nкартинка\n^^^ текст", "<p>текст</p>")]
    public void TagsUnknownToSanitizer_DoNotLoseText(string markdown, string expected)
        => Render(markdown).ShouldContain(expected);

    [Theory]
    [InlineData("<script>alert(1)</script>привет")]
    [InlineData("<img src=x onerror=alert(1)>привет")]
    [InlineData("<del onclick=alert(1)>привет</del>")]
    public void RawHtml_IsShownAsText(string markdown)
    {
        var result = Render(markdown);

        result.ShouldContain("&lt;");
        result.ShouldContain("привет");
        result.Replace("<p>", "").Replace("</p>", "").ShouldNotContain("<");
    }

    [Theory]
    [InlineData("[привет](javascript:alert(1))")]
    [InlineData("[привет](JaVaScRiPt:alert(1))")]
    [InlineData("[привет](&#106;avascript:alert(1))")]
    [InlineData("[привет](vbscript:alert(1))")]
    [InlineData("[привет](data:text/html,alert)")]
    public void DangerousLink_BecomesPlainText(string markdown)
        => Render(markdown).ShouldBe("<p>привет</p>");

    [Theory]
    [InlineData("![x](javascript:alert(1))")]
    [InlineData("![x](data:image/svg+xml;base64,AAAA)")]
    public void DangerousImage_IsRemoved(string markdown)
        => Render(markdown).ShouldBe("<p></p>");

    // Markdig разрешает задавать атрибуты прямо в тексте: {#id .class onclick=…}.
    [Theory]
    [InlineData("привет{onclick=alert(1) style=\"position:fixed\" #blazor-error-ui .btn}", "<p>привет</p>")]
    [InlineData("# привет {onclick=alert(1)}", "<h1>привет</h1>")]
    [InlineData("~~привет~~{onclick=alert(1)}", "<p><s>привет</s></p>")]
    [InlineData("###### привет {onclick=\"alert(1)>\"}", "<h5>")]
    public void AttributesFromMarkdown_AreRemoved(string markdown, string expected)
    {
        var result = Render(markdown);

        result.ShouldStartWith(expected);
        result.ShouldNotContain("<script");
        System.Text.RegularExpressions.Regex.IsMatch(result, "<[^>]*(onclick|style|id=|class=)").ShouldBeFalse(result);
    }
}
