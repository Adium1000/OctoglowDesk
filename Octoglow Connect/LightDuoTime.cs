using System.Globalization;
namespace OctoglowSender;

internal static class LightDuoTime
{
    internal static IEnumerable<KeyValuePair<string, string>> Form() => new Dictionary<string, string>
    {
        ["epoch"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
        ["offset"] = ((int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes).ToString(CultureInfo.InvariantCulture),
        ["tz"] = Posix(TimeZoneInfo.Local, DateTime.Today),
    };
    internal static string Posix(TimeZoneInfo zone, DateTime today)
    {
        static string Offset(TimeSpan value) { var v = -value; return (v < TimeSpan.Zero ? "-" : "") + Math.Abs((int)v.TotalHours) + (v.Minutes == 0 ? "" : $":{Math.Abs(v.Minutes):00}"); }
        static string Rule(TimeZoneInfo.TransitionTime t) => $"M{t.Month}.{t.Week}.{(int)t.DayOfWeek}/{t.TimeOfDay.Hour}" + (t.TimeOfDay.Minute == 0 ? "" : $":{t.TimeOfDay.Minute:00}");
        var rule = zone.GetAdjustmentRules().FirstOrDefault(r => r.DateStart <= today && r.DateEnd >= today && r.DaylightDelta != TimeSpan.Zero);
        if (rule is not null && !rule.DaylightTransitionStart.IsFixedDateRule && !rule.DaylightTransitionEnd.IsFixedDateRule)
            return "STD" + Offset(zone.BaseUtcOffset + rule.BaseUtcOffsetDelta) + "DST" + Offset(zone.BaseUtcOffset + rule.BaseUtcOffsetDelta + rule.DaylightDelta) + "," + Rule(rule.DaylightTransitionStart) + "," + Rule(rule.DaylightTransitionEnd);
        return "STD" + Offset(zone.GetUtcOffset(today));
    }
}
