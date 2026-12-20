using System;
using System.Linq;
using StepPlaza.Core;
using StepPlaza.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace StepPlaza.Presentation.UI
{
    // Player list ranked by this week's points (the weekly crown race), with online status,
    // steps this week, lifetime steps (moved + button, both simulated) and team totals.
    // Only redraws when the roster changes.
    public sealed class LeaderboardView : IDisposable
    {
        private const long LastSeenRefreshMs = 30_000;

        private readonly PlayerRegistry _registry;
        private readonly GameConfig _config;
        private readonly Func<string> _localPlayerId;
        private readonly Func<int> _dayOffset;
        private readonly VisualElement _rows;
        private readonly Label _onlineCount;
        private readonly Label _teamTotal;
        private readonly IVisualElementScheduledItem _lastSeenRefresh;
        private readonly VisualElement _body;
        private readonly Button _toggle;

        // dayOffset = demo days skipped on the server, so "last seen" matches the server's clock
        public LeaderboardView(VisualElement root, PlayerRegistry registry, GameConfig config, Func<string> localPlayerId, Func<int> dayOffset = null)
        {
            _registry = registry;
            _config = config;
            _localPlayerId = localPlayerId;
            _dayOffset = dayOffset ?? (() => 0);
            _rows = root.Q("leaderboard-rows");
            _onlineCount = root.Q<Label>("online-count");
            _teamTotal = root.Q<Label>("team-total");
            _body = root.Q("lb-body");
            _toggle = root.Q<Button>("lb-toggle");
            _toggle.focusable = false;
            _toggle.clicked += ToggleBody;

            // built from the config so the rules on screen always match the server
            root.Q<Label>("lb-rules").text =
                $"Points: {_config.PointsPerStep} per step · {_config.CoinPoints} per coin · {_config.TeamLevelBonusPoints} per team level. " +
                "Points reset to 0 every Monday (UTC). Most points by Sunday night wins the crown" +
                (_config.WeeklyChampionBonusPoints > 0 ? $" and a {_config.WeeklyChampionBonusPoints}-point head start." : ".");

            _registry.RosterChanged += Redraw;
            _lastSeenRefresh = root.schedule.Execute(Redraw).Every(LastSeenRefreshMs);
            Redraw();
        }

        public void Dispose()
        {
            _registry.RosterChanged -= Redraw;
            _toggle.clicked -= ToggleBody;
            _lastSeenRefresh.Pause();
        }

        // collapse to just the title so the plaza is fully visible
        private void ToggleBody()
        {
            var show = _body.resolvedStyle.display == DisplayStyle.None;
            _body.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _toggle.text = show ? "Hide" : "Show";
        }

        private void Redraw()
        {
            var players = _registry.Players.ToList();
            var ranked = LeaderboardRanker.Rank(players.Select(p => p.ToLeaderboardEntry()));
            var localId = _localPlayerId();
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + _dayOffset() * 86_400L;

            _rows.Clear();
            for (var i = 0; i < ranked.Count; i++)
            {
                var entry = ranked[i];
                var player = players.First(p => p.Id == entry.PlayerId);
                _rows.Add(CreateRow(i + 1, entry, player, entry.PlayerId == localId, now - player.LastSeenUnixSeconds));
            }

            var online = players.Count(p => p.IsOnline);
            _onlineCount.text = $"{online} online · {players.Count - online} offline";
            _teamTotal.text =
                $"Team: {LeaderboardRanker.TeamWeekSteps(ranked):N0} steps this week · {LeaderboardRanker.TeamTotalSteps(ranked):N0} all time";
        }

        // top line: rank, status, colour, name, points this week, steps this week
        // underneath: online status; for your own row also all-time steps (moved + button) and coins / streak / badges
        private VisualElement CreateRow(int rank, LeaderboardEntry entry, NetPlayerState player, bool isLocal, long secondsSinceSeen)
        {
            var row = new VisualElement();
            row.AddToClassList("lb-row");
            row.EnableInClassList("lb-row--local", isLocal);
            row.EnableInClassList("lb-row--offline", !entry.IsOnline);

            var main = new VisualElement();
            main.AddToClassList("lb-row-main");
            main.Add(MakeLabel($"{rank}", "lb-rank"));

            var dot = new VisualElement();
            dot.AddToClassList("status-dot");
            dot.EnableInClassList("status-dot--online", entry.IsOnline);
            main.Add(dot);

            var swatch = new VisualElement();
            swatch.AddToClassList("swatch");
            swatch.style.backgroundColor = _config.GetPlayerColor(entry.ColorIndex);
            main.Add(swatch);

            var nameRow = new VisualElement();
            nameRow.AddToClassList("lb-name-row");
            nameRow.Add(MakeLabel(isLocal ? $"{entry.DisplayName} (you)" : entry.DisplayName, "lb-name"));
            if (entry.IsChampion)
            {
                nameRow.Add(MakeLabel("CHAMPION", "lb-champion"));
            }

            main.Add(nameRow);
            main.Add(MakeLabel($"{entry.Score:N0} pts", "lb-points"));
            main.Add(MakeLabel($"{entry.WeekSteps:N0} steps", "lb-week-steps"));
            row.Add(main);

            var details = new VisualElement();
            details.AddToClassList("lb-row-details");
            details.Add(MakeLabel(entry.IsOnline ? "online" : $"offline · last seen {FormatAgo(secondsSinceSeen)}", "lb-status"));
            if (isLocal)
            {
                details.Add(MakeLabel($"all time {entry.TotalSteps:N0} steps ({entry.WalkedSteps:N0} moved · {entry.SimulatedSteps:N0} button)", "lb-sim"));
                details.Add(MakeLabel(DescribeEngagement(player), "lb-meta"));
            }
            row.Add(details);
            return row;
        }

        private static string DescribeEngagement(NetPlayerState player)
        {
            var badges = BadgeRules.Count(player.BadgeFlags);
            return $"{player.CoinsCollected} coins · {player.StreakDays}-day streak · {badges} badge{(badges == 1 ? "" : "s")}";
        }

        private static Label MakeLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }

        private static string FormatAgo(long seconds)
        {
            seconds = Math.Max(0, seconds);
            if (seconds < 60)
            {
                return "just now";
            }

            if (seconds < 3600)
            {
                return $"{seconds / 60}m ago";
            }

            return seconds < 86400 ? $"{seconds / 3600}h ago" : $"{Mathf.FloorToInt(seconds / 86400f)}d ago";
        }
    }
}
