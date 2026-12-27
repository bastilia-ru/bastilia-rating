using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;
using Markdig;

namespace Bastilia.Rating.Portal.Common.Telegram;

public class NewsHtmlRenderer(ITelegramHtmlPreparer htmlPreparer)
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
    /// <remarks>
    /// Блочные теги (абзацы, списки) не трогаем: переносы и маркеры пунктов вместо них ставит preparer.
    /// </remarks>
    internal string RenderMarkdownToHtml(string markdown)
        => Markdown.ToHtml(markdown, MarkdownPipeline);
}
