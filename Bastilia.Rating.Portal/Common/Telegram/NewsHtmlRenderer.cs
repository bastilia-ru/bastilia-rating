using System.Text.RegularExpressions;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;
using Markdig;

namespace Bastilia.Rating.Portal.Common.Telegram;

public partial class NewsHtmlRenderer(ITelegramHtmlPreparer htmlPreparer)
{
    private static readonly MarkdownPipeline MarkdownPipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseAutoLinks()
        .DisableHtml()
        .Build();

    /// <summary>
    /// Готовый к показу Telegram HTML новости (санитизирован и сокращён до лимита Telegram).
    /// Используется для показа новости на сайте.
    /// </summary>
    public TelegramHtmlString RenderMarkdownToTelegramHtml(string markdown)
        => htmlPreparer.Prepare(RenderMarkdownToHtml(markdown));

    /// <summary>
    /// HTML-фрагмент новости <b>без санитизации</b>: только для сборки сообщения, которое
    /// затем целиком проходит через <see cref="ITelegramHtmlPreparer"/> (см. <see cref="NewsMessageBuilder"/>).
    /// Поэтому internal — снаружи сборки доступен только санитизированный вариант.
    /// </summary>
    internal string RenderMarkdownToHtml(string markdown)
        => PrepareBlocks(Markdown.ToHtml(markdown, MarkdownPipeline));

    /// <summary>
    /// Telegram не понимает блочные теги, а <see cref="ITelegramHtmlPreparer"/> выбрасывает их,
    /// оставляя только переносы строк, уже бывшие в исходном HTML. Markdig разделяет абзацы
    /// одним переносом, поэтому без подготовки абзацы шли бы подряд без пустой строки между ними.
    /// Вставляем переносы и маркеры пунктов заранее, пока теги ещё на месте.
    /// </summary>
    /// <remarks>
    /// Эквивалент ToTelegramHtmlString из JoinRpg.Markdown (MarkDownRendererFacade), плюс:
    /// <list type="bullet">
    /// <item>пункты списков получают маркер («• » или номер), обёртки ul/ol убираются;
    /// пункты идут через одиночный перенос, который Markdig ставит после <c>&lt;/li&gt;</c> сам;</item>
    /// <item>Markdig ставит перенос после <c>&lt;br /&gt;</c>, а preparer сам превращает
    /// <c>&lt;br&gt;</c> в перенос — убираем лишний, иначе жёсткий перенос строки
    /// превращался бы в пустую строку;</item>
    /// <item>на стыках блоков (абзац + список и т.п.) переносы складываются — схлопываем
    /// больше одной пустой строки подряд (кроме блоков кода).</item>
    /// </list>
    /// </remarks>
    private static string PrepareBlocks(string html)
        => CollapseEmptyLines(
            AddListMarkers(html
                .Replace("<br />\n", "<br />")
                .Replace("</p>", "</p>\n")))
            .Trim();

    private static string AddListMarkers(string html)
    {
        // Номер следующего пункта для нумерованного списка, null — для маркированного.
        var lists = new Stack<int?>();
        return ListMarkupRegex().Replace(html, match =>
        {
            if (match.Value == "</li>")
            {
                return string.Empty;
            }

            if (match.Groups["close"].Success)
            {
                lists.TryPop(out _);
                return string.Empty;
            }

            if (match.Groups["list"].Success)
            {
                var start = ListStartRegex().Match(match.Groups["attributes"].Value);
                lists.Push(match.Groups["list"].Value == "ol"
                    ? (start.Success ? int.Parse(start.Groups["start"].Value) : 1)
                    : null);
                return string.Empty;
            }

            if (!lists.TryPop(out var number))
            {
                return "• ";
            }
            lists.Push(number + 1);
            return number is null ? "• " : $"{number}. ";
        });
    }

    private static string CollapseEmptyLines(string html)
        => string.Concat(PreBlockRegex().Split(html)
            .Select((part, index) => index % 2 == 1 ? part : ExtraNewLinesRegex().Replace(part, "\n\n")));

    // Открывающие <ul>, <ol start="3"> и <li ...> — вместе с переносом после них (у «рыхлых»
    // списков Markdig кладёт текст пункта в <p> на следующей строке); закрывающие </ul>, </ol> —
    // без него: этот перенос отделяет список пустой строкой от следующего абзаца. </li> просто
    // убираем: Markdig сам ставит перенос после него, а оставшийся тег мешал бы схлопыванию
    // пустых строк на стыке вложенных и «рыхлых» списков.
    [GeneratedRegex("""<(?<list>ul|ol)(?<attributes>\s[^>]*)?>\n?|</(?<close>ul|ol)>|<li(?=[\s>])[^>]*>\n?|</li>""")]
    private static partial Regex ListMarkupRegex();

    [GeneratedRegex("""\bstart="(?<start>\d+)"\s*""")]
    private static partial Regex ListStartRegex();

    [GeneratedRegex(@"(<pre[\s\S]*?</pre>)")]
    private static partial Regex PreBlockRegex();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExtraNewLinesRegex();
}
