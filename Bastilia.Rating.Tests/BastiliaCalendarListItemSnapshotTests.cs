using System.Net;
using System.Text.RegularExpressions;
using Bastilia.Rating.Portal.Client.Components.Calendar;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VerifyXunit;

namespace Bastilia.Rating.Tests;

public partial class BastiliaCalendarListItemSnapshotTests : VerifyBase
{
    // Год заведомо прошедший: у дат текущего года он не выводится, и снимок менялся бы.
    private static readonly DateOnly Start = new(2020, 9, 17);
    private static readonly DateOnly End = new(2020, 9, 19);

    public BastiliaCalendarListItemSnapshotTests() : base()
    {
    }

    [Fact]
    public async Task AllTypes_ProduceStableTexts()
    {
        var lines = new List<string>();
        foreach (var type in Enum.GetValues<BastiliaCalendarItemType>())
        {
            lines.Add($"{type}: {await RenderAsText(new BastiliaCalendarItem(type, Start, End, "Название", 42))}");
        }

        await Verify(lines);
    }

    [Fact]
    public async Task LinkedEvents_ProduceStableTexts()
    {
        var birthday = new BastiliaCalendarItem(BastiliaCalendarItemType.Birthday, Start, "Марта Ковальски", 4);
        var party = new BastiliaCalendarItem(BastiliaCalendarItemType.BirthdayParty, new DateOnly(2020, 9, 26), "Марта Ковальски", 4);

        await Verify(new[]
        {
            await RenderAsText(birthday with { LinkedItem = party }),
            await RenderAsText(party with { LinkedItem = birthday }),
        });
    }

    /// <summary>
    /// Текст, как его видит пользователь: без тегов, ссылка — «[текст](адрес)», всплывающая подсказка — «{текст}» сразу за целью.
    /// </summary>
    private static async Task<string> RenderAsText(BastiliaCalendarItem item)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(BastiliaCalendarListItem.Item)] = item,
            });
            return (await renderer.RenderComponentAsync<BastiliaCalendarListItem>(parameters)).ToHtmlString();
        });

        html = TooltipPopup().Replace(html, "{$1}");
        html = Link().Replace(html, "[$2]($1)");
        html = Tag().Replace(html, "");
        return WebUtility.HtmlDecode(Whitespace().Replace(html, " ").Trim());
    }

    // Вместе с пробелами вокруг: они внутри inline-block, на экране их нет, и слипшиеся слова они бы скрыли.
    [GeneratedRegex("""\s*<span class="join-tooltip__popup"[^>]*>\s*(.*?)\s*</span>\s*""", RegexOptions.Singleline)]
    private static partial Regex TooltipPopup();

    [GeneratedRegex("""<a href="([^"]*)">(.*?)</a>""", RegexOptions.Singleline)]
    private static partial Regex Link();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
