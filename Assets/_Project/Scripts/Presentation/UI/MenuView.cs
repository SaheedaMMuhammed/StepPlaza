using System;
using UnityEngine.UIElements;

namespace StepPlaza.Presentation.UI
{
    // Start menu with two tabs that share the same three boxes:
    //   Join a room: your name, room name (or an IP), password
    //   Host a room: your name, room name, password (optional)
    // Each tab remembers its own room and password, so switching tabs doesn't mix them up.
    public sealed class MenuView : IDisposable
    {
        private const string ActiveTab = "menu-tab--active";

        private const string JoinHint =
            "Ask the host for the room name and password. On the same PC or network you can type the host's IP instead of a room name.";

        private const string HostHint =
            "Pick a room name and tell your friends the name and password. Leave the password empty for an open room. Works over the internet.";

        private readonly VisualElement _root;
        private readonly Button _joinTab;
        private readonly Button _hostTab;
        private readonly TextField _nameField;
        private readonly TextField _roomField;
        private readonly TextField _passwordField;
        private readonly VisualElement _joinActions;
        private readonly VisualElement _hostActions;
        private readonly Button _joinButton;
        private readonly Button _hostButton;
        private readonly Button _serverButton;
        private readonly Label _message;
        private readonly Label _hint;

        private bool _hosting;
        private string _joinRoom = string.Empty;
        private string _joinPassword = string.Empty;
        private string _hostRoom;
        private string _hostPassword = string.Empty;

        public MenuView(VisualElement root, string defaultName, string lastJoinRoom, string lastHostRoom)
        {
            _root = root;
            _joinTab = root.Q<Button>("join-tab");
            _hostTab = root.Q<Button>("host-tab");
            _nameField = root.Q<TextField>("name-field");
            _roomField = root.Q<TextField>("room-field");
            _passwordField = root.Q<TextField>("password-field");
            _joinActions = root.Q("join-actions");
            _hostActions = root.Q("host-actions");
            _joinButton = root.Q<Button>("join-button");
            _hostButton = root.Q<Button>("host-button");
            _serverButton = root.Q<Button>("server-button");
            _message = root.Q<Label>("menu-message");
            _hint = root.Q<Label>("menu-hint");

            _passwordField.isPasswordField = true;
            _nameField.value = defaultName;
            _hostRoom = lastHostRoom ?? string.Empty;
            // starts on the Join tab
            _roomField.SetValueWithoutNotify(lastJoinRoom ?? string.Empty);
            _passwordField.SetValueWithoutNotify(string.Empty);

            _joinTab.clicked += ShowJoinTab;
            _hostTab.clicked += ShowHostTab;
            _joinButton.clicked += HandleJoin;
            _hostButton.clicked += HandleHost;
            _serverButton.clicked += HandleServer;

            SelectTab(hosting: false);
        }

        // name, room (or IP), password
        public event Action<string, string, string> JoinRequested;

        // name, room, password
        public event Action<string, string, string> HostRequested;

        // room, password
        public event Action<string, string> ServerRequested;

        public void Show(string message, bool isError, bool busy)
        {
            _root.style.display = DisplayStyle.Flex;
            _root.SetEnabled(true);
            _message.text = message;
            _message.EnableInClassList("error", isError);
            _joinButton.SetEnabled(!busy);
            _hostButton.SetEnabled(!busy);
            _serverButton.SetEnabled(!busy);
            _joinTab.SetEnabled(!busy);
            _hostTab.SetEnabled(!busy);
        }

        public void Hide()
        {
            // the name field keeps focus even after the panel is hidden, so WASD typed into it.
            // drop focus and lock the fields while in game
            _root.focusController?.focusedElement?.Blur();
            _root.SetEnabled(false);
            _root.style.display = DisplayStyle.None;
        }

        public void Dispose()
        {
            _joinTab.clicked -= ShowJoinTab;
            _hostTab.clicked -= ShowHostTab;
            _joinButton.clicked -= HandleJoin;
            _hostButton.clicked -= HandleHost;
            _serverButton.clicked -= HandleServer;
        }

        private void ShowJoinTab() => SelectTab(hosting: false);

        private void ShowHostTab() => SelectTab(hosting: true);

        private void SelectTab(bool hosting)
        {
            // park what was typed on the tab we're leaving
            if (_hosting)
            {
                _hostRoom = _roomField.value;
                _hostPassword = _passwordField.value;
            }
            else
            {
                _joinRoom = _roomField.value;
                _joinPassword = _passwordField.value;
            }

            _hosting = hosting;
            _joinTab.EnableInClassList(ActiveTab, !hosting);
            _hostTab.EnableInClassList(ActiveTab, hosting);
            _joinActions.style.display = hosting ? DisplayStyle.None : DisplayStyle.Flex;
            _hostActions.style.display = hosting ? DisplayStyle.Flex : DisplayStyle.None;

            _roomField.label = hosting ? "Room name" : "Room name or IP";
            _passwordField.label = hosting ? "Password (optional)" : "Password";
            _roomField.SetValueWithoutNotify(hosting ? _hostRoom : _joinRoom);
            _passwordField.SetValueWithoutNotify(hosting ? _hostPassword : _joinPassword);
            _hint.text = hosting ? HostHint : JoinHint;
            _message.text = string.Empty;
            _message.RemoveFromClassList("error");
        }

        private void HandleJoin() => JoinRequested?.Invoke(_nameField.value, _roomField.value.Trim(), _passwordField.value);

        private void HandleHost() => HostRequested?.Invoke(_nameField.value, _roomField.value.Trim(), _passwordField.value);

        private void HandleServer() => ServerRequested?.Invoke(_roomField.value.Trim(), _passwordField.value);
    }
}
