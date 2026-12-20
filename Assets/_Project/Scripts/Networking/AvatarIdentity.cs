using System;
using Unity.Collections;
using Unity.Netcode;

namespace StepPlaza.Networking
{
    // name, colour and the weekly crown, set by the server
    public struct AvatarIdentity : INetworkSerializable, IEquatable<AvatarIdentity>
    {
        public FixedString64Bytes PlayerId;
        public FixedString64Bytes DisplayName;
        public int ColorIndex;
        public bool IsChampion;

        public bool IsAssigned => PlayerId.Length > 0;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref PlayerId);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref ColorIndex);
            serializer.SerializeValue(ref IsChampion);
        }

        public bool Equals(AvatarIdentity other) =>
            PlayerId.Equals(other.PlayerId) && DisplayName.Equals(other.DisplayName) && ColorIndex == other.ColorIndex
            && IsChampion == other.IsChampion;

        public override bool Equals(object obj) => obj is AvatarIdentity other && Equals(other);

        public override int GetHashCode() => PlayerId.GetHashCode();
    }
}
