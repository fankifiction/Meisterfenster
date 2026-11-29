using Wochenplanung.Domain.ValueObjects;
using Wochenplanung.Presentation.ViewModels;

namespace Wochenplanung.Presentation.Services;

public static class ScheduleDisplayDays
{
    public static List<DateTime> Get(
        ScheduleViewMode mode,
        DateTime selectedDate,
        DateTime monthStart,
        WeekInfo week,
        bool showWeekend)
    {
        if (mode == ScheduleViewMode.Day)
            return new List<DateTime> { selectedDate.Date };

        if (mode == ScheduleViewMode.Month)
        {
            var start = new DateTime(monthStart.Year, monthStart.Month, 1);
            var end = start.AddMonths(1).AddDays(-1);
            var days = new List<DateTime>(end.Day);
            for (var d = start; d <= end; d = d.AddDays(1))
                days.Add(d);
            return days;
        }

        return week.GetDays(includeWeekend: showWeekend);
    }

    /// <summary>
    /// Datum für die Datumsanzeige in der Monatsansicht: heute, wenn der Monat heute enthält,
    /// sonst derselbe Tag im Zielmonat (am Monatsende gekürzt).
    /// </summary>
    public static DateTime DateInMonth(DateTime preferred, DateTime monthStart, DateTime? today = null)
    {
        var start = new DateTime(monthStart.Year, monthStart.Month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var todayDate = (today ?? DateTime.Today).Date;
        if (todayDate >= start && todayDate <= end)
            return todayDate;

        var preferredDate = preferred.Date;
        if (preferredDate >= start && preferredDate <= end)
            return preferredDate;

        var day = Math.Min(Math.Max(preferredDate.Day, 1), end.Day);
        return new DateTime(start.Year, start.Month, day);
    }

    /// <summary>
    /// Sichtbares Datum der aktuellen Ansicht – für den Wechsel Tag/Woche/Monat,
    /// ohne auf heute zu springen.
    /// </summary>
    public static DateTime VisibleAnchor(
        ScheduleViewMode mode,
        DateTime selectedDate,
        DateTime monthStart,
        WeekInfo week)
    {
        var selected = selectedDate.Date;
        if (mode == ScheduleViewMode.Month)
        {
            var start = new DateTime(monthStart.Year, monthStart.Month, 1);
            var end = start.AddMonths(1).AddDays(-1);
            if (selected >= start && selected <= end)
                return selected;
            var day = Math.Min(Math.Max(selected.Day, 1), end.Day);
            return new DateTime(start.Year, start.Month, day);
        }

        if (mode == ScheduleViewMode.Week)
        {
            var start = week.StartDate.Date;
            var end = week.EndDate.Date;
            if (selected >= start && selected <= end)
                return selected;
            return start;
        }

        return selected;
    }
}
