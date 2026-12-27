using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Telegram.Bot.Types;

namespace Bastilia.Rating.Tests;

public class TelegramUpdateHandlerTests : IDisposable
{
    private readonly MeterListenerCollector collector = new(TelegramMetrics.MeterName);

    private static readonly JoinRpgHostNamesOptions HostNames = new()
    {
        MainHost = "joinrpg.ru",
        IdHost = "id.joinrpg.ru",
        KogdaIgraHost = "kogda-igra.ru",
        RatingHost = "rating.bastilia.ru",
    };

    [Fact]
    public async Task StartCommand_KnownMember_SendsWelcomeWithProfileLink()
    {
        var factory = new FakeTelegramServiceFactory();
        var handler = CreateHandler(factory, CreateMember(slug: "leo"));

        await handler.HandleStartCommandAsync(CreateStartUpdate(123));

        factory.RequestedBotKeys.ShouldHaveSingleItem().ShouldBeNull();
        var message = factory.Sender.Messages.ShouldHaveSingleItem();
        message.Target.ChatId.ShouldBe(new TelegramChatId(123));
        message.Format.ShouldBe(TelegramTextFormat.Html);
        message.DisableLinkPreview.ShouldBeTrue();
        message.Text.ShouldContain("https://rating.bastilia.ru/member/leo");

        AssertWelcomeSendRecorded("success");
        collector.Measurements.ShouldNotContain(m => m.Instrument == "telegram.sends"
            && Equals(m.Tags.GetValueOrDefault("kind"), "welcome")
            && Equals(m.Tags.GetValueOrDefault("result"), "success")
            && (m.Tags.ContainsKey("reason") || m.Tags.ContainsKey("retryable")));
    }

    [Fact]
    public async Task StartCommand_UnknownMember_SendsWelcomeWithoutLink()
    {
        var factory = new FakeTelegramServiceFactory();
        var handler = CreateHandler(factory, member: null);

        await handler.HandleStartCommandAsync(CreateStartUpdate(999));

        var message = factory.Sender.Messages.ShouldHaveSingleItem();
        message.Target.ChatId.ShouldBe(new TelegramChatId(999));
        message.Text.ShouldNotContain("/member/");

        AssertWelcomeSendRecorded("success");
    }

    [Fact]
    public async Task StartCommandWithBotMention_IsHandled()
    {
        var factory = new FakeTelegramServiceFactory();
        var handler = CreateHandler(factory, CreateMember(slug: "leo"));
        var update = CreateStartUpdate(123);
        update.Message!.Text = "/start@bastilia_bot";

        await handler.HandleStartCommandAsync(update);

        factory.Sender.Messages.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task PlainText_DoesNotSend()
    {
        var factory = new FakeTelegramServiceFactory();
        var handler = CreateHandler(factory, CreateMember(slug: "leo"));
        var update = CreateStartUpdate(123);
        update.Message!.Text = "привет";

        await handler.HandleStartCommandAsync(update);

        factory.Sender.Messages.ShouldBeEmpty();

        collector.Measurements.ShouldContain(m => m.Instrument == "telegram.webhooks"
            && Equals(m.Tags.GetValueOrDefault("result"), "skipped")
            && Equals(m.Tags.GetValueOrDefault("reason"), "not_start_command"));
    }

    [Fact]
    public async Task NonMessageUpdate_DoesNotSend()
    {
        var factory = new FakeTelegramServiceFactory();
        var handler = CreateHandler(factory, CreateMember(slug: "leo"));

        await handler.HandleStartCommandAsync(new Update());

        factory.Sender.Messages.ShouldBeEmpty();

        collector.Measurements.ShouldContain(m => m.Instrument == "telegram.webhooks"
            && Equals(m.Tags.GetValueOrDefault("result"), "skipped")
            && Equals(m.Tags.GetValueOrDefault("reason"), "not_start_command"));
    }

    [Fact]
    public async Task TelegramDisabled_RecordsSkipped()
    {
        var factory = new FakeTelegramServiceFactory();
        factory.Sender.Result = new TelegramSendDisabled();
        var handler = CreateHandler(factory, CreateMember(slug: "leo"));

        await handler.HandleStartCommandAsync(CreateStartUpdate(123));

        AssertWelcomeSendRecorded("skipped", reason: "Telegram не настроен");
    }

    [Theory]
    [InlineData(TelegramErrorKind.RecipientBlocked, false)]
    [InlineData(TelegramErrorKind.TemporaryUnavailable, true)]
    public async Task SendFailed_DoesNotThrow_RecordsFailure(TelegramErrorKind kind, bool retryable)
    {
        var factory = new FakeTelegramServiceFactory();
        factory.Sender.Result = FakeTelegramSender.Failed(kind, "bot was blocked");
        var handler = CreateHandler(factory, CreateMember(slug: "leo"));

        await handler.HandleStartCommandAsync(CreateStartUpdate(123));

        AssertWelcomeSendRecorded("failure", reason: kind.ToString(), retryable: retryable.ToString());
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        var factory = new FakeTelegramServiceFactory();
        var handler = CreateHandler(factory, CreateMember(slug: "leo"));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            () => handler.HandleStartCommandAsync(CreateStartUpdate(123), cts.Token));

        factory.Sender.Messages.ShouldBeEmpty();
    }

    private void AssertWelcomeSendRecorded(string result, string? reason = null, string? retryable = null)
        => collector.Measurements.ShouldContain(m => m.Instrument == "telegram.sends"
            && Equals(m.Tags.GetValueOrDefault("kind"), "welcome")
            && Equals(m.Tags.GetValueOrDefault("result"), result)
            && (reason == null || Equals(m.Tags.GetValueOrDefault("reason"), reason))
            && (retryable == null || Equals(m.Tags.GetValueOrDefault("retryable"), retryable)));

    private static Update CreateStartUpdate(long chatId) => new()
    {
        Message = new Message
        {
            Chat = new Chat { Id = chatId },
            Text = "/start",
        },
    };

    private static BastiliaMember CreateMember(string slug) =>
        new(JoinrpgUserId: new UserIdentification(42), UserName: "Имя", AvatarUrl: "", Slug: slug,
            ParticipateInRating: true, StatusHistory: [], HisProjects: [], Achievements: [],
            BirthDay: null, Telegram: null);

    private static TelegramUpdateHandler CreateHandler(FakeTelegramServiceFactory factory, BastiliaMember? member)
        => new(new FakeMemberRepository(member), factory, TelegramTestFactory.CreateWelcomeMessageBuilder(), Options.Create(HostNames), NullLogger<TelegramUpdateHandler>.Instance);

    public void Dispose() => collector.Dispose();
}
