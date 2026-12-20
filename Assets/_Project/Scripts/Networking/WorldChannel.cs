using System;
using StepPlaza.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace StepPlaza.Networking
{
    public struct TeamChallengeState : INetworkSerializable, IEquatable<TeamChallengeState>
    {
        public FixedString32Bytes DayKey;
        public int Level;
        public int Goal;
        public int Progress;
        public int StepsToday;

        // demo time skip: is it on, and how many days ahead of the real date the server is
        public bool TimeSkipEnabled;
        public int DayOffset;

        public float Fraction => Goal <= 0 ? 0f : Mathf.Clamp01((float)Progress / Goal);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref DayKey);
            serializer.SerializeValue(ref Level);
            serializer.SerializeValue(ref Goal);
            serializer.SerializeValue(ref Progress);
            serializer.SerializeValue(ref StepsToday);
            serializer.SerializeValue(ref TimeSkipEnabled);
            serializer.SerializeValue(ref DayOffset);
        }

        public bool Equals(TeamChallengeState other) =>
            DayKey.Equals(other.DayKey) && Level == other.Level && Goal == other.Goal
            && Progress == other.Progress && StepsToday == other.StepsToday
            && TimeSkipEnabled == other.TimeSkipEnabled && DayOffset == other.DayOffset;

        public override bool Equals(object obj) => obj is TeamChallengeState other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(DayKey.GetHashCode(), Level, Progress, StepsToday);
    }

    // Server -> everyone. The team challenge is a NetworkVariable so late joiners get it,
    // coin pickups / badges / level ups / daily and weekly awards are one-off RPCs.
    public sealed class WorldChannel : NetworkBehaviour
    {
        private readonly NetworkVariable<TeamChallengeState> _challenge = new();

        public event Action<TeamChallengeState> ChallengeChanged;
        public event Action<Vector3, string, int> CoinCollected;
        public event Action<string, Badge> BadgeEarned;
        // level reached, bonus points each
        public event Action<int, int> TeamLevelUp;

        // name, steps that day
        public event Action<string, int> TopWalkerAwarded;

        // name, steps that week, bonus points
        public event Action<string, int, int> ChampionCrowned;

        // new (skipped to) day key
        public event Action<string> DaySkipped;

        // server side: someone pressed F9, WorldServer decides if that's allowed
        public event Action SkipDayRequested;

        public TeamChallengeState Challenge => _challenge.Value;

        public override void OnNetworkSpawn()
        {
            _challenge.OnValueChanged += HandleChallengeChanged;
            ChallengeChanged?.Invoke(_challenge.Value);
        }

        public override void OnNetworkDespawn() => _challenge.OnValueChanged -= HandleChallengeChanged;

        // client side, F9
        public void RequestSkipDay()
        {
            if (IsSpawned)
            {
                SkipDayRpc();
            }
        }

        public void ServerSetChallenge(DailyChallenge challenge, bool timeSkipEnabled, int dayOffset)
        {
            RequireServer();
            _challenge.Value = new TeamChallengeState
            {
                DayKey = challenge.DayKey,
                Level = challenge.Level,
                Goal = challenge.Goal,
                Progress = challenge.Progress,
                StepsToday = challenge.StepsToday,
                TimeSkipEnabled = timeSkipEnabled,
                DayOffset = dayOffset
            };
        }

        public void ServerAnnounceCoin(Vector3 position, string playerName, int points)
        {
            RequireServer();
            CoinCollectedRpc(position, playerName, points);
        }

        public void ServerAnnounceBadge(string playerName, Badge badge)
        {
            RequireServer();
            BadgeEarnedRpc(playerName, (int)badge);
        }

        public void ServerAnnounceTeamLevel(int level, int bonusPoints)
        {
            RequireServer();
            TeamLevelUpRpc(level, bonusPoints);
        }

        public void ServerAnnounceTopWalker(string playerName, int steps)
        {
            RequireServer();
            TopWalkerRpc(playerName, steps);
        }

        public void ServerAnnounceChampion(string playerName, int points, int bonusPoints)
        {
            RequireServer();
            ChampionRpc(playerName, points, bonusPoints);
        }

        public void ServerAnnounceDaySkipped(string dayKey)
        {
            RequireServer();
            DaySkippedRpc(dayKey);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SkipDayRpc() => SkipDayRequested?.Invoke();

        [Rpc(SendTo.Everyone)]
        private void DaySkippedRpc(FixedString32Bytes dayKey) => DaySkipped?.Invoke(dayKey.ToString());

        [Rpc(SendTo.Everyone)]
        private void CoinCollectedRpc(Vector3 position, FixedString64Bytes playerName, int points) =>
            CoinCollected?.Invoke(position, playerName.ToString(), points);

        [Rpc(SendTo.Everyone)]
        private void BadgeEarnedRpc(FixedString64Bytes playerName, int badge) =>
            BadgeEarned?.Invoke(playerName.ToString(), (Badge)badge);

        [Rpc(SendTo.Everyone)]
        private void TeamLevelUpRpc(int level, int bonusPoints) => TeamLevelUp?.Invoke(level, bonusPoints);

        [Rpc(SendTo.Everyone)]
        private void TopWalkerRpc(FixedString64Bytes playerName, int steps) =>
            TopWalkerAwarded?.Invoke(playerName.ToString(), steps);

        [Rpc(SendTo.Everyone)]
        private void ChampionRpc(FixedString64Bytes playerName, int points, int bonusPoints) =>
            ChampionCrowned?.Invoke(playerName.ToString(), points, bonusPoints);

        private void HandleChallengeChanged(TeamChallengeState previous, TeamChallengeState current) =>
            ChallengeChanged?.Invoke(current);

        private void RequireServer()
        {
            if (!IsServer)
            {
                throw new InvalidOperationException("Only the server can write to the world channel.");
            }
        }
    }
}
