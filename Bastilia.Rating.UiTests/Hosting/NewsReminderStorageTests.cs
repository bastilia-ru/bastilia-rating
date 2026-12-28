using Bastilia.Rating.Domain;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure.Job;
using Microsoft.Extensions.DependencyInjection;

namespace Bastilia.Rating.UiTests.Hosting;

/// <summary>Напоминания о новостях на настоящей базе. Портал свой: тест меняет данные.</summary>
public class NewsReminderStorageTests
{
    [Fact]
    public async Task Reminder_MarksOnlyDeliveredProjects()
    {
        await using var portal = await PortalHost.Start();
        await using var scope = portal.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBastiliaProjectRepository>();
        var service = scope.ServiceProvider.GetRequiredService<IProjectService>();
        var date = new DateOnly(2026, 12, 28);
        var id = (await repository.GetBySlugAsync("vestnik"))!.BastiliaProjectId;

        // Telegram здесь выключен: джоба проходит целиком, но ничего не доставляет и не отмечает
        var job = scope.ServiceProvider.GetServices<IJobRunner>().Single(r => r.JobType.Name == "NewsReminderJob");
        await job.RunJob(scope, CancellationToken.None);
        (await repository.GetAllProjects()).ShouldAllBe(p => p.LastNewsReminderDate == null);

        await service.MarkNewsReminderSent([id], date);

        (await repository.GetByIdAsync(id))!.LastNewsReminderDate.ShouldBe(date);
        (await repository.GetAllProjects()).Where(p => p.LastNewsReminderDate is not null)
            .ShouldHaveSingleItem().BastiliaProjectId.ShouldBe(id);

        await service.MarkNewsReminderSent([id], date.AddDays(7));
        (await repository.GetByIdAsync(id))!.NewsRemindersSent.ShouldBe(2);

        await scope.ServiceProvider.GetRequiredService<IProjectNewsService>()
            .Publish(id, new UserIdentification(SeedData.CoordinatorId), "Новость");
        var project = (await repository.GetByIdAsync(id))!;
        project.LastNewsReminderDate.ShouldBeNull();
        project.NewsRemindersSent.ShouldBe(0);
    }
}
