using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using JoinRpg.XGameApi.Contract;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Client
{
    public class JoinUserInfoClient(HttpClient httpClient, IOptions<JoinConnectOptions> options, ILogger<JoinUserInfoClient> logger)
    {
        private readonly string host = options.Value.Host.TrimEnd('/');
        private readonly string username = options.Value.UserName;
        private readonly string password = options.Value.Password;

        private string? accessToken = null;

        public async Task<PlayerInfo?> GetUserInfo(int userId, CancellationToken cancellationToken = default)
        {
            accessToken ??= await AuthenticateAsync(cancellationToken);

            // Заголовки — на запрос, а не в DefaultRequestHeaders: там User-Agent удлинялся бы с каждым вызовом.
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"{host}/x-api/users/{userId}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (compatible; RatingbastiliaRu/1.0)");
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                // Токен истёк: клиент живёт, пока открыта страница. Следующий вызов получит новый.
                accessToken = null;
            }
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<PlayerInfo>(cancellationToken);
        }

        private async Task<string?> AuthenticateAsync(CancellationToken cancellationToken)
        {
            try
            {
                var formData = new Dictionary<string, string>
                {
                    { "username", username },
                    { "password", password },
                    { "grant_type", "password" }
                };

                var content = new FormUrlEncodedContent(formData);

                var response = await httpClient.PostAsync($"{host}/x-api/token", content, cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    var tokenResponse = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);

                    if (tokenResponse?.access_token != null)
                    {
                        return tokenResponse.access_token;
                    }
                }
                logger.LogWarning("Ошибка авторизации: {StatusCode}", response.StatusCode);
                var errorResponse = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning("Ответ сервера: {ErrorResponse}", errorResponse);
                return null;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Ошибка при авторизации: {Message}", ex.Message);
                return null;
            }
        }
        private record class TokenResponse(string access_token, string token_type, int expires_in);
    }
}
