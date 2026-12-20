using System;
using StepPlaza.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace StepPlaza.Presentation.UI
{
    // top bar: status, role, room / IP to share (with Copy), Leave button
    public sealed class ConnectionBannerView : IDisposable
    {
        private readonly SessionService _session;
        private readonly VisualElement _banner;
        private readonly Label _status;
        private readonly Button _leaveButton;
        private readonly Button _copyButton;

        public ConnectionBannerView(VisualElement banner, SessionService session)
        {
            _banner = banner;
            _session = session;
            _status = banner.Q<Label>("banner-status");
            _leaveButton = banner.Q<Button>("leave-button");
            _leaveButton.focusable = false;
            _copyButton = banner.Q<Button>("copy-button");
            _copyButton.focusable = false;

            _leaveButton.clicked += HandleLeave;
            _copyButton.clicked += HandleCopy;
            _session.StatusChanged += HandleStatusChanged;
            HandleStatusChanged(_session.Status, string.Empty);
        }

        public void Dispose()
        {
            _leaveButton.clicked -= HandleLeave;
            _copyButton.clicked -= HandleCopy;
            _session.StatusChanged -= HandleStatusChanged;
        }

        private void HandleLeave() => _session.Leave();

        // so the host can paste the room name (or IP) into a chat
        private void HandleCopy()
        {
            if (string.IsNullOrEmpty(_session.ShareText))
            {
                return;
            }

            GUIUtility.systemCopyBuffer = _session.ShareText;
            _copyButton.text = "Copied!";
            _copyButton.schedule.Execute(() => _copyButton.text = "Copy").StartingIn(1500);
        }

        private void HandleStatusChanged(SessionStatus status, string detail)
        {
            var reconnecting = status == SessionStatus.Reconnecting;
            _banner.EnableInClassList("banner--warning", reconnecting);
            // only the one running the game needs to hand out the room name / IP
            var sharing = (_session.Role is SessionRole.Host or SessionRole.Server) && !string.IsNullOrEmpty(_session.ShareText);
            _copyButton.style.display = sharing ? DisplayStyle.Flex : DisplayStyle.None;

            var role = _session.Role switch
            {
                SessionRole.Server => "SERVER",
                SessionRole.Host => "HOST",
                SessionRole.Client => "CLIENT",
                _ => string.Empty
            };

            var who = string.IsNullOrEmpty(_session.PlayerName) || _session.Role == SessionRole.Server
                ? role
                : $"{role} · {_session.PlayerName}";
            _status.text = string.IsNullOrEmpty(detail) ? who : $"{who} — {detail}";
        }
    }
}
