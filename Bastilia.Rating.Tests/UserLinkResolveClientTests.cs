using System.Net;
using System.Net.Http.Json;
using Bastilia.Rating.Portal.Common;
using JoinRpg.Client;
using JoinRpg.Common.WebComponents;
using JoinRpg.XGameApi.Contract;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VerifyXunit;

namespace Bastilia.Rating.Tests;

public class UserLinkResolveClientTests : VerifyBase
{
    private static readonly BastiliaMember Member =
        new(new UserIdentification(42), "Иван", "https://example.com/a.png", "ivanov", true, [], [], [], null, null);

    public UserLinkResolveClientTests() : base()
    {
    }

    [Theory]
    [InlineData("42")]
    [InlineData("ivanov")]
    [InlineData("https://joinrpg.ru/user/42")]
    [InlineData("https://rating.bastilia.ru/member/ivanov")]
    public async Task LocalMember_ResolvedWithoutJoinRpg(string input)
    {
        var joinRpg = new JoinRpgStub(HttpStatusCode.InternalServerError);

        var user = await CreateClient(Member, joinRpg).ResolveUserLink(input);

        user.ShouldBe(new UserLinkViewModel(new UserIdentification(42), "Иван", ViewMode.Show, "ivanov"));
        joinRpg.UserRequests.ShouldBeEmpty();
    }

    [Fact]
    public async Task UnknownLocally_ResolvedFromJoinRpg_WithoutContacts()
    {
        var user = await CreateClient(member: null, new JoinRpgStub(HttpStatusCode.OK)).ResolveUserLink("42");

        user.ShouldBe(new UserLinkViewModel(new UserIdentification(42), "nick", ViewMode.Show));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task JoinRpgFailure_IsNotReportedAsNotFound(HttpStatusCode statusCode)
    {
        var client = CreateClient(member: null, new JoinRpgStub(statusCode));

        // Для JoinUserLinkEditor это временный сбой: текст он пишет свой, а запрос потом повторяет.
        await Should.ThrowAsync<HttpRequestException>(() => client.ResolveUserLink("42"));
    }

    [Fact]
    public async Task ExpiredToken_IsRequestedAgainOnNextCall()
    {
        var joinRpg = new JoinRpgStub(HttpStatusCode.Unauthorized);
        var client = CreateClient(member: null, joinRpg);
        await Should.ThrowAsync<HttpRequestException>(() => client.ResolveUserLink("42"));

        joinRpg.UserStatusCode = HttpStatusCode.OK;
        _ = await client.ResolveUserLink("42");
        _ = await client.ResolveUserLink("42");

        joinRpg.TokenRequestCount.ShouldBe(2);
        joinRpg.UserRequests.ShouldAllBe(userAgent => userAgent == "Mozilla/5.0 (compatible; RatingbastiliaRu/1.0)");
    }

    [Fact]
    public async Task ErrorMessages_AreStable()
    {
        var client = CreateClient(member: null, new JoinRpgStub(HttpStatusCode.Gone));

        var messages = new Dictionary<string, string>();
        foreach (var input in new[] { " ", "https://vk.com/id1", "ivanov", "42" })
        {
            var exception = await Should.ThrowAsync<Exception>(() => client.ResolveUserLink(input));
            messages[input] = $"{exception.GetType().Name}: {exception.Message}";
        }

        await Verify(messages);
    }

    private static UserLinkResolveClient CreateClient(BastiliaMember? member, JoinRpgStub joinRpg)
    {
        var options = Options.Create(new JoinConnectOptions { Host = "https://joinrpg.ru", UserName = "user", Password = "password" });
        return new(
            UserLinkParserTests.CreateParser(),
            new FakeMemberRepository(member),
            new JoinUserInfoClient(new HttpClient(joinRpg), options, NullLogger<JoinUserInfoClient>.Instance));
    }

    internal sealed class JoinRpgStub(HttpStatusCode userStatusCode) : HttpMessageHandler
    {
        public HttpStatusCode UserStatusCode { get; set; } = userStatusCode;

        public int TokenRequestCount { get; private set; }

        /// <summary>User-Agent каждого запроса о пользователе.</summary>
        public List<string> UserRequests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/x-api/token")
            {
                TokenRequestCount++;
                return Respond(HttpStatusCode.OK, new { access_token = "token", token_type = "Bearer", expires_in = 3600 });
            }

            UserRequests.Add(request.Headers.UserAgent.ToString());
            return Respond(UserStatusCode, new PlayerInfo(42, "nick", "Full Name", "https://a/64.png", new PlayerContacts("a@b.c", null, null, null)));
        }

        private static Task<HttpResponseMessage> Respond(HttpStatusCode statusCode, object body)
            => Task.FromResult(new HttpResponseMessage(statusCode) { Content = JsonContent.Create(body) });
    }
}
