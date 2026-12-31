using System.Net;
using Bastilia.Rating.Domain.DomainServices;
using Bastilia.Rating.Portal.AppServices.Jobs;
using JoinRpg.Client;
using JoinRpg.XGameApi.Contract;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Tests;

public class RefreshUsersJobTests
{
    private const string OldAvatar = "https://a/old.png";

    private readonly JoinRpgStub joinRpg = new();
    private readonly FakeUserDbService db = new();

    [Fact]
    public async Task NickChanged_UpdatesNickAsIs()
    {
        joinRpg.Users[1] = Player("⌗ Ник", OldAvatar);

        await Run([Member(1)]);

        db.UpdateCalls.ShouldBe([(1, "⌗ Ник", null, null)]);
    }

    [Fact]
    public async Task AvatarChanged_UpdatesAvatarOnly()
    {
        joinRpg.Users[1] = Player("old", "https://a/new.png");

        await Run([Member(1)]);

        db.UpdateCalls.ShouldBe([(1, null, "https://a/new.png", null)]);
    }

    [Fact]
    public async Task NothingChanged_NoUpdate()
    {
        joinRpg.Users[1] = Player("old", OldAvatar);

        await Run([Member(1)]);

        joinRpg.RequestedUsers.ShouldBe([1]);
        db.UpdateCalls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public async Task EmptyValues_DoNotOverwrite(string? empty)
    {
        joinRpg.Users[1] = Player(empty, empty);
        joinRpg.Users[2] = Player("new", empty);

        await Run([Member(1), Member(2)]);

        db.UpdateCalls.ShouldBe([(2, "new", null, null)]);
    }

    [Fact]
    public async Task TelegramLink_IsNotPassed()
    {
        joinRpg.Users[1] = Player("new", OldAvatar);

        await Run([Member(1) with { Telegram = TelegramSocialLink.FromOptional(123L, "telegram") }]);

        db.UpdateCalls.ShouldHaveSingleItem().Telegram.ShouldBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.Gone)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(null)] // joinrpg не ответил за отведённое время
    public async Task OneUserFailed_OthersAreUpdated(HttpStatusCode? error)
    {
        joinRpg.OnUserRequest = id => id != 1 ? null
            : error is { } status ? new HttpResponseMessage(status)
            : throw new TaskCanceledException("timeout");
        joinRpg.Users[2] = Player("new", OldAvatar);

        await Run([Member(1), Member(2)]);

        db.UpdateCalls.ShouldBe([(2, "new", null, null)]);
    }

    [Fact]
    public async Task SaveFailed_OthersAreUpdated()
    {
        db.FailOnUserId = 1;
        joinRpg.Users[1] = Player("new", OldAvatar);
        joinRpg.Users[2] = Player("new", OldAvatar);

        await Run([Member(1), Member(2)]);

        db.UpdateCalls.ShouldBe([(2, "new", null, null)]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task EveryRequestFails_StopsAfterFive(HttpStatusCode status)
    {
        joinRpg.OnUserRequest = _ => new HttpResponseMessage(status);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => Run([.. Enumerable.Range(1, 10).Select(Member)]));

        joinRpg.RequestedUsers.ShouldBe([1, 2, 3, 4, 5]);
    }

    [Fact]
    public async Task AuthenticationAlwaysFails_StopsAfterFive()
    {
        joinRpg.TokenStatusCode = HttpStatusCode.BadRequest;

        _ = await Should.ThrowAsync<InvalidOperationException>(() => Run([.. Enumerable.Range(1, 10).Select(Member)]));

        joinRpg.RequestedUsers.ShouldBe([1, 2, 3, 4, 5]);
    }

    [Fact]
    public async Task AuthenticationFailedOnce_OthersAreUpdated()
    {
        joinRpg.TokenStatusCode = HttpStatusCode.BadGateway;
        joinRpg.OnTokenRequest = () =>
        {
            if (joinRpg.TokenRequestCount == 2)
            {
                joinRpg.TokenStatusCode = HttpStatusCode.OK;
            }
        };
        joinRpg.Users[2] = Player("new", OldAvatar);

        await Run([Member(1), Member(2)]);

        db.UpdateCalls.ShouldBe([(2, "new", null, null)]);
    }

    [Fact]
    public async Task FailuresNotInRow_DoNotStop()
    {
        // Каждый пятый обновляется, остальные падают.
        joinRpg.OnUserRequest = id => id % 5 == 0 ? null : new HttpResponseMessage(HttpStatusCode.InternalServerError);
        joinRpg.Users[5] = Player("new", OldAvatar);
        joinRpg.Users[10] = Player("new", OldAvatar);

        await Run([.. Enumerable.Range(1, 10).Select(Member)]);

        db.UpdateCalls.Select(c => c.Id).ShouldBe([5, 10]);
    }

    [Fact]
    public async Task DeletedUsers_DoNotStop()
    {
        joinRpg.OnUserRequest = _ => new HttpResponseMessage(HttpStatusCode.Gone);

        await Run([.. Enumerable.Range(1, 10).Select(Member)]);

        joinRpg.RequestedUsers.Count.ShouldBe(10);
    }

    [Fact]
    public async Task PseudoUsers_AreSkipped()
    {
        joinRpg.Users[1] = Player("old", OldAvatar);

        await Run([Member(-1), Member(0), Member(1)]);

        joinRpg.RequestedUsers.ShouldBe([1]);
    }

    [Fact]
    public async Task CancelledDuringRequest_StopsWithoutUpdate()
    {
        using var cts = new CancellationTokenSource();
        joinRpg.OnUserRequest = _ =>
        {
            cts.Cancel();
            return null;
        };
        joinRpg.Users[1] = Player("new", OldAvatar);
        joinRpg.Users[2] = Player("new", OldAvatar);

        _ = await Should.ThrowAsync<OperationCanceledException>(() => Run([Member(1), Member(2)], cts.Token));

        joinRpg.RequestedUsers.ShouldBe([1]);
        db.UpdateCalls.ShouldBeEmpty();
    }

    [Fact]
    public async Task CancelledDuringAuthentication_DoesNotRequestUsers()
    {
        using var cts = new CancellationTokenSource();
        joinRpg.OnTokenRequest = cts.Cancel;

        _ = await Should.ThrowAsync<OperationCanceledException>(() => Run([Member(1)], cts.Token));

        joinRpg.RequestedUsers.ShouldBeEmpty();
    }

    private Task Run(IReadOnlyCollection<BastiliaMember> members, CancellationToken cancellationToken = default)
    {
        var repository = new FakeMemberRepository(allMembers: members);
        var options = Options.Create(new JoinConnectOptions { Host = "https://joinrpg.example", UserName = "user", Password = "password" });
        var client = new JoinUserInfoClient(new HttpClient(joinRpg), options, NullLogger<JoinUserInfoClient>.Instance);
        var importService = new UserImportService(repository, client, db, NullLogger<UserImportService>.Instance);
        return new RefreshUsersJob(repository, importService, NullLogger<RefreshUsersJob>.Instance).RunOnce(cancellationToken);
    }

    private static BastiliaMember Member(int id)
        => new(new UserIdentification(id), "old", OldAvatar, Slug: null, ParticipateInRating: true, [], [], [], BirthDay: null, Telegram: null);

    private static PlayerInfo Player(string? nickName, string? avatarUrl)
        => new(1, nickName!, "Full Name", avatarUrl!, new PlayerContacts("a@b.c", null, null, null));

    private sealed class JoinRpgStub : HttpMessageHandler
    {
        public Dictionary<int, PlayerInfo> Users { get; } = [];
        public HttpStatusCode TokenStatusCode { get; set; } = HttpStatusCode.OK;
        public Action? OnTokenRequest { get; set; }

        /// <summary>Подменяет ответ о пользователе; null — обычный ответ.</summary>
        public Func<int, HttpResponseMessage?>? OnUserRequest { get; set; }

        public int TokenRequestCount { get; private set; }
        public List<int> RequestedUsers { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/x-api/token")
            {
                TokenRequestCount++;
                OnTokenRequest?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();
                return Respond(TokenStatusCode, new { access_token = "token", token_type = "Bearer", expires_in = 3600 });
            }

            var userId = int.Parse(request.RequestUri.Segments[^1]);
            RequestedUsers.Add(userId);
            // Как настоящий сервер: без токена — 401.
            if (string.IsNullOrEmpty(request.Headers.Authorization?.Parameter))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            }
            var response = OnUserRequest?.Invoke(userId);
            cancellationToken.ThrowIfCancellationRequested();
            return response is not null ? Task.FromResult(response) : Respond(HttpStatusCode.OK, Users[userId]);
        }

        private static Task<HttpResponseMessage> Respond<T>(HttpStatusCode statusCode, T body)
            => Task.FromResult(new HttpResponseMessage(statusCode) { Content = JsonContent.Create(body) });
    }

    private sealed class FakeUserDbService : IUserDbService
    {
        public List<(int Id, string? Nick, string? Avatar, TelegramSocialLink? Telegram)> UpdateCalls { get; } = [];
        public int? FailOnUserId { get; set; }

        public Task<BastiliaMember> AddUser(UserIdentification playerId, string nickName, string avatarUrl, TelegramSocialLink? telegram = null)
            => throw new NotSupportedException("Джоба не создаёт пользователей");

        public Task<BastiliaMember> UpdateUser(UserIdentification playerId, string? nickName, string? avatarUrl, TelegramSocialLink? telegram = null)
        {
            if (playerId.Value == FailOnUserId)
            {
                throw new InvalidOperationException("База недоступна");
            }
            UpdateCalls.Add((playerId.Value, nickName, avatarUrl, telegram));
            return Task.FromResult(Member(playerId.Value));
        }
    }
}
