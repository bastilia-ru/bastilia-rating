namespace Bastilia.Rating.Portal.Common;

/// <summary>
/// Временный переключатель стилей на время отказа от Bootstrap (секция <c>UiStyles</c>).
/// Удаляется вместе с Bootstrap в https://github.com/bastilia-ru/bastilia-rating/issues/357.
/// </summary>
public class UiStylesOptions
{
    /// <summary>
    /// false (по умолчанию) — сайт на Bootstrap; true — вместо него базовый слой
    /// JoinRpg.Common.WebComponents (join-reset, join-base, Roboto).
    /// </summary>
    public bool WithoutBootstrap { get; set; }
}

internal static class UiStylesRegistration
{
    public static IServiceCollection AddUiStyles(this IServiceCollection services)
    {
        services.AddOptions<UiStylesOptions>().BindConfiguration("UiStyles");
        return services;
    }
}
