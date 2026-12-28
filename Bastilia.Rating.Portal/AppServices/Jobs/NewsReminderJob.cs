using Bastilia.Rating.Domain;
using Bastilia.Rating.Domain.DomainServices;
using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure.Job;

namespace Bastilia.Rating.Portal.AppServices.Jobs;

/// <summary>
/// Напоминает в Telegram координаторам проектов, где давно не было новостей, а если координаторам написать нельзя — председателю.
/// Запускается ежедневно, но о каждом проекте напоминает всё реже, пока не появится новость:
/// паузы — <see cref="BastiliaProject.GetNewsReminderPauseDays" />, дата и число напоминаний хранятся в проекте.
/// Если напоминание не доставлено никому, оно уйдёт при следующем запуске; если хотя бы одному получателю — всем после паузы.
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
        var projects = await projectRepository.GetActiveProjects();
        var members = await memberRepository.GetAllAsync();
        HashSet<BastiliaProjectId> delivered = [];
        HashSet<UserIdentification> unreachable = [];

        var plan = NewsReminderPlanner.CreatePlan(projects, members, today);
        await Send(NewsReminderKind.Coordinator);

        if (unreachable.Count > 0)
        {
            // Кто-то из координаторов заблокировал бота: если написать не удалось никому, проект достаётся председателю.
            plan = NewsReminderPlanner.CreatePlan(
                [.. projects.Where(p => !delivered.Contains(p.BastiliaProjectId))],
                [.. members.Where(m => !unreachable.Contains(m.JoinrpgUserId))],
                today);
        }
        await Send(NewsReminderKind.President);

        foreach (var project in plan.Unreachable)
        {
            logger.LogWarning("В проекте {ProjectId} давно нет новостей, но напомнить некому: ни координаторам, ни председателю нельзя написать в Telegram",
                project.BastiliaProjectId);
        }

        async Task Send(NewsReminderKind kind)
        {
            foreach (var reminder in plan.Reminders.Where(r => r.Kind == kind))
            {
                foreach (var chunk in reminder.Projects.Chunk(MaxProjectsInMessage))
                {
                    var result = await sender.SendAsync(reminder.Recipient, kind, chunk, today, cancellationToken);
                    if (result == NewsReminderResult.Delivered)
                    {
                        // Проект отмечаем один раз за запуск, сколько бы человек ни получили напоминание: от числа отметок зависит пауза.
                        List<BastiliaProjectId> projectIds = [.. chunk.Select(p => p.BastiliaProjectId).Where(delivered.Add)];
                        // Сразу после отправки: если джоба прервётся, уже отправленное завтра не повторится.
                        await projectService.MarkNewsReminderSent(projectIds, today);
                    }
                    else if (result == NewsReminderResult.RecipientUnreachable)
                    {
                        unreachable.Add(reminder.Recipient.JoinrpgUserId);
                        break;
                    }
                }
            }
        }
    }
}
