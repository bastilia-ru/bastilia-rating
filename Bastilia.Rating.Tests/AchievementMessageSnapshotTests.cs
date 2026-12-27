using Bastilia.Rating.Portal.Common.Telegram;
using VerifyXunit;
using AchievementTemplate = Bastilia.Rating.Domain.AchievementTemplate;

namespace Bastilia.Rating.Tests;

public class AchievementMessageSnapshotTests : VerifyBase
{
    public AchievementMessageSnapshotTests() : base()
    {
    }

    [Fact]
    public Task BuildMessage_ProducesStableNotification()
    {
        var template = new AchievementTemplate(
            Project: null, Name: "Спасатель <Моржов>",
            Description: "desc", DefaultUri: false,
            RatingValue: 0, YearlyAchievement: false, TemplateId: new TemplateId(7));

        var message = TelegramTestFactory.CreateAchievementMessageBuilder()
            .BuildMessage("Имя & Фамилия", template, "Проект «Рассвет»", "rassvet", "rating.bastilia.ru", participatesInRating: true);

        return Verify(message.Contents);
    }

    [Fact]
    public Task BuildMessage_NotParticipatingInRating_OmitsRatingPoints()
    {
        var template = new AchievementTemplate(
            Project: null, Name: "Спасатель <Моржов>",
            Description: "desc", DefaultUri: false,
            RatingValue: 5, YearlyAchievement: false, TemplateId: new TemplateId(7));

        var message = TelegramTestFactory.CreateAchievementMessageBuilder()
            .BuildMessage("Имя & Фамилия", template, "Проект «Рассвет»", "rassvet", "rating.bastilia.ru", participatesInRating: false);

        return Verify(message.Contents);
    }
}
