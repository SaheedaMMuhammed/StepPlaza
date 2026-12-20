using Unity.Netcode;
using UnityEngine;
using UnityEngine.Pool;

namespace StepPlaza.Networking
{
    // Reuses copies of one network prefab instead of Instantiate / Destroy on every spawn.
    // It's registered as Netcode's prefab handler, so it works on both sides: the server takes coins
    // from it, and when a coin is despawned every client hides its copy and keeps it for the next spawn.
    public sealed class NetworkObjectPool : INetworkPrefabInstanceHandler
    {
        private readonly NetworkObject _prefab;
        private readonly ObjectPool<NetworkObject> _pool;
        private readonly string _rootName;
        private Transform _root;

        // Every copy lives under one plain "PointsPool" GameObject, only to keep the Hierarchy tidy.
        // Netcode normally only allows network objects under other network objects, so each copy has
        // AutoObjectParentSync turned off: the parent is local-only, never checked or sent, and spawn
        // positions are always synced in world space. The parent is set once per copy when it's created,
        // so reusing a copy costs exactly what it did before.
        // No prewarm: in the Editor, Netcode's play mode scene pass marks any copy that already
        // exists as "in-scene placed". The pool fills up with the first spawns and reuses them after that.
        public NetworkObjectPool(NetworkObject prefab, int expectedSize, string rootName = "PointsPool")
        {
            _prefab = prefab;
            _rootName = rootName;
            _pool = new ObjectPool<NetworkObject>(
                createFunc: Create,
                actionOnRelease: item => item.gameObject.SetActive(false),
                actionOnDestroy: item =>
                {
                    if (item != null)
                    {
                        Object.Destroy(item.gameObject);
                    }
                },
                collectionCheck: false,
                defaultCapacity: Mathf.Max(1, expectedSize));
        }

        public int CountAll => _pool.CountAll;
        public int CountInactive => _pool.CountInactive;

        // the Hierarchy folder for the copies, made on first use (null until then)
        public Transform Root => _root;

        // Netcode calls this on clients when the server spawns one, and on the server through InstantiateAndSpawn
        public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation)
        {
            var item = _pool.Get();
            // move before showing it, so it never flashes at its old spot
            item.transform.SetPositionAndRotation(position, rotation);
            item.gameObject.SetActive(true);
            return item;
        }

        // Netcode calls this instead of destroying when the object is despawned
        public void Destroy(NetworkObject networkObject) => _pool.Release(networkObject);

        // destroys the spare copies (the ones in use are cleaned up by Netcode / the scene)
        public void Clear() => _pool.Clear();

        private NetworkObject Create()
        {
            var item = Object.Instantiate(_prefab);
            item.gameObject.SetActive(false);
            // must be off before the parent changes, otherwise Netcode reverts it and logs an error
            item.AutoObjectParentSync = false;
            item.transform.SetParent(GetRoot(), worldPositionStays: false);
            return item;
        }

        // at the origin with no rotation or scale, so local and world positions are the same
        private Transform GetRoot()
        {
            if (_root == null)
            {
                _root = new GameObject(_rootName).transform;
            }

            return _root;
        }
    }
}
