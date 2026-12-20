using System;
using System.Collections.Generic;
using System.Threading;
using StepPlaza.Core;
using Unity.Netcode;
using UnityEngine;

namespace StepPlaza.Networking
{
    public interface ICoinCollector
    {
        void CollectCoin(string playerId, Vector3 position);
    }

    // Server only. Keeps the coins spread around the plaza, checks pickups and respawns them.
    // Clients just see the coin objects. Coins come from a pool on every machine (see NetworkObjectPool),
    // so picking one up and respawning it never instantiates or destroys anything.
    public sealed class CoinField : NetworkBehaviour
    {
        private const float CoinHeight = 0.8f;
        private const float MinCoinSpacing = 2f;
        private const int MaxPlacementAttempts = 20;

        [SerializeField] private GameConfig config;
        [SerializeField] private NetworkObject coinPrefab;

        private readonly List<NetworkObject> _coins = new();
        private ICoinCollector _collector;
        private NetworkObjectPool _pool;
        private NetworkManager _poolOwner;
        private CancellationTokenSource _respawns;

        // for the play mode check / debugging
        public NetworkObjectPool Pool => _pool;

        // Called once at startup by the bootstrap, on every build (server, host and client),
        // before any connection, so a client's very first coins are already handled by the pool.
        public void UsePool(NetworkManager network)
        {
            _poolOwner = network;
            _pool = new NetworkObjectPool(coinPrefab, config.CoinCount);
            network.PrefabHandler.AddHandler(coinPrefab, _pool);
        }

        public void ServerBind(ICoinCollector collector) => _collector = collector;

        public void ServerUnbind() => _collector = null;

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            _respawns = new CancellationTokenSource();
            for (var i = 0; i < config.CoinCount; i++)
            {
                SpawnCoin();
            }
        }

        public override void OnNetworkDespawn()
        {
            // the coins themselves go back to the pool through the prefab handler
            _respawns?.Cancel();
            _respawns?.Dispose();
            _respawns = null;
            _coins.Clear();
        }

        public override void OnDestroy()
        {
            if (_poolOwner != null)
            {
                _poolOwner.PrefabHandler.RemoveHandler(coinPrefab);
            }

            _pool?.Clear();
            base.OnDestroy();
        }

        // Players move every frame, so pickups are a distance check here (a dozen coins, a few players).
        // Everything that follows a pickup (points, toast, sparkle) is events.
        private void Update()
        {
            if (!IsSpawned || !IsServer || _collector == null)
            {
                return;
            }

            CollectTouchedCoins();
        }

        private void CollectTouchedCoins()
        {
            var radiusSqr = config.CoinPickupRadius * config.CoinPickupRadius;
            for (var i = _coins.Count - 1; i >= 0; i--)
            {
                var coin = _coins[i];
                var coinPosition = coin.transform.position;

                foreach (var avatar in PlayerAvatar.Active)
                {
                    if (!avatar.Identity.IsAssigned)
                    {
                        continue;
                    }

                    var offset = avatar.transform.position - coinPosition;
                    offset.y = 0f;
                    if (offset.sqrMagnitude > radiusSqr)
                    {
                        continue;
                    }

                    _coins.RemoveAt(i);
                    // back to the pool on the server and on every client
                    coin.Despawn();
                    RespawnLater(_respawns.Token);
                    _collector.CollectCoin(avatar.Identity.PlayerId.ToString(), coinPosition);
                    break;
                }
            }
        }

        private async void RespawnLater(CancellationToken token)
        {
            try
            {
                await Awaitable.WaitForSecondsAsync(config.CoinRespawnSeconds, token);
                if (IsSpawned && IsServer)
                {
                    SpawnCoin();
                }
            }
            catch (OperationCanceledException)
            {
                // server stopped, nothing to respawn
            }
        }

        private void SpawnCoin()
        {
            // goes through the prefab handler, so this takes a coin from the pool
            var coin = NetworkManager.SpawnManager.InstantiateAndSpawn(
                coinPrefab, destroyWithScene: true, position: PickCoinPosition(), rotation: Quaternion.identity);
            _coins.Add(coin);
        }
        private Vector3 PickCoinPosition()
        {
            var candidate = Vector3.zero;
            for (var attempt = 0; attempt < MaxPlacementAttempts; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var distance = UnityEngine.Random.Range(config.CoinInnerRadius, config.CoinOuterRadius);
                candidate = new Vector3(Mathf.Cos(angle) * distance, CoinHeight, Mathf.Sin(angle) * distance);
                if (IsFarFromOtherCoins(candidate))
                {
                    break;
                }
            }

            return candidate;
        }

        private bool IsFarFromOtherCoins(Vector3 point)
        {
            foreach (var coin in _coins)
            {
                if ((coin.transform.position - point).sqrMagnitude < MinCoinSpacing * MinCoinSpacing)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
