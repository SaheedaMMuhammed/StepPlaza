using StepPlaza.Core;
using System;
using StepPlaza.Networking;
using StepPlaza.Persistence;
using StepPlaza.Presentation;
using StepPlaza.Presentation.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace StepPlaza.Bootstrap
{
    // Sets everything up: creates the services and views, hooks up their events, reads the command line args.
    public sealed class GameBootstrap : MonoBehaviour
    {
        private const string JoinRoomKey = "StepPlaza.JoinRoom";
        private const string HostRoomKey = "StepPlaza.HostRoom";
        private const string PlayerNameKey = "StepPlaza.PlayerName";

        [SerializeField] private NetworkManager network;
        [SerializeField] private PlayerRegistry registry;
        [SerializeField] private WorldChannel channel;
        [SerializeField] private CoinField coins;
        [SerializeField] private GameConfig config;
        [SerializeField] private UIDocument document;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private CameraFollow cameraFollow;
        [SerializeField] private NameplateLayer nameplates;
        [SerializeField] private FeedbackEffects effects;

        private SessionService _session;
        private KeyboardPlayerInput _input;
        private MenuView _menu;
        private LeaderboardView _leaderboard;
        private ActivityFeedView _feed;
        private ConnectionBannerView _banner;
        private ControlsView _controls;
        private TeamChallengeView _challenge;
        private WelcomeView _welcome;
        private VisualElement _hud;
        private PlayerAvatar _localAvatar;
        private LaunchOptions _launch;
        private OnlineRooms _rooms;

        private void Awake()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;

            _launch = LaunchOptions.FromEnvironment();
            coins.UsePool(network);
            var allowTimeSkip = Application.isEditor || _launch.DevTools;

            var repository = JsonProgressRepository.InPersistentData();
            Debug.Log($"[StepPlaza] Progress file: {repository.FilePath}");
            // one lock shared by the session (sets the password) and the server (checks it)
            var roomLock = new RoomLock();
            _rooms = new OnlineRooms();
            _session = new SessionService(network, config, () => new WorldServer(
                network, registry, channel, coins, repository, config,
                () => DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                roomLock, allowTimeSkip), _rooms, roomLock);
            _input = new KeyboardPlayerInput();

            var root = document.rootVisualElement;
            _hud = root.Q("hud");
            _menu = new MenuView(root.Q("menu"), PlayerPrefs.GetString(PlayerNameKey, DefaultName()),
                PlayerPrefs.GetString(JoinRoomKey, string.Empty), PlayerPrefs.GetString(HostRoomKey, string.Empty));
            _leaderboard = new LeaderboardView(root.Q("leaderboard"), registry, config, LocalPlayerId, () => channel.Challenge.DayOffset);
            _feed = new ActivityFeedView(root.Q("feed"), registry, channel);
            _banner = new ConnectionBannerView(root.Q("banner"), _session);
            _controls = new ControlsView(root.Q("controls"), _input, channel, config);
            _challenge = new TeamChallengeView(root.Q("challenge"), channel);
            _welcome = new WelcomeView(root.Q("welcome"));
            effects.Initialize(channel, () => _session.PlayerName);
            nameplates.Initialize(root.Q("nameplates"), worldCamera, config);

            _menu.JoinRequested += HandleJoinRequested;
            _menu.HostRequested += HandleHostRequested;
            _menu.ServerRequested += HandleServerRequested;
            _session.StatusChanged += HandleStatusChanged;
            _input.SkipDayRequested += channel.RequestSkipDay;

            HandleStatusChanged(SessionStatus.Offline, string.Empty);
        }

        private void OnEnable()
        {
            PlayerAvatar.LocalAvatarSpawned += HandleLocalAvatarSpawned;
            PlayerAvatar.AnyDespawned += HandleAvatarDespawned;
        }

        private void OnDisable()
        {
            PlayerAvatar.LocalAvatarSpawned -= HandleLocalAvatarSpawned;
            PlayerAvatar.AnyDespawned -= HandleAvatarDespawned;
        }

        private void Start() => ApplyLaunchOptions(_launch);

        private void OnDestroy()
        {
            _menu.JoinRequested -= HandleJoinRequested;
            _menu.HostRequested -= HandleHostRequested;
            _menu.ServerRequested -= HandleServerRequested;
            _session.StatusChanged -= HandleStatusChanged;
            _input.SkipDayRequested -= channel.RequestSkipDay;

            _menu.Dispose();
            _leaderboard.Dispose();
            _feed.Dispose();
            _banner.Dispose();
            _controls.Dispose();
            _challenge.Dispose();
            _welcome.Dispose();
            _session.Dispose();
            _rooms.Dispose();
            _input.Dispose();
        }

        private void ApplyLaunchOptions(LaunchOptions options)
        {
            var name = string.IsNullOrWhiteSpace(options.PlayerName) ? PlayerPrefs.GetString(PlayerNameKey, DefaultName()) : options.PlayerName;
            var address = string.IsNullOrWhiteSpace(options.Address) ? config.DefaultAddress : options.Address;
            var port = options.Port ?? config.DefaultPort;
            var password = options.Password ?? string.Empty;
            var room = options.Room;
            var online = !string.IsNullOrWhiteSpace(room);

            switch (options.Mode)
            {
                case LaunchMode.Server when online:
                    Host(null, room, password);
                    break;
                case LaunchMode.Server:
                    _session.StartServer(port, password);
                    break;
                case LaunchMode.Host when online:
                    Host(name, room, password);
                    break;
                case LaunchMode.Host:
                    _session.StartHost(name, port, password);
                    break;
                case LaunchMode.Client:
                    Join(name, online ? room : address, password, port);
                    break;
            }
        }

        private void HandleJoinRequested(string name, string roomOrAddress, string password)
        {
            if (!TryRememberName(name))
            {
                return;
            }

            if (Join(name, roomOrAddress, password, config.DefaultPort))
            {
                PlayerPrefs.SetString(JoinRoomKey, roomOrAddress.Trim());
                PlayerPrefs.Save();
            }
        }

        // a room name is looked up online, an IP connects directly
        private bool Join(string name, string roomOrAddress, string password, ushort port)
        {
            if (!JoinTarget.TryParse(roomOrAddress, out var target))
            {
                _menu.Show("Type the room name the host gave you, or the host's IP (like 192.168.1.23).", isError: true, busy: false);
                return false;
            }

            if (target.Kind == JoinTargetKind.Room)
            {
                _session.JoinRoom(name, target.Value, password);
            }
            else
            {
                _session.StartClient(name, target.Value, port, password);
            }

            return true;
        }

        private void HandleHostRequested(string name, string room, string password)
        {
            if (TryRememberName(name) && Host(name, room, password))
            {
                PlayerPrefs.SetString(HostRoomKey, room.Trim());
                PlayerPrefs.Save();
            }
        }

        private void HandleServerRequested(string room, string password) => Host(null, room, password);

        // null name = server only
        private bool Host(string name, string room, string password)
        {
            if (!RoomRules.TryNormalizeName(room, out var roomName))
            {
                _menu.Show(RoomRules.NameHint, isError: true, busy: false);
                return false;
            }

            if (!RoomRules.IsValidPassword(password))
            {
                _menu.Show($"Passwords can be up to {RoomRules.MaxPasswordLength} characters.", isError: true, busy: false);
                return false;
            }

            _session.OpenRoom(name, roomName, password);
            return true;
        }

        private bool TryRememberName(string name)
        {
            if (!PlayerNameRules.TryNormalize(name, out var displayName))
            {
                _menu.Show("Please enter a name.", isError: true, busy: false);
                return false;
            }

            PlayerPrefs.SetString(PlayerNameKey, displayName);
            PlayerPrefs.Save();
            return true;
        }

        private void HandleStatusChanged(SessionStatus status, string detail)
        {
            if (Application.isBatchMode && !string.IsNullOrEmpty(detail))
            {
                // headless servers have no banner, the log is the only place to see this
                Debug.Log($"[StepPlaza] {status}: {detail}");
            }

            var inWorld = status is SessionStatus.Online or SessionStatus.Reconnecting;
            _hud.style.display = inWorld ? DisplayStyle.Flex : DisplayStyle.None;
            _controls.SetVisible(_session.Role != SessionRole.Server);

            if (inWorld)
            {
                _menu.Hide();
                if (status == SessionStatus.Reconnecting)
                {
                    _feed.Show(detail, "toast--leave");
                }

                return;
            }

            _menu.Show(detail, isError: status == SessionStatus.Failed, busy: status == SessionStatus.Connecting);
            _welcome.Hide();
            cameraFollow.Clear();
        }

        private void HandleLocalAvatarSpawned(PlayerAvatar avatar)
        {
            _localAvatar = avatar;
            avatar.Welcomed += HandleWelcomed;
            avatar.BindInput(_input);
            cameraFollow.Follow(avatar.transform);
        }

        private void HandleAvatarDespawned(PlayerAvatar avatar)
        {
            if (avatar != _localAvatar)
            {
                return;
            }

            avatar.Welcomed -= HandleWelcomed;
            avatar.UnbindInput();
            _localAvatar = null;
            cameraFollow.Clear();
        }

        private void HandleWelcomed(WelcomeMessage message) => _welcome.Show(_session.PlayerName, message);

        private string LocalPlayerId() =>
            (_session.Role is SessionRole.Client or SessionRole.Host) && PlayerNameRules.TryNormalize(_session.PlayerName, out var name)
                ? PlayerNameRules.ToPlayerId(name)
                : string.Empty;

        private static string DefaultName() => $"Walker{UnityEngine.Random.Range(100, 1000)}";
    }
}
