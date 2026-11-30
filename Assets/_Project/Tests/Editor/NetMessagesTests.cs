using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using TrainSimulator.Network;

namespace TrainSimulator.Tests
{
    /// <summary>
    /// The custom network messages must come out of the wire exactly as they went in.
    /// </summary>
    public class NetMessagesTests
    {
        private static EnemySnapshot RoundTrip(EnemySnapshot value)
        {
            FastBufferWriter writer = new FastBufferWriter(256, Allocator.Temp, 65536);
            try
            {
                writer.WriteNetworkSerializable(in value);
                FastBufferReader reader = new FastBufferReader(writer, Allocator.Temp);
                try
                {
                    reader.ReadNetworkSerializable(out EnemySnapshot result);
                    return result;
                }
                finally
                {
                    reader.Dispose();
                }
            }
            finally
            {
                writer.Dispose();
            }
        }

        private static WorldFullState RoundTrip(WorldFullState value)
        {
            FastBufferWriter writer = new FastBufferWriter(256, Allocator.Temp, 65536);
            try
            {
                writer.WriteNetworkSerializable(in value);
                FastBufferReader reader = new FastBufferReader(writer, Allocator.Temp);
                try
                {
                    reader.ReadNetworkSerializable(out WorldFullState result);
                    return result;
                }
                finally
                {
                    reader.Dispose();
                }
            }
            finally
            {
                writer.Dispose();
            }
        }

        [Test]
        public void EnemySnapshot_RoundTrips()
        {
            EnemySnapshot sent = new EnemySnapshot
            {
                States = new[]
                {
                    new EnemyNetState { Id = 1, Position = new Vector3(6.5f, 0f, 120.25f), Yaw = 90f, Health = 80f, Moving = true, AttackSeq = 0 },
                    new EnemyNetState { Id = 7, Position = new Vector3(-9f, 1.5f, 131f), Yaw = 271.5f, Health = 12.5f, Moving = false, AttackSeq = 254 }
                }
            };

            EnemySnapshot received = RoundTrip(sent);

            Assert.AreEqual(2, received.States.Length);
            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual(sent.States[i].Id, received.States[i].Id);
                Assert.AreEqual(sent.States[i].Position, received.States[i].Position);
                Assert.AreEqual(sent.States[i].Yaw, received.States[i].Yaw);
                Assert.AreEqual(sent.States[i].Health, received.States[i].Health);
                Assert.AreEqual(sent.States[i].Moving, received.States[i].Moving);
                Assert.AreEqual(sent.States[i].AttackSeq, received.States[i].AttackSeq);
            }
        }

        [Test]
        public void EnemySnapshot_Empty_RoundTripsAsEmpty()
        {
            EnemySnapshot received = RoundTrip(new EnemySnapshot { States = new EnemyNetState[0] });
            Assert.IsNotNull(received.States);
            Assert.AreEqual(0, received.States.Length);

            // A default struct (null array) must not break either.
            received = RoundTrip(default(EnemySnapshot));
            Assert.IsNotNull(received.States);
            Assert.AreEqual(0, received.States.Length);
        }

        [Test]
        public void EnemySnapshot_ManyEnemies_GrowsTheBuffer()
        {
            EnemyNetState[] states = new EnemyNetState[60];
            for (int i = 0; i < states.Length; i++)
            {
                states[i] = new EnemyNetState { Id = i + 1, Position = new Vector3(i, 0f, i * 2f), Health = 80f - i };
            }

            EnemySnapshot received = RoundTrip(new EnemySnapshot { States = states });

            Assert.AreEqual(60, received.States.Length);
            Assert.AreEqual(60, received.States[59].Id);
            Assert.AreEqual(new Vector3(59f, 0f, 118f), received.States[59].Position);
        }

        [Test]
        public void WorldFullState_RoundTrips()
        {
            WorldFullState sent = new WorldFullState
            {
                DepletedNodeKeys = new[] { 12345, -987654, 0 },
                LootedChestKeys = new[] { 42 },
                BarricadeTiers = new byte[] { 0, 1, 2 },
                BarricadeHealth = new[] { 0f, 60f, 300f },
                BarricadeMaxHealth = new[] { 100f, 100f, 300f },
                SpikeIds = new[] { 3, 4 },
                SpikePositions = new[] { new Vector3(5f, 0f, 200f), new Vector3(-6f, 0f, 210f) },
                SpikeYaws = new[] { 15f, 180f },
                StationDay = 3,
                StationZ = 1524.75f,
                StationDocked = true
            };

            WorldFullState received = RoundTrip(sent);

            CollectionAssert.AreEqual(sent.DepletedNodeKeys, received.DepletedNodeKeys);
            CollectionAssert.AreEqual(sent.LootedChestKeys, received.LootedChestKeys);
            CollectionAssert.AreEqual(sent.BarricadeTiers, received.BarricadeTiers);
            CollectionAssert.AreEqual(sent.BarricadeHealth, received.BarricadeHealth);
            CollectionAssert.AreEqual(sent.BarricadeMaxHealth, received.BarricadeMaxHealth);
            CollectionAssert.AreEqual(sent.SpikeIds, received.SpikeIds);
            CollectionAssert.AreEqual(sent.SpikePositions, received.SpikePositions);
            CollectionAssert.AreEqual(sent.SpikeYaws, received.SpikeYaws);
            Assert.AreEqual(3, received.StationDay);
            Assert.AreEqual(1524.75f, received.StationZ);
            Assert.IsTrue(received.StationDocked);
        }

        [Test]
        public void WorldFullState_Default_RoundTripsWithEmptyArrays()
        {
            WorldFullState received = RoundTrip(default(WorldFullState));

            Assert.AreEqual(0, received.DepletedNodeKeys.Length);
            Assert.AreEqual(0, received.LootedChestKeys.Length);
            Assert.AreEqual(0, received.BarricadeTiers.Length);
            Assert.AreEqual(0, received.SpikeIds.Length);
            Assert.AreEqual(0, received.SpikePositions.Length);
            Assert.AreEqual(0, received.StationDay);
            Assert.IsFalse(received.StationDocked);
        }
    }
}
