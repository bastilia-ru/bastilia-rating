using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Telegram.Bot.Types;

namespace Bastilia.Rating.Tests;

public class TelegramLongPollingServiceTests
{
    private static readonly JoinRpgHostNamesOptions HostNames = new()
    {
        MainHost = "joinrpg.ru",
        IdHost = "id.joinrpg.ru",
        KogdaIgraHost = "kogda-igra.ru",
        RatingHost = "rating.bastilia.ru",
    };

    private static TelegramBotOptions EnabledBot => new() { BotId = new TelegramChatId(42), BotSecret = "s" };

    private static BastiliaTelegramOptions LongPollingOptions => new() { Transport = TelegramTransport.LongPolling };

    [Fact]
    public async Task DisabledTelegram_DoesNotPoll()
    {
        var fake = new FakeTelegramBotApi();
        var service = CreateService(new TelegramBotOptions(), LongPollingOptions, fake);

        await RunService(service);

        fake.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task WebhookTransport_DoesNotPoll()
    {
        var fake = new FakeTelegramBotApi();
        var service = CreateService(EnabledBot, new BastiliaTelegramOptions { Transport = TelegramTransport.Webhook }, fake);

        await RunService(service);

        fake.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task LongPolling_ProcessesUpdates()
    {
        var fake = new FakeTelegramBotApi();
        var service = CreateService(EnabledBot, LongPollingOptions, fake);
        fake.EnqueueUpdates(CreateStartUpdate(updateId: 101, chatId: 555));
        fake.EnqueueCancellation();

        await RunService(service);

        fake.Calls.ShouldBe(["delete", "get:0:25", "send:555", "get:102:25"]);
        fake.CapturedChatIds.ShouldBe([new TelegramChatId(555)]);
    }

    [Fact]
    public async Task DeleteWebhookThrows_StillStartsPolling()
    {
        var fake = new FakeTelegramBotApi { DeleteWebhookExceptionToThrow = new HttpRequestException("connection failed") };
        var service = CreateService(EnabledBot, LongPollingOptions, fake);
        fake.EnqueueUpdates(CreateStartUpdate(updateId: 7, chatId: 444));
        fake.EnqueueCancellation();

        await RunService(service);

        fake.Calls.ShouldBe(["delete", "get:0:25", "send:444", "get:8:25"]);
        fake.CapturedChatIds.ShouldBe([new TelegramChatId(444)]);
    }

    [Fact]
    public async Task GetUpdatesThrows_RetriesAndContinues()
    {
        var fake = new FakeTelegramBotApi { ErrorRetryDelay = TimeSpan.FromMilliseconds(1) };
        var service = CreateService(EnabledBot, LongPollingOptions, fake);
        fake.EnqueueError(new HttpRequestException("connection failed"));
        fake.EnqueueUpdates(CreateStartUpdate(updateId: 9, chatId: 333));
        fake.EnqueueCancellation();

        await RunService(service);

        fake.RequestedOffsets.ShouldBe([0, 0, 10]);
        fake.CapturedChatIds.ShouldBe([new TelegramChatId(333)]);
    }

    [Fact]
    public async Task UpdateHandlingThrows_SkipsPoisonousUpdateAndAdvancesOffset()
    {
        var fake = new FakeTelegramBotApi();
        var service = CreateService(EnabledBot, LongPollingOptions, fake, memberLookupExceptionForChat: 111);
        fake.EnqueueUpdates(
            CreateStartUpdate(updateId: 1, chatId: 111),
            CreateStartUpdate(updateId: 2, chatId: 222));
        fake.EnqueueCancellation();

        await RunService(service);

        fake.RequestedOffsets.ShouldBe([0, 3]);
        fake.CapturedChatIds.ShouldBe([new TelegramChatId(222)]);
    }

    [Fact]
    public async Task SendFailed_ContinuesPolling()
    {
        var fake = new FakeTelegramBotApi();
        fake.SenderFactory.Sender.Result = FakeTelegramSender.Failed(TelegramErrorKind.RecipientBlocked, "bot was blocked");
        var service = CreateService(EnabledBot, LongPollingOptions, fake);
        fake.EnqueueUpdates(
            CreateStartUpdate(updateId: 1, chatId: 111),
            CreateStartUpdate(updateId: 2, chatId: 222));
        fake.EnqueueCancellation();

        await RunService(service);

        fake.RequestedOffsets.ShouldBe([0, 3]);
        fake.CapturedChatIds.ShouldBe([new TelegramChatId(111), new TelegramChatId(222)]);
    }

    private static async Task RunService(TelegramLongPollingService service)
    {
        await service.StartAsync(CancellationToken.None);
        // В .NET 10 StartAsync ставит ExecuteAsync в очередь пула потоков и возвращается
        // сразу; ждём именно задачу выполнения, иначе StopAsync ниже может отменить её
        // до старта, и тело не выполнится.
        if (service.ExecuteTask is { } executeTask)
        {
            await executeTask;
        }

        await service.StopAsync(CancellationToken.None);
    }

    private static TelegramLongPollingService CreateService(
        TelegramBotOptions botOptions,
        BastiliaTelegramOptions options,
        FakeTelegramBotApi fake,
        long? memberLookupExceptionForChat = null)
    {
        var member = memberLookupExceptionForChat is null ? null : CreateMember("leo");
        var services = new ServiceCollection();
        services.AddSingleton<IBastiliaMemberRepository>(new FakeMemberRepository(member, memberLookupExceptionForChat));
        services.AddSingleton<ITelegramServiceFactory>(fake.SenderFactory);
        services.AddSingleton(TelegramTestFactory.CreateHtmlPreparer());
        services.AddTransient<WelcomeMessageBuilder>();
        services.AddSingleton(Options.Create(HostNames));
        services.AddSingleton<ILogger<TelegramUpdateHandler>>(NullLogger<TelegramUpdateHandler>.Instance);
        services.AddTransient<TelegramUpdateHandler>();
        // ValidateScopes = true: фиксируем регрессию исходного бага
        // (singleton hosted service, потребляющий scoped-зависимости).
        var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        return new TelegramLongPollingService(
            NullLogger<TelegramLongPollingService>.Instance,
            Options.Create(botOptions),
            Options.Create(options),
            fake,
            serviceProvider.GetRequiredService<IServiceScopeFactory>())
        { ErrorRetryDelay = fake.ErrorRetryDelay };
    }

    private static Update CreateStartUpdate(long updateId, long chatId) => new()
    {
        Id = (int)updateId,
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

    /// <summary>
    /// Управляющий API (webhook/getUpdates) плюс фабрика отправки: вызовы обоих пишутся
    /// в общий <see cref="Calls" />, чтобы проверять порядок.
    /// </summary>
    private sealed class FakeTelegramBotApi : ITelegramBotApi
    {
        private readonly Queue<object> getUpdatesResponses = new();

        public FakeTelegramBotApi()
            => SenderFactory.Sender.OnSend = message =>
            {
                Calls.Add($"send:{message.Target.ChatId.Value}");
                CapturedChatIds.Add(message.Target.ChatId);
            };

        public FakeTelegramServiceFactory SenderFactory { get; } = new();
        public List<string> Calls { get; } = [];
        public List<int> RequestedOffsets { get; } = [];
        public List<TelegramChatId> CapturedChatIds { get; } = [];
        public TimeSpan ErrorRetryDelay { get; set; } = TimeSpan.FromSeconds(5);
        public Exception? DeleteWebhookExceptionToThrow { get; set; }

        public void EnqueueUpdates(params Update[] updates) => getUpdatesResponses.Enqueue((IReadOnlyList<Update>)updates);
        public void EnqueueError(Exception exception) => getUpdatesResponses.Enqueue(exception);
        public void EnqueueCancellation() => getUpdatesResponses.Enqueue(new OperationCanceledException());

        public Task<IReadOnlyList<Update>> GetUpdatesAsync(int offset, TimeSpan timeout, CancellationToken cancellationToken = default)
        {
            Calls.Add($"get:{offset}:{timeout.TotalSeconds}");
            RequestedOffsets.Add(offset);
            var response = getUpdatesResponses.Dequeue();
            if (response is Exception exception)
            {
                throw exception;
            }

            return Task.FromResult((IReadOnlyList<Update>)response);
        }

        public Task SetWebhookAsync(string url, string secret, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task DeleteWebhookAsync(CancellationToken cancellationToken = default)
        {
            Calls.Add("delete");
            if (DeleteWebhookExceptionToThrow is not null)
            {
                throw DeleteWebhookExceptionToThrow;
            }

            return Task.CompletedTask;
        }
    }
}
