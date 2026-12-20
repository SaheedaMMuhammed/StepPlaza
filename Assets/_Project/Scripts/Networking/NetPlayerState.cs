using System;
using StepPlaza.Core;
using Unity.Collections;
using Unity.Netcode;

namespace StepPlaza.Networking
{
    // smaller version of PlayerProfile that gets synced to every client
    public struct NetPlayerState : INetworkSerializable, IEquatable<NetPlayerState>
    {
        public FixedString64Bytes PlayerId;
        public FixedString64Bytes DisplayName;
        public int ColorIndex;
        public int WalkedSteps;
        public int SimulatedSteps;
        public int Score;
        public int CoinsCollected;
        public int StreakDays;
        public int Badges;
        public bool IsOnline;
        public long LastSeenUnixSeconds;
        public int DaySteps;
        public int WeekSteps;
        public bool IsChampion;

        public int TotalSteps => WalkedSteps + SimulatedSteps;
        public string Id => PlayerId.ToString();
        public string Name => DisplayName.ToString();
        public Badge BadgeFlags => (Badge)Badges;

        public static NetPlayerState FromProfile(PlayerProfile profile) => new()
        {
            PlayerId = profile.Id,
            DisplayName = profile.DisplayName,
            ColorIndex = profile.ColorIndex,
            WalkedSteps = profile.WalkedSteps,
            SimulatedSteps = profile.SimulatedSteps,
            Score = profile.Score,
            CoinsCollected = profile.CoinsCollected,
            StreakDays = profile.StreakDays,
            Badges = (int)profile.Badges,
            IsOnline = profile.IsOnline,
            LastSeenUnixSeconds = profile.LastSeenUnixSeconds,
            DaySteps = profile.DaySteps,
            WeekSteps = profile.WeekSteps,
            IsChampion = profile.IsChampion
        };

        public LeaderboardEntry ToLeaderboardEntry() =>
            new(Id, Name, ColorIndex, WalkedSteps, SimulatedSteps, Score, IsOnline, WeekSteps, IsChampion);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref PlayerId);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref ColorIndex);
            serializer.SerializeValue(ref WalkedSteps);
            serializer.SerializeValue(ref SimulatedSteps);
            serializer.SerializeValue(ref Score);
            serializer.SerializeValue(ref CoinsCollected);
            serializer.SerializeValue(ref StreakDays);
            serializer.SerializeValue(ref Badges);
            serializer.SerializeValue(ref IsOnline);
            serializer.SerializeValue(ref LastSeenUnixSeconds);
            serializer.SerializeValue(ref DaySteps);
            serializer.SerializeValue(ref WeekSteps);
            serializer.SerializeValue(ref IsChampion);
        }

        public bool Equals(NetPlayerState other) =>
            PlayerId.Equals(other.PlayerId)
            && DisplayName.Equals(other.DisplayName)
            && ColorIndex == other.ColorIndex
            && WalkedSteps == other.WalkedSteps
            && SimulatedSteps == other.SimulatedSteps
            && Score == other.Score
            && CoinsCollected == other.CoinsCollected
            && StreakDays == other.StreakDays
            && Badges == other.Badges
            && IsOnline == other.IsOnline
            && LastSeenUnixSeconds == other.LastSeenUnixSeconds
            && DaySteps == other.DaySteps
            && WeekSteps == other.WeekSteps
            && IsChampion == other.IsChampion;

        public override bool Equals(object obj) => obj is NetPlayerState other && Equals(other);

        public override int GetHashCode() => PlayerId.GetHashCode();
    }
}
