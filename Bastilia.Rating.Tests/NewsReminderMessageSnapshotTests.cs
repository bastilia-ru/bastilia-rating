using Bastilia.Rating.Domain.DomainServices;
using Bastilia.Rating.Portal.Common.Telegram;
using VerifyXunit;
using static Bastilia.Rating.Tests.NewsReminderTestData;

namespace Bastilia.Rating.Tests;

public class NewsReminderMessageSnapshotTests : VerifyBase
{
    public NewsReminderMessageSnapshotTests() : base()
    {
    }

    [Fact]
    public Task Coordinator_SeveralProjects() => VerifyMessage("Тихон Лесной", NewsReminderKind.Coordinator,
        CreateProject(1, "Летняя школа", "letnyaya-shkola", daysWithoutNews: 77),
        CreateProject(2, "Библиотека <Книг & Свитков>", daysWithoutNews: null));

    [Fact]
    public Task Coordinator_OneProject() => VerifyMessage("Тихон & Лесной", NewsReminderKind.Coordinator,
        CreateProject(1, "Летняя школа", "letnyaya-shkola", daysWithoutNews: 77));

    [Fact]
    public Task President_SeveralProjects() => VerifyMessage("Агата Винтер", NewsReminderKind.President,
        CreateProject(1, "Сольвейг", "solveig", daysWithoutNews: 121),
        CreateProject(2, "Маяк", "mayak", daysWithoutNews: null, coordinators: [CreateMember(1, hasTelegram: false)]),
        CreateProject(3, "Вестник", "vestnik", daysWithoutNews: 52,
            coordinators: [CreateMember(1, hasTelegram: false), CreateMember(2, hasTelegram: false)]));

    [Fact]
    public Task President_OneProject() => VerifyMessage("Агата Винтер", NewsReminderKind.President,
        CreateProject(1, "Сольвейг", "solveig", daysWithoutNews: 118));

    [Theory]
    [InlineData(21, "день")]
    [InlineData(22, "дня")]
    [InlineData(25, "дней")]
    [InlineData(111, "дней")]
    [InlineData(112, "дней")]
    [InlineData(121, "день")]
    public void DaysWord(int days, string expected) => NewsReminderMessageBuilder.GetDaysWord(days).ShouldBe(expected);

    private Task VerifyMessage(string name, NewsReminderKind kind, params Domain.BastiliaProject[] projects)
        => Verify(TelegramTestFactory.CreateNewsReminderMessageBuilder()
            .BuildMessage(name, kind, projects, "rating.bastilia.ru", Today).Contents);
}
