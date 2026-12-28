using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Bastilia.Rating.Tests;

/// <summary>
/// Страницы «Не найдено» и «Нет доступа» на настоящем конвейере портала: посетитель видит страницу
/// с правильным кодом, а программы (API, пробы, загрузка статики) HTML не получают.
/// </summary>
public class ErrorPagesTests(ErrorPagesTests.PortalFactory factory) : IClassFixture<ErrorPagesTests.PortalFactory>
{
    private const string BrowserAccept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
    private const string EnhancedNavigationAccept = "text/html; blazor-enhanced-nav=on";
    // Без открывающего тега: Blazor добавляет в него атрибут изоляции стилей.
    private const string NotFoundTitle = ">Страница не найдена</h1>";
    private const string ForbiddenTitle = ">Нет доступа</h1>";
    private const int SiteAdminId = 1;
    private const int OtherUserId = 77;

    [Theory]
    [InlineData("/no-such-page", BrowserAccept)]
    [InlineData("/no/such/page", BrowserAccept)]
    [InlineData("/no-such-page", EnhancedNavigationAccept)]
    [InlineData("/404", BrowserAccept)]
    public async Task UnknownAddress_ShowsNotFoundPage(string path, string accept)
        => await ShouldBePage(await Get(path, accept), HttpStatusCode.NotFound, NotFoundTitle);

    [Fact]
    public async Task PostToUnknownAddress_ShowsNotFoundPage()
        => await ShouldBePage(await Send(HttpMethod.Post, "/no-such-page", BrowserAccept), HttpStatusCode.NotFound, NotFoundTitle);

    [Fact]
    public async Task UnknownAddress_ShowsNotFoundPageToLoggedInUser()
        => await ShouldBePage(await Get("/no-such-page", BrowserAccept, await LogIn()), HttpStatusCode.NotFound, NotFoundTitle);

    [Fact]
    public async Task UnknownProject_LeadsToNotFoundPage()
    {
        var response = await Get("/project/404", BrowserAccept);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        await ShouldBePage(await Get(LocationOf(response), BrowserAccept), HttpStatusCode.NotFound, NotFoundTitle);
    }

    [Theory]
    [InlineData("/admin")] // запрет политикой
    [InlineData("/admin/users/telegram")]
    [InlineData("/project/1/manage")] // проверка в коде страницы
    public async Task PageWithoutRights_LeadsToForbiddenPage(string path)
    {
        var cookie = await LogIn();

        var response = await Get(path, BrowserAccept, cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        await ShouldBePage(await Get(LocationOf(response), BrowserAccept, cookie), HttpStatusCode.Forbidden, ForbiddenTitle);
    }

    [Theory]
    [InlineData("/api/no-such-method", BrowserAccept)]
    [InlineData("/no-such-page", "*/*")]
    [InlineData("/no-such-page", null)]
    [InlineData("/no-such-style.css", "text/css,*/*;q=0.1")]
    [InlineData("/_framework/no-such-script.js", "*/*")]
    [InlineData("/_content/no-such-image.png", "image/avif,image/webp,*/*;q=0.8")]
    public async Task NotPageRequest_GetsBareNotFound(string path, string? accept)
    {
        var response = await Get(path, accept);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/health/live", HttpStatusCode.OK, "Healthy")]
    [InlineData("/health/ready", HttpStatusCode.ServiceUnavailable, "Unhealthy")]
    public async Task HealthCheck_KeepsPlainTextAnswer(string path, HttpStatusCode statusCode, string body)
    {
        var response = await Get(path, BrowserAccept);

        response.StatusCode.ShouldBe(statusCode);
        (await response.Content.ReadAsStringAsync()).ShouldBe(body);
    }

    [Fact]
    public async Task StaticFile_IsServedAsIs()
    {
        var response = await Get("/app.css", BrowserAccept);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/css");
    }

    [Fact]
    public async Task TelegramWebhookWithWrongSecret_GetsBareUnauthorized()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Portal.Common.Telegram.TelegramWebhookRegistrar.WebhookPath)
        {
            Content = new StringContent("""{"update_id":1}""", System.Text.Encoding.UTF8, "application/json"),
        };

        var response = await CreateClient().SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task ProtectedPage_SendsGuestToLogin()
    {
        var response = await Get("/admin", BrowserAccept);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        LocationOf(response).ShouldStartWith("/login?");
    }

    [Fact]
    public async Task AdminPage_OpensForSiteAdmin()
    {
        var response = await Get("/admin", BrowserAccept, await LogIn(SiteAdminId));

        await ShouldBePage(response, HttpStatusCode.OK, "href=\"/admin/users/telegram\"");
    }

    [Fact]
    public async Task FailedOAuthCallback_KeepsItsOwnAnswer()
    {
        // Без state ответ формирует OpenIddict, до страницы ошибки дело не доходит.
        var response = await Get("/signin-joinrpg?code=1", BrowserAccept);

        ((int)response.StatusCode).ShouldBeInRange(400, 499);
        response.Content.Headers.ContentType?.MediaType.ShouldNotBe("text/html");
        (await response.Content.ReadAsStringAsync()).ShouldNotBeEmpty();
    }

    private static async Task ShouldBePage(HttpResponseMessage response, HttpStatusCode statusCode, string title)
    {
        response.StatusCode.ShouldBe(statusCode);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()).ShouldContain(title);
    }

    private static string LocationOf(HttpResponseMessage response)
        => new Uri(new Uri("https://localhost"), response.Headers.Location.ShouldNotBeNull()).PathAndQuery;

    private Task<HttpResponseMessage> Get(string path, string? accept, string? cookie = null)
        => Send(HttpMethod.Get, path, accept, cookie);

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accept, string? cookie = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (accept is not null)
        {
            request.Headers.Add("Accept", accept);
        }
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }
        return await CreateClient().SendAsync(request);
    }

    private async Task<string> LogIn(int userId = OtherUserId)
    {
        var response = await Get($"{PortalFactory.LogInPath}?id={userId}", accept: null);
        return response.Headers.GetValues("Set-Cookie").ShouldHaveSingleItem().Split(';')[0];
    }

    private HttpClient CreateClient() => factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });

    /// <summary>Портал без базы и фоновых служб. Вход — настоящей cookie-схемой, минуя id.joinrpg.ru.</summary>
    public sealed class PortalFactory : WebApplicationFactory<Program>
    {
        internal const string LogInPath = "/__test/login";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Production);
            builder.UseSetting("ConnectionStrings:BastiliaRating", "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=1");
            builder.UseSetting("Telegram:WebhookSecret", "secret");
            builder.UseSetting("SiteAdmin:AdminUserIds:0", SiteAdminId.ToString());
            // Запасной маршрут статики на любой адрес есть только в неопубликованной сборке, на проде его нет.
            builder.UseSetting("DisableStaticAssetNotFoundRuntimeFallback", "true");
            builder.ConfigureTestServices(services =>
            {
                foreach (var service in services
                    .Where(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType?.Name != "GenericWebHostService")
                    .ToList())
                {
                    services.Remove(service);
                }
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.Replace(ServiceDescriptor.Transient<IBastiliaProjectRepository, FakeProjectRepository>());
                services.AddHealthChecks().AddCheck("always-broken", () => HealthCheckResult.Unhealthy(), tags: ["ready"]);
                services.AddSingleton<IStartupFilter, LogInFilter>();
            });
        }

        private sealed class LogInFilter : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
            {
                app.Map(LogInPath, branch => branch.Run(context => context.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, context.Request.Query["id"].ToString()), new Claim(ClaimTypes.Name, "Вошедший")],
                        CookieAuthenticationDefaults.AuthenticationScheme)))));
                next(app);
            };
        }
    }

    /// <summary>Единственный проект — с id 1, координаторов у него нет.</summary>
    private sealed class FakeProjectRepository : IBastiliaProjectRepository
    {
        public Task<BastiliaProjectWithDetails?> GetByIdAsync(BastiliaProjectId projectId)
            => Task.FromResult(projectId.Value == 1 ? CreateProject(projectId) : null);

        public Task<BastiliaProjectWithDetails?> GetBySlugAsync(string slug) => Task.FromResult<BastiliaProjectWithDetails?>(null);

        public Task<IReadOnlyCollection<BastiliaProjectId>> GetProjectIdsForCoordinator(UserIdentification joinrpgUserId)
            => Task.FromResult<IReadOnlyCollection<BastiliaProjectId>>([]);

        public Task<IReadOnlyCollection<Domain.BastiliaProject>> GetActiveProjects() => throw new NotImplementedException();
        public Task<IReadOnlyCollection<Domain.BastiliaProject>> GetAllProjects() => throw new NotImplementedException();
        public Task<IReadOnlyCollection<BastiliaCalendarItem>> GetProjectCalendarFor(int year) => throw new NotImplementedException();

        private static BastiliaProjectWithDetails CreateProject(BastiliaProjectId id) => new(
            id, "Чужой проект", default, default, OngoingProject: true, ProjectOfTheYear: null,
            JoinrpgProjectId: null, KogdaIgraProjectId: null, ProjectUri: null,
            Coordinators: [], ProjectMemberAchievements: [], Templates: [],
            endDate: null, projectLevel: null, HowToHelp: "", ProjectDescription: "",
            ProjectIconUri: new Uri("https://example.org/icon.png"), slug: null, deletedAt: null, lastUpdatedAt: null,
            plannedEndDate: null, lastNewsDate: null, createDate: new DateOnly(2026, 1, 1), newsCadence: default,
            lastNewsReminderDate: null, newsRemindersSent: 0);
    }
}
