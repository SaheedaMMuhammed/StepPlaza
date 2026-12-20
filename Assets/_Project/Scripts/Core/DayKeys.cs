using System;
using System.Globalization;

namespace StepPlaza.Core
{
    // day keys are UTC "yyyy-MM-dd" strings
    public static class DayKeys
    {
        private const string Format = "yyyy-MM-dd";

        public static string FromUnixSeconds(long unixSeconds) =>
            DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime.ToString(Format, CultureInfo.InvariantCulture);

        public static bool TryParse(string dayKey, out DateTime day) =>
            DateTime.TryParseExact(dayKey, Format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out day);

        // null if either key can't be parsed
        public static int? DaysBetween(string earlier, string later) =>
            TryParse(earlier, out var a) && TryParse(later, out var b) ? (int)(b.Date - a.Date).TotalDays : null;

        // weeks run Monday to Sunday, the key is the Monday's day key. null for a bad key
        public static string WeekOf(string dayKey)
        {
            if (!TryParse(dayKey, out var day))
            {
                return null;
            }

            var sinceMonday = ((int)day.DayOfWeek + 6) % 7;
            return day.Date.AddDays(-sinceMonday).ToString(Format, CultureInfo.InvariantCulture);
        }
    }

    public static class StreakRules
    {
        // same day = no change, next day = +1, missed a day = back to 1
        public static int OnJoin(int currentStreak, string lastPlayedDay, string today)
        {
            return DayKeys.DaysBetween(lastPlayedDay, today) switch
            {
                0 => Math.Max(1, currentStreak),
                1 => currentStreak + 1,
                _ => 1
            };
        }
    }
}
