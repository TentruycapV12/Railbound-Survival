using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using TrainSimulator.AI;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;
using TrainSimulator.Train;
using TrainSimulator.World;
using Object = UnityEngine.Object;

namespace TrainSimulator.Tests
{
    /// <summary>
    /// Plays the real game scene as a host (no second player, no Relay) and drives every shared
    /// system through the same requests a client would send. It proves the scene, the player
    /// prefab and the network code work together inside the engine.
    ///
    /// It does not prove what a second machine sees: that needs two running game instances.
    /// </summary>
    public class CoopHostSmokeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Stage1_TrainPrototype.unity";
        private const ushort TestPort = 47811;

        private static readonly List<string> problems = new List<string>();

        private static void RecordLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception)
            {
                problems.Add("EXCEPTION: " + condition + "\n" + stackTrace);
            }
            else if (type == LogType.Error &&
                     (condition.Contains("Netcode") || condition.Contains("NetworkObject") ||
                      condition.Contains("NetworkVariable") || condition.Contains("Rpc") ||
                      condition.Contains("NetworkBehaviour") || condition.Contains("NetworkManager")))
            {
                problems.Add("NETWORK ERROR: " + condition);
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Assert.Fail("Timed out after " + timeoutSeconds + "s waiting for: " + what);
                }
                yield return null;
            }
        }

        private static IEnumerator WaitFrames(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator HostSession_RunsEverySharedSystem()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            yield return new EnterPlayMode();

            // Entering play mode reloads the scripting domain, which wipes this method's local
            // state. Everything that needs locals therefore lives in a separate routine that
            // only starts once play mode is running.
            yield return RunHostSession();

            yield return new ExitPlayMode();
        }

        private static IEnumerator RunHostSession()
        {
            // Unrelated services (Relay sign-in) may log errors without a linked cloud project;
            // this test judges exceptions and network errors itself.
            LogAssert.ignoreFailingMessages = true;
            problems.Clear();
            Application.logMessageReceived += RecordLog;

            yield return WaitFrames(5);

            // ---------------- Lobby: the shared world is frozen ----------------
            NetworkManager nm = NetworkManager.Singleton;
            Assert.IsNotNull(nm, "The scene has no NetworkManager.");
            Assert.IsTrue(NetSession.IsInLobby, "Before hosting the game must be in the lobby.");

            TimeManager clock = Object.FindAnyObjectByType<TimeManager>();
            TrainController train = Object.FindAnyObjectByType<TrainController>();
            Assert.IsNotNull(clock, "TimeManager missing from scene.");
            Assert.IsNotNull(train, "TrainController missing from scene.");

            float lobbyTimer = clock.PhaseTimer;
            float lobbyZ = train.transform.position.z;
            yield return WaitFrames(30);
            Assert.AreEqual(lobbyTimer, clock.PhaseTimer, 0.0001f, "The clock must not run in the lobby.");
            Assert.AreEqual(lobbyZ, train.transform.position.z, 0.0001f, "The train must not move in the lobby.");

            // ---------------- Host ----------------
            UnityTransport transport = nm.GetComponent<UnityTransport>();
            Assert.IsNotNull(transport, "NetworkManager has no UnityTransport.");
            transport.SetConnectionData("127.0.0.1", TestPort);

            Assert.IsTrue(nm.StartHost(), "StartHost failed.");
            Assert.IsFalse(NetSession.IsInLobby);
            Assert.IsTrue(NetSession.IsServer);
            Assert.IsTrue(NetSession.IsAuthority);
            Assert.IsFalse(NetSession.IsReplica);

            yield return WaitUntil(() => NetSession.Ready, 10f, "the shared network object to spawn");
            yield return WaitUntil(() => nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 10f,
                "the host's player to spawn");
            yield return WaitUntil(() => NetSession.LocalInventory != null, 10f, "the local inventory to be bound");
            yield return WaitFrames(10);

            SharedTrainNetworkManager shared = NetSession.Shared;
            Inventory bag = NetSession.LocalInventory;
            NetworkObject player = nm.LocalClient.PlayerObject;
            TrainStats stats = train.Stats;

            Assert.AreEqual(1, shared.ConnectedPlayerCount.Value, "One player (the host) is connected.");
            Assert.AreSame(bag, player.GetComponent<Inventory>(), "The HUD inventory is the spawned player's.");
            Assert.Less(Vector3.Distance(player.transform.position, train.transform.position), 40f,
                "The player spawns on the train.");

            PlayerStats playerStats = player.GetComponent<PlayerStats>();
            Assert.IsTrue(playerStats.enabled, "The owner simulates its own survival stats.");
            CollectionAssert.Contains(PlayerRegistry.All, playerStats, "Enemies can find the player.");

            // ---------------- Clock ----------------
            float hostTimer = clock.PhaseTimer;
            yield return WaitUntil(() => clock.PhaseTimer > hostTimer + 0.2f, 10f, "the clock to run once hosting");
            yield return WaitUntil(() => Mathf.Abs(shared.PhaseTimer.Value - clock.PhaseTimer) < 1.0f, 5f,
                "the published clock to follow the host clock");
            Assert.AreEqual(clock.CurrentDay, shared.SyncedDay.Value);
            Assert.AreEqual(clock.IsNight, shared.IsNight.Value);

            // ---------------- Train: throttle request -> motion -> published state ----------------
            Assert.Greater(stats.Fuel, 0f, "The train starts with fuel.");
            float startZ = train.transform.position.z;
            shared.RequestCycleThrottleServerRpc();
            yield return WaitUntil(() => train.CurrentThrottle != ThrottleLevel.Stop, 3f, "the throttle to leave STOP");
            yield return WaitUntil(() => train.transform.position.z > startZ + 0.5f, 15f, "the train to roll forward");
            yield return WaitFrames(3);
            Assert.AreEqual(train.transform.position.z, shared.TrainZ.Value, 1.0f, "Published train position follows the train.");
            Assert.AreEqual((int)train.CurrentThrottle, shared.Throttle.Value);
            Assert.Greater(shared.TrainSpeed.Value, 0f);

            // Stop again so the rest of the test runs on a parked train.
            train.SetThrottle(ThrottleLevel.Stop);
            yield return WaitUntil(() => !train.IsMoving, 15f, "the train to stop");

            // ---------------- Fuel ----------------
            float fuelBefore = stats.Fuel;
            shared.RequestAddFuelServerRpc((int)ResourceType.Coal);
            yield return WaitFrames(2);
            Assert.Greater(stats.Fuel, fuelBefore, "Loading coal raises the fuel.");
            yield return WaitUntil(() => Mathf.Abs(shared.Fuel.Value - stats.Fuel) < 0.2f, 3f, "published fuel to follow");

            // ---------------- Pressure valve ----------------
            stats.ApplyNetworkState(stats.Fuel, 90f, stats.Durability);
            shared.RequestReleasePressureServerRpc();
            yield return WaitFrames(2);
            Assert.Less(stats.Pressure, 90f, "Releasing steam lowers the pressure.");

            // ---------------- Hull repair ----------------
            stats.ApplyNetworkState(stats.Fuel, stats.Pressure, stats.MaxDurability - 200f);
            shared.RequestRepairTrainServerRpc(35f);
            yield return WaitFrames(2);
            Assert.AreEqual(stats.MaxDurability - 165f, stats.Durability, 0.01f);

            // ---------------- Tech tier ----------------
            NetSession.UnlockTier(2);
            yield return WaitFrames(2);
            Assert.AreEqual(2, shared.TechTier.Value);
            Assert.AreEqual(2, GameManager.Instance.UnlockedTechTier);

            // ---------------- Barricade ----------------
            BarricadeSlot[] slots = Object.FindObjectsByType<BarricadeSlot>(FindObjectsInactive.Include);
            if (slots.Length > 0)
            {
                HashSet<int> indices = new HashSet<int>();
                foreach (BarricadeSlot s in slots)
                {
                    Assert.GreaterOrEqual(s.NetIndex, 0, "Every barricade slot has a shared index.");
                    Assert.IsTrue(indices.Add(s.NetIndex), "Barricade indices are unique.");
                }

                BarricadeSlot slot = slots[0];
                if (slot.CurrentTier == BarricadeTier.None)
                {
                    shared.RequestBarricadeActionServerRpc(slot.NetIndex, (byte)BarricadeAction.BuildWood);
                    yield return WaitFrames(2);
                    Assert.AreEqual(BarricadeTier.Wood, slot.CurrentTier, "The host built the requested barricade.");

                    // A second, now stale, identical request must be refused and refunded.
                    int woodBefore = bag.GetCount(ResourceType.Wood);
                    shared.RequestBarricadeActionServerRpc(slot.NetIndex, (byte)BarricadeAction.BuildWood);
                    yield return WaitFrames(2);
                    Assert.AreEqual(BarricadeTier.Wood, slot.CurrentTier);
                    Assert.AreEqual(woodBefore + 2, bag.GetCount(ResourceType.Wood), "A rejected action refunds its cost.");
                }
            }
            else
            {
                Debug.Log("[CoopHostSmokeTests] No BarricadeSlot in the scene; barricade checks skipped.");
            }

            // ---------------- Resource node ----------------
            ResourceNode node = null;
            foreach (ResourceNode candidate in Object.FindObjectsByType<ResourceNode>())
            {
                if (!candidate.IsDepleted && candidate.Data != null) { node = candidate; break; }
            }
            if (node != null)
            {
                Assert.IsTrue(ResourceNode.TryGetByKey(node.NetKey, out ResourceNode byKey) && byKey == node,
                    "A node is found again by its shared key.");
                ResourceType yieldType = node.Data.resourceType;
                int before = bag.GetCount(yieldType);

                shared.RequestHarvestHitServerRpc(node.NetKey, 1f);
                yield return WaitFrames(2);
                Assert.IsFalse(node.IsDepleted, "One weak hit does not fell the node.");
                Assert.AreEqual(before, bag.GetCount(yieldType), "No yield before the finishing hit.");

                shared.RequestHarvestHitServerRpc(node.NetKey, 500f);
                yield return WaitFrames(2);
                Assert.IsTrue(node.IsDepleted, "The finishing hit depletes the node.");
                Assert.AreEqual(before + node.Data.yieldAmount, bag.GetCount(yieldType), "The finisher receives the yield.");
                CollectionAssert.Contains(ResourceNode.GetDepletedKeys(), node.NetKey);
            }
            else
            {
                Debug.Log("[CoopHostSmokeTests] No ResourceNode in the scene; harvest checks skipped.");
            }

            // ---------------- Wooden spikes ----------------
            int spikesBefore = Object.FindObjectsByType<WoodenSpikes>().Length;
            shared.RequestPlaceSpikesServerRpc(train.transform.position + new Vector3(8f, 0f, 0f), 45f);
            yield return WaitFrames(2);
            WoodenSpikes[] spikes = Object.FindObjectsByType<WoodenSpikes>();
            Assert.AreEqual(spikesBefore + 1, spikes.Length, "The host placed the requested spikes.");
            Assert.Greater(spikes[0].NetId, 0, "Spikes carry a shared id.");
            foreach (WoodenSpikes s in spikes) Object.Destroy(s.gameObject); // keep them away from the test enemy
            yield return WaitFrames(2);

            // ---------------- Wagon from the crew stockpile ----------------
            TrainCarBuilder builder = Object.FindAnyObjectByType<TrainCarBuilder>(FindObjectsInactive.Include);
            if (builder != null)
            {
                int wagonsBefore = builder.CoupledWagonCount;
                int woodBefore = shared.SharedWood.Value;
                int oreBefore = shared.SharedOre.Value;
                Assert.IsTrue(SharedStockpileMath.CanAfford(woodBefore, oreBefore, shared.BoxcarWoodCost, shared.BoxcarOreCost),
                    "The starting stockpile covers one wagon.");

                shared.RequestContributeAndBuildBoxcarServerRpc(0, 0);
                yield return WaitFrames(3);

                Assert.AreEqual(wagonsBefore + 1, builder.CoupledWagonCount, "The wagon was built.");
                Assert.AreEqual(builder.CoupledWagonCount, shared.WagonCount.Value, "The wagon count is published.");
                Assert.AreEqual(woodBefore - shared.BoxcarWoodCost, shared.SharedWood.Value);
                Assert.AreEqual(oreBefore - shared.BoxcarOreCost, shared.SharedOre.Value);

                Transform wagon = train.transform.Find($"BoxcarWagon_{builder.CoupledWagonCount:00}");
                Assert.IsNotNull(wagon, "The wagon is attached to the train.");
                Assert.IsNull(wagon.GetComponent<NetworkObject>(), "Locally built wagons carry no NetworkObject.");

                // Not enough left for a second one: nothing is built, nothing goes negative.
                shared.RequestContributeAndBuildBoxcarServerRpc(0, 0);
                yield return WaitFrames(3);
                Assert.AreEqual(wagonsBefore + 1, builder.CoupledWagonCount);
                Assert.GreaterOrEqual(shared.SharedWood.Value, 0);
                Assert.GreaterOrEqual(shared.SharedOre.Value, 0);
            }
            else
            {
                Debug.Log("[CoopHostSmokeTests] No TrainCarBuilder in the scene; wagon checks skipped.");
            }

            // ---------------- Enemy: spawn, publish, damage request, kill ----------------
            BloodMoonSpawner spawner = Object.FindAnyObjectByType<BloodMoonSpawner>();
            if (spawner != null)
            {
                int killsBefore = GameManager.Instance.ZombiesKilled;
                EnemyAI enemy = spawner.SpawnZombie(train.transform.position + new Vector3(25f, 0f, 10f));
                if (enemy != null)
                {
                    Assert.IsFalse(enemy.IsPuppet, "The host runs real enemies, not puppets.");
                    yield return WaitUntil(() => enemy == null || enemy.NetId != 0, 5f, "the enemy to get a shared id");
                    Assert.IsNotNull(enemy);
                    int enemyId = enemy.NetId;

                    shared.RequestDamageEnemyServerRpc(enemyId, 1f, Vector3.zero);
                    yield return WaitFrames(2);
                    Assert.IsFalse(enemy.IsDead);

                    shared.RequestDamageEnemyServerRpc(enemyId, 500f, Vector3.zero);
                    yield return WaitFrames(2);
                    Assert.IsTrue(enemy.IsDead, "The damage request killed the enemy on the host.");
                    Assert.AreEqual(killsBefore + 1, GameManager.Instance.ZombiesKilled);
                }
                else
                {
                    Debug.Log("[CoopHostSmokeTests] Spawner has no zombie prefab; enemy checks skipped.");
                }
            }

            // ---------------- Player death in co-op: respawn instead of game over ----------------
            playerStats.TakeDamage(10000f);
            yield return WaitFrames(3);
            Assert.IsTrue(playerStats.IsDead, "The player is down.");
            Assert.IsFalse(GameManager.Instance.IsGameOver, "One player dying does not end a co-op run.");
            yield return WaitUntil(() => !playerStats.IsDead, 12f, "the player to respawn");
            Assert.Greater(playerStats.Health, 0f);

            // ---------------- Let everything run together for a moment ----------------
            float until = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < until) yield return null;

            Application.logMessageReceived -= RecordLog;
            if (problems.Count > 0)
            {
                Assert.Fail(problems.Count + " problem(s) logged during the host session:\n" + string.Join("\n---\n", problems));
            }

            nm.Shutdown();
            yield return WaitFrames(5);
        }
    }
}
