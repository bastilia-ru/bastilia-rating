using System.Net;
using System.Text.Json;
using Bastilia.Rating.Domain.DomainServices;
using Bastilia.Rating.Portal.Common;
using JoinRpg.Client;
using JoinRpg.Common.WebComponents;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VerifyXunit;

namespace Bastilia.Rating.Tests;

public class UserLinkFormLoaderTests : VerifyBase
{
    private readonly FakeUserDbService db = new();

    public UserLinkFormLoaderTests() : base()
    {
    }

    [Fact]
    public async Task LocalUser_BlankAndRepeatedLinksDropped()
    {
        var loader = CreateLoader(existingMember: CreateMember(42));

        var result = await loader.Load(["42", " ", "", "ivanov", " 42 "]);

        result.Errors.ShouldBeEmpty();
        result.UserIds.ShouldBe([new UserIdentification(42)]);
        db.AddedUserIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task UnknownLocally_Imported()
    {
        var loader = CreateLoader(existingMember: null);

        var result = await loader.Load(["42"]);

        result.Errors.ShouldBeEmpty();
        result.UserIds.ShouldBe([new UserIdentification(42)]);
        db.AddedUserIds.ShouldBe([42]);
    }

    [Fact]
    public async Task OneBadLink_NobodyImported()
    {
        var loader = CreateLoader(existingMember: null);

        var result = await loader.Load(["42", "unknown"]);

        result.UserIds.ShouldBeEmpty();
        result.Errors.Count.ShouldBe(1);
        db.AddedUserIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task JoinRpgFailsDuringImport_ReportedAsError()
    {
        var loader = CreateLoader(existingMember: null, HttpStatusCode.ServiceUnavailable);

        var result = await loader.Load(["42"]);

        result.UserIds.ShouldBeEmpty();
        result.Errors.ShouldBe(["Не удалось проверить пользователя «42»: joinrpg не отвечает. Попробуйте ещё раз."]);
        db.AddedUserIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task ErrorMessages_AreStable()
    {
        var result = await CreateLoader(existingMember: null).Load(["https://vk.com/id1", "unknown", "500", "timeout", "html"]);

        await Verify(result.Errors);
    }

    private UserLinkFormLoader CreateLoader(BastiliaMember? existingMember, HttpStatusCode importStatusCode = HttpStatusCode.OK)
    {
        var options = Options.Create(new JoinConnectOptions { Host = "https://joinrpg.ru", UserName = "user", Password = "password" });
        var joinRpgClient = new JoinUserInfoClient(
            new HttpClient(new UserLinkResolveClientTests.JoinRpgStub(importStatusCode)),
            options,
            NullLogger<JoinUserInfoClient>.Instance);
        return new(
            new FakeResolveClient(),
            new UserImportService(new FakeMemberRepository(existingMember), joinRpgClient, db, NullLogger<UserImportService>.Instance),
            NullLogger<UserLinkFormLoader>.Instance);
    }

    private static BastiliaMember CreateMember(int id)
        => new(new UserIdentification(id), "Иван", "https://example.com/a.png", "ivanov", true, [], [], [], null, null);

    private sealed class FakeResolveClient : IUserLinkResolveClient
    {
        public async Task<UserLinkViewModel> ResolveUserLink(string userLink)
        {
            await Task.Yield();
            return userLink switch
            {
                "42" or "ivanov" => new UserLinkViewModel(new UserIdentification(42), "Иван", ViewMode.Show),
                "unknown" => throw new ServerProblemException("Пользователь «unknown» не найден."),
                "500" => throw new HttpRequestException("Internal Server Error"),
                "timeout" => throw new TaskCanceledException(),
                "html" => throw new JsonException("'<' is an invalid start of a value"),
                _ => throw new FormatException($"Не удалось разобрать ссылку «{userLink}»."),
            };
        }
    }

    private sealed class FakeUserDbService : IUserDbService
    {
        public List<int> AddedUserIds { get; } = [];

        public Task<BastiliaMember> AddUser(UserIdentification playerId, string nickName, string avatarUrl, TelegramSocialLink? telegram = null)
        {
            AddedUserIds.Add(playerId.Value);
            return Task.FromResult(CreateMember(playerId.Value));
        }

        public Task<BastiliaMember> UpdateUser(UserIdentification playerId, string? nickName, string? avatarUrl, TelegramSocialLink? telegram = null)
            => throw new NotImplementedException();
    }
}
