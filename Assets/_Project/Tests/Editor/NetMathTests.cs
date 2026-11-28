using NUnit.Framework;
using UnityEngine;
using TrainSimulator.Network;

namespace TrainSimulator.Tests
{
    /// <summary>
    /// Pure maths behind the co-op sync: object keys, train smoothing on clients,
    /// train-relative player positions and the shared stockpile rules.
    /// </summary>
    public class NetMathTests
    {
        // ------------------------------------------------------------------
        // NetKeys
        // ------------------------------------------------------------------

        [Test]
        public void PositionKey_SamePosition_GivesSameKey()
        {
            Vector3 a = new Vector3(10.5f, 0f, 160f);
            Vector3 b = new Vector3(10.5f, 3f, 160f); // height is ignored
            Assert.AreEqual(NetKeys.PositionKey(a), NetKeys.PositionKey(b));
        }

        [Test]
        public void PositionKey_IgnoresSubCentimetreNoise()
        {
            Vector3 a = new Vector3(8.0f, 0f, 164.0f);
            Vector3 b = new Vector3(8.004f, 0f, 163.996f);
            Assert.AreEqual(NetKeys.PositionKey(a), NetKeys.PositionKey(b));
        }

        [Test]
        public void PositionKey_NeighbouringNodes_GetDifferentKeys()
        {
            // Layout of a Resource Clearing stop: nodes a few metres apart on both sides of the track.
            Vector3 center = new Vector3(10.5f, 0f, 160f);
            Vector3[] nodes =
            {
                center + new Vector3(-2.5f, 0f, -4f),
                center + new Vector3(2.8f, 0f, 4f),
                center + new Vector3(-2.0f, 0f, 6f),
                center + new Vector3(3.2f, 0f, -6f),
                center,
                new Vector3(-10.5f, 0f, 160f),
                new Vector3(10.5f, 0f, 420f)
            };

            for (int i = 0; i < nodes.Length; i++)
            {
                for (int j = i + 1; j < nodes.Length; j++)
                {
                    Assert.AreNotEqual(NetKeys.PositionKey(nodes[i]), NetKeys.PositionKey(nodes[j]),
                        $"nodes {i} and {j} collide");
                }
            }
        }

        // ------------------------------------------------------------------
        // TrainReplicaMotion
        // ------------------------------------------------------------------

        [Test]
        public void TrainReplica_FarFromServer_Snaps()
        {
            float next = TrainReplicaMotion.Step(0f, 500f, 0f, 0f, 0.016f);
            Assert.AreEqual(500f, next, 0.0001f);
        }

        [Test]
        public void TrainReplica_StoppedTrain_ConvergesOnServerPosition()
        {
            float z = 100f;
            const float serverZ = 102f;
            for (int i = 0; i < 300; i++)
            {
                z = TrainReplicaMotion.Step(z, serverZ, 0f, 0.5f, 1f / 60f);
            }
            Assert.AreEqual(serverZ, z, 0.01f);
        }

        [Test]
        public void TrainReplica_StoppedTrainAhead_IsPulledBack()
        {
            // The replica overshot the platform; once the host has stopped it must settle back.
            float z = 101f;
            for (int i = 0; i < 300; i++)
            {
                z = TrainReplicaMotion.Step(z, 100f, 0f, 0.5f, 1f / 60f);
            }
            Assert.AreEqual(100f, z, 0.01f);
        }

        [Test]
        public void TrainReplica_MovingTrain_NeverRollsBackwards()
        {
            // Replica is slightly ahead of the host while the train runs at full speed.
            float z = 50.8f;
            float previous = z;
            for (int i = 0; i < 120; i++)
            {
                z = TrainReplicaMotion.Step(z, 50f + i * (12.5f / 60f), 12.5f, 0f, 1f / 60f);
                Assert.GreaterOrEqual(z, previous, "train slid backwards on frame " + i);
                previous = z;
            }
        }

        [Test]
        public void TrainReplica_FollowsHostAtFullSpeed_WithSmallError()
        {
            // Host: 12.5 m/s, sampled 30 times a second. Client: 60 fps, samples arrive 50 ms late.
            const float speed = 12.5f;
            const float frame = 1f / 60f;
            const float latency = 0.05f;

            float replicaZ = 0f;
            float sampleZ = 0f;
            float sampleArrivedAt = 0f;
            float worstError = 0f;

            for (int f = 1; f <= 600; f++)
            {
                float now = f * frame;

                // A new sample arrives every other frame, describing where the host was `latency` ago.
                if (f % 2 == 0)
                {
                    sampleZ = speed * (now - latency);
                    sampleArrivedAt = now;
                }

                replicaZ = TrainReplicaMotion.Step(replicaZ, sampleZ, speed, now - sampleArrivedAt, frame);

                if (f > 120) // after settling
                {
                    float hostZNow = speed * now;
                    worstError = Mathf.Max(worstError, Mathf.Abs(hostZNow - replicaZ));
                }
            }

            // Only the network delay itself remains: speed * latency = 0.625 m.
            Assert.Less(worstError, 0.75f);
        }

        // ------------------------------------------------------------------
        // PlayerNetPose
        // ------------------------------------------------------------------

        [Test]
        public void PlayerPose_OffTrain_IsPlainWorldPosition()
        {
            Vector3 world = new Vector3(12f, 0.1f, 340f);
            Vector3 train = new Vector3(0f, 0f, 300f);
            Vector3 encoded = PlayerNetPose.Encode(world, train, false);
            Assert.AreEqual(world, encoded);
            Assert.AreEqual(world, PlayerNetPose.Decode(encoded, train, false));
        }

        [Test]
        public void PlayerPose_OnTrain_RoundTrips()
        {
            Vector3 world = new Vector3(0.4f, 1.35f, 296.5f);
            Vector3 train = new Vector3(0f, 0f, 300f);
            Vector3 decoded = PlayerNetPose.Decode(PlayerNetPose.Encode(world, train, true), train, true);
            Assert.AreEqual(world.x, decoded.x, 0.0001f);
            Assert.AreEqual(world.y, decoded.y, 0.0001f);
            Assert.AreEqual(world.z, decoded.z, 0.0001f);
        }

        [Test]
        public void PlayerPose_OnTrain_RidesWithTheLocalTrain()
        {
            // The owner stood 3.5 m behind the train origin. On another machine the train replica
            // is 0.6 m behind the host's train; the remote body must still be 3.5 m behind *that* train.
            Vector3 ownerTrain = new Vector3(0f, 0f, 300f);
            Vector3 ownerWorld = new Vector3(0.4f, 1.35f, 296.5f);
            Vector3 encoded = PlayerNetPose.Encode(ownerWorld, ownerTrain, true);

            Vector3 remoteTrain = new Vector3(0f, 0f, 299.4f);
            Vector3 remoteWorld = PlayerNetPose.Decode(encoded, remoteTrain, true);

            Assert.AreEqual(-3.5f, remoteWorld.z - remoteTrain.z, 0.0001f);
            Assert.AreEqual(ownerWorld.x, remoteWorld.x, 0.0001f);
        }

        // ------------------------------------------------------------------
        // SharedStockpileMath
        // ------------------------------------------------------------------

        [TestCase(100, 50, 45, 0)]  // stockpile already covers the cost
        [TestCase(100, 30, 45, 15)] // pays exactly what is missing
        [TestCase(10, 30, 45, 10)]  // pays everything they carry
        [TestCase(0, 0, 45, 0)]     // carries nothing
        [TestCase(100, 0, 45, 45)]  // empty stockpile
        public void Stockpile_Contribution(int playerHas, int sharedHas, int cost, int expected)
        {
            Assert.AreEqual(expected, SharedStockpileMath.ComputeContribution(playerHas, sharedHas, cost));
        }

        [Test]
        public void Stockpile_CanAfford_NeedsBothResources()
        {
            Assert.IsTrue(SharedStockpileMath.CanAfford(45, 15, 45, 15));
            Assert.IsFalse(SharedStockpileMath.CanAfford(44, 15, 45, 15));
            Assert.IsFalse(SharedStockpileMath.CanAfford(45, 14, 45, 15));
        }
    }
}
