using System.Text.RegularExpressions;

namespace Bastilia.Rating.Tests;

/// <summary>
/// Bootstrap удалён (#357), его классы и файлы не возвращаем: стилей для них нет, вёрстка просто сломается.
/// Проверяются исходники портала, а не готовые страницы: в вёрстке пакета могут быть похожие имена.
/// </summary>
public partial class NoBootstrapTests
{
    private static readonly string[] Projects = ["Bastilia.Rating.Portal", "Bastilia.Rating.Portal.Client"];
    private static readonly string[] SourceExtensions = [".razor", ".cshtml", ".html", ".cs", ".js", ".css"];

    [Fact]
    public void PortalSources_DoNotUseBootstrap()
    {
        string root = FindRepositoryRoot();
        var files = Projects
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root, project), "*", SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(file => !file.Contains("/bin/") && !file.Contains("/obj/"))
            .ToList();
        files.ShouldContain("Bastilia.Rating.Portal/Components/App.razor");

        var problems = files
            .Where(file => Path.GetFileName(file).StartsWith("bootstrap", StringComparison.OrdinalIgnoreCase))
            .Concat(files
                .Where(file => SourceExtensions.Contains(Path.GetExtension(file)))
                .SelectMany(file => File.ReadLines(Path.Combine(root, file))
                    .SelectMany((line, index) => FindBootstrap(line).Select(found => $"{file}:{index + 1}: {found}"))))
            .ToList();

        problems.ShouldBeEmpty("""
            Bootstrap на сайте нет, эти классы и файлы ничего не дадут. Возьмите компонент JoinRpg.Common.WebComponents
            или общий класс bastilia-* из app.css, а свои стили положите в .razor.css. Если это ваш собственный класс,
            назовите его по компоненту: project-card вместо card.
            """);
    }

    [Theory]
    [InlineData("<div class=\"row my-class\">", "row")]
    [InlineData("<QuickGrid Class=\"table\">", "table")]
    [InlineData("<a class=\"@(isActive ? \"btn btn-primary\" : \"\")\">", "btn-primary", "btn")]
    [InlineData("<a class=\"menu-link @(isActive ? \"row\" : \"\")\">", "row")]
    [InlineData("<a class=\"@(IsActive(x) ? \"row\" : \"card\")\">", "row", "card")]
    [InlineData("<div class=\"flex-md-row align-middle text-lg-end form-select-sm\">", "flex-md-row", "align-middle", "text-lg-end", "form-select-sm")]
    [InlineData("""var html ="<div class=\"card mb-3\">";""", "mb-3", "card")]
    [InlineData("<i class=\"bi bi-star\"></i>", "bi", "bi-star")]
    [InlineData("string css = \"col-md-6 mb-3\";", "col-md-6", "mb-3")]
    [InlineData("element.classList.add('d-none');", "d-none")]
    [InlineData("<button data-bs-toggle=\"modal\">", "data-bs-toggle")]
    [InlineData("<link rel=\"stylesheet\" href=\"https://cdn.example/bootstrap@5.3/bootstrap.min.css\" />", "bootstrap.min.css")]
    public void FindBootstrap_FindsClassesAndFiles(string line, params string[] expected)
        => FindBootstrap(line).ShouldBe(expected);

    [Theory]
    [InlineData("<div class=\"project-card bastilia-table-scroll menu-link content\">")]
    [InlineData("<span class=\"col-title-text join-input member-card__info\">")]
    [InlineData("var tags = new[] { \"table\", \"row\", \"text/html\", \"text-align\" };")]
    [InlineData("// раньше здесь был Bootstrap")]
    public void FindBootstrap_IgnoresOwnNames(string line)
        => FindBootstrap(line).ShouldBeEmpty();

    /// <summary>
    /// Имена из нескольких частей (<c>btn-primary</c>, <c>mb-3</c>) ищутся во всей строке, обычные слова
    /// (<c>row</c>, <c>table</c>) — только в атрибуте class: в коде они значат что угодно.
    /// Проверка построчная и ловит обычные случаи, а не все: например, <c>btn-@kind</c> и свои селекторы в CSS — нет.
    /// </summary>
    private static IEnumerable<string> FindBootstrap(string line)
        => BootstrapReference().Matches(line).Select(match => match.Value)
            .Concat(GetWords(line).Where(word => CompoundClass().IsMatch(word)))
            .Concat(ClassAttribute().Matches(line).SelectMany(match => GetWords(match.Value)).Where(word => SimpleClass().IsMatch(word)))
            .Distinct();

    private static string[] GetWords(string text)
        => text.Split([' ', '\t', '"', '\'', '`', '\\', '(', ')'], StringSplitOptions.RemoveEmptyEntries);

    private static string FindRepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Bastilia.Rating.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new InvalidOperationException($"Не найден корень репозитория над {AppContext.BaseDirectory}");
    }

    [GeneratedRegex("""data-bs-[\w-]+|bootstrap[\w.-]*\.(css|js)\b""", RegexOptions.IgnoreCase)]
    private static partial Regex BootstrapReference();

    // Внутри @(…) могут быть свои кавычки и вызов метода: class="menu-link @(IsActive(x) ? "row" : "")"
    [GeneratedRegex("""\b\w*[Cc]lass=\\?["'](@\(([^()]|\([^()]*\))*\)|[^"'])*""")]
    private static partial Regex ClassAttribute();

    [GeneratedRegex("""
        ^(
            (col|row-cols|offset|order|g[xy]?|[mp][tbsexy]?)(-(sm|md|lg|xl|xxl))?-(\d+|auto|n\d)
          | col-(sm|md|lg|xl|xxl)
          | d-((sm|md|lg|xl|xxl|print)-)?(none|block|flex|grid|inline|inline-block|inline-flex|table)
          | (justify-content|align-items|align-self|align-content)(-(sm|md|lg|xl|xxl))?-\w+
          | align-(baseline|top|middle|bottom|text-top|text-bottom)
          | flex(-(sm|md|lg|xl|xxl))?-(row|column|wrap|nowrap|fill|grow-\d|shrink-\d)
          | (w|h|mw|mh|vw|vh)-(25|50|75|100|auto) | (fw|fs|fst)-\w+ | overflow-(auto|hidden|visible|scroll)
          | (btn|alert|badge|bg|border|text|table|list-group-item)-(primary|secondary|success|danger|warning|info|light|dark)
          | btn-(outline-\w+|sm|lg|link|close|group|toolbar)
          | text(-(sm|md|lg|xl|xxl))?-(start|center|end) | float(-(sm|md|lg|xl|xxl))?-(start|end|none)
          | text-(muted|nowrap|wrap|truncate|break|body-secondary|uppercase|lowercase|capitalize) | text-(bg|decoration)-\w+
          | table-(striped|bordered|borderless|hover|sm|responsive) | (in)?valid-(feedback|tooltip)
          | card-(header|body|footer|title|text|img-top)
          | form-(control|select)(-(sm|lg))? | form-(label|switch|check|check-input|check-label|group|text|floating) | input-group(-text)?
          | list-(group|unstyled|inline) | list-group-(item|flush) | rounded-(circle|pill|\d) | shadow-(sm|lg) | display-\d | visually-hidden
          | gap(-(sm|md|lg|xl|xxl))?-\d | (text|bg)-(white|body) | border-(0|top|bottom|start|end) | position-(relative|absolute|fixed|sticky|static)
        )$
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CompoundClass();

    [GeneratedRegex("""
        ^(
            container(-fluid)? | row | col | btn | table | card | badge | alert | modal | nav | navbar(-\w+)* | dropdown(-\w+)*
          | accordion(-\w+)* | breadcrumb(-item)? | pagination | progress(-bar)? | collapse | offcanvas(-\w+)* | toast | lead
          | spinner-(border|grow) | nav-(link|item|tabs|pills) | modal-(dialog|content|header|body|footer|title)
          | img-(fluid|thumbnail) | rounded | shadow | border | bi | bi-[\w-]+
        )$
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex SimpleClass();
}
