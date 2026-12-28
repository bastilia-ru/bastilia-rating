using System.Text.Json.Serialization;

namespace Bastilia.Rating.Domain;

[method: JsonConstructor]
[TypedEntityId]
public partial record class BastiliaProjectId(int Value)
{
}

public record BastiliaProject(BastiliaProjectId BastiliaProjectId,
                              string ProjectName,
                              ProjectType ProjectType,
                              BrandType BrandType,
                              bool OngoingProject,
                              bool? ProjectOfTheYear,
                              int? JoinrpgProjectId,
                              int? KogdaIgraProjectId,
                              string? ProjectUri,
                              IReadOnlyCollection<IUserLink> Coordinators,
                              DateOnly? EndDate,
                              ProjectLevel? ProjectLevel,
                              string HowToHelp,
                              Uri ProjectIconUri,
                              string? Slug,
                              DateTimeOffset? DeletedAt,
                              DateTimeOffset? LastUpdatedAt,
                              DateOnly? PlannedEndDate,
                              int TemplatesCount,
                              int AchievementsCount,
                              DateTimeOffset? LastNewsDate,
                              DateOnly CreateDate,
                              NewsCadence NewsCadence,
                              DateOnly? LastNewsReminderDate,
                              int NewsRemindersSent
                              ) : IBastiliaProjectLink
{
    public bool IsActive => Status != ProjectStatus.Completed && Status != ProjectStatus.Deleted;
    public ProjectStatus Status { get; } = CalculateStatus(OngoingProject, EndDate, DeletedAt);
    public bool HelpRequired => !string.IsNullOrWhiteSpace(HowToHelp) && IsActive;
    public ProjectProblem Problems => CalculateProblems(PlannedEndDate, EndDate, Status, TemplatesCount, AchievementsCount, ProjectLevel, NewsCadence, LastNewsOrCreateDate, DateOnly.FromDateTime(DateTime.UtcNow));
    public bool HasProblems => Problems != ProjectProblem.None;

    /// <summary>Дата последней новости, а если новостей не было — создания проекта.</summary>
    public DateOnly LastNewsOrCreateDate => LastNewsDate is null
        ? CreateDate
        : DateOnly.FromDateTime(LastNewsDate.Value.UtcDateTime);

    /// <summary>Новостей нет существенно дольше обещанного, и с прошлого напоминания прошло достаточно времени.</summary>
    public bool IsNewsReminderDue(DateOnly today) =>
        Status == ProjectStatus.Ongoing
        && NewsCadence != NewsCadence.Never
        && LastNewsOrCreateDate < today.AddDays(-NewsCadence.GetReminderThresholdDays())
        && (LastNewsReminderDate is null || LastNewsReminderDate <= today.AddDays(-GetNewsReminderPauseDays(NewsRemindersSent)));

    /// <summary>
    /// Пауза перед следующим напоминанием: каждый раз вдвое длиннее, но не больше 30 дней — 7, 14, 28, 30, 30…
    /// </summary>
    /// <param name="remindersSent">Сколько напоминаний уже отправлено с последней новости.</param>
    public static int GetNewsReminderPauseDays(int remindersSent) => remindersSent switch
    {
        <= 1 => 7,
        2 => 14,
        3 => 28,
        _ => 30,
    };

    private static ProjectStatus CalculateStatus(bool ongoingProject, DateOnly? endDate, DateTimeOffset? deletedAt)
    {
        return (ongoingProject, endDate, deletedAt)
            switch
        {
            (_, _, DateTimeOffset) => ProjectStatus.Deleted,
            (_, DateOnly, _) => ProjectStatus.Completed,
            (true, _, _) => ProjectStatus.Ongoing,
            (false, _, _) => ProjectStatus.Future,
        };
    }

    private static ProjectProblem CalculateProblems(DateOnly? plannedEndDate, DateOnly? endDate, ProjectStatus status, int templatesCount, int achievementsCount, ProjectLevel? projectLevel, NewsCadence newsCadence, DateOnly lastNewsOrCreateDate, DateOnly today)
    {
        var problems = ProjectProblem.None;
        if (endDate is null && plannedEndDate is not null && plannedEndDate < today)
        {
            problems |= ProjectProblem.PlannedEndDatePassed;
        }
        if (status == ProjectStatus.Completed && templatesCount == 0)
        {
            problems |= ProjectProblem.CompletedWithoutTemplates;
        }
        if (status == ProjectStatus.Completed && projectLevel is null)
        {
            problems |= ProjectProblem.CompletedWithoutLevel;
        }
        if (templatesCount > 0 && achievementsCount == 0)
        {
            problems |= ProjectProblem.TemplatesWithoutAchievements;
        }
        if (status == ProjectStatus.Ongoing && newsCadence != NewsCadence.Never)
        {
            if (lastNewsOrCreateDate < today.AddDays(-newsCadence.GetIntervalDays()))
            {
                problems |= ProjectProblem.NewsOverdue;
            }
        }
        return problems;
    }
}

public enum ProjectStatus
{
    Completed,
    Future,
    Ongoing,
    Deleted
}

[Flags]
public enum ProjectProblem
{
    None = 0,
    PlannedEndDatePassed = 1,
    CompletedWithoutTemplates = 2,
    CompletedWithoutLevel = 4,
    TemplatesWithoutAchievements = 8,
    NewsOverdue = 16,
}
