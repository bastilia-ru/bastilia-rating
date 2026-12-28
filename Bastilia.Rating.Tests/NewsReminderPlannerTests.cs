using Bastilia.Rating.Domain.DomainServices;
using static Bastilia.Rating.Tests.NewsReminderTestData;

namespace Bastilia.Rating.Tests;

public class NewsReminderPlannerTests
{
    [Theory]
    [InlineData(NewsCadence.Weekly, 14)]
    [InlineData(NewsCadence.Biweekly, 21)]
    [InlineData(NewsCadence.Monthly, 45)]
    [InlineData(NewsCadence.Quarterly, 122)]
    [InlineData(NewsCadence.Yearly, 395)]
    public void Due_OnlyAfterThreshold(NewsCadence cadence, int threshold)
    {
        CreateProject(1, daysWithoutNews: threshold, cadence: cadence).IsNewsReminderDue(Today).ShouldBeFalse();
        CreateProject(1, daysWithoutNews: threshold + 1, cadence: cadence).IsNewsReminderDue(Today).ShouldBeTrue();
    }

    /// <summary>Прогоняет ежедневную джобу и сверяет, на какой день без новостей придёт каждое напоминание.</summary>
    [Theory]
    [InlineData(NewsCadence.Weekly, new[] { 15, 22, 36, 64, 94, 124 })]
    [InlineData(NewsCadence.Biweekly, new[] { 22, 29, 43, 71, 101, 131 })]
    [InlineData(NewsCadence.Monthly, new[] { 46, 53, 67, 95, 125, 155 })]
    [InlineData(NewsCadence.Quarterly, new[] { 123, 130, 144, 172, 202, 232 })]
    [InlineData(NewsCadence.Yearly, new[] { 396, 403, 417, 445, 475, 505 })]
    public void Schedule_SlowsDownToMonthly(NewsCadence cadence, int[] expectedDays)
    {
        var project = CreateProject(1, daysWithoutNews: 0, cadence: cadence);
        List<int> reminderDays = [];

        for (var day = 1; reminderDays.Count < expectedDays.Length && day < 1000; day++)
        {
            var date = Today.AddDays(day);
            if (project.IsNewsReminderDue(date))
            {
                reminderDays.Add(day);
                project = project with { LastNewsReminderDate = date, NewsRemindersSent = project.NewsRemindersSent + 1 };
            }
        }

        reminderDays.ShouldBe(expectedDays);
    }

    [Fact]
    public void Due_WithoutNews_CountsFromCreation()
    {
        CreateProject(1, daysWithoutNews: null, createDate: Today.AddDays(-45)).IsNewsReminderDue(Today).ShouldBeFalse();
        CreateProject(1, daysWithoutNews: null, createDate: Today.AddDays(-46)).IsNewsReminderDue(Today).ShouldBeTrue();
    }

    [Fact]
    public void NotDue_ForNeverCadenceFutureAndCompleted()
    {
        CreateProject(1, cadence: NewsCadence.Never).IsNewsReminderDue(Today).ShouldBeFalse();
        CreateProject(1, ongoing: false).IsNewsReminderDue(Today).ShouldBeFalse();
        CreateProject(1, endDate: new DateOnly(2026, 1, 1)).IsNewsReminderDue(Today).ShouldBeFalse();
    }

    [Fact]
    public void Coordinator_GetsOneReminderAboutAllProjects_PresidentGetsNothing()
    {
        var coordinator = CreateMember(1);
        var president = CreateMember(2, isPresident: true);

        var plan = NewsReminderPlanner.CreatePlan(
            [CreateProject(1, coordinators: [coordinator]), CreateProject(2, coordinators: [coordinator])], [coordinator, president], Today);

        var reminder = plan.Reminders.ShouldHaveSingleItem();
        reminder.Recipient.ShouldBe(coordinator);
        reminder.Kind.ShouldBe(NewsReminderKind.Coordinator);
        reminder.Projects.Count.ShouldBe(2);
    }

    [Fact]
    public void AllCoordinatorsWithTelegram_AreReminded()
    {
        var first = CreateMember(1);
        var second = CreateMember(2);
        var withoutTelegram = CreateMember(3, hasTelegram: false);

        var plan = NewsReminderPlanner.CreatePlan(
            [CreateProject(1, coordinators: [first, second, withoutTelegram])],
            [first, second, withoutTelegram, CreateMember(4, isPresident: true)], Today);

        plan.Reminders.Select(r => r.Recipient).ShouldBe([first, second]);
    }

    [Fact]
    public void NoCoordinatorOrNoTelegram_GoesToPresident()
    {
        var withoutTelegram = CreateMember(1, hasTelegram: false);
        var president = CreateMember(2, isPresident: true);

        var plan = NewsReminderPlanner.CreatePlan(
            [CreateProject(1), CreateProject(2, coordinators: [withoutTelegram])], [withoutTelegram, president], Today);

        var reminder = plan.Reminders.ShouldHaveSingleItem();
        reminder.Recipient.ShouldBe(president);
        reminder.Kind.ShouldBe(NewsReminderKind.President);
        reminder.Projects.Count.ShouldBe(2);
        plan.Unreachable.ShouldBeEmpty();
    }

    [Fact]
    public void NobodyToRemind_IsReported()
    {
        var plan = NewsReminderPlanner.CreatePlan([CreateProject(1)], [CreateMember(2, hasTelegram: false, isPresident: true)], Today);

        plan.Reminders.ShouldBeEmpty();
        plan.Unreachable.ShouldHaveSingleItem();
    }
}
