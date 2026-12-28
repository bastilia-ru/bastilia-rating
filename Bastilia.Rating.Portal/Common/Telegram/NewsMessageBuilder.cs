using System.Net;
using System.Text.RegularExpressions;
using Bastilia.Rating.Domain;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.Telegram;

namespace Bastilia.Rating.Portal.Common.Telegram;

public partial class NewsMessageBuilder(NewsHtmlRenderer htmlRenderer, ITelegramHtmlPreparer htmlPreparer)
{
    /// <summary>Лимит Telegram на длину текста сообщения (в UTF-16 code units видимого текста).</summary>
    internal const int TelegramMessageLimit = 4096;

    private const string Separator = "\n\n";

    public TelegramHtmlString BuildMessage(ProjectNews news, string projectName, string? projectSlug, string ratingHost)
    {
        var header = $"<b>{WebUtility.HtmlEncode(projectName)}</b>" + (projectSlug is not null ? $" #{projectSlug}" : string.Empty);
        var linkTarget = projectSlug ?? news.ProjectId.Value.ToString();
        var footer = $"— {WebUtility.HtmlEncode(news.AuthorName)} · <a href=\"https://{ratingHost}/project/{linkTarget}\">{ratingHost}/project/{linkTarget}</a>";

        var bodyLimit = TelegramMessageLimit - VisibleLength(header) - VisibleLength(footer) - (2 * Separator.Length);
        var body = TruncateBody(htmlRenderer.RenderMarkdownToUnsafeTelegramHtml(news.Text), bodyLimit);

        // Финальная подготовка всего сообщения: санитизирует header/footer и тело. Тело уже
        // сокращено так, что всё сообщение укладывается в лимит, и preparer его не режет.
        return htmlPreparer.Prepare(string.Join(Separator, header, body, footer));
    }

    /// <summary>
    /// Сокращает тело новости так, чтобы заголовок и footer со ссылкой на проект остались
    /// в сообщении целиком: иначе preparer, сокращая всё сообщение, отрезал бы именно footer.
    /// </summary>
    /// <remarks>
    /// Своего лимита preparer не принимает (всегда 4096), поэтому перед телом ставим «заглушку»
    /// из <c>x</c> нужной длины и срезаем её с результата: сокращает сам preparer — не разрывая
    /// теги, entities и surrogate pairs и добавляя «...». Заглушка — отдельный абзац, поэтому
    /// preparer всегда отделяет её от тела пустой строкой; эту строку учитываем в длине и тоже срезаем.
    /// </remarks>
    private string TruncateBody(string body, int limit)
    {
        if (limit <= 0)
        {
            // Заголовок и footer сами съели весь лимит (не бывает при разумных названиях) —
            // остаётся сокращение всего сообщения финальным Prepare.
            return body;
        }
        var truncated = PrepareWithLimit(body, limit);

        // Если срез пришёлся внутрь цитаты или кода, «...» стоит после закрывающего тега, и финальный
        // Prepare отделит его пустой строкой. Тогда оставляем под неё место.
        return VisibleLength(htmlPreparer.Prepare(truncated).Contents) > limit
            ? PrepareWithLimit(body, limit - Separator.Length)
            : truncated;
    }

    private string PrepareWithLimit(string body, int limit)
    {
        var padding = new string('x', TelegramMessageLimit - limit - Separator.Length);
        var prepared = htmlPreparer.Prepare($"<p>{padding}</p>{body}").Contents;
        return prepared.StartsWith(padding, StringComparison.Ordinal) ? prepared[padding.Length..].TrimStart('\n') : body;
    }

    /// <summary>Длина видимого текста в UTF-16 code units — так длину сообщения считает Telegram.</summary>
    internal static int VisibleLength(string html)
        => WebUtility.HtmlDecode(TagRegex().Replace(html, string.Empty)).Length;

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex TagRegex();
}
