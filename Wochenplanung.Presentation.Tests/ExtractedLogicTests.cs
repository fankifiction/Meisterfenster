using System.IO;
using Wochenplanung.Presentation.Localization;
using Wochenplanung.Presentation.Services;
using Wochenplanung.Presentation.ViewModels;
using Xunit;

namespace Wochenplanung.Presentation.Tests;

public sealed class TaskHistoryTests
{
    [Fact]
    public async Task UndoRedo_RestoresValuesAndIgnoresPushWhileApplying()
    {
        var history = new TaskHistory();
        var value = 1;
        history.Push(
            undoAsync: () => { value = 0; return Task.CompletedTask; },
            redoAsync: () => { value = 1; return Task.CompletedTask; });

        Assert.True(history.CanUndo);
        Assert.False(history.CanRedo);

        await history.UndoAsync();
        Assert.Equal(0, value);
        Assert.True(history.CanRedo);

        await history.RedoAsync();
        Assert.Equal(1, value);
        Assert.True(history.CanUndo);
    }

    [Fact]
    public async Task Push_DuringUndo_IsIgnored()
    {
        var history = new TaskHistory();
        var extraPushed = false;
        history.Push(
            undoAsync: () =>
            {
                history.Push(() => Task.CompletedTask, () => Task.CompletedTask);
                extraPushed = history.CanUndo;
                return Task.CompletedTask;
            },
            redoAsync: () => Task.CompletedTask);

        await history.UndoAsync();

        Assert.False(extraPushed);
        Assert.False(history.CanUndo);
        Assert.True(history.CanRedo);
    }
}

public sealed class ScheduleHighlightTests
{
    [Fact]
    public void CellColumnAndRowModes_MatchExpectedTargets()
    {
        var day = new DateTime(2026, 7, 8);
        Assert.True(ScheduleHighlight.IsCellHighlighted(ScheduleHighlightMode.Cell, 3, day, null, null, 3, day));
        Assert.False(ScheduleHighlight.IsCellHighlighted(ScheduleHighlightMode.Cell, 3, day, null, null, 4, day));
        Assert.True(ScheduleHighlight.IsColumnHeaderHighlighted(ScheduleHighlightMode.Column, day, day));
        Assert.True(ScheduleHighlight.IsEmployeeNameHighlighted(ScheduleHighlightMode.Row, 9, 9));
        Assert.False(ScheduleHighlight.IsEmployeeNameHighlighted(ScheduleHighlightMode.None, 9, 9));
    }
}

public sealed class ScheduleGridLayoutTests
{
    [Fact]
    public void ColumnIndexes_FollowGripEmployeeSplitterPattern()
    {
        Assert.Equal(3, ScheduleGridLayout.DayContentColumn(0));
        Assert.Equal(5, ScheduleGridLayout.DayContentColumn(1));
        Assert.Equal(16, ScheduleGridLayout.TrailingSplitterColumn(7));
        Assert.Equal(17, ScheduleGridLayout.TrailingFillerColumn(7));
        Assert.Equal(18, ScheduleGridLayout.TotalColumnCount(7));
        Assert.True(ScheduleGridLayout.IsSplitterColumn(2));
        Assert.False(ScheduleGridLayout.IsSplitterColumn(3));
        Assert.True(ScheduleGridLayout.IsDayContentColumn(3, 7));
        Assert.True(ScheduleGridLayout.IsDayContentColumn(15, 7));
        Assert.False(ScheduleGridLayout.IsDayContentColumn(1, 7));
        Assert.False(ScheduleGridLayout.IsDayContentColumn(16, 7));
        Assert.True(ScheduleGridLayout.IsFillerColumn(17, 7));
        Assert.Equal(ScheduleGridLayout.GripColumnWidth, ScheduleGridLayout.GetDefaultColumnWidth(0));
        Assert.Equal(ScheduleGridLayout.DefaultEmployeeColumnWidth, ScheduleGridLayout.GetDefaultColumnWidth(1));
        Assert.Equal(ScheduleGridLayout.DefaultDayColumnWidth, ScheduleGridLayout.GetDefaultColumnWidth(3));
        Assert.Equal(0, ScheduleGridLayout.GetDefaultColumnWidth(17, 7));
    }

    [Fact]
    public void EnsureColumnWidths_ResetsWhenSwitchingWeekToMonth()
    {
        var widths = new List<double> { 28, 180, 8, 400, 8, 400, 8, 400, 8, 400, 8, 400, 8, 0 };
        ScheduleGridLayout.EnsureColumnWidths(widths, 5, 30);

        Assert.Equal(ScheduleGridLayout.TotalColumnCount(30), widths.Count);
        Assert.Equal(ScheduleGridLayout.DefaultDayColumnWidth, widths[ScheduleGridLayout.DayContentColumn(0)]);
        Assert.Equal(ScheduleGridLayout.DefaultDayColumnWidth, widths[ScheduleGridLayout.DayContentColumn(5)]);
        Assert.Equal(ScheduleGridLayout.DefaultDayColumnWidth, widths[ScheduleGridLayout.DayContentColumn(29)]);
        Assert.True(ScheduleGridLayout.ComputeContentWidth(widths, 30) > 30 * ScheduleColumnLayout.MonthDayColumnMinWidth);
    }

    [Fact]
    public void FitDayColumns_MakesAllMonthDaysEqualAndFillWidth()
    {
        var widths = new List<double>();
        var total = ScheduleGridLayout.FitDayColumnsToAvailableWidth(widths, 31, 1550);

        Assert.Equal(ScheduleGridLayout.TotalColumnCount(31), widths.Count);
        var day0 = widths[ScheduleGridLayout.DayContentColumn(0)];
        var day30 = widths[ScheduleGridLayout.DayContentColumn(30)];
        Assert.Equal(day0, day30);
        Assert.True(day0 >= ScheduleColumnLayout.MonthDayColumnMinWidth);
        Assert.InRange(total, 1540, 1560);
    }
}

public sealed class SoftWrapTextTests
{
    [Fact]
    public void InsertHints_BreaksLongWordsAndSeparators()
    {
        var wrapped = SoftWrapText.InsertHints("einhängen+Werbetafel");
        Assert.Contains('\u200B', wrapped);
        Assert.Contains("Werbetafel", wrapped);
        Assert.Contains("+", wrapped);
    }
}

public sealed class UiCatalogTests
{
    [Fact]
    public void Tr_UsesCurrentUiCulture()
    {
        var original = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("en-US");
            Assert.Equal("Cancel", UiText.Tr("Abbrechen", "Cancel", "Annuler", "Annulla"));

            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("de-CH");
            Assert.Equal("Abbrechen", UiText.Tr("Abbrechen", "Cancel", "Annuler", "Annulla"));
            Assert.Equal("Gelb", UiText.TaskColorName(Wochenplanung.Domain.Entities.TaskColor.Yellow));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentUICulture = original;
        }
    }
}

public sealed class UiLayoutSettingsTests
{
    [Fact]
    public void ClampTemplatePanelWidth_KeepsValueInsideBounds()
    {
        Assert.Equal(UiLayoutSettings.MinTemplatePanelWidth, UiLayoutSettings.ClampTemplatePanelWidth(10));
        Assert.Equal(UiLayoutSettings.MaxTemplatePanelWidth, UiLayoutSettings.ClampTemplatePanelWidth(5000));
        Assert.Equal(240, UiLayoutSettings.ClampTemplatePanelWidth(240));
    }
}

public sealed class DatabaseSettingsStoreTests
{
    [Fact]
    public void ToOptions_LocalMode_UsesSqliteFile()
    {
        var options = DatabaseSettingsStore.ToOptions(new DatabaseSettings { Provider = "Sqlite" });
        Assert.Equal(Wochenplanung.Infrastructure.Data.DatabaseProvider.Sqlite, options.Provider);
        Assert.False(options.IsServer);
        Assert.Contains("schedule.db", options.ConnectionString);
    }

    [Fact]
    public void ToOptions_ServerMode_UsesSqlServer()
    {
        var options = DatabaseSettingsStore.ToOptions(new DatabaseSettings
        {
            Provider = "SqlServer",
            Server = @"BUERO\SQLEXPRESS",
            Database = "Wochenplanung",
            UseWindowsAuthentication = true
        });
        Assert.True(options.IsServer);
        Assert.Contains(@"tcp:BUERO\SQLEXPRESS", options.ConnectionString, StringComparison.OrdinalIgnoreCase);
        Assert.True(
            options.ConnectionString.Contains("Integrated Security=True", StringComparison.OrdinalIgnoreCase)
            || options.ConnectionString.Contains("Trusted_Connection=True", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Connect Retry Count=0", options.ConnectionString, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(@"BUERO\SQLEXPRESS", options.DisplayName);
    }

    [Fact]
    public void ToOptions_SqlLogin_IncludesUser()
    {
        var options = DatabaseSettingsStore.ToOptions(new DatabaseSettings
        {
            Provider = "SqlServer",
            Server = "BUEROSERVER",
            Database = "Wochenplanung",
            UseWindowsAuthentication = false,
            User = "planuser",
            Password = "secret"
        });
        Assert.True(options.IsServer);
        Assert.Contains("User ID=planuser", options.ConnectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Integrated Security=True", options.ConnectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Trusted_Connection=True", options.ConnectionString, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("tcp:BUEROSERVER", options.ConnectionString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ToOptions_ServerWithoutName_FallsBackToSqlite()
    {
        var options = DatabaseSettingsStore.ToOptions(new DatabaseSettings
        {
            Provider = "SqlServer",
            Server = "  "
        });
        Assert.False(options.IsServer);
        Assert.Equal(Wochenplanung.Infrastructure.Data.DatabaseProvider.Sqlite, options.Provider);
    }

    [Fact]
    public void ToOptions_DoesNotDoubleTcpPrefix()
    {
        var options = DatabaseSettingsStore.ToOptions(new DatabaseSettings
        {
            Provider = "SqlServer",
            Server = @"tcp:BUERO\SQLEXPRESS",
            UseWindowsAuthentication = true
        });
        Assert.Contains(@"tcp:BUERO\SQLEXPRESS", options.ConnectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"tcp:tcp:", options.ConnectionString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ApplyStoredPassword_MarksUnreadableDpapiPayload()
    {
        var settings = new DatabaseSettings { Password = "dpapi:%%%" };
        DatabaseSettingsStore.ApplyStoredPassword(settings);
        Assert.True(settings.PasswordCouldNotBeRead);
        Assert.Equal(string.Empty, settings.Password);
    }
}

public sealed class AppLaunchLocationTests
{
    [Fact]
    public void IsNetworkPath_DetectsUnc()
    {
        Assert.True(AppLaunchLocation.IsNetworkPath(@"\\buero\share\Wochenplanung.Presentation.exe"));
        Assert.True(AppLaunchLocation.IsNetworkPath("//buero/share/Wochenplanung.Presentation.exe"));
        Assert.False(AppLaunchLocation.IsNetworkPath(@"C:\Programme\Meisterfenster\Wochenplanung.Presentation.exe"));
        Assert.False(AppLaunchLocation.IsNetworkPath(""));
    }

    [Fact]
    public void IsLocalAppCopy_MatchesAppDataFolder()
    {
        var localExe = Path.Combine(AppLaunchLocation.LocalAppFolder, "Wochenplanung.Presentation.exe");
        Assert.True(AppLaunchLocation.IsLocalAppCopy(localExe));
        Assert.False(AppLaunchLocation.IsLocalAppCopy(@"\\buero\share\Wochenplanung.Presentation.exe"));
    }

    [Fact]
    public void CopyBundle_CopiesNewerFilesOnly()
    {
        var sourceDir = Path.Combine(Path.GetTempPath(), "mf-src-" + Guid.NewGuid().ToString("N"));
        var destDir = Path.Combine(Path.GetTempPath(), "mf-dst-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sourceDir);
        try
        {
            var sourceExe = Path.Combine(sourceDir, "Wochenplanung.Presentation.exe");
            File.WriteAllText(sourceExe, "exe-v1");
            File.WriteAllText(Path.Combine(sourceDir, "VERSION.txt"), "1");

            var copied = AppLaunchLocation.CopyBundle(sourceExe, destDir);
            Assert.True(File.Exists(copied));
            Assert.Equal("exe-v1", File.ReadAllText(copied));

            var destTime = File.GetLastWriteTimeUtc(copied);
            AppLaunchLocation.CopyBundle(sourceExe, destDir);
            Assert.Equal(destTime, File.GetLastWriteTimeUtc(copied));

            File.WriteAllText(sourceExe, "exe-v2");
            AppLaunchLocation.CopyBundle(sourceExe, destDir);
            Assert.Equal("exe-v2", File.ReadAllText(copied));
        }
        finally
        {
            try { Directory.Delete(sourceDir, true); } catch { }
            try { Directory.Delete(destDir, true); } catch { }
        }
    }
}

public sealed class TimeTextTests
{
    [Theory]
    [InlineData("10:00", 10, 0)]
    [InlineData("9:30", 9, 30)]
    [InlineData("09.30", 9, 30)]
    [InlineData("1000", 10, 0)]
    [InlineData("930", 9, 30)]
    [InlineData("9", 9, 0)]
    [InlineData("10", 10, 0)]
    [InlineData("  0830  ", 8, 30)]
    public void TryParse_AcceptsCommonWorkshopInputs(string input, int hour, int minute)
    {
        Assert.True(TimeText.TryParse(input, out var time));
        Assert.Equal(new TimeSpan(hour, minute, 0), time);
    }

    [Fact]
    public void TryParse_Empty_MeansNoTime()
    {
        Assert.True(TimeText.TryParse("  ", out var time));
        Assert.Null(time);
    }

    [Theory]
    [InlineData("25:00")]
    [InlineData("1099")]
    [InlineData("abc")]
    public void TryParse_RejectsInvalidValues(string input)
    {
        Assert.False(TimeText.TryParse(input, out _));
    }
}

public sealed class PlanShareAndQrTests
{
    [Fact]
    public void BuildHtml_IncludesAutoRefresh()
    {
        var week = new Wochenplanung.Domain.ValueObjects.WeekInfo(new DateTime(2026, 7, 6));
        var html = PlanShareHost.BuildHtml(week, Array.Empty<Wochenplanung.Domain.Entities.Employee>(), Array.Empty<Wochenplanung.Domain.Entities.WorkTask>());
        Assert.Contains("15000", html);
        Assert.Contains("Woche ▶", html);
        Assert.Contains(">Tag<", html);
        Assert.Contains(">Woche<", html);
        Assert.Contains(">Monat<", html);
        Assert.Contains("v=day", html);
        Assert.Contains("v=month", html);
        Assert.Contains("Alle Personen", html);
        Assert.Contains("2 Wochen", html);
        Assert.Contains("4 Wochen", html);
        Assert.Contains("Von", html);
        Assert.Contains("Bis", html);
        Assert.Contains("Filtern", html);
        Assert.Contains("name=\"from\"", html);
        Assert.Contains("name=\"to\"", html);
    }

    [Fact]
    public void BuildHtml_RendersEmployeeFilterAndMultipleWeeks()
    {
        var week = new Wochenplanung.Domain.ValueObjects.WeekInfo(new DateTime(2026, 7, 6));
        var employees = new[]
        {
            new Wochenplanung.Domain.Entities.Employee { Id = 3, FirstName = "Anna", LastName = "Meier", IsActive = true },
            new Wochenplanung.Domain.Entities.Employee { Id = 8, FirstName = "Ben", LastName = "Keller", IsActive = true }
        };
        var html = PlanShareHost.BuildHtml(week, 2, employees, Array.Empty<Wochenplanung.Domain.Entities.WorkTask>(), new[] { 3 });
        Assert.Contains("data-id=\"3\"", html);
        Assert.Contains("data-emp=\"3\"", html);
        Assert.Contains("Anna Meier", html);
        Assert.Contains("KW 28", html);
        Assert.Contains("KW 29", html);
        Assert.Contains("n=2", html);
        Assert.Contains("p=3", html);
    }

    [Fact]
    public void PlanShareQuery_ParsesWeekPeopleAndCount()
    {
        var query = PlanShareQuery.Parse("GET /?d=2026-07-13&n=4&p=3,8 HTTP/1.1\r\nHost: x\r\n\r\n");
        Assert.Equal(new DateTime(2026, 7, 13), query.Date);
        Assert.Equal(4, query.WeekCount);
        Assert.Equal(PlanShareView.Week, query.View);
        Assert.Equal(new[] { 3, 8 }, query.PeopleIds);
    }

    [Fact]
    public void PlanShareQuery_DefaultsWhenEmpty()
    {
        var query = PlanShareQuery.Parse("GET / HTTP/1.1\r\n\r\n");
        Assert.Null(query.Date);
        Assert.Null(query.From);
        Assert.Null(query.To);
        Assert.Equal(1, query.WeekCount);
        Assert.Equal(PlanShareView.Week, query.View);
        Assert.Empty(query.PeopleIds);
        Assert.False(query.HasDateRange);
    }

    [Fact]
    public void PlanShareQuery_ParsesAndNormalizesDateRange()
    {
        var query = PlanShareQuery.Parse("GET /?from=2026-07-10&to=2026-07-08 HTTP/1.1\r\n\r\n");
        Assert.Equal(new DateTime(2026, 7, 8), query.From);
        Assert.Equal(new DateTime(2026, 7, 10), query.To);
        var longRange = PlanShareQuery.NormalizeRange(new DateTime(2026, 7, 1), new DateTime(2026, 12, 1));
        Assert.Equal(new DateTime(2026, 7, 1), longRange.From);
        Assert.Equal(new DateTime(2026, 7, 1).AddDays(PlanShareQuery.MaxRangeDays), longRange.To);
    }

    [Fact]
    public void PlanShareQuery_ParsesViewDayAndMonth()
    {
        Assert.Equal(PlanShareView.Day, PlanShareQuery.Parse("GET /?v=tag&d=2026-07-08 HTTP/1.1\r\n\r\n").View);
        Assert.Equal(PlanShareView.Month, PlanShareQuery.Parse("GET /?v=month HTTP/1.1\r\n\r\n").View);
    }

    [Fact]
    public void BuildHtml_DateRangeShowsOnlySelectedDays()
    {
        var week = new Wochenplanung.Domain.ValueObjects.WeekInfo(new DateTime(2026, 7, 6));
        var html = PlanShareHost.BuildHtml(
            week, 2,
            Array.Empty<Wochenplanung.Domain.Entities.Employee>(),
            Array.Empty<Wochenplanung.Domain.Entities.WorkTask>(),
            Array.Empty<int>(),
            new DateTime(2026, 7, 8),
            new DateTime(2026, 7, 10));
        Assert.Contains("08.07.2026", html);
        Assert.Contains("10.07.2026", html);
        Assert.Contains("value=\"2026-07-08\"", html);
        Assert.Contains("value=\"2026-07-10\"", html);
        Assert.DoesNotContain(">Mo 06.07.<", html);
    }

    [Fact]
    public void BuildHtml_DayViewShowsSingleDay()
    {
        var week = new Wochenplanung.Domain.ValueObjects.WeekInfo(new DateTime(2026, 7, 8));
        var html = PlanShareHost.BuildHtml(
            week, 1,
            Array.Empty<Wochenplanung.Domain.Entities.Employee>(),
            Array.Empty<Wochenplanung.Domain.Entities.WorkTask>(),
            Array.Empty<int>(),
            view: PlanShareView.Day,
            anchorDate: new DateTime(2026, 7, 8));
        Assert.Contains("Tagesplan", html);
        Assert.Contains("Tag ▶", html);
        Assert.DoesNotContain("2 Wochen", html);
        Assert.DoesNotContain(">Do 09.07.<", html);
    }

    [Fact]
    public void BuildHtml_MonthViewShowsMonthNameAndWeeks()
    {
        var week = new Wochenplanung.Domain.ValueObjects.WeekInfo(new DateTime(2026, 7, 1));
        var html = PlanShareHost.BuildHtml(
            week, 1,
            Array.Empty<Wochenplanung.Domain.Entities.Employee>(),
            Array.Empty<Wochenplanung.Domain.Entities.WorkTask>(),
            Array.Empty<int>(),
            view: PlanShareView.Month,
            anchorDate: new DateTime(2026, 7, 1));
        Assert.Contains("Monatsplan", html);
        Assert.Contains("Juli 2026", html);
        Assert.Contains("Monat ▶", html);
        Assert.Contains("KW 27", html);
        Assert.Contains("KW 31", html);
        Assert.Contains("nur ansehen", html);
        Assert.Contains("keine Änderungen möglich", html);
    }

    [Fact]
    public void BuildHtml_WeekIncludesWeekendAndPersonCards()
    {
        var week = new Wochenplanung.Domain.ValueObjects.WeekInfo(new DateTime(2026, 7, 6));
        var employees = new[]
        {
            new Wochenplanung.Domain.Entities.Employee { Id = 1, FirstName = "Anna", LastName = "Meier", IsActive = true, EmployeeNumber = "12" }
        };
        var html = PlanShareHost.BuildHtml(week, employees, Array.Empty<Wochenplanung.Domain.Entities.WorkTask>());
        Assert.Contains("Sa 11.07.", html);
        Assert.Contains("So 12.07.", html);
        Assert.Contains("class=\"person\"", html);
        Assert.Contains("data-emp=\"1\"", html);
        Assert.DoesNotContain("<table", html);
    }

    [Fact]
    public void BuildHtml_KeepsTasksOnCorrectEmployeeAndDay()
    {
        var week = new Wochenplanung.Domain.ValueObjects.WeekInfo(new DateTime(2026, 7, 6));
        var simon = new Wochenplanung.Domain.Entities.Employee
        {
            Id = 11, FirstName = "Simon", LastName = "Wyss", EmployeeNumber = "1", IsActive = true
        };
        var jan = new Wochenplanung.Domain.Entities.Employee
        {
            Id = 22, FirstName = "Jan", LastName = "Ledermann", EmployeeNumber = "2", IsActive = true
        };
        var tasks = new[]
        {
            new Wochenplanung.Domain.Entities.WorkTask
            {
                Id = 1, EmployeeId = 11, Description = "Putzen",
                StartDate = new DateTime(2026, 7, 9), Color = Wochenplanung.Domain.Entities.TaskColor.Orange
            },
            new Wochenplanung.Domain.Entities.WorkTask
            {
                Id = 2, EmployeeId = 11, Description = "Rep. HST Herrengasse 11, Balsthal",
                StartDate = new DateTime(2026, 7, 9), Color = Wochenplanung.Domain.Entities.TaskColor.Red
            },
            new Wochenplanung.Domain.Entities.WorkTask
            {
                Id = 3, EmployeeId = 22, Description = "Montage Pirracchio Kestenholz",
                StartDate = new DateTime(2026, 7, 7), EndDate = new DateTime(2026, 7, 11),
                Color = Wochenplanung.Domain.Entities.TaskColor.Green
            },
            new Wochenplanung.Domain.Entities.WorkTask
            {
                Id = 4, EmployeeId = 22, Description = "1000 LKW Kran für Glaseinsatz",
                StartDate = new DateTime(2026, 7, 8), Color = Wochenplanung.Domain.Entities.TaskColor.Red
            }
        };

        var html = PlanShareHost.BuildHtml(week, new[] { simon, jan }, tasks);
        var simonCard = ArticleFor(html, 11);
        var janCard = ArticleFor(html, 22);

        Assert.Contains("Putzen", simonCard);
        Assert.Contains("Rep. HST Herrengasse 11, Balsthal", simonCard);
        Assert.Contains("data-day=\"2026-07-09\"", simonCard);
        Assert.DoesNotContain("Montage Pirracchio", simonCard);
        Assert.DoesNotContain("1000 LKW", simonCard);

        Assert.Contains("Montage Pirracchio Kestenholz", janCard);
        Assert.Contains(System.Net.WebUtility.HtmlEncode("1000 LKW Kran für Glaseinsatz"), janCard);
        Assert.Contains("data-day=\"2026-07-07\"", janCard);
        Assert.Contains("data-day=\"2026-07-08\"", janCard);
        Assert.DoesNotContain("Putzen", janCard);
        Assert.DoesNotContain("Rep. HST", janCard);

        Assert.Contains(">1 Woche<", html);
        Assert.Contains("n=1\">1 Woche</a>", html);
        Assert.DoesNotContain("KW 28–", html);
    }

    private static string ArticleFor(string html, int employeeId)
    {
        var marker = $"data-emp=\"{employeeId}\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Karte {employeeId} fehlt.");
        var articleStart = html.LastIndexOf("<article", start, StringComparison.Ordinal);
        var articleEnd = html.IndexOf("</article>", start, StringComparison.Ordinal);
        Assert.True(articleStart >= 0 && articleEnd > articleStart);
        return html[articleStart..(articleEnd + "</article>".Length)];
    }

    [Fact]
    public void PlanShareQuery_RejectsNonGet()
    {
        Assert.False(PlanShareQuery.IsGetRequest("POST / HTTP/1.1\r\n\r\n"));
        Assert.True(PlanShareQuery.IsGetRequest("GET / HTTP/1.1\r\n\r\n"));
    }

    [Fact]
    public void QrPng_FromText_ReturnsPngBytes()
    {
        var png = QrPng.FromText("http://10.0.0.5:5088/");
        Assert.True(png.Length > 32);
        Assert.Equal(0x89, png[0]);
        Assert.Equal((byte)'P', png[1]);
        Assert.Equal((byte)'N', png[2]);
        Assert.Equal((byte)'G', png[3]);
    }
}

public sealed class LanIpTests
{
    [Theory]
    [InlineData("192.168.1.20", true)]
    [InlineData("10.10.0.5", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("169.254.12.4", false)]
    [InlineData("10.0.2.15", false)]
    [InlineData("192.168.56.1", false)]
    public void IsUsableIPv4_FiltersLoopbackApipaAndVirtualBoxNat(string ip, bool expected)
    {
        Assert.Equal(expected, LanIp.IsUsableIPv4(ip));
    }

    [Fact]
    public void PreferOfficeFirst_PutsDhcpOfficeLanFirst()
    {
        var ordered = LanIp.PreferOfficeFirst(new[]
        {
            ("192.168.241.13", false),
            ("192.168.0.11", true),
            ("10.8.0.2", true)
        });
        Assert.Equal("192.168.0.11", ordered[0]);
    }

    [Fact]
    public void IsVirtualAdapter_SkipsVirtualBoxAndDocker()
    {
        Assert.True(LanIp.IsVirtualAdapter("Ethernet", "VirtualBox Host-Only Ethernet Adapter"));
        Assert.True(LanIp.IsVirtualAdapter("vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter"));
        Assert.False(LanIp.IsVirtualAdapter("Ethernet", "Intel(R) Ethernet Connection"));
        Assert.False(LanIp.IsVirtualAdapter("Ethernet", "Realtek PCIe GbE Family Controller"));
    }
}

public sealed class TaskTemplateSortTests
{
    [Fact]
    public void SortTemplates_PutsNewestNonFavoritesFirstAfterFavorites()
    {
        var older = new TaskTemplate { Description = "Alt", CreatedAt = new DateTime(2026, 1, 1) };
        var newer = new TaskTemplate { Description = "Neu", CreatedAt = new DateTime(2026, 11, 1) };
        var favorite = new TaskTemplate { Description = "Fav", IsFavorite = true, CreatedAt = new DateTime(2025, 1, 1) };
        var pending = new TaskTemplate { Description = "Pendent", IsPending = true, CreatedAt = new DateTime(2026, 12, 1) };

        var sorted = TaskTemplateStorage.SortTemplates(new[] { older, pending, newer, favorite });
        Assert.Equal(new[] { "Fav", "Neu", "Alt", "Pendent" }, sorted.Select(t => t.Description).ToArray());
    }
}
