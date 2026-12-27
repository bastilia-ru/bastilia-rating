using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Portal.Common;

/// <summary>
/// Разбор строк, которыми пользователя указывают в формах: числовой id, короткий ник (slug),
/// ссылка на профиль на joinrpg или на этом сайте.
/// </summary>
/// <remarks>
/// Один и тот же разбор нужен и подсказке под полем (<see cref="UserLinkResolveClient"/>), и сохранению формы —
/// иначе форма может сохранить не того, кого показала. Результат подходит <see cref="UserLoaderHelper"/>.
/// </remarks>
internal class UserLinkParser(IOptions<JoinRpgHostNamesOptions> hostNames)
{
    /// <summary>Возвращает id или короткий ник. Существование пользователя не проверяет.</summary>
    /// <exception cref="FormatException">Строка не разобрана. Текст — для пользователя.</exception>
    public string Parse(string userLink)
    {
        var text = userLink.Trim();
        if (text.Length == 0)
        {
            throw new FormatException("Не указан пользователь. " + ExpectedFormat);
        }

        // В id и нике косой черты нет, так что всё остальное — ссылка (возможно, скопированная без https://).
        if (!text.Contains('/'))
        {
            return text;
        }

        return ParseProfileUrl(text)
            ?? throw new FormatException($"Не удалось разобрать ссылку «{text}». " + ExpectedFormat);
    }

    /// <summary>То же для списка строк. Пустые строки пропускает.</summary>
    /// <exception cref="FormatException">Одна из строк не разобрана. Текст — для пользователя.</exception>
    public IReadOnlyList<string> ParseMany(IEnumerable<string> userLinks)
        => [.. userLinks.Where(link => !string.IsNullOrWhiteSpace(link)).Select(Parse)];

    private string ExpectedFormat
        => $"Введите ID, короткий ник или ссылку вида https://{hostNames.Value.MainHost}/user/1 или https://{hostNames.Value.RatingHost}/member/1.";

    private string? ParseProfileUrl(string text)
    {
        var url = text.Contains("://", StringComparison.Ordinal) ? text : "https://" + text;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }

        return uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries) switch
        {
            [var section, var user] when IsProfileSection(uri.Authority, section) => Uri.UnescapeDataString(user),
            _ => null,
        };
    }

    private bool IsProfileSection(string host, string section)
        => (Same(host, hostNames.Value.MainHost) && Same(section, "user"))
        || (Same(host, hostNames.Value.RatingHost) && Same(section, "member"));

    private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
