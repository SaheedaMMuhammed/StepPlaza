using System;
using StepPlaza.Core;
using StepPlaza.Networking;
using UnityEngine.UIElements;

namespace StepPlaza.Presentation.UI
{
    // short notices: joins, leaves, badges, team levels, daily/weekly winners
    public sealed class ActivityFeedView : IDisposable
    {
        private const long ToastLifetimeMs = 4500;
        private const int MaxToasts = 5;

        private readonly PlayerRegistry _registry;
        private readonly WorldChannel _channel;
        private readonly VisualElement _feed;

        public ActivityFeedView(VisualElement feed, PlayerRegistry registry, WorldChannel channel)
        {
            _feed = feed;
            _registry = registry;
            _channel = channel;
            _registry.PlayerJoined += HandleJoined;
            _registry.PlayerLeft += HandleLeft;
            _channel.BadgeEarned += HandleBadgeEarned;
            _channel.TeamLevelUp += HandleTeamLevelUp;
            _channel.TopWalkerAwarded += HandleTopWalker;
            _channel.ChampionCrowned += HandleChampion;
            _channel.DaySkipped += HandleDaySkipped;
        }

        public void Dispose()
        {
            _registry.PlayerJoined -= HandleJoined;
            _registry.PlayerLeft -= HandleLeft;
            _channel.BadgeEarned -= HandleBadgeEarned;
            _channel.TeamLevelUp -= HandleTeamLevelUp;
            _channel.TopWalkerAwarded -= HandleTopWalker;
            _channel.ChampionCrowned -= HandleChampion;
            _channel.DaySkipped -= HandleDaySkipped;
        }

        public void Show(string message, string modifier = null)
        {
            var toast = new Label(message);
            toast.AddToClassList("toast");
            if (!string.IsNullOrEmpty(modifier))
            {
                toast.AddToClassList(modifier);
            }

            _feed.Add(toast);
            while (_feed.childCount > MaxToasts)
            {
                _feed.RemoveAt(0);
            }

            toast.schedule.Execute(() => toast.RemoveFromHierarchy()).StartingIn(ToastLifetimeMs);
        }

        private void HandleJoined(NetPlayerState player, bool isReturning) =>
            Show(isReturning ? $"{player.Name} is back!" : $"{player.Name} joined the plaza", "toast--join");

        private void HandleLeft(NetPlayerState player) => Show($"{player.Name} went offline", "toast--leave");

        private void HandleBadgeEarned(string playerName, Badge badge) =>
            Show($"{playerName} earned a badge: {BadgeRules.DisplayName(badge)}", "toast--badge");

        private void HandleDaySkipped(string dayKey) =>
            Show(DayKeys.TryParse(dayKey, out var day)
                ? $"Demo time skip: it's now {day:ddd d MMM} (UTC)"
                : "Demo time skip: next day", "toast--leave");

        private void HandleTeamLevelUp(int level, int bonus) =>
            Show($"Team reached level {level}! Everyone online gets +{bonus} points.", "toast--goal");

        private void HandleTopWalker(string playerName, int steps) =>
            Show($"{playerName} was yesterday's Top Walker with {steps:N0} steps!", "toast--goal");

        private void HandleChampion(string playerName, int points, int bonus) =>
            Show($"{playerName} is the Weekly Champion with {points:N0} points! " +
                 (bonus > 0 ? $"The crown and a {bonus}-point head start this week." : "The crown is theirs. New week, everyone starts at 0."),
                "toast--champion");
    }
}
