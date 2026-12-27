using System.Net;
using Bastilia.Rating.Domain;
using Bastilia.Rating.Portal.Client;
using JoinRpg.Client;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;

namespace Bastilia.Rating.Portal.Common;

/// <summary>
/// Показывает в <see cref="JoinUserLinkEditor"/>, кого имел в виду пользователь.
/// </summary>
/// <remarks>
/// Вызывается по мере ввода, поэтому ничего не пишет в базу: импорт с joinrpg остаётся при сохранении формы
/// (<see cref="UserLinkFormLoader"/>, <see cref="UserLoaderHelper"/>).
/// <para>
/// Компонент показывает текст только у <see cref="FormatException"/> и <see cref="ServerProblemException"/>.
/// Остальные исключения (сеть, база) он считает временным сбоем: просит попробовать ещё раз и не запоминает ответ,
/// поэтому их здесь не ловим.
/// </para>
/// </remarks>
internal class UserLinkResolveClient(
    UserLinkParser parser,
    IBastiliaMemberRepository memberRepository,
    JoinUserInfoClient joinUserInfoClient) : IUserLinkResolveClient
{
    public async Task<UserLinkViewModel> ResolveUserLink(string userLink)
    {
        var userIdOrSlug = parser.Parse(userLink);

        if (!UserIdentification.TryParse(userIdOrSlug, null, out var userId))
        {
            var memberBySlug = await memberRepository.GetBySlugAsync(userIdOrSlug);
            return memberBySlug?.ToViewModel()
                ?? throw new ServerProblemException($"Пользователь «{userIdOrSlug}» не найден. По нику ищем только тех, кто уже есть на этом сайте, остальных укажите по ID.");
        }

        var member = await memberRepository.GetByIdAsync(userId);
        return member?.ToViewModel() ?? await ResolveFromJoinRpg(userId);
    }

    private async Task<UserLinkViewModel> ResolveFromJoinRpg(UserIdentification userId)
    {
        try
        {
            var info = await joinUserInfoClient.GetUserInfo(userId.Value)
                ?? throw new InvalidOperationException($"joinrpg вернул пустой ответ о пользователе {userId}");

            // В ответе есть ФИО и контакты — наружу только id и отображаемое имя.
            return new UserLinkViewModel(new UserIdentification(info.PlayerId), info.NickName, ViewMode.Show);
        }
        // Именно так x-api отвечает, если пользователя нет. 404 сюда не относится: это неверный адрес API.
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Gone)
        {
            throw new ServerProblemException($"Пользователь с ID {userId.Value} не найден.");
        }
    }
}

internal static class UserLinkResolveRegistration
{
    public static IServiceCollection AddUserLinkResolver(this IServiceCollection services)
        => services
            .AddTransient<UserLinkParser>()
            .AddTransient<IUserLinkResolveClient, UserLinkResolveClient>()
            .AddTransient<UserLinkFormLoader>();
}
