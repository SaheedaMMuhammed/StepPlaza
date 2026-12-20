using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using StepPlaza.Core;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace StepPlaza.Networking
{
    // a problem the player can fix (name taken, no such room), shown as is
    public sealed class RoomException : Exception
    {
        public RoomException(string message) : base(message)
        {
        }
    }

    // Online rooms that players find by name, over the internet with no IP or port forwarding.
    // - Relay carries the game traffic (everyone connects out to Unity's relay server).
    // - Lobby is the room list: the host lists "Sam's Plaza" with the Relay join code attached,
    //   and a joiner looks the room up by name to get the code. Players never see the code.
    // The password isn't stored online at all, the game server checks it when you connect (RoomLock).
    // Unity services need a signed-in player, so we sign in anonymously. Each running copy of the game
    // uses its own sign-in profile, so two windows on one PC count as two different players.
    public sealed class OnlineRooms : IDisposable
    {
        // encrypted UDP, the normal choice for desktop builds
        private const string ConnectionType = "dtls";
        private const string RoomKeyField = "room";
        private const string JoinCodeField = "code";
        private const string LockedField = "locked";
        // Lobby hides a room that hasn't sent a heartbeat for 30 s
        private const float HeartbeatSeconds = 15f;

        private static readonly string Profile = "sp" + Guid.NewGuid().ToString("N").Substring(0, 16);

        private string _lobbyId;
        private CancellationTokenSource _heartbeat;

        // host / server: list the room and get the relay data to start the game with
        public async Task<RelayServerData> OpenAsync(string roomName, bool hasPassword, int maxConnections)
        {
            await SignInAsync();
            if (await FindAsync(roomName) != null)
            {
                throw new RoomException($"A room called \"{roomName}\" is already open. Pick another room name");
            }

            var allocation = await RelayService.Instance.CreateAllocationAsync(Math.Max(1, maxConnections));
            var joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            var options = new CreateLobbyOptions
            {
                IsPrivate = false,
                Data = new Dictionary<string, DataObject>
                {
                    // indexed so we can search for it, lower case so the name isn't case sensitive
                    [RoomKeyField] = new(DataObject.VisibilityOptions.Public, RoomRules.ToKey(roomName), DataObject.IndexOptions.S1),
                    [JoinCodeField] = new(DataObject.VisibilityOptions.Public, joinCode),
                    [LockedField] = new(DataObject.VisibilityOptions.Public, hasPassword ? "1" : "0")
                }
            };

            // only the host is ever a lobby member, players join the game itself, not the lobby
            var lobby = await LobbyService.Instance.CreateLobbyAsync(roomName, Math.Max(2, maxConnections + 1), options);
            _lobbyId = lobby.Id;
            KeepAlive(_lobbyId);
            return allocation.ToRelayServerData(ConnectionType);
        }

        // joiner: find the room by name and connect to its relay
        public async Task<(RelayServerData Data, bool Locked)> JoinAsync(string roomName)
        {
            await SignInAsync();
            var lobby = await FindAsync(roomName);
            if (lobby == null || !lobby.Data.TryGetValue(JoinCodeField, out var code))
            {
                throw new RoomException($"No open room called \"{roomName}\". Check the name, or the host may have left");
            }

            var locked = lobby.Data.TryGetValue(LockedField, out var flag) && flag.Value == "1";
            var allocation = await RelayService.Instance.JoinAllocationAsync(code.Value);
            return (allocation.ToRelayServerData(ConnectionType), locked);
        }

        // take the room off the list (host left / server stopped)
        public async void Close()
        {
            StopKeepAlive();
            var lobbyId = _lobbyId;
            _lobbyId = null;
            if (lobbyId == null)
            {
                return;
            }

            try
            {
                await LobbyService.Instance.DeleteLobbyAsync(lobbyId);
            }
            catch (Exception error)
            {
                // not a big deal, it drops off the list by itself 30 s after the heartbeat stops
                Debug.LogWarning($"[StepPlaza] Couldn't remove the room from the list: {error.Message}");
            }
        }

        public void Dispose() => Close();

        // short reason for the menu / banner
        public static string Describe(Exception error) => error switch
        {
            RoomException room => room.Message,
            RelayServiceException { Reason: RelayExceptionReason.JoinCodeNotFound } => "That room has closed",
            RelayServiceException relay => $"Relay error: {relay.Reason}",
            LobbyServiceException lobby => $"Lobby error: {lobby.Reason}",
            AuthenticationException => "Couldn't sign in to Unity services",
            RequestFailedException => "No connection to Unity services (offline?)",
            ServicesInitializationException => "Unity services aren't set up for this project",
            _ => error.Message
        };

        private static async Task<Lobby> FindAsync(string roomName)
        {
            var response = await LobbyService.Instance.QueryLobbiesAsync(new QueryLobbiesOptions
            {
                Count = 1,
                Filters = new List<QueryFilter>
                {
                    new(QueryFilter.FieldOptions.S1, RoomRules.ToKey(roomName), QueryFilter.OpOptions.EQ)
                }
            });

            return response.Results.Count > 0 ? response.Results[0] : null;
        }

        private async void KeepAlive(string lobbyId)
        {
            StopKeepAlive();
            _heartbeat = new CancellationTokenSource();
            var token = _heartbeat.Token;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Awaitable.WaitForSecondsAsync(HeartbeatSeconds, token);
                    await LobbyService.Instance.SendHeartbeatPingAsync(lobbyId);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception error)
                {
                    // one missed ping is fine, keep going
                    Debug.LogWarning($"[StepPlaza] Room heartbeat failed: {error.Message}");
                }
            }
        }

        private void StopKeepAlive()
        {
            _heartbeat?.Cancel();
            _heartbeat?.Dispose();
            _heartbeat = null;
        }

        private static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(Profile));
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }
    }
}
