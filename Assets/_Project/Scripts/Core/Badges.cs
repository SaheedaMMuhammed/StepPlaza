using System;
using System.Collections.Generic;

namespace StepPlaza.Core
{
    // one-time achievements, saved as bit flags
    [Flags]
    public enum Badge
    {
        None = 0,
        FirstSteps = 1 << 0,
        CoinCollector = 1 << 1,
        Marathoner = 1 << 2,
        Regular = 1 << 3,
        TopWalker = 1 << 4,
        WeeklyChampion = 1 << 5
    }

    public static class BadgeRules
    {
        public const int FirstStepsThreshold = 100;
        public const int CoinCollectorThreshold = 10;
        public const int MarathonerThreshold = 1000;
        public const int RegularStreakThreshold = 3;

        public static readonly Badge[] All =
        {
            Badge.FirstSteps, Badge.CoinCollector, Badge.Marathoner, Badge.Regular, Badge.TopWalker, Badge.WeeklyChampion
        };

        public static Badge Qualified(PlayerProfile profile)
        {
            var earned = Badge.None;
            if (profile.TotalSteps >= FirstStepsThreshold)
            {
                earned |= Badge.FirstSteps;
            }

            if (profile.CoinsCollected >= CoinCollectorThreshold)
            {
                earned |= Badge.CoinCollector;
            }

            if (profile.TotalSteps >= MarathonerThreshold)
            {
                earned |= Badge.Marathoner;
            }

            if (profile.StreakDays >= RegularStreakThreshold)
            {
                earned |= Badge.Regular;
            }

            if (profile.TopWalkerDays > 0)
            {
                earned |= Badge.TopWalker;
            }

            if (profile.ChampionWeeks > 0)
            {
                earned |= Badge.WeeklyChampion;
            }

            return earned;
        }

        // qualifies for but doesn't have yet
        public static Badge NewlyEarned(PlayerProfile profile) => Qualified(profile) & ~profile.Badges;

        public static int Count(Badge badges)
        {
            var count = 0;
            foreach (var badge in All)
            {
                if ((badges & badge) != 0)
                {
                    count++;
                }
            }

            return count;
        }

        public static IEnumerable<Badge> Split(Badge badges)
        {
            foreach (var badge in All)
            {
                if ((badges & badge) != 0)
                {
                    yield return badge;
                }
            }
        }

        public static string DisplayName(Badge badge) => badge switch
        {
            Badge.FirstSteps => "First 100 Steps",
            Badge.CoinCollector => "Coin Collector",
            Badge.Marathoner => "Marathoner",
            Badge.Regular => "Regular (3-day streak)",
            Badge.TopWalker => "Top Walker",
            Badge.WeeklyChampion => "Weekly Champion",
            _ => badge.ToString()
        };
    }
}
