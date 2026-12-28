namespace Bastilia.Rating.Domain.DomainServices;

/// <summary>Одно напоминание одному человеку о проектах, где давно не было новостей.</summary>
public record NewsReminder(BastiliaMember Recipient, NewsReminderKind Kind, IReadOnlyCollection<BastiliaProject> Projects);

public enum NewsReminderKind
{
    /// <summary>Получатель координирует эти проекты.</summary>
    Coordinator,
    /// <summary>Получатель — председатель, а координаторам напомнить нельзя: их нет, у них не привязан Telegram или заблокирован бот.</summary>
    President,
}

/// <param name="Reminders">Кому и о чём напомнить.</param>
/// <param name="Unreachable">Проекты, о которых пора напомнить, но некому.</param>
public record NewsReminderPlan(IReadOnlyCollection<NewsReminder> Reminders, IReadOnlyCollection<BastiliaProject> Unreachable);

public static class NewsReminderPlanner
{
    public static NewsReminderPlan CreatePlan(
        IReadOnlyCollection<BastiliaProject> projects, IReadOnlyCollection<BastiliaMember> members, DateOnly today)
    {
        // Писать можно только тем, у кого есть ChatId: по отображаемому имени бот отправить сообщение не может.
        var reachable = members.Where(m => m.Telegram?.ChatId is not null).ToDictionary(m => m.JoinrpgUserId);
        var presidents = reachable.Values.Where(m => m.IsPresident).ToList();

        var assignments = projects
            .Where(p => p.IsNewsReminderDue(today))
            .OrderBy(p => p.ProjectName, StringComparer.Ordinal)
            .Select(p => (Project: p, Coordinators: p.Coordinators
                .Where(c => reachable.ContainsKey(c.JoinrpgUserId))
                .Select(c => reachable[c.JoinrpgUserId])
                .ToList()))
            .ToList();

        var forCoordinators = assignments
            .SelectMany(a => a.Coordinators.Select(c => (Coordinator: c, a.Project)))
            .GroupBy(x => x.Coordinator.JoinrpgUserId)
            .Select(g => new NewsReminder(reachable[g.Key], NewsReminderKind.Coordinator, [.. g.Select(x => x.Project)]));

        List<BastiliaProject> withoutCoordinator = [.. assignments.Where(a => a.Coordinators.Count == 0).Select(a => a.Project)];
        if (withoutCoordinator.Count == 0 || presidents.Count == 0)
        {
            return new NewsReminderPlan([.. forCoordinators], withoutCoordinator);
        }

        var forPresidents = presidents.Select(p => new NewsReminder(p, NewsReminderKind.President, withoutCoordinator));
        return new NewsReminderPlan([.. forCoordinators, .. forPresidents], []);
    }
}
