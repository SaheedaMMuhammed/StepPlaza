using System;
using System.Collections.Generic;
using StepPlaza.Core;
using Unity.Netcode;
using UnityEngine;

namespace StepPlaza.Networking
{
    // sent to a player when they join (new or returning + their stats)
    public readonly struct WelcomeMessage
    {
        public WelcomeMessage(bool isReturning, int lifetimeSteps, int coins, int streakDays, Badge badges)
        {
            IsReturning = isReturning;
            LifetimeSteps = lifetimeSteps;
            Coins = coins;
            StreakDays = streakDays;
            Badges = badges;
        }

        public bool IsReturning { get; }
        public int LifetimeSteps { get; }
        public int Coins { get; }
        public int StreakDays { get; }
        public Badge Badges { get; }
    }

    // Root of the player prefab. Holds the identity and raises spawn events,
    // so the camera and nameplates don't need to search the scene.
    [RequireComponent(typeof(PlayerMotor), typeof(PlayerActivity))]
    public sealed class PlayerAvatar : NetworkBehaviour
    {
        private static readonly HashSet<PlayerAvatar> ActiveAvatars = new();

        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerActivity activity;

        private readonly NetworkVariable<AvatarIdentity> _identity = new();

        // our own avatar
        public static event Action<PlayerAvatar> LocalAvatarSpawned;

        public static event Action<PlayerAvatar> AnySpawned;

        public static event Action<PlayerAvatar> AnyDespawned;

        public static IReadOnlyCollection<PlayerAvatar> Active => ActiveAvatars;

        public event Action<AvatarIdentity> IdentityChanged;

        // owner only
        public event Action<WelcomeMessage> Welcomed;

        public AvatarIdentity Identity => _identity.Value;

        public override void OnNetworkSpawn()
        {
            ActiveAvatars.Add(this);
            _identity.OnValueChanged += HandleIdentityChanged;

            // late joiners get the identity with the spawn and no change event fires for that,
            // so raise it once here
            if (_identity.Value.IsAssigned)
            {
                IdentityChanged?.Invoke(_identity.Value);
            }

            AnySpawned?.Invoke(this);

            if (IsOwner)
            {
                LocalAvatarSpawned?.Invoke(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            ActiveAvatars.Remove(this);
            _identity.OnValueChanged -= HandleIdentityChanged;
            AnyDespawned?.Invoke(this);
        }

        // server only
        public void ServerAssign(PlayerProfile profile, IPlayerActivitySink sink, bool isReturning)
        {
            if (!IsServer)
            {
                throw new InvalidOperationException($"{nameof(ServerAssign)} may only be called on the server.");
            }

            _identity.Value = new AvatarIdentity
            {
                PlayerId = profile.Id,
                DisplayName = profile.DisplayName,
                ColorIndex = profile.ColorIndex,
                IsChampion = profile.IsChampion
            };
            activity.ServerBegin(profile.Id, sink);
            WelcomeRpc(isReturning, profile.TotalSteps, profile.CoinsCollected, profile.StreakDays, (int)profile.Badges);
        }

        // server only, crown on / off
        public void ServerSetChampion(bool isChampion)
        {
            if (!IsServer || _identity.Value.IsChampion == isChampion)
            {
                return;
            }

            var identity = _identity.Value;
            identity.IsChampion = isChampion;
            _identity.Value = identity;
        }

        // owner only
        public void BindInput(IPlayerInput input)
        {
            motor.Bind(input);
            activity.BindInput(input);
        }

        public void UnbindInput()
        {
            motor.Unbind();
            activity.UnbindInput();
        }

        [Rpc(SendTo.Owner)]
        private void WelcomeRpc(bool isReturning, int lifetimeSteps, int coins, int streakDays, int badges) =>
            Welcomed?.Invoke(new WelcomeMessage(isReturning, lifetimeSteps, coins, streakDays, (Badge)badges));

        private void HandleIdentityChanged(AvatarIdentity previous, AvatarIdentity current) => IdentityChanged?.Invoke(current);

        private void Reset()
        {
            motor = GetComponent<PlayerMotor>();
            activity = GetComponent<PlayerActivity>();
        }
    }
}
