using System.Security.Claims;
using Bastilia.Rating.Portal.Auth;
using Bastilia.Rating.Portal.Components.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bastilia.Rating.Tests;

public class NavMenuTests
{
    private const string AdminLink = "href=\"admin\"";
    private const int SiteAdminId = 1;
    private const int OtherUserId = 2;

    [Theory]
    [InlineData(SiteAdminId, null)]
    [InlineData(SiteAdminId, BastiliaRoles.President)]
    public async Task SiteAdmin_SeesAdminLink(int userId, string? role)
    {
        var html = await RenderMenu(CreateUser(userId, role));

        html.ShouldContain(AdminLink);
        html.ShouldContain("href=\"logout\"");
    }

    // Координатор проекта — не роль: для меню он такой же пользователь, как любой вошедший.
    [Theory]
    [InlineData(OtherUserId, null)]
    [InlineData(OtherUserId, BastiliaRoles.Member)]
    [InlineData(OtherUserId, BastiliaRoles.President)]
    public async Task NotSiteAdmin_DoesNotSeeAdminLink(int userId, string? role)
    {
        // Проекты под управлением пункт меню не открывают (#362).
        var html = await RenderMenu(CreateUser(userId, role), managedProjects: [new BastiliaProjectId(4)]);

        html.ShouldNotContain(AdminLink);
        html.ShouldContain("href=\"logout\"");
    }

    [Fact]
    public async Task Guest_DoesNotSeeAdminLink()
    {
        var html = await RenderMenu(new ClaimsPrincipal(new ClaimsIdentity()));

        html.ShouldNotContain(AdminLink);
        html.ShouldContain("href=\"login\"");
    }

    private static ClaimsPrincipal CreateUser(int userId, string? role)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, userId.ToString())];
        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static async Task<string> RenderMenu(ClaimsPrincipal user, HashSet<BastiliaProjectId>? managedProjects = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SiteAdmin:AdminUserIds:0"] = SiteAdminId.ToString() })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSiteAdminAuthorization(configuration);
        services.AddCascadingAuthenticationState();
        services.AddSingleton<AuthenticationStateProvider>(new StubAuthenticationStateProvider(user));
        services.AddSingleton<NavigationManager, StubNavigationManager>();
        // Так же, как MainLayout передаёт список проектов под управлением.
        services.AddCascadingValue(_ => managedProjects ?? []);

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<NavMenu>()).ToHtmlString());
    }

    private sealed class StubAuthenticationStateProvider(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
    }

    private sealed class StubNavigationManager : NavigationManager
    {
        public StubNavigationManager() => Initialize("https://example.test/", "https://example.test/");
    }
}
