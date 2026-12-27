using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Telegram.Bot.Types;

namespace Bastilia.Rating.Tests;

public class TelegramWebhookEndpointsTests : IDisposable
{
    private const string WebhookSecret = "topsecret";
    private const string SecretHeader = "X-Telegram-Bot-Api-Secret-Token";

    private readonly MeterListenerCollector collector = new(TelegramMetrics.MeterName);

    private static readonly JoinRpgHostNamesOptions HostNames = new()
    {
        MainHost = "joinrpg.ru",
        IdHost = "id.joinrpg.ru",
        KogdaIgraHost = "kogda-igra.ru",
        RatingHost = "rating.bastilia.ru",
    };

    private static readonly BastiliaTelegramOptions OptionsWithSecret = new()
    {
        ChatId = new TelegramChatId(100),
        WebhookSecret = WebhookSecret,
    };

    [Fact]
    public async Task InvalidSecret_ReturnsUnauthorized_AndRecordsSkipped()
    {
        var factory = new FakeTelegramServiceFactory();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[SecretHeader] = "wrong-secret";

        var result = await TelegramWebhookEndpoints.HandleWebhookAsync(
            CreateStartUpdate(123), CreateHandler(factory), Options.Create(OptionsWithSecret), httpContext, CancellationToken.None);

        result.ShouldBeOfType<Microsoft.AspNetCore.Http.HttpResults.UnauthorizedHttpResult>();
        factory.Sender.Messages.ShouldBeEmpty();

        collector.Measurements.ShouldContain(m => m.Instrument == "telegram.webhooks"
            && Equals(m.Tags.GetValueOrDefault("result"), "skipped")
            && Equals(m.Tags.GetValueOrDefault("reason"), "invalid_secret"));
    }

    [Fact]
    public async Task ValidStartCommand_ReturnsOk_AndRecordsProcessed()
    {
        var factory = new FakeTelegramServiceFactory();
        var httpContext = CreateAuthorizedHttpContext();

        var result = await TelegramWebhookEndpoints.HandleWebhookAsync(
            CreateStartUpdate(123), CreateHandler(factory), Options.Create(OptionsWithSecret), httpContext, CancellationToken.None);

        result.ShouldBeOfType<Microsoft.AspNetCore.Http.HttpResults.Ok>();
        factory.Sender.Messages.ShouldHaveSingleItem().Target.ChatId.ShouldBe(new TelegramChatId(123));

        collector.Measurements.ShouldContain(m => m.Instrument == "telegram.webhooks"
            && Equals(m.Tags.GetValueOrDefault("result"), "processed")
            && !m.Tags.ContainsKey("reason"));
    }

    [Fact]
    public async Task ValidSecret_SendFails_ReturnsOk_AndStillRecordsProcessed()
    {
        var factory = new FakeTelegramServiceFactory();
        factory.Sender.Result = FakeTelegramSender.Failed(TelegramErrorKind.RecipientBlocked, "bot was blocked");
        var httpContext = CreateAuthorizedHttpContext();

        var result = await TelegramWebhookEndpoints.HandleWebhookAsync(
            CreateStartUpdate(123), CreateHandler(factory), Options.Create(OptionsWithSecret), httpContext, CancellationToken.None);

        result.ShouldBeOfType<Microsoft.AspNetCore.Http.HttpResults.Ok>();

        collector.Measurements.ShouldContain(m => m.Instrument == "telegram.webhooks"
            && Equals(m.Tags.GetValueOrDefault("result"), "processed"));
        collector.Measurements.ShouldContain(m => m.Instrument == "telegram.sends"
            && Equals(m.Tags.GetValueOrDefault("kind"), "welcome")
            && Equals(m.Tags.GetValueOrDefault("result"), "failure")
            && Equals(m.Tags.GetValueOrDefault("reason"), "RecipientBlocked"));
    }

    [Fact]
    public async Task RequestAborted_CancellationPropagates()
    {
        var factory = new FakeTelegramServiceFactory();
        var httpContext = CreateAuthorizedHttpContext();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => TelegramWebhookEndpoints.HandleWebhookAsync(
            CreateStartUpdate(123), CreateHandler(factory), Options.Create(OptionsWithSecret), httpContext, cts.Token));

        factory.Sender.Messages.ShouldBeEmpty();
    }

    private static DefaultHttpContext CreateAuthorizedHttpContext()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[SecretHeader] = WebhookSecret;
        return httpContext;
    }

    private static Update CreateStartUpdate(long chatId) => new()
    {
        Message = new Message
        {
            Chat = new Chat { Id = chatId },
            Text = "/start",
        },
    };

    private static TelegramUpdateHandler CreateHandler(FakeTelegramServiceFactory factory)
        => new(new FakeMemberRepository(), factory, TelegramTestFactory.CreateWelcomeMessageBuilder(), Options.Create(HostNames), NullLogger<TelegramUpdateHandler>.Instance);

    public void Dispose() => collector.Dispose();
}
