using System;
using System.Linq;
using StepPlaza.Core;
using StepPlaza.Networking;
using UnityEngine.UIElements;

namespace StepPlaza.Presentation.UI
{
    // "Welcome back" card with lifetime stats, or the intro for new players
    public sealed class WelcomeView : IDisposable
    {
        private const long AutoHideMs = 8000;

        private readonly VisualElement _root;
        private readonly Label _title;
        private readonly Label _body;
        private readonly Button _closeButton;
        private IVisualElementScheduledItem _autoHide;

        public WelcomeView(VisualElement root)
        {
            _root = root;
            _title = root.Q<Label>("welcome-title");
            _body = root.Q<Label>("welcome-body");
            _closeButton = root.Q<Button>("welcome-close");
            _closeButton.focusable = false;
            _closeButton.clicked += Hide;
            Hide();
        }

        public void Show(string playerName, WelcomeMessage message)
        {
            if (message.IsReturning)
            {
                _title.text = $"Welcome back, {playerName}!";
                var badges = BadgeRules.Split(message.Badges).Select(BadgeRules.DisplayName).ToList();
                _body.text =
                    $"Lifetime: {message.LifetimeSteps:N0} steps · {message.Coins:N0} coins\n" +
                    $"Daily streak: {message.StreakDays} day{(message.StreakDays == 1 ? "" : "s")}\n" +
                    (badges.Count > 0 ? $"Badges: {string.Join(", ", badges)}" : "No badges yet. Walk 100 steps for your first!");
            }
            else
            {
                _title.text = $"Welcome to Step Plaza, {playerName}!";
                _body.text =
                    "Every step is a point, gold coins are worth a lot more,\n" +
                    "and filling the team bar gives everyone online bonus points.\n" +
                    "Most steps each day = Top Walker. Most points in the week = the crown.";
            }

            _root.style.display = DisplayStyle.Flex;
            _autoHide?.Pause();
            _autoHide = _root.schedule.Execute(Hide).StartingIn(AutoHideMs);
        }

        public void Hide()
        {
            _autoHide?.Pause();
            _root.style.display = DisplayStyle.None;
        }

        public void Dispose() => _closeButton.clicked -= Hide;
    }
}
