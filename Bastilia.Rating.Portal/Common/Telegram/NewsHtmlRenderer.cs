using System.Text.RegularExpressions;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure.HtmlSanitize;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Renderers.Html.Inlines;
using Microsoft.AspNetCore.Components;

namespace Bastilia.Rating.Portal.Common.Telegram;

public partial class NewsHtmlRenderer(ITelegramHtmlPreparer htmlPreparer, IJoinSimpleHtmlSanitizer siteSanitizer)
{
    private static readonly MarkdownPipeline MarkdownPipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseAutoLinks()
        .DisableHtml()
        .Build();

    /// <summary>
    /// Текст новости для сайта: обычный HTML с абзацами, списками и заголовками. Санитизирован,
    /// поэтому его можно выводить на страницу как есть.
    /// </summary>
    public MarkupString RenderMarkdownToSiteHtml(string markdown)
        => new(siteSanitizer.Sanitize(TagUnknownToSiteSanitizerRegex().Replace(RenderMarkdownToHtml(markdown), ReplaceUnknownTag)));

    /// <summary>
    /// Санитайзер сайта и preparer Telegram выбрасывают незнакомые им теги вместе с текстом внутри:
    /// <c>==выделенное==</c> или <c>10^2^</c> потеряли бы текст. Заменяем теги с текстом, которые выдаёт Markdig,
    /// на разрешённые. Только до санитизации: последнее слово всегда за санитайзером.
    /// Галочки чек-листов по-прежнему пропадают и там, и там, а видео (кроме YouTube) — на сайте;
    /// в Telegram от видео остаётся подпись (<see cref="TelegramLinkRenderer"/>).
    /// </summary>
    private static string ReplaceUnknownTag(Match match)
    {
        var replacement = match.Groups["tag"].Value switch
        {
            "del" => "s",
            "h6" => "h5",
            "dl" or "figure" => "div",
            "dt" or "dd" or "figcaption" or "footer" => "p",
            _ => "span",
        };
        // Верхний индекс без тега слился бы с текстом: 10² читалось бы как 102.
        var prefix = match.Value.StartsWith("<sup", StringComparison.Ordinal) ? "^" : string.Empty;
        return $"<{match.Groups["slash"].Value}{replacement}>{prefix}";
    }

    /// <summary>Теги, которых не знают ни сайт, ни Telegram.</summary>
    private const string UnknownTags = "dl|dt|dd|figure|figcaption|footer|mark|sub|sup|abbr|cite";

    [GeneratedRegex($"<(?<slash>/?)(?<tag>del|h6|ins|{UnknownTags})(?=[ >])[^>]*>")]
    private static partial Regex TagUnknownToSiteSanitizerRegex();

    // del и ins Telegram понимает сам, а заголовков в HTML для него не бывает.
    [GeneratedRegex($"<(?<slash>/?)(?<tag>{UnknownTags})(?=[ >])[^>]*>")]
    private static partial Regex TagUnknownToTelegramRegex();

    /// <summary>
    /// Готовый к показу Telegram HTML новости (санитизирован и сокращён до лимита Telegram).
    /// Для сайта не подходит: блоки в нём разделены переводами строк, а не тегами.
    /// </summary>
    public TelegramHtmlString RenderMarkdownToTelegramHtml(string markdown)
        => htmlPreparer.Prepare(RenderMarkdownToUnsafeTelegramHtml(markdown));

    /// <summary>
    /// HTML-фрагмент новости <b>без санитизации</b>: только для сборки сообщения, которое
    /// затем целиком проходит через <see cref="ITelegramHtmlPreparer"/> (см. <see cref="NewsMessageBuilder"/>),
    /// и для метода выше, который санитизирует его сам. Поэтому internal — снаружи сборки доступен только санитизированный вариант.
    /// </summary>
    /// <remarks>
    /// Заголовки и таблицы preparer удалил бы вместе с текстом, поэтому сразу выводим их абзацами,
    /// вместо картинки и видео — подпись, а незнакомые Telegram теги заменяем (<see cref="ReplaceUnknownTag"/>).
    /// Абзацы, списки и цитаты не трогаем: переносы и маркеры пунктов вместо них ставит preparer.
    /// </remarks>
    internal string RenderMarkdownToUnsafeTelegramHtml(string markdown)
    {
        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        MarkdownPipeline.Setup(renderer);
        renderer.ObjectRenderers.ReplaceOrAdd<HeadingRenderer>(new TelegramHeadingRenderer());
        renderer.ObjectRenderers.ReplaceOrAdd<HtmlTableRenderer>(new TelegramTableRenderer());
        renderer.ObjectRenderers.ReplaceOrAdd<LinkInlineRenderer>(new TelegramLinkRenderer());
        renderer.Render(Markdown.Parse(markdown, MarkdownPipeline));
        return TagUnknownToTelegramRegex().Replace(writer.ToString(), ReplaceUnknownTag);
    }

    private static string RenderMarkdownToHtml(string markdown)
        => Markdown.ToHtml(markdown, MarkdownPipeline);
}
