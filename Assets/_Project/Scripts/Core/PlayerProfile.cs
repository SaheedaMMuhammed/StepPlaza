using UnityEngine;

namespace StepPlaza.Core
{
    // Server side player record. It gets saved, so stats/colour/streak/badges come back on rejoin.
    public sealed class PlayerProfile
    {
        public PlayerProfile(string id, string displayName, int colorIndex)
        {
            Id = id;
            DisplayName = displayName;
            ColorIndex = colorIndex;
        }

        // lower case name
        public string Id { get; }
        public string DisplayName { get; internal set; }
        public int ColorIndex { get; internal set; }

        // from walking around in game
        public int WalkedSteps { get; internal set; }

        // from the step button
        public int SimulatedSteps { get; internal set; }

        public int TotalSteps => WalkedSteps + SimulatedSteps;
        // points this week, back to 0 every Monday (UTC)
        public int Score { get; internal set; }
        public int CoinsCollected { get; internal set; }

        // days in a row (UTC)
        public int StreakDays { get; internal set; }

        // yyyy-MM-dd
        public string LastPlayedDay { get; internal set; }

        public Badge Badges { get; internal set; }

        // steps on DayKey / in the week starting WeekKey, used for the daily and weekly awards
        public string DayKey { get; internal set; }
        public int DaySteps { get; internal set; }
        public string WeekKey { get; internal set; }
        public int WeekSteps { get; internal set; }

        // how many times they won the daily Top Walker / the weekly crown
        public int TopWalkerDays { get; internal set; }
        public int ChampionWeeks { get; internal set; }

        // wears the crown until the next weekly award
        public bool IsChampion { get; internal set; }

        public bool IsOnline { get; internal set; }

        // only valid while online
        public ulong ClientId { get; internal set; }

        public long LastSeenUnixSeconds { get; internal set; }

        // so they respawn where they left
        public Vector3? LastPosition { get; internal set; }
    }
}
