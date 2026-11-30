using Unity.Netcode;
using UnityEngine;

namespace TrainSimulator.Network
{
    /// <summary>One host-run enemy as seen by clients.</summary>
    public struct EnemyNetState : INetworkSerializable
    {
        public int Id;
        public Vector3 Position;
        public float Yaw;
        public float Health;
        public bool Moving;
        public byte AttackSeq;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref Health);
            serializer.SerializeValue(ref Moving);
            serializer.SerializeValue(ref AttackSeq);
        }
    }

    /// <summary>All living host-run enemies at one moment. Enemies missing from it no longer exist.</summary>
    public struct EnemySnapshot : INetworkSerializable
    {
        public EnemyNetState[] States;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            int count = States != null ? States.Length : 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader)
            {
                States = new EnemyNetState[Mathf.Max(0, count)];
            }
            for (int i = 0; i < count; i++)
            {
                States[i].NetworkSerialize(serializer);
            }
        }
    }

    /// <summary>
    /// Everything about the shared world that is not already carried by NetworkVariables,
    /// sent once to a player who joins a running session.
    /// </summary>
    public struct WorldFullState : INetworkSerializable
    {
        public int[] DepletedNodeKeys;
        public int[] LootedChestKeys;

        public byte[] BarricadeTiers;
        public float[] BarricadeHealth;
        public float[] BarricadeMaxHealth;

        public int[] SpikeIds;
        public Vector3[] SpikePositions;
        public float[] SpikeYaws;

        public int StationDay;
        public float StationZ;
        public bool StationDocked;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            SerializeInts(serializer, ref DepletedNodeKeys);
            SerializeInts(serializer, ref LootedChestKeys);

            SerializeBytes(serializer, ref BarricadeTiers);
            SerializeFloats(serializer, ref BarricadeHealth);
            SerializeFloats(serializer, ref BarricadeMaxHealth);

            SerializeInts(serializer, ref SpikeIds);
            SerializeVectors(serializer, ref SpikePositions);
            SerializeFloats(serializer, ref SpikeYaws);

            serializer.SerializeValue(ref StationDay);
            serializer.SerializeValue(ref StationZ);
            serializer.SerializeValue(ref StationDocked);
        }

        // Arrays are written element by element (length first) so only the most basic
        // serializer calls are used.
        private static void SerializeInts<T>(BufferSerializer<T> serializer, ref int[] values) where T : IReaderWriter
        {
            int count = values != null ? values.Length : 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader) values = new int[Mathf.Max(0, count)];
            for (int i = 0; i < count; i++) serializer.SerializeValue(ref values[i]);
        }

        private static void SerializeFloats<T>(BufferSerializer<T> serializer, ref float[] values) where T : IReaderWriter
        {
            int count = values != null ? values.Length : 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader) values = new float[Mathf.Max(0, count)];
            for (int i = 0; i < count; i++) serializer.SerializeValue(ref values[i]);
        }

        private static void SerializeBytes<T>(BufferSerializer<T> serializer, ref byte[] values) where T : IReaderWriter
        {
            int count = values != null ? values.Length : 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader) values = new byte[Mathf.Max(0, count)];
            for (int i = 0; i < count; i++) serializer.SerializeValue(ref values[i]);
        }

        private static void SerializeVectors<T>(BufferSerializer<T> serializer, ref Vector3[] values) where T : IReaderWriter
        {
            int count = values != null ? values.Length : 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader) values = new Vector3[Mathf.Max(0, count)];
            for (int i = 0; i < count; i++) serializer.SerializeValue(ref values[i]);
        }
    }
}
