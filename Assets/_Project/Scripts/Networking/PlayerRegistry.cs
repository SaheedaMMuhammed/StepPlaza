using System;
using System.Collections.Generic;
using StepPlaza.Core;
using Unity.Netcode;

namespace StepPlaza.Networking
{
    // Syncs every player's record to all clients and turns list changes into
    // joined / left / updated events for the UI. Server writes, clients only read.
    public sealed class PlayerRegistry : NetworkBehaviour
    {
        private readonly Dictionary<string, NetPlayerState> _known = new();
        private NetworkList<NetPlayerState> _players;

        // isReturning = this client has seen them before
        public event Action<NetPlayerState, bool> PlayerJoined;

        // record stays in Players
        public event Action<NetPlayerState> PlayerLeft;

        public event Action RosterChanged;

        public IReadOnlyCollection<NetPlayerState> Players => _known.Values;

        public bool TryGetPlayer(string playerId, out NetPlayerState state) => _known.TryGetValue(playerId, out state);

        private void Awake() => _players = new NetworkList<NetPlayerState>();

        public override void OnNetworkSpawn()
        {
            _players.OnListChanged += HandleListChanged;
            RebuildCache();
        }

        public override void OnNetworkDespawn()
        {
            _players.OnListChanged -= HandleListChanged;
            _known.Clear();
            RosterChanged?.Invoke();
        }

        // server only
        public void ServerPublish(PlayerProfile profile)
        {
            if (!IsServer)
            {
                throw new InvalidOperationException($"{nameof(ServerPublish)} may only be called on the server.");
            }

            var state = NetPlayerState.FromProfile(profile);
            for (var i = 0; i < _players.Count; i++)
            {
                if (_players[i].PlayerId.Equals(state.PlayerId))
                {
                    if (!_players[i].Equals(state))
                    {
                        _players[i] = state;
                    }

                    return;
                }
            }

            _players.Add(state);
        }

        private void HandleListChanged(NetworkListEvent<NetPlayerState> change)
        {
            switch (change.Type)
            {
                case NetworkListEvent<NetPlayerState>.EventType.Add:
                case NetworkListEvent<NetPlayerState>.EventType.Insert:
                case NetworkListEvent<NetPlayerState>.EventType.Value:
                    Apply(change.Value);
                    break;
                default:
                    RebuildCache();
                    break;
            }
        }

        private void Apply(NetPlayerState state)
        {
            var id = state.Id;
            var seenBefore = _known.TryGetValue(id, out var previous);
            _known[id] = state;

            var wasOnline = seenBefore && previous.IsOnline;
            if (state.IsOnline && !wasOnline)
            {
                PlayerJoined?.Invoke(state, seenBefore);
            }
            else if (!state.IsOnline && wasOnline)
            {
                PlayerLeft?.Invoke(state);
            }

            RosterChanged?.Invoke();
        }

        // full re-read without join/leave events (initial sync, clear)
        private void RebuildCache()
        {
            _known.Clear();
            foreach (var state in _players)
            {
                _known[state.Id] = state;
            }

            RosterChanged?.Invoke();
        }
    }
}
