using System;
using System.Collections.Generic;
using System.Threading;
using StepPlaza.Core;
using Unity.Netcode;
using UnityEngine;

namespace StepPlaza.Networking
{
    public interface IServerWorld : IDisposable
    {
        // call before the NetworkManager starts
        void Start();
    }

    // All the server side rules: approving joins, identity/spawn, online status, steps,
    // coins, badges, team levels, daily/weekly awards and saving. Only exists on the server/host.
    public sealed class WorldServer : IServerWorld, IPlayerActivitySink, ICoinCollector
    {
        private const int MaxPayloadBytes = 256;
        private const int MaxSpawnAttempts = 12;
        private const float MinSpawnSeparation = 2f;
        private const long SecondsPerDay = 86_400;
        private const float SkipDayCooldownSeconds = 1f;

        private readonly NetworkManager _network;
        private readonly PlayerRegistry _registry;
        private readonly WorldChannel _channel;
        private readonly CoinField _coins;
        private readonly IProgressRepository _repository;
        private readonly GameConfig _config;
        private readonly Func<long> _clock;
        private readonly bool _allowTimeSkip;
        private readonly PlayerRoster _roster;
        private readonly RoomLock _roomLock;
        private readonly Dictionary<ulong, string> _approvedNames = new();

        private DailyChallenge _challenge;
        private CancellationTokenSource _autosave;
        private bool _dirty;
        private int _dayOffset;
        private float _nextSkipTime;

        public WorldServer(
            NetworkManager network,
            PlayerRegistry registry,
            WorldChannel channel,
            CoinField coins,
            IProgressRepository repository,
            GameConfig config,
            Func<long> clock,
            RoomLock roomLock,
            bool allowTimeSkip = false)
        {
            _network = network;
            _registry = registry;
            _channel = channel;
            _coins = coins;
            _repository = repository;
            _config = config;
            _clock = clock;
            _allowTimeSkip = allowTimeSkip;
            _roomLock = roomLock;
            _roster = new PlayerRoster(config.ColorCount, config.MaxOnlinePlayers, () => Today, config.PointsPerStep);
        }

        // real time plus any demo days skipped
        private long Now => _clock() + _dayOffset * SecondsPerDay;

        private string Today => DayKeys.FromUnixSeconds(Now);

        public void Start()
        {
            LoadProgress();

            _network.NetworkConfig.ConnectionApproval = true;
            _network.ConnectionApprovalCallback = Approve;
            _network.OnServerStarted += PublishEverything;
            _network.OnClientConnectedCallback += HandleClientConnected;
            _network.OnClientDisconnectCallback += HandleClientDisconnected;
            _roster.ProfileChanged += HandleProfileChanged;
            _roster.BadgeEarned += HandleBadgeEarned;
            _challenge.Changed += HandleChallengeChanged;
            _challenge.LevelCompleted += HandleLevelCompleted;
            _channel.SkipDayRequested += HandleSkipDayRequested;
            _coins.ServerBind(this);

            // server may have been off over midnight, hand out what was missed
            CheckRollover();
            _roster.StartPeriod(Today);

            _autosave = new CancellationTokenSource();
            RunAutosave(_autosave.Token);
        }

        public void Dispose()
        {
            _autosave?.Cancel();
            _autosave?.Dispose();
            _autosave = null;

            if (_network != null)
            {
                _network.ConnectionApprovalCallback = null;
                _network.OnServerStarted -= PublishEverything;
                _network.OnClientConnectedCallback -= HandleClientConnected;
                _network.OnClientDisconnectCallback -= HandleClientDisconnected;
            }

            _roster.ProfileChanged -= HandleProfileChanged;
            _roster.BadgeEarned -= HandleBadgeEarned;
            _challenge.Changed -= HandleChallengeChanged;
            _challenge.LevelCompleted -= HandleLevelCompleted;
            _channel.SkipDayRequested -= HandleSkipDayRequested;
            _coins.ServerUnbind();
            _approvedNames.Clear();

            SaveProgress();
        }

        public void ReportWalkedSteps(string playerId, int steps)
        {
            CheckRollover();
            _roster.AddWalkedSteps(playerId, steps);
            _challenge.AddSteps(steps, Today);
        }

        public void ReportSimulatedStep(string playerId)
        {
            CheckRollover();
            _roster.AddSimulatedSteps(playerId, 1);
            _challenge.AddSteps(1, Today);
        }

        public void ReportPosition(string playerId, Vector3 position) => _roster.RecordPosition(playerId, position);

        public void CollectCoin(string playerId, Vector3 position)
        {
            // hand out last week's awards before this coin counts towards the new week
            CheckRollover();
            if (!_roster.TryGet(playerId, out var profile))
            {
                return;
            }

            _roster.AddCoin(playerId, _config.CoinPoints);
            Broadcast(() => _channel.ServerAnnounceCoin(position, profile.DisplayName, _config.CoinPoints));
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var name = string.Empty;
            var password = string.Empty;
            if (request.Payload is { Length: > 0 and <= MaxPayloadBytes })
            {
                ConnectionPayload.Decode(request.Payload, out name, out password);
            }

            // password first, so a stranger can't find out which names are online
            if (!_roomLock.Accepts(password))
            {
                response.Approved = false;
                response.Reason = string.IsNullOrEmpty(password) ? "This room needs a password." : "Wrong password.";
                return;
            }

            var rejection = _roster.Validate(name);
            if (rejection != JoinRejection.None)
            {
                response.Approved = false;
                response.Reason = Describe(rejection);
                return;
            }

            _approvedNames[request.ClientNetworkId] = name;
            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Position = SpawnPositionFor(name);
            response.Rotation = Quaternion.identity;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (!_approvedNames.Remove(clientId, out var name))
            {
                return;
            }

            var result = _roster.Join(name, clientId, Now);
            if (!result.Accepted)
            {
                // two clients took the same name between approval and connect
                _network.DisconnectClient(clientId, Describe(result.Rejection));
                return;
            }

            var playerObject = _network.ConnectedClients.TryGetValue(clientId, out var client) ? client.PlayerObject : null;
            if (playerObject != null && playerObject.TryGetComponent(out PlayerAvatar avatar))
            {
                avatar.ServerAssign(result.Profile, this, result.IsReturning);
            }

            SaveProgress();
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            _approvedNames.Remove(clientId);
            if (_roster.TryLeave(clientId, Now, out _))
            {
                SaveProgress();
            }
        }

        private void PublishEverything()
        {
            foreach (var profile in _roster.Profiles)
            {
                PublishProfile(profile);
            }

            PublishChallenge();
        }

        private void PublishChallenge() =>
            Broadcast(() => _channel.ServerSetChallenge(_challenge, _allowTimeSkip, _dayOffset));

        private void HandleProfileChanged(PlayerProfile profile)
        {
            _dirty = true;
            PublishProfile(profile);
            SyncCrown(profile);
        }

        private void SyncCrown(PlayerProfile profile)
        {
            if (profile.IsOnline
                && _network.ConnectedClients.TryGetValue(profile.ClientId, out var client)
                && client.PlayerObject != null
                && client.PlayerObject.TryGetComponent(out PlayerAvatar avatar))
            {
                avatar.ServerSetChampion(profile.IsChampion);
            }
        }

        private void PublishProfile(PlayerProfile profile)
        {
            if (_registry.IsSpawned)
            {
                _registry.ServerPublish(profile);
            }
        }

        private void HandleBadgeEarned(PlayerProfile profile, Badge badge) =>
            Broadcast(() => _channel.ServerAnnounceBadge(profile.DisplayName, badge));

        private void HandleChallengeChanged(DailyChallenge challenge)
        {
            _dirty = true;
            PublishChallenge();
        }

        private void HandleLevelCompleted(DailyChallenge challenge, int completedLevel)
        {
            var bonus = _config.TeamLevelBonusPoints;
            _roster.AddScoreToOnline(bonus);
            Broadcast(() => _channel.ServerAnnounceTeamLevel(completedLevel + 1, bonus));
        }

        // Demo only (F9, needs -devtools or the Editor): move the server clock a day ahead,
        // which runs the normal midnight logic straight away.
        private void HandleSkipDayRequested()
        {
            if (!_allowTimeSkip || Time.realtimeSinceStartup < _nextSkipTime)
            {
                return;
            }

            _nextSkipTime = Time.realtimeSinceStartup + SkipDayCooldownSeconds;
            _dayOffset++;
            _dirty = true;
            Broadcast(() => _channel.ServerAnnounceDaySkipped(Today));
            CheckRollover();
            PublishChallenge();
        }

        // Runs when the UTC day changes: yesterday's Top Walker, and on Monday last week's champion
        // plus the weekly points reset. The challenge's day key is the last day we handled.
        private void CheckRollover()
        {
            var today = Today;
            var lastDay = _challenge.DayKey;
            if (lastDay == today || DayKeys.DaysBetween(lastDay, today) < 0)
            {
                // same day, or the clock went backwards (only move forward)
                return;
            }

            var bonus = _config.WeeklyChampionBonusPoints;
            var result = _roster.RollOver(lastDay, today, bonus);

            if (result.TopWalker != null)
            {
                var name = result.TopWalker.DisplayName;
                Broadcast(() => _channel.ServerAnnounceTopWalker(name, result.TopWalkerSteps));
            }

            if (result.Champion != null)
            {
                var name = result.Champion.DisplayName;
                Broadcast(() => _channel.ServerAnnounceChampion(name, result.ChampionPoints, bonus));
            }

            _challenge.Roll(today);
        }

        private void Broadcast(Action send)
        {
            if (_channel.IsSpawned)
            {
                send();
            }
        }

        private void LoadProgress()
        {
            var snapshot = _repository.Load();
            _dayOffset = Math.Max(0, snapshot.dayOffset);
            _roster.Restore(snapshot.players);

            // keep the saved day even if it's old, CheckRollover uses it to give out missed awards
            var saved = snapshot.challenge;
            _challenge = !string.IsNullOrEmpty(saved?.dayKey)
                ? new DailyChallenge(_config.DailyTeamGoalSteps, saved.dayKey, saved.level, saved.progress, saved.stepsToday)
                : new DailyChallenge(_config.DailyTeamGoalSteps, Today);
        }

        private void SaveProgress()
        {
            _repository.Save(new ProgressSnapshot
            {
                players = _roster.Capture(),
                challenge = new SavedChallenge
                {
                    dayKey = _challenge.DayKey,
                    level = _challenge.Level,
                    progress = _challenge.Progress,
                    stepsToday = _challenge.StepsToday
                },
                dayOffset = _dayOffset
            });
            _dirty = false;
        }

        private async void RunAutosave(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await Awaitable.WaitForSecondsAsync(_config.AutosaveIntervalSeconds, token);
                    CheckRollover();
                    if (_dirty)
                    {
                        SaveProgress();
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // stopped, Dispose does the last save
            }
        }

        private Vector3 SpawnPositionFor(string rawName)
        {
            if (PlayerNameRules.TryNormalize(rawName, out var displayName)
                && _roster.TryGet(PlayerNameRules.ToPlayerId(displayName), out var profile)
                && profile.LastPosition is { } last
                && IsClearOfFountain(last))
            {
                return last;
            }

            // free spot on the spawn ring, otherwise physics pushes players apart
            // and that counts as steps
            var candidate = Vector3.zero;
            for (var attempt = 0; attempt < MaxSpawnAttempts; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var distance = UnityEngine.Random.Range(_config.SpawnInnerRadius, _config.SpawnOuterRadius);
                candidate = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                if (IsClearOfOnlinePlayers(candidate))
                {
                    break;
                }
            }

            return candidate;
        }

        // The fountain fills the middle of the plaza. A saved spot inside it or against its rim
        // could trap the player on rejoin, so they start on the spawn ring instead.
        private bool IsClearOfFountain(Vector3 point)
        {
            var flat = new Vector2(point.x, point.z);
            return flat.sqrMagnitude >= _config.SpawnInnerRadius * _config.SpawnInnerRadius;
        }

        private bool IsClearOfOnlinePlayers(Vector3 point)
        {
            foreach (var profile in _roster.Profiles)
            {
                if (profile.IsOnline && profile.LastPosition is { } other && (other - point).sqrMagnitude < MinSpawnSeparation * MinSpawnSeparation)
                {
                    return false;
                }
            }

            return true;
        }

        private static string Describe(JoinRejection rejection) => rejection switch
        {
            JoinRejection.InvalidName => "Please enter a name.",
            JoinRejection.NameAlreadyOnline => "That name is already online. Pick another name.",
            JoinRejection.ServerFull => "The plaza is full. Try again later.",
            _ => "Connection refused."
        };
    }
}
