using System.Net;

namespace Bastilia.Rating.UiTests.Pages;

internal static class HttpResponseExtensions
{
    /// <summary>HTML с раскрытыми сущностями: Blazor пишет кириллицу как <c>&amp;#x410;</c>.</summary>
    public static async Task<string> ReadHtml(this HttpResponseMessage response)
        => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    public static async Task<string> GetPage(this HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, path);
        return await response.ReadHtml();
    }

    /// <summary>Куда переадресует ответ, без адреса сайта и параметров.</summary>
    public static string? GetRedirectPath(this HttpResponseMessage response)
        => response.Headers.Location is { } location ? new Uri(new Uri("http://localhost"), location).AbsolutePath : null;
}
