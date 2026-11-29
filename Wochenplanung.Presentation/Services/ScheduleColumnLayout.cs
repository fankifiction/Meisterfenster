using System.Globalization;
using System.Windows;

namespace Wochenplanung.Presentation.Services;

public static class ScheduleColumnLayout
{
    public const double MinDayColumnWidth = 88;
    public const double MonthDayColumnMinWidth = 28;

    public static bool UseFixedDayWidths(int dayCount) => dayCount >= 14;

    public static GridLength DayColumnWidth(double storedWidth, int dayCount)
    {
        if (UseFixedDayWidths(dayCount))
            return new GridLength(Math.Max(MonthDayColumnMinWidth, storedWidth));
        return new GridLength(Math.Max(1, storedWidth), GridUnitType.Star);
    }

    public static double DayColumnMinWidth(int dayCount) =>
        UseFixedDayWidths(dayCount) ? MonthDayColumnMinWidth : 32;

    public static string FormatDayHeader(DateTime day, int dayCount, string? holiday = null, string? todayLabel = null)
    {
        var culture = CultureInfo.CurrentCulture;
        var name = dayCount >= 14
            ? culture.DateTimeFormat.GetAbbreviatedDayName(day.DayOfWeek)
            : culture.DateTimeFormat.GetDayName(day.DayOfWeek);
        var date = dayCount >= 14
            ? day.ToString("dd.MM", culture)
            : day.ToString("dd.MM.yyyy", culture);
        var text = $"{name}\n{date}";
        if (day.Date == DateTime.Today && !string.IsNullOrWhiteSpace(todayLabel))
            text += $"\n☀ {todayLabel}";
        else if (!string.IsNullOrWhiteSpace(holiday))
            text += $"\n{holiday}";
        return text;
    }
}
