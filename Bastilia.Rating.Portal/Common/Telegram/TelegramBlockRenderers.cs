using Markdig.Extensions.Tables;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Renderers.Html.Inlines;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bastilia.Rating.Portal.Common.Telegram;

/// <summary>Заголовок для Telegram: абзац жирным. Теги <c>h1</c>–<c>h6</c> preparer удалил бы вместе с текстом.</summary>
internal sealed class TelegramHeadingRenderer : HtmlObjectRenderer<HeadingBlock>
{
    protected override void Write(HtmlRenderer renderer, HeadingBlock heading)
    {
        // Не у самого блока: Descendants не заходит в текст блока, который не контейнер.
        heading.Inline?.UnwrapBold();
        renderer.Write("<p><b>");
        renderer.WriteLeafInline(heading);
        renderer.WriteLine("</b></p>");
    }
}

/// <summary>
/// Таблица для Telegram: абзац, в котором каждая строка таблицы — строка текста, а шапка выделена жирным.
/// Тег <c>table</c> preparer удалил бы вместе с текстом.
/// </summary>
internal sealed class TelegramTableRenderer : HtmlObjectRenderer<Table>
{
    private const string CellSeparator = " | ";
    private const string EmptyCell = "–";

    protected override void Write(HtmlRenderer renderer, Table table)
    {
        renderer.Write("<p>");
        var isFirst = true;
        // Пустая строка — обычно шапка, которую автор оставил незаполненной.
        foreach (var row in table.OfType<TableRow>().Where(row => row.OfType<TableCell>().Any(HasContent)))
        {
            if (!isFirst)
            {
                renderer.Write("<br>");
            }
            isFirst = false;
            WriteRow(renderer, row);
        }
        renderer.WriteLine("</p>");
    }

    private static void WriteRow(HtmlRenderer renderer, TableRow row)
    {
        if (row.IsHeader)
        {
            row.UnwrapBold();
            renderer.Write("<b>");
        }

        var isFirst = true;
        foreach (var cell in row.OfType<TableCell>())
        {
            if (!isFirst)
            {
                renderer.Write(CellSeparator);
            }
            isFirst = false;
            WriteCell(renderer, cell);
        }

        if (row.IsHeader)
        {
            renderer.Write("</b>");
        }
    }

    /// <summary>Ячейка с несколькими абзацами или списком (бывает в таблицах из <c>+---+</c>) пишется в одну строку.</summary>
    private static void WriteCell(HtmlRenderer renderer, TableCell cell)
    {
        if (!HasContent(cell))
        {
            renderer.Write(EmptyCell);
            return;
        }

        foreach (var lineBreak in cell.Descendants<LineBreakInline>().ToList())
        {
            lineBreak.ReplaceBy(new LiteralInline(" "));
        }

        var isFirst = true;
        foreach (var block in cell.Descendants<LeafBlock>().Where(HasContent))
        {
            if (!isFirst)
            {
                renderer.Write(" ");
            }
            isFirst = false;

            if (block.Inline is not null)
            {
                renderer.WriteLeafInline(block);
            }
            else
            {
                renderer.WriteEscape(block.Lines.ToString().ReplaceLineEndings(" "));
            }
        }
    }

    private static bool HasContent(TableCell cell) => cell.Descendants<LeafBlock>().Any(HasContent);

    private static bool HasContent(LeafBlock block) => block.Inline?.FirstChild is not null || (block.Inline is null && block.Lines.Count > 0);
}

/// <summary>
/// Картинка или видео для Telegram: только подпись. Теги <c>img</c>, <c>video</c> и <c>iframe</c> preparer
/// удалил бы, и подпись пропала бы вместе с ними. Обычные ссылки выводятся как всегда.
/// </summary>
internal sealed class TelegramLinkRenderer : LinkInlineRenderer
{
    protected override void Write(HtmlRenderer renderer, LinkInline link)
    {
        if (link.IsImage)
        {
            // Картинки, стоящие вплотную, видны как отдельные, а их подписи слились бы в одно слово.
            if (link.PreviousSibling is LinkInline { IsImage: true })
            {
                renderer.Write(" ");
            }
            renderer.WriteChildren(link);
        }
        else
        {
            base.Write(renderer, link);
        }
    }
}

internal static class TelegramMarkdownExtensions
{
    /// <summary>Убирает жирный внутри текста, который и так целиком станет жирным.</summary>
    public static void UnwrapBold(this MarkdownObject content)
    {
        foreach (var bold in content.Descendants<EmphasisInline>().Where(e => e is { DelimiterChar: '*' or '_', DelimiterCount: 2 }).ToList())
        {
            bold.ReplaceBy(new ContainerInline());
        }
    }
}
