using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Wochenplanung.Domain.Entities;
using Wochenplanung.Domain.ValueObjects;

namespace Wochenplanung.Presentation.Services;

public sealed class PlanShareHost : IDisposable
{
    public const int DefaultPort = 5088;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Func<PlanShareQuery, Task<string>>? _html;

    public bool IsRunning => _listener != null;
    public string? PublicUrl { get; private set; }
    public IReadOnlyList<string> ExtraUrls { get; private set; } = Array.Empty<string>();

    public void Start(Func<PlanShareQuery, Task<string>> htmlFactory, int port = DefaultPort)
    {
        Stop();
        _html = htmlFactory;
        var ips = LanIp.ListUsableIPv4();
        var ip = ips.FirstOrDefault() ?? "127.0.0.1";
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        PublicUrl = $"http://{ip}:{port}/";
        ExtraUrls = ips.Skip(1).Select(a => $"http://{a}:{port}/").ToList();
        _cts = new CancellationTokenSource();
        _ = ListenAsync(_cts.Token);
    }

    public void Stop()
    {
        try
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            _listener?.Stop();
            _listener = null;
        }
        catch
        {
            // ignore
        }

        PublicUrl = null;
        ExtraUrls = Array.Empty<string>();
        _html = null;
    }

    public void Dispose() => Stop();

    public static string BuildHtml(
        WeekInfo week,
        IReadOnlyList<Employee> employees,
        IReadOnlyList<WorkTask> tasks) =>
        BuildHtml(week, weekCount: 1, employees, tasks, Array.Empty<int>());

    public static string BuildHtml(
        WeekInfo startWeek,
        int weekCount,
        IReadOnlyList<Employee> employees,
        IReadOnlyList<WorkTask> tasks,
        IReadOnlyList<int> selectedPeople,
        DateTime? rangeFrom = null,
        DateTime? rangeTo = null,
        PlanShareView view = PlanShareView.Week,
        DateTime? anchorDate = null)
    {
        weekCount = Math.Clamp(weekCount, 1, 4);
        var hasRange = rangeFrom.HasValue && rangeTo.HasValue;
        DateTime? from = null;
        DateTime? to = null;
        if (hasRange)
            (from, to) = PlanShareQuery.NormalizeRange(rangeFrom!.Value, rangeTo!.Value);

        var active = employees.Where(e => e.IsActive).ToList();
        var selected = selectedPeople.Count == 0
            ? null
            : selectedPeople.ToHashSet();
        var de = CultureInfo.GetCultureInfo("de-CH");
        var lastWeek = startWeek;
        for (var i = 1; i < weekCount; i++)
            lastWeek = lastWeek.GetNextWeek();
        var anchor = (anchorDate ?? startWeek.StartDate).Date;
        var monthStart = new DateTime(anchor.Year, anchor.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var formFrom = from ?? view switch
        {
            PlanShareView.Day => anchor,
            PlanShareView.Month => monthStart,
            _ => startWeek.StartDate
        };
        var formTo = to ?? view switch
        {
            PlanShareView.Day => anchor,
            PlanShareView.Month => monthEnd,
            _ => lastWeek.StartDate.AddDays(6)
        };
        var today = DateTime.Today;
        var peopleQs = selected is { Count: > 0 } ? string.Join(",", selected.OrderBy(x => x)) : "";

        string PeopleSuffix() => peopleQs.Length == 0 ? "" : $"&p={peopleQs}";
        string Href(PlanShareView v, DateTime day, int n = 1)
        {
            var s = $"?v={PlanShareQuery.ViewKey(v)}&d={day:yyyy-MM-dd}";
            if (v == PlanShareView.Week)
                s += $"&n={n}";
            return s + PeopleSuffix();
        }
        string HrefRange(DateTime a, DateTime b) => $"?from={a:yyyy-MM-dd}&to={b:yyyy-MM-dd}{PeopleSuffix()}";

        var sb = new StringBuilder();
        sb.Append("""
            <!DOCTYPE html><html lang="de"><head><meta charset="utf-8"/>
            <meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover"/>
            <meta name="robots" content="noindex,nofollow"/>
            <meta name="theme-color" content="#4E646E"/>
            <meta name="apple-mobile-web-app-capable" content="yes"/>
            <title>Meisterfenster Plan</title>
            <style>
            :root{--frame:#4E646E;--glass:#F4FAFC;--canvas:#D5E3EA;--brick:#C45C32;--ink:#1A2428;--muted:#5A6B72;--today:#F6D2C4;--line:#B7C9D1}
            *{box-sizing:border-box}
            html{color-scheme:light;-webkit-text-size-adjust:100%}
            body{margin:0;font-family:Segoe UI,system-ui,sans-serif;background:var(--frame);color:var(--ink);padding:env(safe-area-inset-top) env(safe-area-inset-right) env(safe-area-inset-bottom) env(safe-area-inset-left)}
            .wrap{max-width:720px;margin:0 auto;background:var(--canvas);min-height:100vh;padding:0 12px 28px}
            .sill{height:8px;background:var(--brick);margin:0 -12px 0}
            .brand{display:flex;align-items:baseline;justify-content:space-between;gap:8px;padding:12px 0 4px}
            .brand strong{color:var(--brick);font-size:13px;letter-spacing:.04em}
            .ro{font-size:12px;background:var(--frame);color:#fff;border-radius:999px;padding:4px 10px;white-space:nowrap}
            h1{font-size:1.35rem;line-height:1.25;margin:4px 0 6px}
            h2{font-size:1rem;margin:20px 0 10px;color:var(--frame)}
            .muted{color:var(--muted);font-size:13px;margin:0 0 10px}
            .bar{position:sticky;top:0;z-index:3;background:var(--canvas);padding:8px 0 10px;margin:0 -12px;padding-left:12px;padding-right:12px;border-bottom:1px solid var(--line)}
            .nav,.views,.weeks,.people{display:flex;flex-wrap:wrap;gap:8px;margin:0 0 8px}
            .people{flex-wrap:nowrap;overflow-x:auto;-webkit-overflow-scrolling:touch;padding-bottom:4px}
            a.btn,button.chip,button.go{display:inline-flex;align-items:center;justify-content:center;min-height:44px;padding:8px 14px;border-radius:22px;border:1px solid var(--line);background:var(--glass);color:var(--ink);text-decoration:none;font-size:15px}
            a.btn.on,button.chip.on{background:var(--brick);color:#fff;border-color:var(--brick)}
            button.chip,button.go{-webkit-appearance:none;appearance:none;cursor:pointer;font:inherit;flex:0 0 auto}
            button.go{background:var(--frame);color:#fff;border-color:var(--frame)}
            details.dates{background:var(--glass);border:1px solid var(--line);border-radius:14px;padding:8px 12px;margin:0 0 8px}
            details.dates summary{cursor:pointer;font-size:15px;min-height:36px;display:flex;align-items:center}
            .dates-row{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin-top:8px}
            .dates-row label{font-size:14px;color:var(--muted);display:flex;align-items:center;gap:6px}
            .dates-row input[type=date]{font-size:16px;padding:8px 10px;border-radius:10px;border:1px solid var(--line);background:#fff;min-height:44px}
            .person{background:var(--glass);border-radius:16px;padding:12px;margin:0 0 12px;border:1px solid var(--line)}
            .person[hidden]{display:none}
            .person-h{display:flex;align-items:baseline;gap:8px;margin:0 0 8px;padding:8px 0;border-bottom:1px solid var(--line);background:var(--glass)}
            .person-h .nr{color:var(--brick);font-weight:700;font-size:15px}
            .day{padding:8px 0;border-bottom:1px dashed var(--line)}
            .day:last-child{border-bottom:0;padding-bottom:0}
            .day-h{font-size:13px;font-weight:700;color:var(--frame);margin:0 0 6px}
            .day.today{background:var(--today);margin:0 -8px;padding:8px;border-radius:12px;border-bottom:0}
            .day.we .day-h{opacity:.7}
            .task{margin:0 0 6px;padding:8px 10px 8px 12px;border-radius:10px;border-left:5px solid rgba(0,0,0,.2);font-size:16px;font-weight:600;line-height:1.3}
            .task:last-child{margin-bottom:0}
            .task .meta{font-weight:500;font-size:13px;color:rgba(26,36,40,.75);margin-top:3px}
            .frei{color:var(--muted);font-size:14px}
            </style>
            </head><body><div class="wrap"><div class="sill"></div>
            """);
        sb.Append("<div class=\"brand\"><strong>Meisterfenster</strong><span class=\"ro\">nur ansehen</span></div>");
        sb.Append("<div class=\"bar\">");
        sb.Append("<div class=\"views\">");
        sb.Append($"<a class=\"btn{(!hasRange && view == PlanShareView.Day ? " on" : "")}\" href=\"{Href(PlanShareView.Day, anchor)}\">Tag</a>");
        sb.Append($"<a class=\"btn{(!hasRange && view == PlanShareView.Week ? " on" : "")}\" href=\"{Href(PlanShareView.Week, startWeek.StartDate, weekCount)}\">Woche</a>");
        sb.Append($"<a class=\"btn{(!hasRange && view == PlanShareView.Month ? " on" : "")}\" href=\"{Href(PlanShareView.Month, monthStart)}\">Monat</a>");
        sb.Append("</div>");
        sb.Append("<div class=\"nav\">");
        if (hasRange)
        {
            sb.Append($"<a class=\"btn\" href=\"{HrefRange(formFrom.AddDays(-7), formTo.AddDays(-7))}\">◀ 7 Tage</a>");
            sb.Append($"<a class=\"btn\" href=\"{HrefRange(today, today)}\">Heute</a>");
            sb.Append($"<a class=\"btn\" href=\"{HrefRange(formFrom.AddDays(7), formTo.AddDays(7))}\">7 Tage ▶</a>");
        }
        else if (view == PlanShareView.Day)
        {
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Day, anchor.AddDays(-1))}\">◀ Tag</a>");
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Day, today)}\">Heute</a>");
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Day, anchor.AddDays(1))}\">Tag ▶</a>");
        }
        else if (view == PlanShareView.Month)
        {
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Month, monthStart.AddMonths(-1))}\">◀ Monat</a>");
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Month, today)}\">Heute</a>");
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Month, monthStart.AddMonths(1))}\">Monat ▶</a>");
        }
        else
        {
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Week, startWeek.GetPreviousWeek().StartDate, weekCount)}\">◀ Woche</a>");
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Week, today, weekCount)}\">Heute</a>");
            sb.Append($"<a class=\"btn\" href=\"{Href(PlanShareView.Week, startWeek.GetNextWeek().StartDate, weekCount)}\">Woche ▶</a>");
        }
        sb.Append("</div>");
        sb.Append("<details class=\"dates\"><summary>Zeitraum wählen</summary>");
        sb.Append("<form class=\"dates-row\" method=\"get\" action=\"/\">");
        sb.Append($"<label>Von <input type=\"date\" name=\"from\" value=\"{formFrom:yyyy-MM-dd}\"/></label>");
        sb.Append($"<label>Bis <input type=\"date\" name=\"to\" value=\"{formTo:yyyy-MM-dd}\"/></label>");
        if (peopleQs.Length > 0)
            sb.Append($"<input type=\"hidden\" name=\"p\" id=\"p-field\" value=\"{peopleQs}\"/>");
        else
            sb.Append("<input type=\"hidden\" name=\"p\" id=\"p-field\" value=\"\"/>");
        sb.Append("<button class=\"go\" type=\"submit\">Filtern</button>");
        sb.Append("</form></details>");
        if (!hasRange && view == PlanShareView.Week)
        {
            sb.Append("<div class=\"weeks\">");
            foreach (var n in new[] { 1, 2, 4 })
            {
                var on = n == weekCount ? " on" : "";
                var label = n == 1 ? "1 Woche" : $"{n} Wochen";
                sb.Append($"<a class=\"btn{on}\" href=\"{Href(PlanShareView.Week, startWeek.StartDate, n)}\">{label}</a>");
            }
            sb.Append("</div>");
        }
        sb.Append("<div class=\"people\" id=\"people\">");
        sb.Append($"<button type=\"button\" class=\"chip{(selected == null ? " on" : "")}\" id=\"chip-all\">Alle Personen</button>");
        foreach (var employee in active)
        {
            var on = selected != null && selected.Contains(employee.Id) ? " on" : "";
            sb.Append($"<button type=\"button\" class=\"chip{on}\" data-id=\"{employee.Id}\">{WebUtility.HtmlEncode(employee.DisplayName)}</button>");
        }
        sb.Append("</div></div>");

        if (hasRange)
        {
            AppendRangeHeading(sb, formFrom, formTo, de);
            AppendRangeTables(sb, formFrom, formTo, active, tasks, selected, de);
        }
        else if (view == PlanShareView.Day)
        {
            sb.Append($"<h1>Tagesplan {anchor.ToString("dddd, dd.MM.yyyy", de)}</h1>");
            sb.Append($"<p class=\"muted\">aktualisiert {DateTime.Now:HH:mm} · alle 15 s neu · keine Änderungen möglich</p>");
            AppendWeekTable(sb, new[] { anchor }, active, tasks, selected, de);
        }
        else if (view == PlanShareView.Month)
        {
            sb.Append($"<h1>Monatsplan {monthStart.ToString("MMMM yyyy", de)}</h1>");
            sb.Append($"<p class=\"muted\">{monthStart:dd.MM.yyyy} – {monthEnd:dd.MM.yyyy} · aktualisiert {DateTime.Now:HH:mm} · alle 15 s neu · keine Änderungen möglich</p>");
            var week = new WeekInfo(monthStart);
            while (week.StartDate <= monthEnd)
            {
                var days = week.GetDays().Where(d => d.Month == monthStart.Month && d.Year == monthStart.Year).ToList();
                if (days.Count > 0)
                {
                    sb.Append($"<h2>KW {week.WeekNumber} · {days[0]:dd.MM.}{(days.Count > 1 ? "–" + days[^1].ToString("dd.MM.") : "")}</h2>");
                    AppendWeekTable(sb, days, active, tasks, selected, de, skipEmptyDays: true);
                }
                week = week.GetNextWeek();
            }
        }
        else
        {
            sb.Append($"<h1>Wochenplan KW {startWeek.WeekNumber}");
            if (weekCount > 1)
                sb.Append($"–{lastWeek.WeekNumber}");
            sb.Append($" / {startWeek.Year}</h1>");
            sb.Append($"<p class=\"muted\">{startWeek.StartDate:dd.MM.yyyy} – {lastWeek.StartDate.AddDays(6):dd.MM.yyyy} · aktualisiert {DateTime.Now:HH:mm} · alle 15 s neu · keine Änderungen möglich</p>");

            var week = startWeek;
            for (var w = 0; w < weekCount; w++)
            {
                if (weekCount > 1)
                    sb.Append($"<h2>KW {week.WeekNumber} · {week.StartDate:dd.MM.}–{week.StartDate.AddDays(6):dd.MM.}</h2>");
                AppendWeekTable(sb, week.GetDays(), active, tasks, selected, de);
                week = week.GetNextWeek();
            }
        }

        sb.Append("""
            </div>
            <script>
            (function(){
              const chips=[...document.querySelectorAll('.chip[data-id]')];
              const all=document.getElementById('chip-all');
              function selectedIds(){return chips.filter(c=>c.classList.contains('on')).map(c=>String(c.dataset.id));}
              function apply(){
                const ids=selectedIds();
                const showAll=ids.length===0||ids.length===chips.length;
                document.querySelectorAll('[data-emp]').forEach(card=>{
                  card.hidden=!showAll && !ids.includes(String(card.dataset.emp));
                });
                all.classList.toggle('on', showAll);
                const u=new URL(location.href);
                const pField=document.getElementById('p-field');
                if(showAll){ u.searchParams.delete('p'); if(pField) pField.value=''; }
                else { u.searchParams.set('p', ids.join(',')); if(pField) pField.value=ids.join(','); }
                history.replaceState(null,'', u.pathname+u.search);
              }
              chips.forEach(c=>c.addEventListener('click',()=>{
                chips.forEach(x=>x.classList.toggle('on', x===c));
                apply();
              }));
              all.addEventListener('click',()=>{
                chips.forEach(c=>c.classList.remove('on'));
                apply();
              });
              apply();
              setInterval(function(){ if(!document.hidden) location.reload(); }, 15000);
            })();
            </script>
            </body></html>
            """);
        return sb.ToString();
    }

    private static void AppendRangeHeading(StringBuilder sb, DateTime formFrom, DateTime formTo, CultureInfo de)
    {
        if (formFrom == formTo)
            sb.Append($"<h1>Plan {formFrom.ToString("dddd, dd.MM.yyyy", de)}</h1>");
        else
            sb.Append($"<h1>Plan {formFrom:dd.MM.yyyy} – {formTo:dd.MM.yyyy}</h1>");
        sb.Append($"<p class=\"muted\">aktualisiert {DateTime.Now:HH:mm} · alle 15 s neu · keine Änderungen möglich</p>");
    }

    private static void AppendRangeTables(
        StringBuilder sb,
        DateTime formFrom,
        DateTime formTo,
        IReadOnlyList<Employee> employees,
        IReadOnlyList<WorkTask> tasks,
        HashSet<int>? selected,
        CultureInfo de)
    {
        foreach (var group in EnumerateDays(formFrom, formTo).GroupBy(d => new WeekInfo(d).StartDate).OrderBy(g => g.Key))
        {
            var week = new WeekInfo(group.Key);
            var days = group.ToList();
            if (days.Count > 1 || formFrom != formTo)
                sb.Append($"<h2>KW {week.WeekNumber} · {days[0]:dd.MM.}{(days.Count > 1 ? "–" + days[^1].ToString("dd.MM.") : "")}</h2>");
            AppendWeekTable(sb, days, employees, tasks, selected, de, skipEmptyDays: days.Count > 5);
        }
    }

    private static IEnumerable<DateTime> EnumerateDays(DateTime from, DateTime to)
    {
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
            yield return day;
    }

    private static void AppendWeekTable(
        StringBuilder sb,
        IReadOnlyList<DateTime> days,
        IReadOnlyList<Employee> employees,
        IReadOnlyList<WorkTask> tasks,
        HashSet<int>? selected,
        CultureInfo de,
        bool skipEmptyDays = false)
    {
        foreach (var employee in employees)
        {
            var hidden = selected != null && !selected.Contains(employee.Id) ? " hidden" : "";
            var nr = string.IsNullOrWhiteSpace(employee.EmployeeNumber) ? "" : employee.EmployeeNumber.Trim();
            var name = string.IsNullOrWhiteSpace(nr)
                ? employee.DisplayName
                : $"{employee.FirstName} {employee.LastName}".Trim();
            sb.Append($"<article class=\"person\" data-emp=\"{employee.Id}\"{hidden}>");
            sb.Append("<header class=\"person-h\">");
            if (nr.Length > 0)
                sb.Append($"<span class=\"nr\">{WebUtility.HtmlEncode(nr)}</span>");
            sb.Append($"<strong>{WebUtility.HtmlEncode(name)}</strong></header>");
            var wroteDay = false;
            foreach (var day in days)
            {
                var dayTasks = ScheduleTableLayout.GetTasksForDay(employee, day, tasks)
                    .OrderBy(t => t.StartTime ?? TimeSpan.Zero)
                    .ThenBy(t => t.Id)
                    .ToList();
                if (skipEmptyDays && dayTasks.Count == 0)
                    continue;
                wroteDay = true;
                var isToday = day.Date == DateTime.Today;
                var isWe = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                var cls = "day" + (isToday ? " today" : "") + (isWe ? " we" : "");
                sb.Append($"<div class=\"{cls}\" data-day=\"{day:yyyy-MM-dd}\"><div class=\"day-h\">{day.ToString("ddd dd.MM.", de)}</div>");
                if (dayTasks.Count == 0)
                {
                    sb.Append("<div class=\"frei\">frei</div>");
                }
                else
                {
                    foreach (var task in dayTasks)
                    {
                        var time = task.StartTime.HasValue
                            ? task.StartTime.Value.ToString(@"hh\:mm") + (task.EndTime.HasValue ? "–" + task.EndTime.Value.ToString(@"hh\:mm") : "")
                            : "";
                        if (task.IsMultiDay)
                            time = string.IsNullOrEmpty(time) ? "mehrere Tage" : time + " · mehrere Tage";
                        sb.Append($"<div class=\"task\" style=\"background:{ColorHex(task.Color)}\">");
                        sb.Append(WebUtility.HtmlEncode(task.Description));
                        if (!string.IsNullOrWhiteSpace(time))
                            sb.Append($"<div class=\"meta\">{time}</div>");
                        if (!string.IsNullOrWhiteSpace(task.Location))
                            sb.Append($"<div class=\"meta\">{WebUtility.HtmlEncode(task.Location)}</div>");
                        sb.Append("</div>");
                    }
                }
                sb.Append("</div>");
            }
            if (!wroteDay)
                sb.Append("<div class=\"frei\">frei</div>");
            sb.Append("</article>");
        }
    }

    private static string ColorHex(TaskColor color) => color switch
    {
        TaskColor.Green => "#9bdcA0",
        TaskColor.Blue => "#9bc3eb",
        TaskColor.Beige => "#ebe4c8",
        TaskColor.Yellow => "#faeb82",
        TaskColor.Red => "#f0a09b",
        _ => "#ffc48c"
    };

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && _listener != null)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch (Exception)
            {
                break;
            }

            _ = Task.Run(() => WriteResponseAsync(client), cancellationToken);
        }
    }

    private async Task WriteResponseAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                using var stream = client.GetStream();
                stream.ReadTimeout = 4000;
                stream.WriteTimeout = 4000;
                var raw = ReadRequest(stream);
                if (!PlanShareQuery.IsGetRequest(raw))
                {
                    WriteBytes(stream, "HTTP/1.1 405 Method Not Allowed\r\nAllow: GET\r\nConnection: close\r\n\r\n", Array.Empty<byte>());
                    return;
                }

                var target = PlanShareQuery.ExtractTarget(raw);
                if (target.StartsWith("/favicon", StringComparison.OrdinalIgnoreCase))
                {
                    WriteBytes(stream, "HTTP/1.1 204 No Content\r\nConnection: close\r\n\r\n", Array.Empty<byte>());
                    return;
                }

                var query = PlanShareQuery.Parse(raw);
                var html = _html != null
                    ? await _html(query)
                    : "<p>Kein Plan.</p>";
                var body = Encoding.UTF8.GetBytes(html);
                var header =
                    "HTTP/1.1 200 OK\r\n" +
                    "Content-Type: text/html; charset=utf-8\r\n" +
                    $"Content-Length: {body.Length}\r\n" +
                    "Cache-Control: no-store\r\n" +
                    "Connection: close\r\n\r\n";
                WriteBytes(stream, header, body);
            }
            catch
            {
                // ignore broken clients
            }
        }
    }

    private static string ReadRequest(NetworkStream stream)
    {
        using var buffer = new System.IO.MemoryStream();
        var tmp = new byte[512];
        while (buffer.Length < 8192)
        {
            int n;
            try
            {
                n = stream.Read(tmp, 0, tmp.Length);
            }
            catch
            {
                break;
            }

            if (n <= 0)
                break;
            buffer.Write(tmp, 0, n);
            var text = Encoding.ASCII.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            if (text.Contains("\r\n\r\n") || text.Contains("\n\n"))
                break;
        }

        return Encoding.ASCII.GetString(buffer.ToArray());
    }

    private static void WriteBytes(NetworkStream stream, string header, byte[] body)
    {
        var head = Encoding.ASCII.GetBytes(header);
        stream.Write(head, 0, head.Length);
        if (body.Length > 0)
            stream.Write(body, 0, body.Length);
    }
}
