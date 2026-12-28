using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Http;

namespace Bastilia.Rating.UiTests.Hosting;

/// <summary>Отвечает вместо joinrpg.ru и КогдаИгры на все запросы портала через HttpClientFactory: в сеть он не ходит.</summary>
internal sealed class ExternalServicesStub : IHttpMessageHandlerBuilderFilter
{
    /// <summary>Игра, которой на КогдаИгре нет. Любой другой id находится.</summary>
    public const int UnknownGameId = 999;

    public Action<HttpMessageHandlerBuilder> Configure(Action<HttpMessageHandlerBuilder> next) => builder =>
    {
        next(builder);
        builder.PrimaryHandler = new StubHandler();
    };

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri.ShouldNotBeNull().AbsolutePath;
            _ = int.TryParse(path.Split('/')[^1], out int id);

            object? body = path switch
            {
                "/x-api/token" => new { access_token = "stub", token_type = "bearer", expires_in = 3600 },
                _ when path.StartsWith("/x-api/users/") => new
                {
                    playerId = id,
                    nickName = $"Новичок {id}",
                    fullName = $"Новичок {id}",
                    avatarUrl = SeedData.CreatePicture("Н", "#7a5195"),
                    playerContacts = new { email = "nobody@example.invalid" },
                },
                _ when path.StartsWith("/api/game/") => new
                {
                    // Так КогдаИгра отвечает, если игры нет
                    id = id == UnknownGameId ? 0 : id,
                    name = "Тени над Вересковой пустошью",
                    begin = "2025-07-10",
                    time = 4,
                    mg = "МГ «Пустошь»",
                    sub_region_disp_name = "Подмосковье",
                    sub_region_name = "Подмосковье",
                    uri = "https://example.org/pustosh",
                },
                _ => null,
            };

            return Task.FromResult(new HttpResponseMessage(body is null ? HttpStatusCode.NotFound : HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = JsonContent.Create(body ?? new { }),
            });
        }
    }
}
