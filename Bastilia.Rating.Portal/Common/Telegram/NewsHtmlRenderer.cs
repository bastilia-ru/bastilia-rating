using System.Text.RegularExpressions;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure.HtmlSanitize;
using Markdig;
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
        => new(siteSanitizer.Sanitize(ReplaceTagsUnknownToSanitizer(RenderMarkdownToHtml(markdown))));

    /// <summary>
    /// Санитайзер выбрасывает незнакомые ему теги вместе с текстом внутри: <c>~~зачёркнутое~~</c>
    /// или <c>###### заголовок</c> пропали бы целиком. Заменяем то, что умеет выдавать Markdig, на
    /// разрешённые теги. Только до санитизации: последнее слово всегда за санитайзером.
    /// </summary>
    private static string ReplaceTagsUnknownToSanitizer(string html)
        => TagUnknownToSanitizerRegex().Replace(html, match =>
        {
            var replacement = match.Groups["tag"].Value switch
            {
                "del" => "s",
                "h6" => "h5",
                "dl" or "figure" => "div",
                "dt" or "dd" or "figcaption" => "p",
                _ => "span",
            };
            return $"<{match.Groups["slash"].Value}{replacement}>";
        });

    [GeneratedRegex("<(?<slash>/?)(?<tag>del|h6|dl|dt|dd|figure|figcaption|ins|mark|sub|sup|abbr|cite)(?=[ >])[^>]*>")]
    private static partial Regex TagUnknownToSanitizerRegex();

    /// <summary>
    /// Готовый к показу Telegram HTML новости (санитизирован и сокращён до лимита Telegram).
    /// Для сайта не подходит: блоки в нём разделены переводами строк, а не тегами.
    /// </summary>
    public TelegramHtmlString RenderMarkdownToTelegramHtml(string markdown)
        => htmlPreparer.Prepare(RenderMarkdownToHtml(markdown));

    /// <summary>
    /// HTML-фрагмент новости <b>без санитизации</b>: только для сборки сообщения, которое
    /// затем целиком проходит через <see cref="ITelegramHtmlPreparer"/> (см. <see cref="NewsMessageBuilder"/>),
    /// и для методов выше, которые санитизируют его сами. Поэтому internal — снаружи сборки доступен только санитизированный вариант.
    /// </summary>
    /// <remarks>
    /// Блочные теги (абзацы, списки) не трогаем: переносы и маркеры пунктов вместо них ставит preparer.
    /// </remarks>
    internal string RenderMarkdownToHtml(string markdown)
        => Markdown.ToHtml(markdown, MarkdownPipeline);
}
