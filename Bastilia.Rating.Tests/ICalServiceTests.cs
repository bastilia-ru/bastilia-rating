using Bastilia.Rating.Portal.AppServices;

namespace JoinRpg.PrimitiveTypes.Test;

public class ICalServiceTests
{
    [Fact]
    public void SingleDayEvent_EndsNextDay()
    {
        var ical = BuildIcal(new(2026, 9, 17), new(2026, 9, 17));

        ShouldHaveDates(ical, start: "20260917", end: "20260918");
    }

    [Fact]
    public void MultiDayEvent_IncludesLastDay()
    {
        var ical = BuildIcal(new(2026, 9, 17), new(2026, 9, 20));

        ShouldHaveDates(ical, start: "20260917", end: "20260921");
    }

    private static string BuildIcal(DateOnly start, DateOnly end)
        => ICalService.BuildIcalCalendar([new BastiliaCalendarItem(BastiliaCalendarItemType.Game, start, end, "Игра", 1)]);

    private static void ShouldHaveDates(string ical, string start, string end)
    {
        // DTSTART есть и в описании часового пояса, поэтому смотрим только на само событие
        var lines = ical[ical.IndexOf("BEGIN:VEVENT", StringComparison.Ordinal)..].Split("\r\n");
        lines.ShouldContain($"DTSTART;VALUE=DATE:{start}");
        lines.ShouldContain($"DTEND;VALUE=DATE:{end}");
    }
}
