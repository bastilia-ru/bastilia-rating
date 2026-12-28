using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Bastilia.Rating.UiTests.Browser;

/// <summary>
/// Сценарии с кликами. Элементы ищем по назначению (адрес ссылки, вид поля), а не по надписям и классам.
/// Портал здесь свой: сценарии меняют данные, и на снимках страниц этого быть не должно.
/// </summary>
public partial class InteractionTests(PortalFixture fixture) : IClassFixture<PortalFixture>
{
    /// <summary>Строки поля «Координаторы»: само поле узнаём по скрытому инпуту с именем свойства.</summary>
    private const string CoordinatorRows = "main form div:has(> input[type=hidden][name$=Coordinators]) > fieldset input";

    [Fact]
    public async Task Coordinator_PublishesNews()
    {
        string text = $"Проверка публикации {Guid.NewGuid()}";
        await using var browser = await fixture.OpenBrowserPage(TestRole.Coordinator);
        var form = browser.Page.Locator("main form:has(textarea)");
        var news = browser.Page.Locator("main").GetByText(text);

        await browser.Goto("/project/turnir/news");
        await form.Locator("textarea").FillAsync(text);
        await form.Locator("button[type=submit]").ClickAsync();
        await Assertions.Expect(form.Locator("textarea")).ToHaveValueAsync("");
        await Assertions.Expect(news).ToBeVisibleAsync();

        await browser.Goto("/project/turnir/news");
        await Assertions.Expect(news).ToBeVisibleAsync();
        await browser.ShouldHaveNoProblems();
    }

    [Fact]
    public async Task President_CreatesProjectFromKogdaIgra()
    {
        await using var browser = await fixture.OpenBrowserPage(TestRole.President);

        await browser.Goto("/projects/from-kogda-igra");
        await browser.Page.Locator("main form input[type=number]").FillAsync("990555");
        await browser.Page.Locator("main form button[type=submit]").ClickAsync();
        await Assertions.Expect(browser.Page).ToHaveURLAsync(CreateFromGameUrl());

        await browser.Page.Locator("main form button[type=submit]").ClickAsync();
        await Assertions.Expect(browser.Page).ToHaveURLAsync(ManageUrl());
        await browser.WaitForInteractive();
        await browser.ShouldHaveNoProblems();
    }

    [Fact]
    public async Task President_PastesCoordinatorListOnCreatePage()
    {
        await using var browser = await fixture.OpenBrowserPage(TestRole.President);
        var rows = browser.Page.Locator(CoordinatorRows);

        await browser.Goto("/projects/create");
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        // Обработчик вставки подключается чуть позже самой формы: повторяем, пока он не перехватит событие.
        await browser.Page.WaitForFunctionAsync("""
            input => {
                const clipboardData = new DataTransfer();
                clipboardData.setData('text', '1\n42');
                return !input.dispatchEvent(new ClipboardEvent('paste', { clipboardData, bubbles: true, cancelable: true }));
            }
            """, await rows.ElementHandleAsync());

        // Последняя строка пустая — для следующего пользователя.
        await Assertions.Expect(rows).ToHaveCountAsync(3);
        await Assertions.Expect(rows.Nth(0)).ToHaveValueAsync("1");
        await Assertions.Expect(rows.Nth(1)).ToHaveValueAsync("42");
        await browser.ShouldHaveNoProblems();
    }

    [Fact]
    public async Task UnknownCoordinatorOnCreatePage_ReasonShownOnce()
    {
        await using var browser = await fixture.OpenBrowserPage(TestRole.President);
        var rows = browser.Page.Locator(CoordinatorRows);

        await browser.Goto("/projects/create");
        await rows.First.FillAsync("no-such-user");
        await browser.Page.Locator("main form button[type=submit]").ClickAsync();

        await Assertions.Expect(rows.First).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(browser.Page.Locator("main").GetByText("«no-such-user» не найден")).ToHaveCountAsync(1);
        await browser.ShouldHaveNoProblems();
    }

    [Fact]
    public async Task Menu_OpensOnPhoneAndLeadsToPage()
    {
        await using var browser = await fixture.OpenBrowserPage(TestRole.Guest, BrowserPage.Phone);
        var link = browser.Page.Locator("nav a[href=projects]");

        await browser.Goto("/about");
        await Assertions.Expect(link).ToBeHiddenAsync();
        await browser.Page.Locator("#menu-toggle").ClickAsync();
        await link.ClickAsync();

        await Assertions.Expect(browser.Page).ToHaveURLAsync(ProjectsUrl());
        await Assertions.Expect(browser.Page.Locator("main a[href*='/project/']").First).ToBeVisibleAsync();
        await browser.ShouldHaveNoProblems();
    }

    [Fact]
    public async Task User_LogsOutAndLogsIn()
    {
        await using var browser = await fixture.OpenBrowserPage(TestRole.Member);
        var login = browser.Page.Locator("nav a[href=login]");
        var logout = browser.Page.Locator("nav a[href=logout]");

        await browser.Goto("/about");
        await logout.ClickAsync();
        await Assertions.Expect(login).ToBeVisibleAsync();

        await login.ClickAsync();
        await browser.Page.Locator($"a[href*='{nameof(TestRole.President)}']").ClickAsync();
        await Assertions.Expect(logout).ToBeVisibleAsync();
        await browser.ShouldHaveNoProblems();
    }

    [GeneratedRegex(@"/projects/create\?kogdaIgraId=990555$")]
    private static partial Regex CreateFromGameUrl();

    [GeneratedRegex(@"/project/\d+/manage$")]
    private static partial Regex ManageUrl();

    [GeneratedRegex("/projects$")]
    private static partial Regex ProjectsUrl();
}
