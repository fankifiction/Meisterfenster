namespace Wochenplanung.Presentation.Services;

public static class ScheduleGridLayout
{
    public const double DefaultEmployeeColumnWidth = 180;
    public const double DefaultDayColumnWidth = 150;
    public const double TaskSlotMinHeight = 40;
    public const double EmployeeRowGap = 6;
    public const double GripColumnWidth = 28;
    public const double SplitterColumnWidth = 8;

    public static int DayContentColumn(int dayIndex) => 3 + dayIndex * 2;
    public static int TrailingSplitterColumn(int dayCount) => 2 + dayCount * 2;
    public static int TrailingFillerColumn(int dayCount) => TrailingSplitterColumn(dayCount) + 1;
    public static int TotalColumnCount(int dayCount) => TrailingFillerColumn(dayCount) + 1;
    public static bool IsSplitterColumn(int index) => index >= 2 && index % 2 == 0;
    public static bool IsFillerColumn(int index, int dayCount) => index == TrailingFillerColumn(dayCount);
    public static bool IsDayContentColumn(int index, int dayCount) =>
        index >= 3 && index < TrailingSplitterColumn(dayCount) && !IsSplitterColumn(index);

    public static double GetDefaultColumnWidth(int index, int dayCount = 7) => index switch
    {
        0 => GripColumnWidth,
        1 => DefaultEmployeeColumnWidth,
        _ when IsSplitterColumn(index) => SplitterColumnWidth,
        _ when IsFillerColumn(index, dayCount) => 0,
        _ => DefaultDayColumnWidth
    };

    public static void ResetColumnWidths(List<double> widths, int dayCount)
    {
        widths.Clear();
        var expected = TotalColumnCount(dayCount);
        for (var i = 0; i < expected; i++)
            widths.Add(GetDefaultColumnWidth(i, dayCount));
    }

    public static void EnsureColumnWidths(List<double> widths, int previousDayCount, int dayCount)
    {
        var expected = TotalColumnCount(dayCount);
        if (previousDayCount != dayCount || widths.Count != expected)
        {
            ResetColumnWidths(widths, dayCount);
            return;
        }

        for (var i = 0; i < expected; i++)
        {
            if (IsSplitterColumn(i))
                widths[i] = SplitterColumnWidth;
            else if (IsFillerColumn(i, dayCount))
                widths[i] = 0;
            else if (IsDayContentColumn(i, dayCount) && widths[i] < DefaultDayColumnWidth / 2)
                widths[i] = DefaultDayColumnWidth;
        }
    }

    public static double ComputeContentWidth(IReadOnlyList<double> widths, int dayCount)
    {
        var expected = TotalColumnCount(dayCount);
        var total = 0d;
        for (var i = 0; i < expected; i++)
        {
            if (IsFillerColumn(i, dayCount))
                continue;
            if (IsSplitterColumn(i))
            {
                total += SplitterColumnWidth;
                continue;
            }

            var stored = i < widths.Count ? widths[i] : GetDefaultColumnWidth(i, dayCount);
            if (IsDayContentColumn(i, dayCount))
                total += Math.Max(ScheduleColumnLayout.DayColumnMinWidth(dayCount), stored);
            else
                total += Math.Max(1, stored);
        }

        return total;
    }

    public static double FitDayColumnsToAvailableWidth(List<double> widths, int dayCount, double availableWidth)
    {
        if (dayCount <= 0)
            return availableWidth;

        EnsureColumnWidths(widths, dayCount, dayCount);

        var grip = widths.Count > 0 ? Math.Max(GripColumnWidth, widths[0]) : GripColumnWidth;
        var employee = widths.Count > 1 ? Math.Max(48, widths[1]) : DefaultEmployeeColumnWidth;
        var splitterCount = dayCount + 1;
        var reserved = grip + employee + SplitterColumnWidth * splitterCount;
        var remaining = Math.Max(0, availableWidth - reserved);
        var dayWidth = Math.Max(ScheduleColumnLayout.MonthDayColumnMinWidth, remaining / dayCount);

        for (var i = 0; i < widths.Count; i++)
        {
            if (i == 0)
                widths[i] = grip;
            else if (i == 1)
                widths[i] = employee;
            else if (IsSplitterColumn(i))
                widths[i] = SplitterColumnWidth;
            else if (IsFillerColumn(i, dayCount))
                widths[i] = 0;
            else if (IsDayContentColumn(i, dayCount))
                widths[i] = dayWidth;
        }

        return reserved + dayWidth * dayCount;
    }
}
