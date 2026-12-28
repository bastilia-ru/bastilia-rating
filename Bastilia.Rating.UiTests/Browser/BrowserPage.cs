using Microsoft.Playwright;

namespace Bastilia.Rating.UiTests.Browser;

/// <summary>Окно браузера, которое помнит все неполадки: ошибки в консоли, ответы 4xx и 5xx, плашку об ошибке Blazor.</summary>
internal sealed class BrowserPage : IAsyncDisposable
{
    public static readonly ViewportSize Desktop = new() { Width = 1280, Height = 900 };
    public static readonly ViewportSize Phone = new() { Width = 390, Height = 844 };

    private readonly IBrowserContext context;
    private readonly List<string> problems = [];

    private BrowserPage(IBrowserContext context, IPage page)
    {
        this.context = context;
        Page = page;
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                AddProblem($"консоль: {message.Text}");
            }
        };
        page.PageError += (_, error) => AddProblem($"исключение: {error}");
        page.Response += (_, response) =>
        {
            if (response.Status >= 400)
            {
                AddProblem($"{response.Status} {response.Url}");
            }
        };
    }

    public IPage Page { get; }

    public static async Task<BrowserPage> Open(IBrowser browser, Uri baseAddress, TestRole role, ViewportSize viewport)
    {
        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = baseAddress.ToString(),
            ViewportSize = viewport,
            Locale = "ru-RU",
            TimezoneId = "Europe/Moscow",
        });
        // Чужие сайты (логотип в меню) не открываем: тест не должен зависеть от сети
        await context.RouteAsync(url => new Uri(url).Authority != baseAddress.Authority, route => route.FulfillAsync(new RouteFulfillOptions
        {
            ContentType = "image/svg+xml",
            Body = """<svg xmlns="http://www.w3.org/2000/svg" width="150" height="50"><rect width="150" height="50" fill="#999"/></svg>""",
        }));

        var page = new BrowserPage(context, await context.NewPageAsync());
        await page.Page.GotoAsync(TestLogin.GetLoginPath(role, "/about"));
        return page;
    }

    /// <summary>Открывает страницу и ждёт, пока она загрузится целиком, а интерактивная — оживёт.</summary>
    public async Task Goto(string path)
    {
        var response = (await Page.GotoAsync(path)).ShouldNotBeNull();
        bool isInteractive = (await response.TextAsync()).Contains("<!--Blazor:{\"type\":\"server\"");
        if (isInteractive)
        {
            await WaitForInteractive();
        }
        await Page.EvaluateAsync("() => document.fonts.ready");
    }

    /// <summary>
    /// Ждёт, пока Blazor Server подключится и заменит готовый HTML живым: до этого введённое пропадёт, а на снимок
    /// может попасть «Идёт загрузка». Публичного признака у Blazor нет, смотрим на его обработчики событий на элементах.
    /// Поэтому интерактивную страницу открывайте под ролью, которой видна хотя бы одна форма или кнопка.
    /// </summary>
    public Task WaitForInteractive()
        => Page.WaitForFunctionAsync("""
            () => [...document.querySelectorAll('main *')].some(element => Object.keys(element).some(key => key.startsWith('_blazorEvents')))
            """);

    public async Task ShouldHaveNoProblems()
    {
        // Плашку прячет CSS: пока он не загружен, она видна всегда
        await Page.WaitForLoadStateAsync();
        if (await Page.Locator("#blazor-error-ui").IsVisibleAsync())
        {
            AddProblem("показана плашка об ошибке Blazor");
        }
        lock (problems)
        {
            problems.ShouldBeEmpty(Page.Url);
        }
    }

    public async ValueTask DisposeAsync() => await context.DisposeAsync();

    private void AddProblem(string problem)
    {
        lock (problems)
        {
            problems.Add(problem);
        }
    }
}
