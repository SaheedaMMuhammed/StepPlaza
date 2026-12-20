using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using StepPlaza.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace StepPlaza.Networking
{
    public enum SessionRole
    {
        None,
        Server,
        Host,
        Client
    }

    public enum SessionStatus
    {
        Offline,
        Connecting,
        Online,
        Reconnecting,
        Failed
    }

    // Starts/stops the network as server, host or client, either as an online room (found by name,
    // through Unity Lobby + Relay, works over the internet) or directly by IP (same PC / network, works offline).
    // Every game can have a password; the server checks it when someone connects (RoomLock).
    // Clients reconnect on their own if the connection drops, looking the room up again each time.
    public sealed class SessionService : IDisposable
    {
        private const string ListenAddress = "0.0.0.0";

        private readonly NetworkManager _network;
        private readonly GameConfig _config;
        private readonly Func<IServerWorld> _createWorld;
        private readonly UnityTransport _transport;
        private readonly OnlineRooms _rooms;
        private readonly RoomLock _roomLock;

        private IServerWorld _world;
        private CancellationTokenSource _reconnectCancellation;
        private bool _leaving;
        private bool _wasConnected;
        private bool _busy;
        private bool _disposed;
        private string _address;
        private ushort _port;
        private string _clientRoom;
        private bool _hasPassword;
        private bool _sentPassword;

        public SessionService(NetworkManager network, GameConfig config, Func<IServerWorld> createWorld, OnlineRooms rooms, RoomLock roomLock)
        {
            _network = network;
            _config = config;
            _createWorld = createWorld;
            _rooms = rooms;
            _roomLock = roomLock;
            _transport = network.GetComponent<UnityTransport>();

            _network.OnClientConnectedCallback += HandleClientConnected;
            _network.OnClientStopped += HandleClientStopped;
            _network.OnServerStopped += HandleServerStopped;
        }

        public event Action<SessionStatus, string> StatusChanged;

        public SessionStatus Status { get; private set; } = SessionStatus.Offline;
        public SessionRole Role { get; private set; } = SessionRole.None;
        public string PlayerName { get; private set; }
        public int ReconnectAttempt { get; private set; }

        // what others type in the Join tab to get into this game: the room name, or the IP for a local game
        public string ShareText { get; private set; }

        // ---- direct by IP (LAN / same PC, no internet needed) ----

        public bool StartServer(ushort port, string password, string note = null)
        {
            if (!CanStart())
            {
                return false;
            }

            Role = SessionRole.Server;
            Lock(password);
            _transport.SetConnectionData(_config.DefaultAddress, port, ListenAddress);
            StartWorld();
            return Finish(_network.StartServer(), LocalDetail(port, note));
        }

        public bool StartHost(string playerName, ushort port, string password, string note = null)
        {
            if (!CanStart())
            {
                return false;
            }

            Role = SessionRole.Host;
            SetPlayer(playerName, password);
            Lock(password);
            _transport.SetConnectionData(_config.DefaultAddress, port, ListenAddress);
            StartWorld();
            return Finish(_network.StartHost(), LocalDetail(port, note));
        }

        public void StartClient(string playerName, string address, ushort port, string password)
        {
            if (!CanStart())
            {
                return;
            }

            Role = SessionRole.Client;
            SetPlayer(playerName, password);
            _clientRoom = null;
            _address = address;
            _port = port;
            _wasConnected = false;
            ConnectClient(SessionStatus.Connecting, $"Connecting to {Target}…");
        }

        // ---- online rooms (by name, over the internet) ----

        // null playerName = server only. If Unity services can't be reached it starts a local game
        // instead, so hosting still works offline (others then join by IP).
        public async void OpenRoom(string playerName, string roomName, string password)
        {
            if (!CanStart())
            {
                return;
            }

            var hosting = playerName != null;
            Role = hosting ? SessionRole.Host : SessionRole.Server;
            if (hosting)
            {
                SetPlayer(playerName, password);
            }

            Lock(password);
            _busy = true;
            SetStatus(SessionStatus.Connecting, $"Opening room \"{roomName}\"…");
            try
            {
                var maxConnections = hosting ? _config.MaxOnlinePlayers - 1 : _config.MaxOnlinePlayers;
                var data = await _rooms.OpenAsync(roomName, _hasPassword, maxConnections);
                if (_disposed)
                {
                    _rooms.Close();
                    return;
                }

                _transport.SetRelayServerData(data);
                ShareText = roomName;
                // a dedicated server has no screen, so the room also goes to its console / log
                Debug.Log($"[StepPlaza] Room open: {roomName}");
                StartWorld();
                if (!Finish(hosting ? _network.StartHost() : _network.StartServer(), RoomDetail(roomName), "Could not start the online game."))
                {
                    _rooms.Close();
                }
            }
            catch (RoomException error)
            {
                // the player's to fix (name taken), so no quiet fallback
                Role = SessionRole.None;
                _roomLock.Clear();
                SetStatus(SessionStatus.Failed, error.Message + ".");
            }
            catch (Exception error)
            {
                if (_disposed)
                {
                    return;
                }

                Debug.LogWarning($"[StepPlaza] Couldn't open an online room, starting a local game instead: {error}");
                Role = SessionRole.None;
                _busy = false;
                var note = $"No online room ({OnlineRooms.Describe(error)}).";
                if (hosting)
                {
                    StartHost(playerName, _config.DefaultPort, password, note);
                }
                else
                {
                    StartServer(_config.DefaultPort, password, note);
                }
            }
            finally
            {
                _busy = false;
            }
        }

        public void JoinRoom(string playerName, string roomName, string password)
        {
            if (!CanStart())
            {
                return;
            }

            Role = SessionRole.Client;
            SetPlayer(playerName, password);
            _clientRoom = roomName;
            _address = null;
            _wasConnected = false;
            ConnectClient(SessionStatus.Connecting, $"Looking for room \"{roomName}\"…");
        }

        // the host's local IPv4 addresses, for joining on the same network
        public static string LocalAddresses()
        {
            try
            {
                var addresses = Dns.GetHostEntry(Dns.GetHostName()).AddressList
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                    .Select(a => a.ToString())
                    .Distinct()
                    .ToList();
                return addresses.Count > 0 ? string.Join(" or ", addresses) : "127.0.0.1";
            }
            catch (SocketException)
            {
                return "127.0.0.1";
            }
        }

        // leaving on purpose, so no reconnect
        public void Leave()
        {
            _leaving = true;
            CancelReconnect();

            if (_network.IsListening)
            {
                _network.Shutdown();
            }
            else
            {
                ResetToOffline(string.Empty);
            }
        }

        public void Dispose()
        {
            _disposed = true;
            CancelReconnect();
            StopWorld();
            CloseRoom();

            if (_network == null)
            {
                return;
            }

            _network.OnClientConnectedCallback -= HandleClientConnected;
            _network.OnClientStopped -= HandleClientStopped;
            _network.OnServerStopped -= HandleServerStopped;
        }

        private string Target => _clientRoom != null ? $"room \"{_clientRoom}\"" : $"{_address}:{_port}";

        private bool CanStart() => !_busy && !_network.IsListening && !_network.ShutdownInProgress;

        private string RoomDetail(string roomName) => $"Room: {roomName}" + (_hasPassword ? " (password)" : " (open)");

        private string LocalDetail(ushort port, string note)
        {
            ShareText = LocalAddresses();
            var prefix = string.IsNullOrEmpty(note) ? string.Empty : note + " ";
            return prefix + $"Join by IP: {ShareText} (port {port})" + (_hasPassword ? ", password on" : string.Empty);
        }

        // the server side: who may come in
        private void Lock(string password)
        {
            _roomLock.Set(password);
            _hasPassword = _roomLock.HasPassword;
        }

        // the client side: what we send when connecting (the host's own player goes through the same check)
        private void SetPlayer(string playerName, string password)
        {
            PlayerName = playerName;
            _sentPassword = !string.IsNullOrEmpty(password);
            _network.NetworkConfig.ConnectionData = ConnectionPayload.Encode(playerName, password);
        }

        private void CloseRoom()
        {
            _rooms.Close();
            _roomLock.Clear();
            ShareText = null;
        }

        private void StartWorld()
        {
            StopWorld();
            _world = _createWorld();
            _world.Start();
        }

        private void StopWorld()
        {
            _world?.Dispose();
            _world = null;
        }

        private bool Finish(bool started, string onlineDetail, string failedDetail = "Could not start. Is the port already in use?")
        {
            if (started)
            {
                _leaving = false;
                SetStatus(SessionStatus.Online, onlineDetail);
                return true;
            }

            StopWorld();
            Role = SessionRole.None;
            _roomLock.Clear();
            ShareText = null;
            SetStatus(SessionStatus.Failed, failedDetail);
            return false;
        }

        private async void ConnectClient(SessionStatus status, string detail)
        {
            _leaving = false;
            SetStatus(status, detail);

            if (_clientRoom != null)
            {
                _busy = true;
                try
                {
                    // look the room up again every attempt: the old relay connection dies with the drop,
                    // and a host that restarted has a new one
                    var (data, locked) = await _rooms.JoinAsync(_clientRoom);
                    if (locked && !_wasConnected && !_sentPassword)
                    {
                        throw new RoomException("That room needs a password");
                    }

                    _transport.SetRelayServerData(data);
                }
                catch (Exception error)
                {
                    if (_disposed || _leaving)
                    {
                        return;
                    }

                    if (_wasConnected)
                    {
                        // the host may just be gone for a moment, keep trying like a normal drop
                        ScheduleReconnect();
                        return;
                    }

                    Role = SessionRole.None;
                    SetStatus(SessionStatus.Failed, $"Couldn't join: {OnlineRooms.Describe(error)}.");
                    return;
                }
                finally
                {
                    _busy = false;
                }

                if (_disposed || _leaving)
                {
                    return;
                }
            }
            else
            {
                _transport.SetConnectionData(_address, _port);
            }

            if (!_network.StartClient())
            {
                SetStatus(SessionStatus.Failed, $"Could not start a connection to {Target}.");
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (Role != SessionRole.Client || clientId != _network.LocalClientId)
            {
                return;
            }

            _wasConnected = true;
            ReconnectAttempt = 0;
            SetStatus(SessionStatus.Online, $"Connected to {Target}");
        }

        private void HandleClientStopped(bool wasHost)
        {
            if (wasHost || Role != SessionRole.Client)
            {
                return;
            }

            var reason = _network.DisconnectReason;
            if (_leaving)
            {
                ResetToOffline(string.Empty);
                return;
            }

            if (!_wasConnected)
            {
                // never got in (name taken, no server...), don't keep retrying
                Role = SessionRole.None;
                SetStatus(SessionStatus.Failed, string.IsNullOrEmpty(reason) ? $"No server found at {Target}." : reason);
                return;
            }

            ScheduleReconnect();
        }

        private void HandleServerStopped(bool wasHost)
        {
            StopWorld();
            CloseRoom();
            if (_leaving)
            {
                ResetToOffline(string.Empty);
                return;
            }

            Role = SessionRole.None;
            SetStatus(SessionStatus.Failed, "The server stopped.");
        }

        private async void ScheduleReconnect()
        {
            ReconnectAttempt++;
            if (ReconnectAttempt > _config.ReconnectAttempts)
            {
                Role = SessionRole.None;
                SetStatus(SessionStatus.Failed, "Lost connection to the server.");
                return;
            }

            SetStatus(SessionStatus.Reconnecting, $"Connection lost. Reconnecting (attempt {ReconnectAttempt}/{_config.ReconnectAttempts})…");

            CancelReconnect();
            _reconnectCancellation = new CancellationTokenSource();
            try
            {
                await Awaitable.WaitForSecondsAsync(_config.ReconnectIntervalSeconds, _reconnectCancellation.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (!_leaving && !_network.IsListening && !_network.ShutdownInProgress)
            {
                ConnectClient(SessionStatus.Reconnecting, $"Reconnecting (attempt {ReconnectAttempt}/{_config.ReconnectAttempts})…");
            }
        }

        private void CancelReconnect()
        {
            _reconnectCancellation?.Cancel();
            _reconnectCancellation?.Dispose();
            _reconnectCancellation = null;
        }

        private void ResetToOffline(string detail)
        {
            Role = SessionRole.None;
            ShareText = null;
            ReconnectAttempt = 0;
            _wasConnected = false;
            SetStatus(SessionStatus.Offline, detail);
        }

        private void SetStatus(SessionStatus status, string detail)
        {
            Status = status;
            StatusChanged?.Invoke(status, detail);
        }
    }
}
