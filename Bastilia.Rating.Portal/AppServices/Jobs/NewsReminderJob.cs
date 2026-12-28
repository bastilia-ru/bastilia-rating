using Bastilia.Rating.Domain;
using Bastilia.Rating.Domain.DomainServices;
using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.WebInfrastructure.Job;

namespace Bastilia.Rating.Portal.AppServices.Jobs;

/// <summary>
/// Напоминает в Telegram координаторам проектов, где давно не было новостей, а если координаторам написать нельзя — председателю.
/// Запускается ежедневно, но о каждом проекте напоминает не чаще раза в неделю: дата последнего напоминания хранится в проекте.
/// Если напоминание не доставлено никому, оно уйдёт при следующем запуске; если хотя бы одному получателю — через неделю всем.
/// </summary>
// Отсчёт от полуночи UTC: 6:00 UTC — 9 утра в Москве, чтобы не будить людей ночью.
// Больше не ставить: если портал перезапустится между полуночью UTC и этим часом, запуск перенесётся на завтра.
[JobDelay(6)]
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
