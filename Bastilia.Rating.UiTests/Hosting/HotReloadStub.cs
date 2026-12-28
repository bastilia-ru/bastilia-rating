using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Bastilia.Rating.UiTests.Hosting;

/// <summary>
/// В сборке Debug SDK добавляет на страницы скрипт горячей перезагрузки. Он спрашивает настройки по этому адресу,
/// а отвечает на него только <c>dotnet watch</c>. Без ответа в консоли браузера была бы ошибка 404,
/// поэтому говорим, что перезагрузка выключена. В Release и в опубликованном портале скрипта нет.
/// </summary>
internal sealed class HotReloadStub : IStartupFilter
{
    private const string SettingsPath = "/_framework/dotnet-browser-tools/hot-reload-settings.json";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) => context.Request.Path == SettingsPath
            ? context.Response.WriteAsJsonAsync(new { hotReload = false })
            : nextMiddleware(context));
        next(app);
    };
}
