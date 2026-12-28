using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Bastilia.Rating.Portal.Client;
using Bastilia.Rating.Portal.Components.Pages.Projects;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using BastiliaProject = Bastilia.Rating.Domain.BastiliaProject;

namespace Bastilia.Rating.Tests;

/// <summary>
/// На /projects два списка, сортировка хранится в адресе: у каждого списка свои параметры.
/// </summary>
public partial class ProjectsPageSortTests
{
    private static readonly string[] ActiveByDefault = ["Активный Б", "Активный А", "Активный В"];
    private static readonly string[] CompletedByDefault = ["Прошедший А", "Прошедший В", "Прошедший Б"];

    [Fact]
    public async Task NoQuery_CompletedAreSortedByYear()
    {
        var (active, completed) = await RenderLists("");

        active.ShouldBe(ActiveByDefault);
        completed.ShouldBe(CompletedByDefault);
    }

    [Fact]
    public async Task ActiveSort_DoesNotAffectCompleted()
    {
        var (active, completed) = await RenderLists("?sort=Название проекта&direction=desc");

        active.ShouldBe(["Активный В", "Активный Б", "Активный А"]);
        completed.ShouldBe(CompletedByDefault);
    }

    // asc — то, что даёт первый щелчок по заголовку.
    [Fact]
    public async Task NameSort_FirstClick_IsAlphabetical()
    {
        var (active, completed) = await RenderLists("?sort=Название проекта&direction=asc&completed-sort=Название проекта&completed-direction=asc");

        active.ShouldBe(["Активный А", "Активный Б", "Активный В"]);
        completed.ShouldBe(["Прошедший А", "Прошедший Б", "Прошедший В"]);
    }

    [Fact]
    public async Task NewsSort_FirstClick_ShowsFreshFirst()
    {
        var (active, _) = await RenderLists("?sort=Новости&direction=asc");

        active.ShouldBe(["Активный Б", "Активный В", "Активный А"]);
    }

    [Fact]
    public async Task CompletedSort_DoesNotAffectActive()
    {
        var (active, completed) = await RenderLists("?completed-sort=Год&completed-direction=asc");

        active.ShouldBe(ActiveByDefault);
        completed.ShouldBe(["Прошедший Б", "Прошедший В", "Прошедший А"]);
    }

    private static async Task<(string[] Active, string[] Completed)> RenderLists(string query)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<NavigationManager>(new FakeNavigationManager("projects" + query));
        services.AddSingleton<IJSRuntime, FakeJsRuntime>();
        services.AddSingleton<IBastiliaProjectRepository, FakeProjectRepository>();
        services.AddSingleton<AuthenticationStateProvider, AnonymousStateProvider>();
        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();
        services.AddUserLinkLocator();

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, NullLoggerFactory.Instance);
        var html = await renderer.Dispatcher.InvokeAsync(
            async () => (await renderer.RenderComponentAsync<Projects>()).ToHtmlString());

        var tables = html.Split("<table")[1..];
        tables.Length.ShouldBe(2);
        return (ProjectNames(tables[0]), ProjectNames(tables[1]));
    }

    private static string[] ProjectNames(string html)
        => [.. ProjectLinkRegex().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value))];

    [GeneratedRegex("""<a href="/project/\d+">([^<]+)</a>""")]
    private static partial Regex ProjectLinkRegex();

    internal sealed class FakeNavigationManager : NavigationManager
    {
        private const string Root = "https://rating.example/";

        public FakeNavigationManager(string relativeUri)
            => Initialize(Root, new Uri(Root + relativeUri).AbsoluteUri);
    }

    internal sealed class FakeJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => throw new NotSupportedException();
    }

    private sealed class AnonymousStateProvider : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    private sealed class FakeProjectRepository : IBastiliaProjectRepository
    {
        public Task<IReadOnlyCollection<BastiliaProject>> GetAllProjects()
            => Task.FromResult<IReadOnlyCollection<BastiliaProject>>(
            [
                CreateProject(1, "Активный Б", lastNewsDate: new DateTimeOffset(2025, 5, 1, 12, 0, 0, TimeSpan.Zero)),
                CreateProject(2, "Активный А"),
                CreateProject(3, "Активный В", lastNewsDate: new DateTimeOffset(2024, 5, 1, 12, 0, 0, TimeSpan.Zero)),
                CreateProject(4, "Прошедший Б", new DateOnly(2021, 7, 1)),
                CreateProject(5, "Прошедший А", new DateOnly(2023, 7, 1)),
                CreateProject(6, "Прошедший В", new DateOnly(2022, 7, 1)),
            ]);

        public Task<BastiliaProjectWithDetails?> GetByIdAsync(BastiliaProjectId projectId) => throw new NotSupportedException();

        public Task<BastiliaProjectWithDetails?> GetBySlugAsync(string slug) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<BastiliaProject>> GetActiveProjects() => throw new NotSupportedException();

        public Task<IReadOnlyCollection<BastiliaCalendarItem>> GetProjectCalendarFor(int year) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<BastiliaProjectId>> GetProjectIdsForCoordinator(UserIdentification joinrpgUserId)
            => throw new NotSupportedException();

        private static BastiliaProject CreateProject(int id, string name, DateOnly? endDate = null, DateTimeOffset? lastNewsDate = null) => new(
            BastiliaProjectId: new BastiliaProjectId(id),
            ProjectName: name,
            ProjectType: ProjectType.MasteringGame,
            BrandType: BrandType.Bastilia,
            OngoingProject: false,
            ProjectOfTheYear: null,
            JoinrpgProjectId: null,
            KogdaIgraProjectId: null,
            ProjectUri: null,
            Coordinators: [],
            EndDate: endDate,
            ProjectLevel: null,
            HowToHelp: "",
            ProjectIconUri: new Uri("https://rating.example/icon.png"),
            Slug: null,
            DeletedAt: null,
            LastUpdatedAt: null,
            PlannedEndDate: null,
            TemplatesCount: 1,
            AchievementsCount: 1,
            LastNewsDate: lastNewsDate,
            CreateDate: new DateOnly(2020, 1, 1),
            NewsCadence: NewsCadence.Never,
            LastNewsReminderDate: null,
            NewsRemindersSent: 0);
    }
}
