using System.Net;
using Bastilia.Rating.UiTests.Browser;
using Microsoft.Playwright;

namespace Bastilia.Rating.UiTests;

/// <summary>
/// Портал и браузер. Тесты из <see cref="PortalCollection"/> делят один экземпляр и данные не меняют.
/// Тем, кто меняет, нужен свой экземпляр: порядок тестов не определён.
/// </summary>
public sealed class PortalFixture : IAsyncLifetime
{
    private readonly Dictionary<TestRole, HttpClient> clients = [];
    private PortalHost portal = null!;
    private IPlaywright? playwright;
    private IBrowser? browser;

    public async Task InitializeAsync() => portal = await PortalHost.Start();

    /// <summary>Клиент, вошедший под ролью. Переадресации не выполняет: по ним видны отказы в доступе.</summary>
    public async Task<HttpClient> GetClient(TestRole role)
    {
        if (!clients.TryGetValue(role, out var client))
        {
            client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }) { BaseAddress = portal.BaseAddress };
            using var response = await client.GetAsync(TestLogin.GetLoginPath(role));
            response.StatusCode.ShouldBe(HttpStatusCode.Found);
            clients[role] = client;
        }
        return client;
    }

    /// <summary>Новое окно браузера, вошедшее под ролью. Браузер запускается при первом обращении.</summary>
    internal async Task<BrowserPage> OpenBrowserPage(TestRole role, ViewportSize? viewport = null)
    {
        playwright ??= await Playwright.CreateAsync();
        // Больше обычных 5 секунд: в CI первая страница открывается на холодном портале
        Assertions.SetDefaultExpectTimeout(20_000);
        // Установленный Chrome: в CI он есть в образе ubuntu-24.04, скачивать ничего не нужно
        browser ??= await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
        return await BrowserPage.Open(browser, portal.BaseAddress, role, viewport ?? BrowserPage.Desktop);
    }

    public async Task DisposeAsync()
    {
        foreach (var client in clients.Values)
        {
            client.Dispose();
        }
        if (browser is not null)
        {
            await browser.DisposeAsync();
        }
        playwright?.Dispose();
        await portal.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class PortalCollection : ICollectionFixture<PortalFixture>
{
    public const string Name = "Портал";
}
