using System;
using StepPlaza.Networking;
using UnityEngine.UIElements;

namespace StepPlaza.Presentation.UI
{
    public sealed class TeamChallengeView : IDisposable
    {
        private readonly WorldChannel _channel;
        private readonly VisualElement _root;
        private readonly VisualElement _fill;
        private readonly Label _label;

        public TeamChallengeView(VisualElement root, WorldChannel channel)
        {
            _root = root;
            _channel = channel;
            _fill = root.Q("challenge-fill");
            _label = root.Q<Label>("challenge-label");

            _channel.ChallengeChanged += Render;
            Render(_channel.Challenge);
        }

        public void Dispose() => _channel.ChallengeChanged -= Render;

        private void Render(TeamChallengeState state)
        {
            _root.style.display = state.Goal > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _fill.style.width = Length.Percent(state.Fraction * 100f);
            // gold from level 2 on, so you can tell the team already levelled today
            _root.EnableInClassList("challenge--complete", state.Level > 1);
            _label.text = $"Team level {state.Level}: {state.Progress:N0} / {state.Goal:N0} steps  ·  {state.StepsToday:N0} today";
            if (state.DayOffset > 0)
            {
                // make it obvious the date is simulated
                _label.text += $"\nDEMO TIME: +{state.DayOffset} day{(state.DayOffset == 1 ? "" : "s")} ({state.DayKey})";
            }
        }
    }
}
