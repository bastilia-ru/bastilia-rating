using Bastilia.Rating.Portal.AppServices.Jobs;
using Bastilia.Rating.Portal.Common.Telegram;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Bastilia.Rating.Tests.NewsReminderTestData;

namespace Bastilia.Rating.Tests;

public class NewsReminderJobTests
{
    private readonly FakeTelegramServiceFactory telegram = new();
    private readonly FakeProjectService projectService = new();

    [Fact]
    public async Task Delivered_IsSentToCoordinatorAndMarked()
    {
        var coordinator = CreateMember(1);

        await Run([CreateProject(1, coordinators: [coordinator])], [coordinator]);

        var message = telegram.Sender.Messages.ShouldHaveSingleItem();
        message.Target.ChatId.ShouldBe(new TelegramChatId(1001));
        message.Format.ShouldBe(TelegramTextFormat.Html);
        projectService.Marked.ShouldBe([(1, Today)]);
    }

    [Fact]
    public async Task DeliveredToSeveralCoordinators_IsMarkedOnce()
    {
        var first = CreateMember(1);
        var second = CreateMember(2);

        await Run([CreateProject(1, coordinators: [first, second])], [first, second]);

        telegram.Sender.Messages.Count.ShouldBe(2);
        projectService.Marked.ShouldBe([(1, Today)]);
    }

    [Fact]
    public async Task NotDelivered_IsNotMarked()
    {
        telegram.Sender.Result = FakeTelegramSender.Failed(TelegramErrorKind.RecipientBlocked, "bot was blocked");
        var first = CreateMember(1);
        var second = CreateMember(2);

        await Run([CreateProject(1, coordinators: [first]), CreateProject(2, coordinators: [second])], [first, second]);

        telegram.Sender.Messages.Count.ShouldBe(2);
        projectService.Marked.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeliveredToOneOfCoordinators_IsMarked()
    {
        var first = CreateMember(1);
        var second = CreateMember(2);
        telegram.Sender.OnSend = message => telegram.Sender.Result = message.Target.ChatId == new TelegramChatId(1001)
            ? new TelegramSendSucceeded(1)
            : FakeTelegramSender.Failed(TelegramErrorKind.RecipientBlocked, "bot was blocked");

        await Run([CreateProject(1, coordinators: [first, second])], [first, second]);

        telegram.Sender.Messages.Count.ShouldBe(2);
        projectService.Marked.ShouldBe([(1, Today)]);
    }

    [Theory]
    [InlineData(TelegramErrorKind.RecipientBlocked, true)]
    [InlineData(TelegramErrorKind.ChatNotFound, true)]
    [InlineData(TelegramErrorKind.Forbidden, true)]
    [InlineData(TelegramErrorKind.TemporaryUnavailable, false)]
    public async Task CoordinatorFailed_GoesToPresidentOnlyIfUnreachable(TelegramErrorKind error, bool presidentReminded)
    {
        var coordinator = CreateMember(1);
        var president = CreateMember(2, isPresident: true);
        telegram.Sender.OnSend = message => telegram.Sender.Result = message.Target.ChatId == new TelegramChatId(1001)
            ? FakeTelegramSender.Failed(error, "error")
            : new TelegramSendSucceeded(1);

        await Run([CreateProject(1, coordinators: [coordinator])], [coordinator, president]);

        telegram.Sender.Messages.Count.ShouldBe(presidentReminded ? 2 : 1);
        projectService.Marked.Count.ShouldBe(presidentReminded ? 1 : 0);
    }

    [Fact]
    public async Task OneCoordinatorBlockedAnotherReminded_PresidentGetsNothing()
    {
        var blocked = CreateMember(1);
        var reachable = CreateMember(2);
        telegram.Sender.OnSend = message => telegram.Sender.Result = message.Target.ChatId == new TelegramChatId(1001)
            ? FakeTelegramSender.Failed(TelegramErrorKind.RecipientBlocked, "bot was blocked")
            : new TelegramSendSucceeded(1);

        await Run([CreateProject(1, coordinators: [blocked, reachable])], [blocked, reachable, CreateMember(3, isPresident: true)]);

        telegram.Sender.Messages.ShouldNotContain(m => m.Target.ChatId == new TelegramChatId(1003));
        projectService.Marked.ShouldBe([(1, Today)]);
    }

    [Fact]
    public async Task TelegramDisabled_IsNotMarked()
    {
        telegram.Sender.Result = new TelegramSendDisabled();
        var coordinator = CreateMember(1);

        await Run([CreateProject(1, coordinators: [coordinator])], [coordinator]);

        projectService.Marked.ShouldBeEmpty();
    }

    [Fact]
    public async Task UnexpectedException_DoesNotFailJob()
    {
        var coordinator = CreateMember(1);

        await Run([CreateProject(1, coordinators: [coordinator])], [coordinator],
            new ThrowingTelegramServiceFactory(new UriFormatException("bad proxy")));

        projectService.Marked.ShouldBeEmpty();
    }

    [Fact]
    public async Task ManyProjects_AreSplitIntoMessages()
    {
        var president = CreateMember(1, isPresident: true);
        var projects = Enumerable.Range(1, NewsReminderJob.MaxProjectsInMessage + 1).Select(id => CreateProject(id)).ToList();

        await Run(projects, [president]);

        telegram.Sender.Messages.Count.ShouldBe(2);
        projectService.Marked.Count.ShouldBe(projects.Count);
    }

    private async Task Run(
        IReadOnlyCollection<Domain.BastiliaProject> projects, IReadOnlyCollection<BastiliaMember> members, ITelegramServiceFactory? factory = null)
    {
        var sender = new NewsReminderSender(
            Options.Create(new JoinRpgHostNamesOptions
            {
                MainHost = "joinrpg.ru",
                IdHost = "id.joinrpg.ru",
                KogdaIgraHost = "kogda-igra.ru",
                RatingHost = "rating.bastilia.ru",
            }),
            factory ?? telegram,
            TelegramTestFactory.CreateNewsReminderMessageBuilder(),
            NullLogger<NewsReminderSender>.Instance);
        var job = new NewsReminderJob(new FakeProjectRepository(projects), new FakeMemberRepository(allMembers: members), projectService,
            sender, new FixedTimeProvider(), NullLogger<NewsReminderJob>.Instance);

        await job.RunOnce(CancellationToken.None);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Today, new TimeOnly(9, 0), TimeSpan.Zero);
    }

    private sealed class FakeProjectRepository(IReadOnlyCollection<Domain.BastiliaProject> projects) : IBastiliaProjectRepository
    {
        public Task<IReadOnlyCollection<Domain.BastiliaProject>> GetActiveProjects() => Task.FromResult(projects);

        public Task<BastiliaProjectWithDetails?> GetByIdAsync(BastiliaProjectId projectId) => throw new NotImplementedException();
        public Task<BastiliaProjectWithDetails?> GetBySlugAsync(string slug) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<Domain.BastiliaProject>> GetAllProjects() => throw new NotImplementedException();
        public Task<IReadOnlyCollection<BastiliaCalendarItem>> GetProjectCalendarFor(int year) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<BastiliaProjectId>> GetProjectIdsForCoordinator(UserIdentification joinrpgUserId)
            => throw new NotImplementedException();
    }

    private sealed class FakeProjectService : IProjectService
    {
        public List<(int ProjectId, DateOnly Date)> Marked { get; } = [];

        public Task MarkNewsReminderSent(IReadOnlyCollection<BastiliaProjectId> projectIds, DateOnly date)
        {
            Marked.AddRange(projectIds.Select(id => (id.Value, date)));
            return Task.CompletedTask;
        }

        public Task<BastiliaProjectId> CreateProject(string projectName, ProjectType projectType, BrandType brandType, bool OngoingProject,
            int? JoinrpgProjectId, int? KogdaIgraProjectId, string ProjectUri, IReadOnlyList<UserIdentification> coordinators,
            DateOnly startDate, DateOnly endDate, bool alreadyCompleted, string projectDescription) => throw new NotImplementedException();
        public Task CompleteProject(BastiliaProjectId projectId, DateOnly endDate, ProjectLevel projectLevel,
            IReadOnlyList<AchievementTemplateInput> achievementTemplates) => throw new NotImplementedException();
        public Task DeleteProject(BastiliaProjectId projectId) => throw new NotImplementedException();
        public Task AddAchievementTemplates(BastiliaProjectId projectId, IReadOnlyList<AchievementTemplateInput> achievementTemplates)
            => throw new NotImplementedException();
        public Task SetProjectLevel(BastiliaProjectId projectId, ProjectLevel projectLevel) => throw new NotImplementedException();
        public Task SetNewsCadence(BastiliaProjectId projectId, NewsCadence newsCadence) => throw new NotImplementedException();
        public Task UpdateCoordinators(BastiliaProjectId projectId, IReadOnlyList<UserIdentification> coordinators)
            => throw new NotImplementedException();
        public Task UpdateAchievementTemplate(TemplateId templateId, string name, string description) => throw new NotImplementedException();
        public Task DeleteAchievementTemplate(TemplateId templateId) => throw new NotImplementedException();
    }
}
