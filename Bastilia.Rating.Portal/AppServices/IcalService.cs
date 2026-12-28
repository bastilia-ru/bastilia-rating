using System.Text;
using Bastilia.Rating.Domain;
using Bastilia.Rating.Domain.DomainServices;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;

namespace Bastilia.Rating.Portal.AppServices
{
    public class ICalService(CalendarService calendarService)
    {
        public async Task<byte[]> GetCurrentIcalCalendar()
        {
            var currentYear = DateTime.UtcNow.Year;
            IReadOnlyCollection<BastiliaCalendarItem> items = [
                .. await calendarService.GetCalendarForYear(currentYear - 1),
            .. await calendarService.GetCalendarForYear(currentYear),
            .. await calendarService.GetCalendarForYear(currentYear + 1)
                ];

            return Encoding.UTF8.GetBytes(BuildIcalCalendar(items)); //TODO stream
        }

        internal static string BuildIcalCalendar(IReadOnlyCollection<BastiliaCalendarItem> items)
        {
            var calendar = new Calendar();
            calendar.AddTimeZone(mskTimeZone);
            calendar.Events.AddRange(items.Select(i => BuildIcalEvent(i, mskTimeZone)));

            var serializer = new CalendarSerializer();
            return serializer.SerializeToString(calendar) ?? "";
        }

        private static CalendarEvent BuildIcalEvent(BastiliaCalendarItem i, TimeZoneInfo timeZone)
        {
            return new CalendarEvent
            {
                Start = new CalDateTime(i.StartDate, time: null, timeZone.Id),
                // EndDate — последний день события, а DTEND по RFC 5545 в событие не входит
                End = new CalDateTime(i.EndDate.AddDays(1), time: null, timeZone.Id),
                Summary = i.Name,
                // TODO добавить ссылку
            };
        }

        private static readonly TimeZoneInfo mskTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");
    }
}
