using System.Net.Http.Json;

namespace Bastilia.Rating.UiTests.Pages;

/// <summary>Страницы на разных состояниях данных и части страниц, которые зависят от роли.</summary>
[Collection(PortalCollection.Name)]
public class PageContentTests(PortalFixture fixture)
{
    [Theory]
    [MemberData(nameof(Ids), 11)]
    public async Task Project_OpensInAnyState(int id)
    {
        var president = await fixture.GetClient(TestRole.President);

        await president.GetPage($"/project/{id}");
        await president.GetPage($"/project/{id}/news");
        await president.GetPage($"/project/{id}/manage");
    }

    [Theory]
    [MemberData(nameof(Ids), 12)]
    public async Task Member_OpensInAnyState(int id)
        => await (await fixture.GetClient(TestRole.Guest)).GetPage($"/member/{id}");

    [Theory]
    [InlineData(TestRole.Guest, false)]
    [InlineData(TestRole.Member, false)]
    [InlineData(TestRole.Coordinator, true)]
    [InlineData(TestRole.President, true)]
    [InlineData(TestRole.Admin, false)]
    public async Task NewsForm_IsShownOnlyToProjectAdmins(TestRole role, bool isShown)
    {
        string html = await (await fixture.GetClient(role)).GetPage("/project/letnyaya-shkola/news");

        html.Contains("<textarea").ShouldBe(isShown);
    }

    [Theory]
    [InlineData(TestRole.Coordinator, false)]
    [InlineData(TestRole.President, true)]
    public async Task ProjectLevel_IsChosenOnlyByPresident(TestRole role, bool isShown)
    {
        string html = await (await fixture.GetClient(role)).GetPage("/project/letnyaya-shkola/manage");

        html.Contains("value=\"XS\"").ShouldBe(isShown);
    }

    [Theory]
    [InlineData("/project/4/manage", "/project/letnyaya-shkola")]
    [InlineData("/project/3/manage", "/project/3")]
    public async Task ManagePage_LinksBackToProject(string managePath, string projectPath)
    {
        string html = await (await fixture.GetClient(TestRole.President)).GetPage(managePath);

        // Логотип и кнопка
        html.Split($"href=\"{projectPath}\"").Length.ShouldBe(3);
    }

    [Fact]
    public async Task Api_ReturnsData()
    {
        var guest = await fixture.GetClient(TestRole.Guest);

        (await guest.GetStringAsync("/health/ready")).ShouldBe("Healthy");
        (await guest.GetStringAsync("/api/calendar/ical")).ShouldContain("BEGIN:VEVENT");
        var members = await guest.GetFromJsonAsync<int[]>("/api/members/actual");
        members.ShouldNotBeNull().ShouldContain(SeedData.MemberId);
        members.ShouldNotContain(6, "бывший бастилец");
    }

    public static TheoryData<int> Ids(int count) => [.. Enumerable.Range(1, count)];
}
