using static Bastilia.Rating.UiTests.Hosting.TestRole;

namespace Bastilia.Rating.UiTests.Pages;

/// <summary>Страница портала и кому она открыта.</summary>
/// <param name="Path">Адрес на данных <see cref="SeedData"/>.</param>
/// <param name="Route">Маршрут из директивы <c>@page</c>.</param>
/// <param name="OpenTo">Роли, которым страница открыта. Всем остальным она <paramref name="Content"/> не показывает.</param>
/// <param name="Content">
/// Кусок HTML, по которому видно, что страница показала своё содержимое: имя из тестовых данных, форма, адрес ссылки.
/// Надписи и заголовки не годятся: их меняют.
/// </param>
internal sealed record PortalPage(string Path, string Route, TestRole[] OpenTo, string? Content = null)
{
    /// <summary>Под кем открывать страницу в браузере и снимать.</summary>
    public TestRole BrowserRole { get; init; } = OpenTo[0];

    private static readonly TestRole[] Everyone = Enum.GetValues<TestRole>();

    /// <summary>Все страницы портала. Новую страницу добавляйте сюда: за этим следит <see cref="PageAccessTests.EveryPage_IsListed"/>.</summary>
    public static readonly PortalPage[] All =
    [
        new("/", "/", Everyone),
        new("/about", "/about", Everyone),
        new("/members", "/members/", Everyone, "Агата Винтер"),
        new("/members/actual", "/members/actual", Everyone, "Агата Винтер"),
        new("/members/history", "/members/history", Everyone, "Гектор Старый"),
        new("/members/rating", "/members/rating", Everyone, "Тихон Лесной"),
        new("/member/marta", "/member/{UserIdentificator}", Everyone, "Защитник брода"),
        new("/projects", "/projects", Everyone, "Летняя школа мастеров"),
        new("/projects/deleted", "/projects/deleted", Everyone, "Отменённый маскарад"),
        new("/projects/templates", "/projects/templates", Everyone, "Распорядитель бала"),
        new("/project/chernyi-brod", "/project/{projectId}", Everyone, "Мастер осадного дела"),
        new("/project/letnyaya-shkola/news", "/project/{projectId}/news", Everyone, "https://example.org/shkola/rules") { BrowserRole = Coordinator },
        new("/calendar/2026", "/calendar/{yearParam:int?}", Everyone, "Зимний ужин в крепости"),
        new("/calendar/ical-help", "/calendar/ical-help", Everyone, "/api/calendar/ical"),

        new("/projects/create", "/projects/create", [President], "<form"),
        new("/projects/from-kogda-igra", "/projects/from-kogda-igra", [President], "<form"),
        // Координатор управляет своим проектом, но не чужим
        new("/project/letnyaya-shkola/manage", "/project/{ProjectId}/manage", [Coordinator, President], "Методист"),
        new("/project/solveig/manage", "/project/{ProjectId}/manage", [President], "<form"),
        new("/admin", "/admin/", [Admin], "/admin/users/telegram"),
        new("/admin/users/telegram", "/admin/users/telegram", [Admin], "example_strazh"),
    ];

    /// <summary>Страницы ошибок: туда попадают переадресацией, прав у них нет.</summary>
    public static readonly string[] ErrorRoutes = ["/Error", "/Error/{StatusCode:int}", "/404", "/403", "/Account/AccessDenied"];
}
