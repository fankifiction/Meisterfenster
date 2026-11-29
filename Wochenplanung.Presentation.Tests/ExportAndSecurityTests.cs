using Wochenplanung.Presentation.Services;
using Wochenplanung.Presentation.ViewModels;
using Xunit;

namespace Wochenplanung.Presentation.Tests;

public sealed class ExportRangeCalculatorTests
{
    [Fact]
    public void GetDefaultRange_UsesCurrentView()
    {
        var weekStart = new DateTime(2026, 7, 6);
        var weekEnd = new DateTime(2026, 7, 12);
        var monthStart = new DateTime(2026, 7, 1);
        var selected = new DateTime(2026, 7, 9);

        Assert.Equal((selected, selected), ExportRangeCalculator.GetDefaultRange(ScheduleViewMode.Day, selected, monthStart, weekStart, weekEnd));
        Assert.Equal((weekStart, weekEnd), ExportRangeCalculator.GetDefaultRange(ScheduleViewMode.Week, selected, monthStart, weekStart, weekEnd));
        Assert.Equal((monthStart, new DateTime(2026, 7, 31)), ExportRangeCalculator.GetDefaultRange(ScheduleViewMode.Month, selected, monthStart, weekStart, weekEnd));
    }
}

public sealed class DayLoadMeterTests
{
    [Fact]
    public void Fill_ScalesWithTaskCount()
    {
        Assert.Equal(0, DayLoadMeter.Fill(0));
        Assert.Equal(0.4, DayLoadMeter.Fill(2), 3);
        Assert.Equal(1, DayLoadMeter.Fill(9));
    }

    [Fact]
    public void CountTasksOnDay_IncludesSpanningTasks()
    {
        var day = new DateTime(2026, 7, 8);
        var tasks = new[]
        {
            new Wochenplanung.Domain.Entities.WorkTask { StartDate = day, EndDate = day },
            new Wochenplanung.Domain.Entities.WorkTask { StartDate = day.AddDays(-1), EndDate = day.AddDays(1) },
            new Wochenplanung.Domain.Entities.WorkTask { StartDate = day.AddDays(2), EndDate = day.AddDays(2) }
        };
        Assert.Equal(2, DayLoadMeter.CountTasksOnDay(tasks, day));
    }
}

public sealed class ScheduleColumnLayoutTests
{
    [Fact]
    public void MonthView_FitsDaysInViewport()
    {
        Assert.False(ScheduleColumnLayout.UseFixedDayWidths(7));
        Assert.True(ScheduleColumnLayout.UseFixedDayWidths(31));
        Assert.Equal(ScheduleColumnLayout.MonthDayColumnMinWidth, ScheduleColumnLayout.DayColumnMinWidth(31));
        Assert.True(ScheduleColumnLayout.DayColumnWidth(40, 31).IsAbsolute);
        Assert.True(ScheduleColumnLayout.DayColumnWidth(150, 7).IsStar);
    }

    [Fact]
    public void FormatDayHeader_UsesAbbreviationInMonthView()
    {
        var day = new DateTime(2026, 11, 2);
        var month = ScheduleColumnLayout.FormatDayHeader(day, 30);
        var week = ScheduleColumnLayout.FormatDayHeader(day, 7);
        Assert.Contains("02.11", month);
        Assert.DoesNotContain("2026", month);
        Assert.Contains("02.11.2026", week);
        Assert.True(month.Length <= week.Length);
    }
}

public sealed class ScheduleDisplayDaysTests
{
    [Fact]
    public void MonthView_IncludesEveryDayIncludingWeekend()
    {
        var monthStart = new DateTime(2026, 11, 1);
        var week = new Domain.ValueObjects.WeekInfo(new DateTime(2026, 11, 23));
        var days = ScheduleDisplayDays.Get(ScheduleViewMode.Month, new DateTime(2026, 11, 28), monthStart, week, showWeekend: false);

        Assert.Equal(30, days.Count);
        Assert.Equal(monthStart, days[0]);
        Assert.Equal(DayOfWeek.Sunday, days[0].DayOfWeek);
        Assert.Contains(days, d => d.Day == 7 && d.DayOfWeek == DayOfWeek.Saturday);
        Assert.Equal(new DateTime(2026, 11, 30), days[^1]);
    }

    [Fact]
    public void DateInMonth_UsesTodayWhenVisible()
    {
        var november = new DateTime(2026, 11, 1);
        var today = new DateTime(2026, 11, 28);
        Assert.Equal(today, ScheduleDisplayDays.DateInMonth(new DateTime(2026, 7, 6), november, today));
    }

    [Fact]
    public void DateInMonth_KeepsDayNumberOutsideCurrentMonth()
    {
        var december = new DateTime(2026, 12, 1);
        var today = new DateTime(2026, 11, 28);
        Assert.Equal(new DateTime(2026, 12, 28), ScheduleDisplayDays.DateInMonth(new DateTime(2026, 11, 28), december, today));
        Assert.Equal(new DateTime(2026, 2, 28), ScheduleDisplayDays.DateInMonth(new DateTime(2026, 1, 31), new DateTime(2026, 2, 1), today));
    }

    [Fact]
    public void VisibleAnchor_KeepsMonthWhenSwitchingViews()
    {
        var july = new DateTime(2026, 7, 6);
        var week = new Domain.ValueObjects.WeekInfo(july);
        var monthStart = new DateTime(2026, 7, 1);

        Assert.Equal(july, ScheduleDisplayDays.VisibleAnchor(ScheduleViewMode.Month, july, monthStart, week));
        Assert.Equal(july, ScheduleDisplayDays.VisibleAnchor(ScheduleViewMode.Week, july, monthStart, week));
        Assert.Equal(new DateTime(2026, 7, 28), ScheduleDisplayDays.VisibleAnchor(ScheduleViewMode.Month, new DateTime(2026, 11, 28), monthStart, week));
        Assert.Equal(week.StartDate.Date, ScheduleDisplayDays.VisibleAnchor(ScheduleViewMode.Week, new DateTime(2026, 11, 28), monthStart, week));
    }

    [Fact]
    public void WeekView_IncludesSaturdayAndSundayWhenEnabled()
    {
        var week = new Domain.ValueObjects.WeekInfo(new DateTime(2026, 11, 23));
        var days = ScheduleDisplayDays.Get(ScheduleViewMode.Week, week.StartDate, week.StartDate, week, showWeekend: true);

        Assert.Equal(7, days.Count);
        Assert.Equal(DayOfWeek.Monday, days[0].DayOfWeek);
        Assert.Equal(DayOfWeek.Saturday, days[5].DayOfWeek);
        Assert.Equal(DayOfWeek.Sunday, days[6].DayOfWeek);
    }
}

public sealed class UiLayoutMigrationTests
{
    [Fact]
    public void OldSettings_TurnWeekendOn()
    {
        var state = new UiLayoutState { ShowWeekend = false, SettingsVersion = null };
        UiLayoutSettings.ApplyMigrations(state);
        Assert.True(state.ShowWeekend);
        Assert.Equal(UiLayoutSettings.CurrentVersion, state.SettingsVersion);
    }

    [Fact]
    public void Version2_KeepsExplicitWeekendOff()
    {
        var state = new UiLayoutState { ShowWeekend = false, SettingsVersion = 2 };
        UiLayoutSettings.ApplyMigrations(state);
        Assert.False(state.ShowWeekend);
    }
}

public sealed class SecretProtectorTests
{
    [Fact]
    public void ProtectAndUnprotect_RoundTripsOnWindows()
    {
        var protectedValue = SecretProtector.Protect("geheim-123");
        Assert.StartsWith("dpapi:", protectedValue);
        Assert.Equal("geheim-123", SecretProtector.Unprotect(protectedValue));
        Assert.Equal("plain", SecretProtector.Unprotect("plain"));
        Assert.Equal(string.Empty, SecretProtector.Unprotect("dpapi:not-valid-base64!!!"));
    }
}

public sealed class DialogOwnerTests
{
    [Fact]
    public void CanOwn_RejectsNull()
    {
        Assert.False(DialogOwner.CanOwn(null));
    }
}

public sealed class ServerStartupErrorTests
{
    [Fact]
    public void IsSqlPermissionError_DetectsMissingEmployeesTable()
    {
        Assert.True(ServerStartupError.IsSqlPermissionError(
            "Cannot find the object \"Employees\" because it does not exist or you do not have permissions."));
        Assert.False(ServerStartupError.IsSqlPermissionError("A network-related error occurred"));
    }

    [Fact]
    public void UsesWindowsAuthentication_DetectsIntegratedSecurity()
    {
        Assert.True(ServerStartupError.UsesWindowsAuthentication("Server=x;Integrated Security=True"));
        Assert.False(ServerStartupError.UsesWindowsAuthentication("Server=x;User ID=planuser;Password=secret"));
    }
}

public sealed class ExportSlotHeightTests
{
    [Fact]
    public void PadSlotHeights_KeepsEveryTaskRow_WhenNameCardNeedsMoreHeight()
    {
        var padded = ExportService.PadSlotHeightsToMinimum(new[] { 26.0, 26.0 }, 70);

        Assert.Equal(2, padded.Length);
        Assert.Equal(26, padded[0]);
        Assert.Equal(44, padded[1]);
    }

    [Fact]
    public void PadSlotHeights_LeavesTallerRowsUnchanged()
    {
        var source = new[] { 40.0, 50.0 };
        Assert.Same(source, ExportService.PadSlotHeightsToMinimum(source, 70));
    }

    [Fact]
    public void CountWrapLines_UsesEnoughRowsForLongGermanText()
    {
        var lines = ExportService.CountWrapLines("Glasersatz mit Katzentüre und Dichtungen ersetzen", 16);
        Assert.True(lines >= 3);
        Assert.True(ExportService.ExcelRowHeight(9, lines) > 40);
    }
}

public sealed class TaskAuditTextTests
{
    [Fact]
    public void FormatTooltip_FallsBackToDescription()
    {
        var task = new Wochenplanung.Domain.Entities.WorkTask { Description = "Montage" };
        Assert.Equal("Montage", TaskAuditText.FormatTooltip(task));
    }
}
