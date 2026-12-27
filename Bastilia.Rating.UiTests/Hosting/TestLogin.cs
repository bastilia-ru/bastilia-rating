using System.Net;
using System.Security.Claims;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Bastilia.Rating.UiTests.Hosting;

/// <summary>
/// Вход без id.joinrpg.ru. Подменяется только проверка личности: claims собирает настоящий обработчик входа
/// портала, cookie ставит и читает настоящая схема. Поэтому права и отказы в доступе — как на проде.
/// </summary>
internal sealed class TestLogin : IStartupFilter
{
    private const string LoginAsPath = "/__uitests/login";

    public static string GetLoginPath(TestRole role, string returnUrl = "/")
        => $"{LoginAsPath}/{role}?returnUrl={Uri.EscapeDataString(returnUrl)}";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        // Не Map: он добавляет свой путь в PathBase, и cookie действовала бы только внутри него
        app.Use((context, nextMiddleware) =>
        {
            if (context.Request.Path.StartsWithSegments(LoginAsPath, out var role))
            {
                return LoginAs(context, role.Value?.TrimStart('/'));
            }
            // Вместо перехода на id.joinrpg.ru
            return context.Request.Path == "/login" ? ShowRoles(context) : nextMiddleware(context);
        });
        next(app);
    };

    private static async Task LoginAs(HttpContext context, string? roleName)
    {
        if (!Enum.TryParse<TestRole>(roleName, ignoreCase: true, out var role))
        {
            await Results.NotFound().ExecuteAsync(context);
            return;
        }

        if (role.GetUserId() is int userId)
        {
            await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, await CreatePrincipal(context, new UserIdentification(userId)));
        }
        else
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        string returnUrl = context.Request.Query["returnUrl"].FirstOrDefault() ?? "/";
        await Results.LocalRedirect(returnUrl).ExecuteAsync(context);
    }

    /// <summary>То же, что делает <c>/signin-joinrpg</c> после ответа id.joinrpg.ru.</summary>
    private static async Task<ClaimsPrincipal> CreatePrincipal(HttpContext context, UserIdentification userId)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, userId.Value.ToString())];
        await context.RequestServices.GetRequiredService<IJoinUserLoginHandler>()
            .HandleLoginAsync(userId, new ClaimsPrincipal(new ClaimsIdentity()), claims, context.RequestAborted);
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    private static Task ShowRoles(HttpContext context)
    {
        string returnUrl = context.Request.Query["ReturnUrl"].FirstOrDefault() ?? "/";
        var links = Enum.GetValues<TestRole>()
            .Select(role => $"<li><a href='{WebUtility.HtmlEncode(GetLoginPath(role, returnUrl))}'>{role.GetDescription()}</a></li>");
        return Results.Content($"<!DOCTYPE html><title>Тестовый вход</title><h1>Кем войти?</h1><ul>{string.Concat(links)}</ul>", "text/html; charset=utf-8")
            .ExecuteAsync(context);
    }
}
