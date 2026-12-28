using System.Net;
using System.Text.RegularExpressions;
using Bastilia.Rating.Portal.Client;
using Bastilia.Rating.Portal.Client.Components.BastiliaUsers;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace Bastilia.Rating.Tests;

/// <summary>Таблица рейтинга: порядок столбцов и строк, стрелка в заголовке соответствует порядку.</summary>
public partial class MemberListSortTests
{
    [Theory]
    [InlineData("", "Рейтинг", "descending", "Вера", "Анна", "Борис")]
    [InlineData("?sort=Имя&direction=asc", "Имя", "ascending", "Анна", "Борис", "Вера")] // первый щелчок
    [InlineData("?sort=Имя&direction=desc", "Имя", "descending", "Вера", "Борис", "Анна")]
    [InlineData("?sort=Рейтинг&direction=asc", "Рейтинг", "ascending", "Борис", "Анна", "Вера")]
    [InlineData("?sort=Исторический&direction=asc", "Исторический", "ascending", "Анна", "Вера", "Борис")]
    [InlineData("?sort=Исторический&direction=desc", "Исторический", "descending", "Борис", "Вера", "Анна")]
    public async Task Rows_AreInOrderShownByArrow(string query, string sortedColumn, string arrow, params string[] expectedNames)
    {
        var html = await Render(query);

        MemberLinkRegex().Matches(html).Select(m => m.Groups[1].Value).ShouldBe(expectedNames);
        Headers(html).Where(h => h.Arrow != "none").ShouldHaveSingleItem().ShouldBe((sortedColumn, arrow));
    }

    [Fact]
    public async Task Rating_IsNextToName()
        => Headers(await Render("")).Select(h => h.Title).ShouldBe(["Имя", "Рейтинг", "Статус", "Исторический"]);

    private static List<(string Title, string Arrow)> Headers(string html)
        => [.. HeaderRegex().Matches(html).Select(m => (m.Groups["title"].Value.Trim(), m.Groups["arrow"].Value))];

    private static async Task<string> Render(string query)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<NavigationManager>(new ProjectsPageSortTests.FakeNavigationManager("members/rating" + query));
        services.AddSingleton<IJSRuntime, ProjectsPageSortTests.FakeJsRuntime>();
        services.AddUserLinkLocator();

        BastiliaMember[] members =
        [
            CreateMember(1, "Борис", activePoints: 1, expiredPoints: 30),
            CreateMember(2, "Вера", activePoints: 10, expiredPoints: 5),
            CreateMember(3, "Анна", activePoints: 5, expiredPoints: 0),
        ];

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, NullLoggerFactory.Instance);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(MemberList.Members)] = members });
        return WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(
            async () => (await renderer.RenderComponentAsync<MemberList>(parameters)).ToHtmlString()));
    }

    private static BastiliaMember CreateMember(int id, string name, int activePoints, int expiredPoints)
    {
        var link = new UserLink(new UserIdentification(id), name);
        return new(link.JoinrpgUserId, name, AvatarUrl: "", Slug: null, ParticipateInRating: true, StatusHistory: [], HisProjects: [],
            Achievements: [CreateAchievement(activePoints, expirationDate: null), CreateAchievement(expiredPoints, new DateOnly(2021, 1, 1))],
            BirthDay: null, Telegram: null);

        MemberAchievement CreateAchievement(int points, DateOnly? expirationDate) => new(
            "Ачивка", "", new Uri("https://rating.example/icon.png"), points, new DateOnly(2020, 1, 1), GrantedBy: link,
            RemoveDate: null, RemovedBy: null, expirationDate, ProjectLink: null, ParticipateInRating: true, User: link,
            UserAvatar: new Uri("https://rating.example/avatar.png"));
    }

    private sealed record UserLink(UserIdentification JoinrpgUserId, string UserName) : IUserLink
    {
        public string? Slug => null;
    }

    [GeneratedRegex("""<a [^>]*href="[^"]*/member/\d+"[^>]*>(?:<[^>]*>|\s)*([^<]+?)\s*<""")]
    private static partial Regex MemberLinkRegex();

    [GeneratedRegex("""<th [^>]*aria-sort="(?<arrow>\w+)".*?class="col-title-text"[^>]*>(?<title>[^<]+)<""", RegexOptions.Singleline)]
    private static partial Regex HeaderRegex();
}
