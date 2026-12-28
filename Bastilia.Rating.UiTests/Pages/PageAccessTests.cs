using System.Net;
using System.Reflection;
using Bastilia.Rating.Portal.Components;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace Bastilia.Rating.UiTests.Pages;

/// <summary>Какая роль какую страницу видит.</summary>
[Collection(PortalCollection.Name)]
public class PageAccessTests(PortalFixture fixture)
{
    // Способ отказа страницы выбирают сами: переадресация, код 403 или пояснение вместо содержимого
    private static readonly string[] RefusalPaths = ["/403", "/Account/AccessDenied"];

    public static TheoryData<string, TestRole> PagesAndRoles()
    {
        var data = new TheoryData<string, TestRole>();
        foreach (var page in PortalPage.All)
        {
            foreach (var role in Enum.GetValues<TestRole>())
            {
                data.Add(page.Path, role);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(PagesAndRoles))]
    public async Task Page_IsOpenOnlyToItsRoles(string path, TestRole role)
    {
        var page = PortalPage.All.Single(p => p.Path == path);
        var client = await fixture.GetClient(role);

        using var response = await client.GetAsync(path);
        string html = await response.ReadHtml();

        if (page.OpenTo.Contains(role))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            if (page.Content is not null)
            {
                html.ShouldContain(page.Content);
            }
        }
        else
        {
            html.ShouldNotContain(page.Content.ShouldNotBeNull());
            if (response.StatusCode == HttpStatusCode.Found)
            {
                response.GetRedirectPath().ShouldBeOneOf(role == TestRole.Guest ? ["/login", .. RefusalPaths] : RefusalPaths);
            }
            else
            {
                response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Forbidden);
            }
        }
    }

    [Fact]
    public async Task PageWithAuthorize_SendsGuestToLogin()
    {
        var client = await fixture.GetClient(TestRole.Guest);
        var paths = PortalPage.All.Where(page => FindComponents(page.Route).Any(c => c.IsDefined(typeof(AuthorizeAttribute)))).Select(page => page.Path).ToList();
        paths.ShouldContain("/admin/users/telegram");

        foreach (string path in paths)
        {
            using var response = await client.GetAsync(path);
            response.GetRedirectPath().ShouldBe("/login", path);
        }
    }

    [Fact]
    public void EveryPage_IsListed()
    {
        string[] listed = [.. PortalPage.All.Select(page => page.Route), .. PortalPage.ErrorRoutes];

        GetRoutes().Select(route => route.Template).Except(listed, StringComparer.OrdinalIgnoreCase)
            .ShouldBeEmpty($"Добавьте страницу и роли, которым она открыта, в {nameof(PortalPage)}.{nameof(PortalPage.All)}");
        PortalPage.All.Where(page => !FindComponents(page.Route).Any())
            .ShouldBeEmpty("Этих страниц в портале больше нет");
    }

    private static IEnumerable<Type> FindComponents(string route)
        => GetRoutes().Where(r => r.Template.Equals(route, StringComparison.OrdinalIgnoreCase)).Select(r => r.Component);

    private static IEnumerable<(string Template, Type Component)> GetRoutes()
        => from assembly in new[] { typeof(App).Assembly, typeof(Portal.Client._Imports).Assembly }
           from component in assembly.GetTypes()
           from route in component.GetCustomAttributes<RouteAttribute>()
           select (route.Template, component);
}
