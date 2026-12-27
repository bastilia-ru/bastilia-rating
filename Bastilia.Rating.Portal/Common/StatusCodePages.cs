using Microsoft.AspNetCore.Diagnostics;

namespace Bastilia.Rating.Portal.Common;

internal static class StatusCodePages
{
    /// <summary>
    /// Вместо пустого ответа с кодом ошибки показывает страницу <c>/Error/{код}</c>. Код ответа не меняется.
    /// </summary>
    /// <remarks>
    /// Нельзя оборачивать в <c>UseWhen</c>: в ответвлении конвейера теряется общая маршрутизация,
    /// и <c>/Error/{код}</c> не находится — посетитель получает пустой ответ. Поэтому лишние запросы
    /// отсекаются через <see cref="IStatusCodePagesFeature"/>.
    /// </remarks>
    public static IApplicationBuilder UseHtmlStatusCodePages(this IApplicationBuilder app)
    {
        app.UseStatusCodePagesWithReExecute("/Error/{0}", createScopeForStatusCodePages: true);

        return app.Use((context, next) =>
        {
            if (!IsPageRequest(context.Request) && context.Features.Get<IStatusCodePagesFeature>() is { } feature)
            {
                feature.Enabled = false;
            }
            return next(context);
        });
    }

    /// <summary>
    /// Страницу открывает браузер, он просит text/html. Программам, пробам и загрузке стилей, скриптов
    /// и картинок нужен ответ без HTML; API — даже если его адрес открыли в браузере.
    /// </summary>
    private static bool IsPageRequest(HttpRequest request)
        => !request.Path.StartsWithSegments("/api")
            && request.GetTypedHeaders().Accept.Any(accept => accept.MediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase));
}
