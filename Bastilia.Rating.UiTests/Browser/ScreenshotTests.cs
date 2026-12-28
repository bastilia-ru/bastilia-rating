using Bastilia.Rating.UiTests.Pages;
using Microsoft.Playwright;

namespace Bastilia.Rating.UiTests.Browser;

/// <summary>
/// Открывает каждую страницу в браузере, проверяет, что нет ошибок, и снимает её на компьютере и телефоне.
/// С эталоном снимки не сравниваются: они лежат в <c>artifacts/ui-screenshots</c>, а в CI — в артефактах прогона.
/// </summary>
[Collection(PortalCollection.Name)]
public class ScreenshotTests(PortalFixture fixture)
{
    // artifacts/bin/Bastilia.Rating.UiTests/{конфигурация}/ → artifacts/ui-screenshots
    private static readonly string Folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../ui-screenshots"));

    public static TheoryData<string> Paths() => [.. PortalPage.All.Select(page => page.Path)];

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Page_OpensInBrowserWithoutErrors(string path)
    {
        var portalPage = PortalPage.All.Single(page => page.Path == path);
        var role = portalPage.BrowserRole;
        await using var browser = await fixture.OpenBrowserPage(role);

        await browser.Goto(path);
        if (portalPage.Content is not null)
        {
            (await browser.Page.ContentAsync()).ShouldContain(portalPage.Content);
        }
        await TakeScreenshot(browser.Page, path, role);

        await browser.Page.SetViewportSizeAsync(BrowserPage.Phone.Width, BrowserPage.Phone.Height);
        await TakeScreenshot(browser.Page, path, role);

        await browser.ShouldHaveNoProblems();
    }

    private static async Task TakeScreenshot(IPage page, string path, TestRole role)
    {
        string name = path == "/" ? "home" : path.Trim('/').Replace('/', '-');
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(Folder, $"{name}-{role.ToString().ToLowerInvariant()}-{page.ViewportSize.ShouldNotBeNull().Width}.png"),
            FullPage = true,
            Animations = ScreenshotAnimations.Disabled,
        });
    }
}
