using System;
using StepPlaza.Core;
using StepPlaza.Networking;
using UnityEngine.UIElements;

namespace StepPlaza.Presentation.UI
{
    public sealed class ControlsView : IDisposable
    {
        private readonly VisualElement _root;
        private readonly Button _simulatedStepButton;
        private readonly KeyboardPlayerInput _input;
        private readonly WorldChannel _channel;
        private readonly VisualElement _timeSkipHint;
        private readonly Button _helpToggle;

        public ControlsView(VisualElement root, KeyboardPlayerInput input, WorldChannel channel, GameConfig config)
        {
            _root = root;
            _input = input;
            _channel = channel;
            _simulatedStepButton = root.Q<Button>("sim-step-button");
            _timeSkipHint = root.Q("time-skip-hint");
            root.Q<Label>("coin-hint").text = $"Gold coins: +{config.CoinPoints} points each ({config.PointsPerStep} per step). Worth the detour!";
            _channel.ChallengeChanged += ShowTimeSkipHint;
            ShowTimeSkipHint(_channel.Challenge);

            // not focusable, otherwise Space clicks the button AND fires the key binding
            _simulatedStepButton.focusable = false;
            _simulatedStepButton.clicked += _input.RequestSimulatedStep;

            // the long explanations stay folded away so the panel doesn't cover the plaza
            _helpToggle = root.Q<Button>("help-toggle");
            _helpToggle.focusable = false;
            _helpToggle.clicked += ToggleHelp;
        }

        private void ToggleHelp()
        {
            _root.ToggleInClassList("controls--help-open");
            _helpToggle.text = _root.ClassListContains("controls--help-open") ? "×" : "?";
        }

        // dedicated server has no avatar
        public void SetVisible(bool visible) => _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        public void Dispose()
        {
            _simulatedStepButton.clicked -= _input.RequestSimulatedStep;
            _helpToggle.clicked -= ToggleHelp;
            _channel.ChallengeChanged -= ShowTimeSkipHint;
        }

        // only when the server allows it
        private void ShowTimeSkipHint(TeamChallengeState state) =>
            _timeSkipHint.style.display = state.TimeSkipEnabled ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
