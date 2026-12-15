using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.Extensions.Logging.Abstractions;
using Telegram.Bot.Types;

namespace Bastilia.Rating.Tests;

public class LoggingTelegramBotApiTests : IDisposable
{
    private readonly MeterListenerCollector collector = new(TelegramMetrics.MeterName);

    [Fact]
    public async Task SuccessfulCall_DelegatesAndRecordsSuccessMetric()
    {
        Update[] updates = [new Update { Id = 7 }];
        var fake = new FakeTelegramBotApi { Updates = updates };
        var api = new LoggingTelegramBotApi(fake, NullLogger<LoggingTelegramBotApi>.Instance);

        var result = await api.GetUpdatesAsync(offset: 3, TimeSpan.FromSeconds(25));

        result.ShouldBe(updates);
        fake.GetUpdatesCalls.ShouldBe(1);
        collector.Measurements.Any(m => m.Instrument == "telegram.api.duration"
            && Equals(m.Tags.GetValueOrDefault("method"), "GetUpdates")
            && Equals(m.Tags.GetValueOrDefault("result"), "success")).ShouldBeTrue();
    }

    [Fact]
    public async Task FailedNonGenericOverloadCall_PropagatesExceptionAndRecordsFailureMetric()
    {
        var fake = new FakeTelegramBotApi { SendException = new InvalidOperationException("proxy is dead") };
        var api = new LoggingTelegramBotApi(fake, NullLogger<LoggingTelegramBotApi>.Instance);

        await Should.ThrowAsync<InvalidOperationException>(
            () => api.SendHtmlMessageAsync(new TelegramChatId(42), new TelegramHtmlString("текст")));

        collector.Measurements.Any(m => m.Instrument == "telegram.api.duration"
            && Equals(m.Tags.GetValueOrDefault("method"), "SendMessage")
            && Equals(m.Tags.GetValueOrDefault("result"), nameof(InvalidOperationException))).ShouldBeTrue();
    }

    [Fact]
    public async Task FailedGenericOverloadCall_PropagatesExceptionAndRecordsFailureMetric()
    {
        var fake = new FakeTelegramBotApi { GetUpdatesException = new InvalidOperationException("proxy is dead") };
        var api = new LoggingTelegramBotApi(fake, NullLogger<LoggingTelegramBotApi>.Instance);

        await Should.ThrowAsync<InvalidOperationException>(() => api.GetUpdatesAsync(offset: 3, TimeSpan.FromSeconds(25)));

        collector.Measurements.Any(m => m.Instrument == "telegram.api.duration"
            && Equals(m.Tags.GetValueOrDefault("method"), "GetUpdates")
            && Equals(m.Tags.GetValueOrDefault("result"), nameof(InvalidOperationException))).ShouldBeTrue();
    }

    [Fact]
    public async Task CallerCancellation_PropagatesWithoutFailureMetric()
    {
        var fake = new FakeTelegramBotApi { CancelGetUpdatesByCaller = true };
        var api = new LoggingTelegramBotApi(fake, NullLogger<LoggingTelegramBotApi>.Instance);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var measurementsBefore = collector.Measurements.Count;

        await Should.ThrowAsync<OperationCanceledException>(
            () => api.GetUpdatesAsync(offset: 3, TimeSpan.FromSeconds(25), cts.Token));

        // Штатная отмена вызывающим кодом — не поломка: метрика api.duration не пишется.
        // (Параллельные тестовые классы пишут свои измерения в тот же listener —
        // сравниваем только инструмент этого класса.)
        collector.Measurements.Skip(measurementsBefore)
            .Where(m => m.Instrument == "telegram.api.duration")
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task HttpClientTimeout_RecordsFailureMetric()
    {
        // Таймаут HttpClient — TaskCanceledException, не связанный с токеном вызывающего:
        // главный симптом «прокси молчит», должен остаться в метриках и Warning-логе.
        var fake = new FakeTelegramBotApi { GetUpdatesException = new TaskCanceledException() };
        var api = new LoggingTelegramBotApi(fake, NullLogger<LoggingTelegramBotApi>.Instance);

        await Should.ThrowAsync<TaskCanceledException>(
            () => api.GetUpdatesAsync(offset: 3, TimeSpan.FromSeconds(25), CancellationToken.None));

        collector.Measurements.Any(m => m.Instrument == "telegram.api.duration"
            && Equals(m.Tags.GetValueOrDefault("method"), "GetUpdates")
            && Equals(m.Tags.GetValueOrDefault("result"), nameof(TaskCanceledException))).ShouldBeTrue();
    }

    public void Dispose() => collector.Dispose();

    private sealed class FakeTelegramBotApi : ITelegramBotApi
    {
        public int GetUpdatesCalls { get; private set; }
        public IReadOnlyList<Update> Updates { get; set; } = [];
        public Exception? SendException { get; set; }
        public Exception? GetUpdatesException { get; set; }
        public bool CancelGetUpdatesByCaller { get; set; }

        public Task SendHtmlMessageAsync(TelegramChatId chatId, TelegramHtmlString html, CancellationToken cancellationToken = default)
            => SendException is null
                ? Task.CompletedTask
                : Task.FromException(SendException);

        public Task SetWebhookAsync(string url, string secret, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task DeleteWebhookAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Update>> GetUpdatesAsync(int offset, TimeSpan timeout, CancellationToken cancellationToken = default)
        {
            GetUpdatesCalls++;
            if (CancelGetUpdatesByCaller)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            return GetUpdatesException is null
                ? Task.FromResult(Updates)
                : Task.FromException<IReadOnlyList<Update>>(GetUpdatesException);
        }
    }
}
