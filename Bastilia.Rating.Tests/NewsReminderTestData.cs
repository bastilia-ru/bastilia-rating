namespace Bastilia.Rating.Tests;

internal static class NewsReminderTestData
{
    public static readonly DateOnly Today = new(2026, 12, 28);

    public static Domain.BastiliaProject CreateProject(
        int id, string name = "Проект", string? slug = null, int? daysWithoutNews = 100, IReadOnlyCollection<BastiliaMember>? coordinators = null,
        NewsCadence cadence = NewsCadence.Monthly, DateOnly? lastReminder = null, bool ongoing = true, DateOnly? endDate = null,
        DateOnly? createDate = null, int remindersSent = 0)
        => new(new BastiliaProjectId(id), name, ProjectType.MasteringGame, BrandType.Bastilia, OngoingProject: ongoing,
            ProjectOfTheYear: null, JoinrpgProjectId: null, KogdaIgraProjectId: null, ProjectUri: null, Coordinators: coordinators ?? [],
            EndDate: endDate, ProjectLevel: null, HowToHelp: "", ProjectIconUri: new Uri("https://example.org/icon.png"), Slug: slug,
            DeletedAt: null, LastUpdatedAt: null, PlannedEndDate: null, TemplatesCount: 0, AchievementsCount: 0,
            LastNewsDate: daysWithoutNews is { } days ? new DateTimeOffset(Today.AddDays(-days), new TimeOnly(12, 0), TimeSpan.Zero) : null,
            CreateDate: createDate ?? new DateOnly(2020, 1, 1), NewsCadence: cadence, LastNewsReminderDate: lastReminder,
            NewsRemindersSent: remindersSent);

    public static BastiliaMember CreateMember(int id, bool hasTelegram = true, bool isPresident = false)
        => new(new UserIdentification(id), $"Участник {id}", AvatarUrl: "", Slug: null, ParticipateInRating: true,
            StatusHistory: isPresident
                ? [new BastiliaStatusHistory(new DateOnly(2020, 1, 1), BastiliaStatusType.President, new DateOnly(2099, 1, 1))]
                : [],
            HisProjects: [], Achievements: [], BirthDay: null,
            Telegram: hasTelegram ? TelegramSocialLink.FromOptional(1000L + id, $"user{id}") : null);
}
