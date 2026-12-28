using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Tests;

public class TelegramNewsSenderTests : IDisposable
{
    private readonly MeterListenerCollector collector = new(TelegramMetrics.MeterName);

    private static TelegramNewsSender CreateSender(BastiliaTelegramOptions telegramOptions, ITelegramServiceFactory factory) =>
        new(Options.Create(telegramOptions),
            Options.Create(new JoinRpgHostNamesOptions
            {
                MainHost = "joinrpg.ru",
                IdHost = "id.joinrpg.ru",
                KogdaIgraHost = "kogda-igra.ru",
                RatingHost = "rating.bastilia.ru",
            }),
            factory,
            TelegramTestFactory.CreateMessageBuilder());

    private void AssertNewsSendRecorded(string result, string? reason = null, string? retryable = null)
        => collector.Measurements.ShouldContain(m => m.Instrument == "telegram.sends"
            && Equals(m.Tags.GetValueOrDefault("kind"), "news")
            && Equals(m.Tags.GetValueOrDefault("result"), result)
            && (reason == null || Equals(m.Tags.GetValueOrDefault("reason"), reason))
            && (retryable == null || Equals(m.Tags.GetValueOrDefault("retryable"), retryable)));

    private static ProjectNews CreateNews(string text = "**текст**") =>
        new(1, new BastiliaProjectId(2), new UserIdentification(3), "Имя Автора", DateTimeOffset.UtcNow, text, NewsSendStatus.NotSent, null);

    private static BastiliaTelegramOptions ChatOptions() => new() { ChatId = new TelegramChatId(100) };

    [Fact]
    public async Task TelegramDisabled_ReturnsSkipped()
    {
        var factory = new FakeTelegramServiceFactory();
        factory.Sender.Result = new TelegramSendDisabled();
        var sender = CreateSender(ChatOptions(), factory);

        var result = await sender.Send(CreateNews(), "Мой проект", "my-project");

        result.Outcome.ShouldBe(NewsSendOutcome.Skipped);
        result.Sent.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("Telegram не настроен");

        AssertNewsSendRecorded("skipped", reason: "Telegram не настроен");
    }

    [Fact]
    public async Task ChatIdNotConfigured_ReturnsSkipped_WithoutSending()
    {
        var factory = new FakeTelegramServiceFactory();
        var sender = CreateSender(new BastiliaTelegramOptions(), factory);

        var result = await sender.Send(CreateNews(), "Мой проект", "my-project");

        result.Outcome.ShouldBe(NewsSendOutcome.Skipped);
        result.Sent.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("ChatId не настроен");
        factory.Sender.Messages.ShouldBeEmpty();

        AssertNewsSendRecorded("skipped", reason: "ChatId не настроен");
    }

    [Fact]
    public async Task SendFailedNotRetryable_ReturnsFailedNotRetryable()
    {
        var factory = new FakeTelegramServiceFactory();
        factory.Sender.Result = FakeTelegramSender.Failed(TelegramErrorKind.Forbidden, "bot was kicked");
        var sender = CreateSender(ChatOptions(), factory);

        var result = await sender.Send(CreateNews(), "Мой проект", "my-project");

        result.Outcome.ShouldBe(NewsSendOutcome.Failed);
        result.Sent.ShouldBeFalse();
        result.Retryable.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("bot was kicked");

        AssertNewsSendRecorded("failure", reason: "Forbidden", retryable: false.ToString());
    }

    [Fact]
    public async Task UnexpectedException_ReturnsFailedNotRetryable()
    {
        // Например, некорректный адрес proxy: фабрика бросает при получении sender'а.
        var sender = CreateSender(ChatOptions(), new ThrowingTelegramServiceFactory(new UriFormatException("bad proxy")));

        var result = await sender.Send(CreateNews(), "Мой проект", "my-project");

        result.Outcome.ShouldBe(NewsSendOutcome.Failed);
        result.Retryable.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("bad proxy");

        AssertNewsSendRecorded("failure", reason: "UnexpectedException", retryable: false.ToString());
    }

    [Fact]
    public async Task SendFailedRetryable_ReturnsFailedRetryable()
    {
        var factory = new FakeTelegramServiceFactory();
        factory.Sender.Result = FakeTelegramSender.Failed(TelegramErrorKind.TemporaryUnavailable, "internal error");
        var sender = CreateSender(ChatOptions(), factory);

        var result = await sender.Send(CreateNews(), "Мой проект", "my-project");

        result.Outcome.ShouldBe(NewsSendOutcome.Failed);
        result.Sent.ShouldBeFalse();
        result.Retryable.ShouldBeTrue();
        result.ErrorMessage.ShouldBe("internal error");

        AssertNewsSendRecorded("failure", reason: "TemporaryUnavailable", retryable: true.ToString());
    }

    [Fact]
    public async Task SendSucceeded_ReturnsSuccess_HtmlToConfiguredChat()
    {
        var factory = new FakeTelegramServiceFactory();
        var sender = CreateSender(ChatOptions(), factory);

        var result = await sender.Send(CreateNews(), "Мой проект", "my-project");

        result.Outcome.ShouldBe(NewsSendOutcome.Sent);
        result.Sent.ShouldBeTrue();
        result.Retryable.ShouldBeFalse();
        result.ErrorMessage.ShouldBeNull();
        factory.RequestedBotKeys.ShouldHaveSingleItem().ShouldBeNull();
        var message = factory.Sender.Messages.ShouldHaveSingleItem();
        message.Target.ChatId.ShouldBe(new TelegramChatId(100));
        message.Format.ShouldBe(TelegramTextFormat.Html);
        message.DisableLinkPreview.ShouldBeTrue();
        message.Text.ShouldContain("<b>");

        AssertNewsSendRecorded("success");
        collector.Measurements.ShouldNotContain(m => m.Instrument == "telegram.sends"
            && Equals(m.Tags.GetValueOrDefault("kind"), "news")
            && Equals(m.Tags.GetValueOrDefault("result"), "success")
            && (m.Tags.ContainsKey("reason") || m.Tags.ContainsKey("retryable")));
    }

    [Fact]
    public async Task Resend_SendsSameTextWithHeadingAndTable()
    {
        var factory = new FakeTelegramServiceFactory();
        var sender = CreateSender(ChatOptions(), factory);
        var news = CreateNews("# Открыт **набор**\n\n| а | б |\n|---|---|\n| 1 | 2 |");

        await sender.Send(news, "Мой проект", "my-project");
        await sender.Send(news with { SendStatus = NewsSendStatus.Failed, TelegramError = "internal error" }, "Мой проект", "my-project");

        factory.Sender.Messages.Count.ShouldBe(2);
        factory.Sender.Messages[0].Text.ShouldContain("\n\n<b>Открыт набор</b>\n\n<b>а | б</b>\n1 | 2\n\n");
        factory.Sender.Messages[1].Text.ShouldBe(factory.Sender.Messages[0].Text);
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        var factory = new FakeTelegramServiceFactory();
        var sender = CreateSender(ChatOptions(), factory);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            () => sender.Send(CreateNews(), "Мой проект", "my-project", cts.Token));

        factory.Sender.Messages.ShouldBeEmpty();
    }

    public void Dispose() => collector.Dispose();
}
