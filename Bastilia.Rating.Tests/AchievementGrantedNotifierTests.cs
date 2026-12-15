using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using AchievementTemplate = Bastilia.Rating.Domain.AchievementTemplate;

namespace Bastilia.Rating.Tests;

public class AchievementGrantedNotifierTests : IDisposable
{
    private readonly MeterListenerCollector collector = new(TelegramMetrics.MeterName);

    private static AchievementGrantedNotifier CreateNotifier(ITelegramServiceFactory factory) =>
        new(Options.Create(new JoinRpgHostNamesOptions
        {
            MainHost = "joinrpg.ru",
            IdHost = "id.joinrpg.ru",
            KogdaIgraHost = "kogda-igra.ru",
            RatingHost = "rating.bastilia.ru",
        }),
            factory,
            TelegramTestFactory.CreateAchievementMessageBuilder(),
            NullLogger<AchievementGrantedNotifier>.Instance);

    private void AssertAchievementSendRecorded(string result, string? reason = null, string? retryable = null)
        => collector.Measurements.ShouldContain(m => m.Instrument == "telegram.sends"
            && Equals(m.Tags.GetValueOrDefault("kind"), "achievement")
            && Equals(m.Tags.GetValueOrDefault("result"), result)
            && (reason == null || Equals(m.Tags.GetValueOrDefault("reason"), reason))
            && (retryable == null || Equals(m.Tags.GetValueOrDefault("retryable"), retryable)));

    private static BastiliaMember CreateMember(TelegramSocialLink? telegram) =>
        new(JoinrpgUserId: new UserIdentification(42), UserName: "Имя", AvatarUrl: "", Slug: null,
            ParticipateInRating: true, StatusHistory: [], HisProjects: [],
            Achievements: [], BirthDay: null, Telegram: telegram);

    private static BastiliaMember LinkedMember() => CreateMember(TelegramSocialLink.FromOptional(123456789L, "leo"));

    private static readonly AchievementTemplate Template =
        new(Project: null, Name: "Ачивка", Description: "", DefaultUri: false,
            RatingValue: 5, YearlyAchievement: false, TemplateId: new TemplateId(7));

    [Fact]
    public async Task TelegramDisabled_RecordsSkipped()
    {
        var factory = new FakeTelegramServiceFactory();
        factory.Sender.Result = new TelegramSendDisabled();
        var notifier = CreateNotifier(factory);

        await notifier.NotifyAchievementGrantedAsync(LinkedMember(), Template, "Мой проект", "my-project");

        AssertAchievementSendRecorded("skipped", reason: "Telegram не настроен");
    }

    [Fact]
    public async Task MemberWithoutTelegram_DoesNotSend()
    {
        var factory = new FakeTelegramServiceFactory();
        var notifier = CreateNotifier(factory);

        await notifier.NotifyAchievementGrantedAsync(CreateMember(null), Template, "Мой проект", "my-project");

        factory.Sender.Messages.ShouldBeEmpty();

        AssertAchievementSendRecorded("skipped", reason: "нет привязки Telegram");
    }

    [Fact]
    public async Task VerifiedMember_SendsHtmlToChatId()
    {
        var factory = new FakeTelegramServiceFactory();
        var notifier = CreateNotifier(factory);

        await notifier.NotifyAchievementGrantedAsync(LinkedMember(), Template, "Мой проект", "my-project");

        factory.RequestedBotKeys.ShouldHaveSingleItem().ShouldBeNull();
        var message = factory.Sender.Messages.ShouldHaveSingleItem();
        message.Target.ChatId.ShouldBe(new TelegramChatId(123456789));
        message.Format.ShouldBe(TelegramTextFormat.Html);
        message.DisableLinkPreview.ShouldBeTrue();
        message.Text.ShouldContain("Ачивка");

        AssertAchievementSendRecorded("success");
        collector.Measurements.ShouldNotContain(m => m.Instrument == "telegram.sends"
            && Equals(m.Tags.GetValueOrDefault("kind"), "achievement")
            && Equals(m.Tags.GetValueOrDefault("result"), "success")
            && (m.Tags.ContainsKey("reason") || m.Tags.ContainsKey("retryable")));
    }

    [Theory]
    [InlineData(TelegramErrorKind.RecipientBlocked, false)]
    [InlineData(TelegramErrorKind.RateLimited, true)]
    public async Task SendFailed_NotifierDoesNotThrow_RecordsFailure(TelegramErrorKind kind, bool retryable)
    {
        var factory = new FakeTelegramServiceFactory();
        factory.Sender.Result = FakeTelegramSender.Failed(kind, "bot was blocked");
        var notifier = CreateNotifier(factory);

        await notifier.NotifyAchievementGrantedAsync(LinkedMember(), Template, "Мой проект", "my-project");

        factory.Sender.Messages.ShouldHaveSingleItem();

        AssertAchievementSendRecorded("failure", reason: kind.ToString(), retryable: retryable.ToString());
    }

    [Fact]
    public async Task UnexpectedException_NotifierDoesNotThrow_RecordsFailure()
    {
        // Например, некорректный адрес proxy: фабрика бросает при получении sender'а.
        // Уведомление не должно прерывать выдачу ачивок остальным участникам.
        var notifier = CreateNotifier(new ThrowingTelegramServiceFactory(new UriFormatException("bad proxy")));

        await notifier.NotifyAchievementGrantedAsync(LinkedMember(), Template, "Мой проект", "my-project");

        AssertAchievementSendRecorded("failure", reason: "UnexpectedException", retryable: false.ToString());
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        var factory = new FakeTelegramServiceFactory();
        var notifier = CreateNotifier(factory);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            () => notifier.NotifyAchievementGrantedAsync(LinkedMember(), Template, "Мой проект", "my-project", cts.Token));

        factory.Sender.Messages.ShouldBeEmpty();
    }

    [Fact]
    public void PackageSemantics_FromOptionalWithChatId_IsVerifiedByDefault()
    {
        // В JoinRpg.Common 2026.9.760 FromOptional с chatId по умолчанию считает ссылку
        // верифицированной (chat id получают только из привязанного ExternalLogin);
        // для неверифицированных данных есть параметр isVerified: false.
        // Нотификатор всё равно проверяет наличие chat id, а не IsVerified.
        var link = TelegramSocialLink.FromOptional(123456789L, "leo");

        link.ShouldNotBeNull();
        link.IsVerified.ShouldBeTrue();
        link.Id.ShouldBe(123456789L);
    }

    [Fact]
    public void PackageSemantics_FromOptionalWithoutChatId_ReturnsNull()
        => TelegramSocialLink.FromOptional((long?)null, "leo").ShouldBeNull();

    public void Dispose() => collector.Dispose();
}
