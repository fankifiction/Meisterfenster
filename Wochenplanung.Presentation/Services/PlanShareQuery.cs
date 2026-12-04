using System.Globalization;

namespace Wochenplanung.Presentation.Services;

public enum PlanShareView
{
    Day,
    Week,
    Month
}

public sealed class PlanShareQuery
{
    public const int MaxRangeDays = 62;

    public DateTime? Date { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public int WeekCount { get; init; } = 1;
    public PlanShareView View { get; init; } = PlanShareView.Week;
    public IReadOnlyList<int> PeopleIds { get; init; } = Array.Empty<int>();
    public bool HasDateRange => From.HasValue && To.HasValue;

    public static PlanShareQuery Parse(string rawRequest)
    {
        var pathAndQuery = ExtractTarget(rawRequest);
        if (!Uri.TryCreate("http://local" + pathAndQuery, UriKind.Absolute, out var uri))
            return new PlanShareQuery();

        var map = ParseQuery(uri.Query);
        DateTime? date = null;
        if (map.TryGetValue("d", out var ds)
            && DateTime.TryParseExact(ds, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            date = parsed.Date;
        }

        var weeks = 1;
        if (map.TryGetValue("n", out var ns) && int.TryParse(ns, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
            weeks = Math.Clamp(n, 1, 4);

        var people = new List<int>();
        if (map.TryGetValue("p", out var ps))
        {
            foreach (var part in ps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                    people.Add(id);
            }
        }

        var from = ParseDay(map, "from");
        var to = ParseDay(map, "to");
        if (from.HasValue || to.HasValue)
            (from, to) = NormalizeRange(from ?? to ?? date ?? DateTime.Today, to ?? from ?? date ?? DateTime.Today);

        return new PlanShareQuery
        {
            Date = date,
            From = from,
            To = to,
            WeekCount = weeks,
            View = ParseView(map),
            PeopleIds = people
        };
    }

    public static (DateTime From, DateTime To) NormalizeRange(DateTime from, DateTime to)
    {
        from = from.Date;
        to = to.Date;
        if (to < from)
            (from, to) = (to, from);
        if ((to - from).TotalDays > MaxRangeDays)
            to = from.AddDays(MaxRangeDays);
        return (from, to);
    }

    public static string ViewKey(PlanShareView view) => view switch
    {
        PlanShareView.Day => "day",
        PlanShareView.Month => "month",
        _ => "week"
    };

    private static PlanShareView ParseView(Dictionary<string, string> map)
    {
        if (!map.TryGetValue("v", out var text) || string.IsNullOrWhiteSpace(text))
            return PlanShareView.Week;
        return text.Trim().ToLowerInvariant() switch
        {
            "day" or "tag" => PlanShareView.Day,
            "month" or "monat" => PlanShareView.Month,
            _ => PlanShareView.Week
        };
    }

    private static DateTime? ParseDay(Dictionary<string, string> map, string key)
    {
        if (!map.TryGetValue(key, out var text))
            return null;
        if (DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed.Date;
        return null;
    }

    public static bool IsGetRequest(string rawRequest)
    {
        if (string.IsNullOrWhiteSpace(rawRequest))
            return false;
        var firstLine = rawRequest.Split('\n')[0].Trim();
        var parts = firstLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 1 && parts[0].Equals("GET", StringComparison.OrdinalIgnoreCase);
    }

    public static string ExtractTarget(string rawRequest)
    {
        if (!IsGetRequest(rawRequest))
            return "/";
        var firstLine = rawRequest.Split('\n')[0].Trim();
        var parts = firstLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? parts[1] : "/";
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var text = query.StartsWith('?') ? query[1..] : query;
        if (string.IsNullOrEmpty(text))
            return map;
        foreach (var pair in text.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(kv[0]);
            var val = kv.Length > 1 ? Uri.UnescapeDataString(kv[1].Replace('+', ' ')) : "";
            map[key] = val;
        }

        return map;
    }
}
