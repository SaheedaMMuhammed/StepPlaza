using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace StepPlaza.Core
{
    public enum JoinRejection
    {
        None,
        InvalidName,
        NameAlreadyOnline,
        ServerFull
    }

    // what happened at midnight: yesterday's Top Walker and, on Mondays, last week's champion.
    // The totals are copied here because the counters are already reset by the time anyone reads this.
    public readonly struct RolloverResult
    {
        public RolloverResult(PlayerProfile topWalker, int topWalkerSteps, PlayerProfile champion, int championPoints)
        {
            TopWalker = topWalker;
            TopWalkerSteps = topWalkerSteps;
            Champion = champion;
            ChampionPoints = championPoints;
        }

        public PlayerProfile TopWalker { get; }
        public int TopWalkerSteps { get; }
        public PlayerProfile Champion { get; }
        public int ChampionPoints { get; }
    }

    public readonly struct JoinResult
    {
        private JoinResult(JoinRejection rejection, PlayerProfile profile, bool isReturning)
        {
            Rejection = rejection;
            Profile = profile;
            IsReturning = isReturning;
        }

        public bool Accepted => Rejection == JoinRejection.None;
        public JoinRejection Rejection { get; }
        public PlayerProfile Profile { get; }
        public bool IsReturning { get; }

        internal static JoinResult Reject(JoinRejection reason) => new(reason, null, false);
        internal static JoinResult Accept(PlayerProfile profile, bool isReturning) => new(JoinRejection.None, profile, isReturning);
    }

    // Everyone who has ever joined, online or not. No netcode in here,
    // PlayerRegistry mirrors it to the clients.
    public sealed class PlayerRoster
    {
        private readonly Dictionary<string, PlayerProfile> _profilesById = new();
        private readonly Dictionary<ulong, string> _onlineIdByClient = new();
        private readonly int _colorCount;
        private readonly int _maxOnlinePlayers;
        private readonly Func<string> _today;
        private readonly int _pointsPerStep;

        // today is the current UTC day key, tests pass a fixed one
        public PlayerRoster(int colorCount, int maxOnlinePlayers, Func<string> today = null, int pointsPerStep = 1)
        {
            if (colorCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(colorCount));
            }

            _colorCount = colorCount;
            _maxOnlinePlayers = Math.Max(1, maxOnlinePlayers);
            _today = today ?? (() => DayKeys.FromUnixSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
            _pointsPerStep = Math.Max(0, pointsPerStep);
        }

        public event Action<PlayerProfile> ProfileChanged;

        public event Action<PlayerProfile, Badge> BadgeEarned;

        public IEnumerable<PlayerProfile> Profiles => _profilesById.Values;
        public int OnlineCount => _onlineIdByClient.Count;

        public JoinRejection Validate(string rawName)
        {
            if (!PlayerNameRules.TryNormalize(rawName, out var displayName))
            {
                return JoinRejection.InvalidName;
            }

            var id = PlayerNameRules.ToPlayerId(displayName);
            if (_profilesById.TryGetValue(id, out var existing) && existing.IsOnline)
            {
                return JoinRejection.NameAlreadyOnline;
            }

            return OnlineCount >= _maxOnlinePlayers ? JoinRejection.ServerFull : JoinRejection.None;
        }

        public JoinResult Join(string rawName, ulong clientId, long nowUnixSeconds)
        {
            var rejection = Validate(rawName);
            if (rejection != JoinRejection.None)
            {
                return JoinResult.Reject(rejection);
            }

            PlayerNameRules.TryNormalize(rawName, out var displayName);
            var id = PlayerNameRules.ToPlayerId(displayName);
            var isReturning = _profilesById.TryGetValue(id, out var profile);

            if (!isReturning)
            {
                profile = new PlayerProfile(id, displayName, PickFreeColor(preferred: null));
                _profilesById.Add(id, profile);
            }
            else
            {
                profile.DisplayName = displayName;
                profile.ColorIndex = PickFreeColor(preferred: profile.ColorIndex);
            }

            var today = DayKeys.FromUnixSeconds(nowUnixSeconds);
            profile.StreakDays = StreakRules.OnJoin(profile.StreakDays, profile.LastPlayedDay, today);
            profile.LastPlayedDay = today;
            profile.IsOnline = true;
            profile.ClientId = clientId;
            profile.LastSeenUnixSeconds = nowUnixSeconds;
            _onlineIdByClient[clientId] = id;

            ProfileChanged?.Invoke(profile);
            AwardBadges(profile);
            return JoinResult.Accept(profile, isReturning);
        }

        // keep the stats for when they come back
        public bool TryLeave(ulong clientId, long nowUnixSeconds, out PlayerProfile profile)
        {
            if (!TryGetByClient(clientId, out profile))
            {
                return false;
            }

            _onlineIdByClient.Remove(clientId);
            profile.IsOnline = false;
            profile.LastSeenUnixSeconds = nowUnixSeconds;
            ProfileChanged?.Invoke(profile);
            return true;
        }

        public bool TryGet(string playerId, out PlayerProfile profile) =>
            _profilesById.TryGetValue(playerId, out profile);

        public bool TryGetByClient(ulong clientId, out PlayerProfile profile)
        {
            profile = null;
            return _onlineIdByClient.TryGetValue(clientId, out var id) && _profilesById.TryGetValue(id, out profile);
        }

        public void AddWalkedSteps(string playerId, int steps) =>
            Modify(playerId, steps, p =>
            {
                p.WalkedSteps += steps;
                CountPeriodSteps(p, steps);
            });

        public void AddSimulatedSteps(string playerId, int steps) =>
            Modify(playerId, steps, p =>
            {
                p.SimulatedSteps += steps;
                CountPeriodSteps(p, steps);
            });

        public void AddScore(string playerId, int points) =>
            Modify(playerId, points, p => p.Score += points);

        public void AddCoin(string playerId, int points) =>
            Modify(playerId, 1, p =>
            {
                p.CoinsCollected++;
                p.Score += Math.Max(0, points);
            });

        // team level-up reward, everyone online gets the points
        public void AddScoreToOnline(int points)
        {
            foreach (var id in _onlineIdByClient.Values.ToList())
            {
                AddScore(id, points);
            }
        }

        // Most steps on that day wins. Returns null if nobody walked.
        public PlayerProfile AwardTopWalker(string day)
        {
            var winner = Leader(p => p.DayKey == day ? p.DaySteps : 0);
            if (winner == null)
            {
                return null;
            }

            winner.TopWalkerDays++;
            ProfileChanged?.Invoke(winner);
            AwardBadges(winner);
            return winner;
        }

        // Everything that happens when the day changes, in the right order:
        // awards for the day / week that just ended, then reset the counters (steps, and on
        // Monday the weekly points), then the champion's bonus so it counts for the new week.
        public RolloverResult RollOver(string lastDay, string today, int championBonus)
        {
            if (lastDay == today || DayKeys.DaysBetween(lastDay, today) < 0)
            {
                return default;
            }

            var topWalker = AwardTopWalker(lastDay);
            var topWalkerSteps = topWalker?.DaySteps ?? 0;

            PlayerProfile champion = null;
            var championPoints = 0;
            var lastWeek = DayKeys.WeekOf(lastDay);
            if (lastWeek != null && lastWeek != DayKeys.WeekOf(today))
            {
                champion = AwardWeeklyChampion(lastWeek);
                championPoints = champion?.Score ?? 0;
            }

            StartPeriod(today);

            if (champion != null)
            {
                AddScore(champion.Id, championBonus);
            }

            return new RolloverResult(topWalker, topWalkerSteps, champion, championPoints);
        }

        // Most points in that week gets the crown (until the next one).
        // The old champion loses the crown even if nobody scored this week.
        public PlayerProfile AwardWeeklyChampion(string week)
        {
            var winner = Leader(p => p.WeekKey == week ? p.Score : 0);

            foreach (var old in _profilesById.Values.Where(p => p.IsChampion && p != winner).ToList())
            {
                old.IsChampion = false;
                ProfileChanged?.Invoke(old);
            }

            if (winner == null)
            {
                return null;
            }

            winner.IsChampion = true;
            winner.ChampionWeeks++;
            ProfileChanged?.Invoke(winner);
            AwardBadges(winner);
            return winner;
        }

        // new day: zero the daily counters of anyone still on an old day,
        // and on a new week their weekly steps and points too
        public void StartPeriod(string today)
        {
            foreach (var profile in _profilesById.Values)
            {
                if (RollPeriods(profile, today))
                {
                    ProfileChanged?.Invoke(profile);
                }
            }
        }

        // only used for respawning, not synced (clients get positions from the NetworkTransform)
        public void RecordPosition(string playerId, Vector3 position)
        {
            if (_profilesById.TryGetValue(playerId, out var profile))
            {
                profile.LastPosition = position;
            }
        }

        // call before anyone joins, everyone loads as offline
        public void Restore(IEnumerable<SavedPlayer> saved)
        {
            _profilesById.Clear();
            _onlineIdByClient.Clear();

            foreach (var data in saved ?? Enumerable.Empty<SavedPlayer>())
            {
                if (string.IsNullOrEmpty(data?.id) || _profilesById.ContainsKey(data.id))
                {
                    continue;
                }

                _profilesById.Add(data.id, new PlayerProfile(data.id, data.displayName ?? data.id, Mathf.Abs(data.colorIndex) % _colorCount)
                {
                    WalkedSteps = Math.Max(0, data.walkedSteps),
                    SimulatedSteps = Math.Max(0, data.simulatedSteps),
                    Score = Math.Max(0, data.score),
                    CoinsCollected = Math.Max(0, data.coinsCollected),
                    StreakDays = Math.Max(0, data.streakDays),
                    LastPlayedDay = data.lastPlayedDay,
                    Badges = (Badge)data.badges,
                    DayKey = data.dayKey,
                    DaySteps = Math.Max(0, data.daySteps),
                    WeekKey = data.weekKey,
                    WeekSteps = Math.Max(0, data.weekSteps),
                    TopWalkerDays = Math.Max(0, data.topWalkerDays),
                    ChampionWeeks = Math.Max(0, data.championWeeks),
                    IsChampion = data.isChampion,
                    LastSeenUnixSeconds = data.lastSeenUnixSeconds,
                    LastPosition = data.hasPosition ? new Vector3(data.x, data.y, data.z) : null
                });
            }
        }

        public List<SavedPlayer> Capture() =>
            _profilesById.Values.Select(p => new SavedPlayer
            {
                id = p.Id,
                displayName = p.DisplayName,
                colorIndex = p.ColorIndex,
                walkedSteps = p.WalkedSteps,
                simulatedSteps = p.SimulatedSteps,
                score = p.Score,
                coinsCollected = p.CoinsCollected,
                streakDays = p.StreakDays,
                lastPlayedDay = p.LastPlayedDay,
                badges = (int)p.Badges,
                dayKey = p.DayKey,
                daySteps = p.DaySteps,
                weekKey = p.WeekKey,
                weekSteps = p.WeekSteps,
                topWalkerDays = p.TopWalkerDays,
                championWeeks = p.ChampionWeeks,
                isChampion = p.IsChampion,
                lastSeenUnixSeconds = p.LastSeenUnixSeconds,
                hasPosition = p.LastPosition.HasValue,
                x = p.LastPosition?.x ?? 0f,
                y = p.LastPosition?.y ?? 0f,
                z = p.LastPosition?.z ?? 0f
            }).ToList();

        private void Modify(string playerId, int amount, Action<PlayerProfile> change)
        {
            if (amount <= 0 || !_profilesById.TryGetValue(playerId, out var profile))
            {
                return;
            }

            // points earned on a new week shouldn't land on last week's total
            RollPeriods(profile, _today());
            change(profile);
            ProfileChanged?.Invoke(profile);
            AwardBadges(profile);
        }

        // every step is also worth points for this week's race
        private void CountPeriodSteps(PlayerProfile profile, int steps)
        {
            profile.Score += steps * _pointsPerStep;
            profile.DaySteps += steps;
            profile.WeekSteps += steps;
        }

        private static bool RollPeriods(PlayerProfile profile, string today)
        {
            var changed = false;
            if (profile.DayKey != today)
            {
                changed |= profile.DaySteps != 0;
                profile.DayKey = today;
                profile.DaySteps = 0;
            }

            var week = DayKeys.WeekOf(today);
            if (profile.WeekKey != week)
            {
                changed |= profile.WeekSteps != 0 || profile.Score != 0;
                profile.WeekKey = week;
                profile.WeekSteps = 0;
                profile.Score = 0;
            }

            return changed;
        }

        // ties go to the higher score, then more steps this week, then the name
        private PlayerProfile Leader(Func<PlayerProfile, int> value) =>
            _profilesById.Values
                .Where(p => value(p) > 0)
                .OrderByDescending(value)
                .ThenByDescending(p => p.Score)
                .ThenByDescending(p => p.WeekSteps)
                .ThenBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

        private void AwardBadges(PlayerProfile profile)
        {
            var earned = BadgeRules.NewlyEarned(profile);
            if (earned == Badge.None)
            {
                return;
            }

            profile.Badges |= earned;
            ProfileChanged?.Invoke(profile);
            foreach (var badge in BadgeRules.Split(earned))
            {
                BadgeEarned?.Invoke(profile, badge);
            }
        }

        private int PickFreeColor(int? preferred)
        {
            var used = new HashSet<int>(_profilesById.Values.Where(p => p.IsOnline).Select(p => p.ColorIndex));

            if (preferred is { } wanted && !used.Contains(wanted))
            {
                return wanted;
            }

            for (var i = 0; i < _colorCount; i++)
            {
                if (!used.Contains(i))
                {
                    return i;
                }
            }

            // ran out of colours, start reusing them
            return _profilesById.Count % _colorCount;
        }
    }
}
