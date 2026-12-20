using System.Collections.Generic;
using System.Linq;

namespace StepPlaza.Core
{
    public readonly struct LeaderboardEntry
    {
        public LeaderboardEntry(
            string playerId, string displayName, int colorIndex, int walkedSteps, int simulatedSteps, int score, bool isOnline,
            int weekSteps = 0, bool isChampion = false)
        {
            PlayerId = playerId;
            DisplayName = displayName;
            ColorIndex = colorIndex;
            WalkedSteps = walkedSteps;
            SimulatedSteps = simulatedSteps;
            Score = score;
            IsOnline = isOnline;
            WeekSteps = weekSteps;
            IsChampion = isChampion;
        }

        public string PlayerId { get; }
        public string DisplayName { get; }
        public int ColorIndex { get; }
        public int WalkedSteps { get; }
        public int SimulatedSteps { get; }
        public int TotalSteps => WalkedSteps + SimulatedSteps;
        public int Score { get; }
        public bool IsOnline { get; }
        public int WeekSteps { get; }
        public bool IsChampion { get; }
    }

    // This week's points decide the weekly crown, so they come first.
    // Then this week's steps, lifetime steps and name.
    public static class LeaderboardRanker
    {
        public static IReadOnlyList<LeaderboardEntry> Rank(IEnumerable<LeaderboardEntry> entries) =>
            entries
                .OrderByDescending(e => e.Score)
                .ThenByDescending(e => e.WeekSteps)
                .ThenByDescending(e => e.TotalSteps)
                .ThenBy(e => e.DisplayName, System.StringComparer.OrdinalIgnoreCase)
                .ToList();

        public static int TeamTotalSteps(IEnumerable<LeaderboardEntry> entries) => entries.Sum(e => e.TotalSteps);

        public static int TeamWeekSteps(IEnumerable<LeaderboardEntry> entries) => entries.Sum(e => e.WeekSteps);
    }
}
