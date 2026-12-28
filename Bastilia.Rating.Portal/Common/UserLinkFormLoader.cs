using System.Text.Json;
using Bastilia.Rating.Domain.DomainServices;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;

namespace Bastilia.Rating.Portal.Common;

/// <summary>
/// Превращает строки из <see cref="JoinUserLinkEditor"/> в пользователей при сохранении формы.
/// </summary>
/// <remarks>
/// Сначала проверяет все строки и только потом импортирует недостающих пользователей с joinrpg: если форму
/// не сохранить из-за одной строки, остальные не оставят следов в базе. В отличие от <see cref="UserLoaderHelper"/>,
/// никуда не уводит со страницы — ошибки показывает форма, введённое остаётся на месте.
/// </remarks>
internal class UserLinkFormLoader(
    IUserLinkResolveClient resolveClient,
    UserImportService userImportService,
    ILogger<UserLinkFormLoader> logger)
{
    /// <summary>Пустые строки пропускает, повторы одного пользователя убирает.</summary>
    public async Task<UserLinkFormResult> Load(IEnumerable<string> userLinks)
    {
        var userIds = new List<UserIdentification>();
        var errors = new List<string>();

        foreach (var link in userLinks.Select(link => link.Trim()).Where(link => link.Length > 0).Distinct())
        {
            await CollectErrors(link, errors, async () =>
            {
                var user = await resolveClient.ResolveUserLink(link);
                userIds.Add(user.UserId ?? throw new InvalidOperationException("У найденного пользователя нет ID"));
            },
            // Подробный текст JoinUserLinkEditor обычно уже показал под строкой, поэтому здесь причина короткая.
            // Совсем без неё нельзя: если при вводе joinrpg не отвечал, под строкой осталось «попробуйте ещё раз».
            exception => $"Исправьте или удалите строку «{link}»: "
                + (exception is FormatException ? "не удалось её разобрать" : "пользователь не найден"));
        }

        userIds = [.. userIds.Distinct()];
        if (errors.Count == 0)
        {
            foreach (var userId in userIds)
            {
                await CollectErrors(userId.Value.ToString(), errors, async () =>
                    _ = await userImportService.ImportUser(userId)
                        ?? throw new HttpRequestException("joinrpg вернул пустой ответ о пользователе"),
                    exception => exception.Message);
            }
        }

        return errors.Count == 0 ? new UserLinkFormResult(userIds, []) : new UserLinkFormResult([], errors);
    }

    private async Task CollectErrors(string userLink, List<string> errors, Func<Task> action, Func<Exception, string> describeRejection)
    {
        try
        {
            await action();
        }
        // У этих исключений текст написан для пользователя, см. UserLinkResolveClient.
        catch (Exception exception) when (exception is FormatException or ServerProblemException)
        {
            errors.Add(describeRejection(exception));
        }
        // Сбой связи, таймаут joinrpg или страница с ошибкой вместо JSON.
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(exception, "Не удалось проверить пользователя при сохранении формы");
            errors.Add($"Не удалось проверить пользователя «{userLink}»: joinrpg не отвечает. Попробуйте ещё раз.");
        }
    }
}

/// <param name="UserIds">Пользователи, которые точно есть в нашей базе. Пусто, если есть ошибки.</param>
/// <param name="Errors">Тексты для пользователя, по одному на строку с ошибкой.</param>
internal record UserLinkFormResult(IReadOnlyList<UserIdentification> UserIds, IReadOnlyList<string> Errors);
