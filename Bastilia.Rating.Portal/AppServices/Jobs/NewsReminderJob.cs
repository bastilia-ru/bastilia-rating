using Bastilia.Rating.Domain;
using Bastilia.Rating.Domain.DomainServices;
using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.WebInfrastructure.Job;

namespace Bastilia.Rating.Portal.AppServices.Jobs;

/// <summary>
/// Напоминает в Telegram координаторам проектов, где давно не было новостей, а если координаторам написать нельзя — председателю.
/// Запускается ежедневно, но о каждом проекте напоминает не чаще раза в неделю: дата последнего напоминания хранится в проекте.
/// Недоставленное напоминание уйдёт при следующем запуске.
/// </summary>
// Отсчёт от полуночи UTC: 9:00 UTC — полдень в Москве, чтобы не будить людей ночью.
[JobDelay(9)]
internal sealed class NewsReminderJob(
    IBastiliaProjectRepository projectRepository,
    IBastiliaMemberRepository memberRepository,
    IProjectService projectService,
    NewsReminderSender sender,
    TimeProvider timeProvider,
    ILogger<NewsReminderJob> logger) : IJob
{
    // Лимит сообщения Telegram — 4096 символов.
    internal const int MaxProjectsInMessage = 20;

    public async Task RunOnce(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var plan = NewsReminderPlanner.CreatePlan(
            await projectRepository.GetActiveProjects(), await memberRepository.GetAllAsync(), today);

        foreach (var project in plan.Unreachable)
        {
            logger.LogWarning("В проекте {ProjectId} давно нет новостей, но напомнить некому: ни у координаторов, ни у председателя нет привязки Telegram",
                project.BastiliaProjectId);
        }

        foreach (var reminder in plan.Reminders)
        {
            foreach (var projects in reminder.Projects.Chunk(MaxProjectsInMessage))
            {
                if (await sender.SendAsync(reminder.Recipient, reminder.Kind, projects, today, cancellationToken))
                {
                    // Сразу после отправки: если джоба прервётся, уже отправленное завтра не повторится.
                    await projectService.MarkNewsReminderSent([.. projects.Select(p => p.BastiliaProjectId)], today);
                }
            }
        }
    }
}
