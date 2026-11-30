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
    /// The real thing: two copies of the game talking over the network on one PC.
    /// One Unity instance plays the host, a second instance (a second copy of the project folder)
    /// plays a client, and each checks that it sees what the other did.
    ///
    /// The test is skipped unless the environment variable COOP_TEST_ROLE is set, because a single
    /// editor cannot be both sides. To run it, start two editors in batch mode:
    ///
    ///   set COOP_TEST_ROLE=host   &amp; Unity -batchmode -nographics -projectPath [copy A] -runTests -testPlatform EditMode -testFilter CoopTwoInstanceTests -testResults host.xml
    ///   set COOP_TEST_ROLE=client &amp; Unity -batchmode -nographics -projectPath [copy B] -runTests -testPlatform EditMode -testFilter CoopTwoInstanceTests -testResults client.xml
    ///
    /// COOP_TEST_PORT (optional) picks the UDP port; both sides must use the same one.
    /// </summary>
    public class CoopTwoInstanceTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Stage1_TrainPrototype.unity";
        private const string RoleVariable = "COOP_TEST_ROLE";
        private const string PortVariable = "COOP_TEST_PORT";
        private const ushort DefaultPort = 47822;

        private static readonly List<string> problems = new List<string>();
        private static float lowestHealthSeen = float.MaxValue;

        private static void TrackHealth(float hp, float stamina, float hunger, float sanity)
        {
            if (hp < lowestHealthSeen) lowestHealthSeen = hp;
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static string Role
        {
            get
            {
                string role = Environment.GetEnvironmentVariable(RoleVariable);
                return string.IsNullOrEmpty(role) ? string.Empty : role.Trim().ToLowerInvariant();
            }
        }

        private static ushort Port
        {
            get
            {
                string raw = Environment.GetEnvironmentVariable(PortVariable);
                return ushort.TryParse(raw, out ushort port) && port > 0 ? port : DefaultPort;
            }
        }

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

        private static void FailIfProblems(string side)
        {
            if (problems.Count > 0)
            {
                Assert.Fail(problems.Count + " problem(s) logged on the " + side + ":\n" + string.Join("\n---\n", problems));
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Assert.Fail("[" + Role + "] Timed out after " + timeoutSeconds + "s waiting for: " + what);
                }
                yield return null;
            }
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static void Step(string message)
        {
            Debug.Log("[CoopTwoInstance][" + Role + "] " + message);
        }

        private static NetworkPlayerController FindPlayer(bool owned)
        {
            foreach (NetworkPlayerController p in Object.FindObjectsByType<NetworkPlayerController>())
            {
                if (p.IsSpawned && p.NetworkObject.IsPlayerObject && p.IsOwner == owned) return p;
            }
            return null;
        }

        /// <summary>A player (own or remote copy) that rides the train stays close to it and above the ground.</summary>
        private static bool IsOnTheTrain(Transform player, Transform train)
        {
            return Mathf.Abs(player.position.z - train.position.z) < 40f && player.position.y > 0.7f;
        }

        /// <summary>The other player is drawn with the animated character model, not the fallback capsule.</summary>
        private static void AssertHasCharacterModel(NetworkPlayerController remotePlayer)
        {
            Transform model = remotePlayer.transform.Find("RemoteAvatar/CharacterModel");
            Assert.IsNotNull(model, "The other player has no character model.");
            Assert.IsNotNull(model.GetComponentInChildren<SkinnedMeshRenderer>(), "The character model has no skinned mesh.");
            Animator animator = model.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator, "The character model has no Animator.");
            Assert.IsNotNull(animator.runtimeAnimatorController, "The character model has no animation controller.");
            Assert.IsFalse(animator.applyRootMotion, "The game moves the body, not the animation.");
        }

        private static int CountDrops(Inventory bag)
        {
            return bag.GetCount(ResourceType.Coal) + bag.GetCount(ResourceType.IronOre) + bag.GetCount(ResourceType.Wood);
        }

        // ------------------------------------------------------------------
        // Test entry
        // ------------------------------------------------------------------

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator HostAndClient_SeeTheSameWorld()
        {
            if (Role != "host" && Role != "client")
            {
                Assert.Ignore("Needs two Unity instances. Set " + RoleVariable + "=host in one and =client in the other (see the class comment).");
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            yield return new EnterPlayMode();

            // Entering play mode reloads the scripting domain and wipes this method's locals,
            // so the real work is done by routines that start afterwards.
            yield return RunRole();

            yield return new ExitPlayMode();
        }

        private static IEnumerator RunRole()
        {
            LogAssert.ignoreFailingMessages = true;
            problems.Clear();
            Application.runInBackground = true;
            for (int i = 0; i < 5; i++) yield return null;

            if (Role == "host")
                yield return RunHost();
            else
                yield return RunClient();
        }

        // ------------------------------------------------------------------
        // Host side
        // ------------------------------------------------------------------

        private static IEnumerator RunHost()
        {
            NetworkManager nm = NetworkManager.Singleton;
            Assert.IsNotNull(nm, "The scene has no NetworkManager.");
            TrainController train = Object.FindAnyObjectByType<TrainController>();
            BloodMoonSpawner spawner = Object.FindAnyObjectByType<BloodMoonSpawner>();
            TrainCarBuilder builder = Object.FindAnyObjectByType<TrainCarBuilder>(FindObjectsInactive.Include);

            nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", Port);
            Assert.IsTrue(nm.StartHost(), "StartHost failed.");
            Application.logMessageReceived += RecordLog;

            yield return WaitUntil(() => NetSession.Ready, 15f, "the shared network object to spawn");
            yield return WaitUntil(() => FindPlayer(true) != null && NetSession.LocalInventory != null, 15f, "the host player");
            SharedTrainNetworkManager shared = NetSession.Shared;
            NetworkPlayerController hostPlayer = FindPlayer(true);
            Step("hosting on port " + Port + ", waiting for the client");

            // ---- A second player joins ----
            yield return WaitUntil(() => shared.ConnectedPlayerCount.Value == 2, 420f, "a client to connect");
            yield return WaitUntil(() => FindPlayer(false) != null, 15f, "the client's player to appear on the host");
            NetworkPlayerController clientCopy = FindPlayer(false);
            PlayerStats clientCopyStats = clientCopy.GetComponent<PlayerStats>();
            Step("client connected");

            CollectionAssert.Contains(PlayerRegistry.All, hostPlayer.GetComponent<PlayerStats>(), "Enemies on the host can target the host player.");
            CollectionAssert.Contains(PlayerRegistry.All, clientCopyStats, "Enemies on the host can target the client's player.");
            Assert.IsFalse(clientCopyStats.enabled, "The host does not simulate the other player's survival stats.");
            Assert.IsNotNull(clientCopyStats.RemoteDamageRouter, "Damage to the client's copy is forwarded to the client.");
            Assert.IsNotNull(clientCopy.transform.Find("RemoteAvatar"), "The other player has a visible body.");
            AssertHasCharacterModel(clientCopy);
            foreach (Camera cam in clientCopy.GetComponentsInChildren<Camera>(true))
            {
                Assert.IsFalse(cam.enabled, "Only the local player's camera renders.");
            }

            yield return WaitUntil(() => IsOnTheTrain(clientCopy.transform, train.transform), 20f,
                "the client's player to be placed on the train (as seen by the host)");

            // ---- Host hurts the client's copy: the damage must land on the client's machine ----
            float hostHealthBefore = hostPlayer.GetComponent<PlayerStats>().Health;
            clientCopyStats.TakeDamage(10f);
            Assert.AreEqual(hostHealthBefore, hostPlayer.GetComponent<PlayerStats>().Health, 0.5f, "The host's own health is untouched.");

            // ---- Drive the train out of the station's safe zone, then park it ----
            float startZ = train.transform.position.z;
            shared.RequestCycleThrottleServerRpc();
            shared.RequestCycleThrottleServerRpc();
            Assert.AreEqual(ThrottleLevel.Full, train.CurrentThrottle);
            Step("train running");
            yield return WaitUntil(() => train.transform.position.z > startZ + 70f, 60f, "the train to travel 70 m");
            Assert.IsTrue(IsOnTheTrain(hostPlayer.transform, train.transform), "The host player rides the moving train.");
            Assert.IsTrue(IsOnTheTrain(clientCopy.transform, train.transform), "The client's copy rides the moving train on the host.");

            train.SetThrottle(ThrottleLevel.Stop);
            yield return WaitUntil(() => !train.IsMoving, 20f, "the train to stop");
            yield return WaitUntil(() => GameManager.Instance == null || !GameManager.Instance.IsInSafeOutpost, 10f,
                "the train to be outside the station safe zone");
            Step("train parked at z=" + train.transform.position.z.ToString("0.0"));

            // ---- An enemy for the client to fight ----
            EnemyAI enemy = spawner != null ? spawner.SpawnZombie(train.transform.position + new Vector3(45f, 0f, 40f)) : null;
            Assert.IsNotNull(enemy, "The host could not spawn an enemy.");
            int killsBefore = GameManager.Instance.ZombiesKilled;
            Step("enemy spawned");

            // ---- The client now does its part and signals the end by unlocking Tech Tier 2 ----
            yield return WaitUntil(() => shared.TechTier.Value >= 2, 240f, "the client to finish its checks");
            yield return WaitSeconds(0.5f);
            Step("client finished, verifying host state");

            Assert.IsTrue(enemy == null || enemy.IsDead, "The enemy the client attacked is dead on the host.");
            Assert.AreEqual(killsBefore + 1, GameManager.Instance.ZombiesKilled);
            Assert.GreaterOrEqual(ResourceNode.GetDepletedKeys().Length, 1, "The node the client harvested is depleted on the host.");
            Assert.GreaterOrEqual(Object.FindObjectsByType<WoodenSpikes>().Length, 1, "The spikes the client placed exist on the host.");
            Assert.AreEqual(2, GameManager.Instance.UnlockedTechTier);
            if (builder != null)
            {
                Assert.AreEqual(1, builder.CoupledWagonCount, "The wagon the client ordered was built on the host.");
                Assert.AreEqual(1, shared.WagonCount.Value);
            }

            bool anyWoodBarricade = false;
            foreach (BarricadeSlot slot in Object.FindObjectsByType<BarricadeSlot>(FindObjectsInactive.Include))
            {
                if (slot.CurrentTier == BarricadeTier.Wood) anyWoodBarricade = true;
            }
            Assert.IsTrue(anyWoodBarricade, "The barricade the client built stands on the host.");

            Assert.IsTrue(IsOnTheTrain(clientCopy.transform, train.transform), "The client's copy is still on the train.");

            Application.logMessageReceived -= RecordLog;
            FailIfProblems("host");

            Step("PASSED");
            yield return WaitSeconds(1f);
            nm.Shutdown();
            yield return WaitSeconds(0.5f);
        }

        // ------------------------------------------------------------------
        // Client side
        // ------------------------------------------------------------------

        private static IEnumerator RunClient()
        {
            NetworkManager nm = NetworkManager.Singleton;
            Assert.IsNotNull(nm, "The scene has no NetworkManager.");
            TrainController train = Object.FindAnyObjectByType<TrainController>();
            TimeManager clock = Object.FindAnyObjectByType<TimeManager>();
            TrainCarBuilder builder = Object.FindAnyObjectByType<TrainCarBuilder>(FindObjectsInactive.Include);
            TrainStats stats = train.Stats;

            nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", Port);

            // The host may still be starting: keep trying until it answers.
            float connectDeadline = Time.realtimeSinceStartup + 420f;
            while (!nm.IsConnectedClient)
            {
                if (!nm.IsListening && !nm.ShutdownInProgress)
                {
                    nm.StartClient();
                }
                if (Time.realtimeSinceStartup > connectDeadline)
                {
                    Assert.Fail("[client] Could not connect to a host on port " + Port + ".");
                }
                yield return null;
            }
            Application.logMessageReceived += RecordLog;
            Step("connected");

            yield return WaitUntil(() => NetSession.Ready && NetSession.Shared.ReplicaStateApplied, 20f, "the host's world state");
            SharedTrainNetworkManager shared = NetSession.Shared;
            Assert.IsTrue(NetSession.IsReplica, "A client mirrors the host.");
            Assert.IsFalse(NetSession.IsAuthority);
            Assert.IsFalse(NetSession.IsServer);
            yield return WaitUntil(() => shared.ConnectedPlayerCount.Value == 2, 10f, "the player count to include me");
            float initialZ = train.transform.position.z;

            // Health changes are watched from the start: the host's hit may heal back before it is checked.
            lowestHealthSeen = float.MaxValue;
            EventBus.OnPlayerStatsChanged += TrackHealth;

            yield return WaitUntil(() => FindPlayer(true) != null && NetSession.LocalInventory != null, 20f, "my own player");
            NetworkPlayerController me = FindPlayer(true);
            PlayerStats myStats = me.GetComponent<PlayerStats>();
            Inventory bag = NetSession.LocalInventory;
            Assert.AreSame(bag, me.GetComponent<Inventory>());

            yield return WaitUntil(() => FindPlayer(false) != null, 20f, "the host's player to appear on the client");
            NetworkPlayerController hostCopy = FindPlayer(false);
            Assert.IsNotNull(hostCopy.transform.Find("RemoteAvatar"), "The host player has a visible body here.");
            AssertHasCharacterModel(hostCopy);
            Assert.IsFalse(hostCopy.GetComponent<PlayerStats>().enabled);
            yield return WaitUntil(() => IsOnTheTrain(me.transform, train.transform), 20f, "my player to be placed on the train");
            yield return WaitUntil(() => IsOnTheTrain(hostCopy.transform, train.transform), 20f, "the host player to stand on the train here");
            Step("both players on the train");

            // ---- Damage decided by the host arrives here ----
            yield return WaitUntil(() => lowestHealthSeen < myStats.MaxHealth - 0.5f, 30f, "the host's damage to reach my player");
            EventBus.OnPlayerStatsChanged -= TrackHealth;

            // ---- The clock is the host's clock ----
            yield return WaitUntil(() => Mathf.Abs(clock.PhaseTimer - shared.PhaseTimer.Value) < 1.5f, 10f, "the clock to match the host");
            float clockBefore = clock.PhaseTimer;
            yield return WaitUntil(() => clock.PhaseTimer > clockBefore + 0.5f, 10f, "the clock to keep running");
            Assert.AreEqual(shared.SyncedDay.Value, clock.CurrentDay);
            Assert.AreEqual(shared.IsNight.Value, clock.IsNight);

            // ---- The train follows the host's train, and players ride it ----
            yield return WaitUntil(() => train.transform.position.z > initialZ + 20f, 90f, "my train to follow the host's train");
            Assert.Less(Mathf.Abs(train.transform.position.z - shared.TrainZ.Value), 3f, "My train stays close to the host's position while moving.");
            Assert.IsTrue(IsOnTheTrain(me.transform, train.transform), "My player rides the moving train.");
            Assert.IsTrue(IsOnTheTrain(hostCopy.transform, train.transform), "The host player rides the moving train here.");
            Step("train following the host");

            yield return WaitUntil(() => shared.TrainSpeed.Value < 0.05f && train.transform.position.z > initialZ + 60f, 90f,
                "the host to park the train");
            yield return WaitSeconds(1.5f);
            Assert.Less(Mathf.Abs(train.transform.position.z - shared.TrainZ.Value), 0.3f, "A parked train sits exactly where the host's does.");
            Assert.IsTrue(IsOnTheTrain(me.transform, train.transform), "My player is still on the train after the ride.");
            Assert.IsTrue(IsOnTheTrain(hostCopy.transform, train.transform), "The host player is still on the train after the ride.");
            Step("train parked at z=" + train.transform.position.z.ToString("0.0"));

            // ---- Boiler and hull are the host's values ----
            Assert.AreEqual(shared.Fuel.Value, stats.Fuel, 0.01f);
            Assert.AreEqual(shared.Durability.Value, stats.Durability, 0.01f);

            // ---- Fuel: my coal, the host's firebox ----
            float fuelBefore = stats.Fuel;
            bag.AddResource(ResourceType.Coal, 1);
            Assert.IsTrue(bag.TryConsumeResource(ResourceType.Coal, 1));
            Assert.IsTrue(stats.AddFuel(ResourceType.Coal));
            yield return WaitUntil(() => stats.Fuel > fuelBefore + 5f, 10f, "the fuel I loaded to show up");

            // ---- Barricade: I pay, the host builds, I see it ----
            BarricadeSlot slot = null;
            foreach (BarricadeSlot candidate in Object.FindObjectsByType<BarricadeSlot>(FindObjectsInactive.Include))
            {
                if (candidate.CurrentTier == BarricadeTier.None && (slot == null || candidate.NetIndex < slot.NetIndex)) slot = candidate;
            }
            if (slot != null)
            {
                int woodBefore = bag.GetCount(ResourceType.Wood);
                bag.AddResource(ResourceType.Wood, 2);
                Assert.IsTrue(slot.TryBuildOrRepair(bag));
                Assert.AreEqual(woodBefore, bag.GetCount(ResourceType.Wood), "I paid for the barricade.");
                yield return WaitUntil(() => slot.CurrentTier == BarricadeTier.Wood, 10f, "the host to build my barricade");
                Assert.AreEqual(slot.MaxHP, slot.CurrentHP, 0.01f);
            }

            // ---- Resource node: the host owns its health, I get the yield ----
            ResourceNode node = null;
            foreach (ResourceNode candidate in Object.FindObjectsByType<ResourceNode>())
            {
                if (!candidate.IsDepleted && candidate.Data != null) { node = candidate; break; }
            }
            Assert.IsNotNull(node, "No resource node available on the client.");
            ResourceType yieldType = node.Data.resourceType;
            int yieldBefore = bag.GetCount(yieldType);
            shared.RequestHarvestHitServerRpc(node.NetKey, 1f);
            yield return WaitUntil(() => node.CurrentHealth < node.MaxHealth, 10f, "the node's health to drop on my side");
            Assert.IsFalse(node.IsDepleted);
            shared.RequestHarvestHitServerRpc(node.NetKey, 500f);
            yield return WaitUntil(() => node.IsDepleted, 10f, "the node to be depleted on my side");
            yield return WaitUntil(() => bag.GetCount(yieldType) == yieldBefore + node.Data.yieldAmount, 10f, "the yield to reach my bag");
            Step("harvest ok");

            // ---- Wooden spikes ----
            int spikesBefore = Object.FindObjectsByType<WoodenSpikes>().Length;
            shared.RequestPlaceSpikesServerRpc(train.transform.position + new Vector3(-14f, 0f, -20f), 30f);
            yield return WaitUntil(() => Object.FindObjectsByType<WoodenSpikes>().Length == spikesBefore + 1, 10f, "my spikes to appear");

            // ---- Wagon from the crew stockpile ----
            if (builder != null)
            {
                int wagonsBefore = builder.CoupledWagonCount;
                Assert.IsTrue(builder.TryBuildBoxcar(bag));
                yield return WaitUntil(() => builder.CoupledWagonCount == wagonsBefore + 1, 10f, "the wagon to be built on my side");
                Assert.AreEqual(builder.CoupledWagonCount, shared.WagonCount.Value);
            }

            // ---- Enemy: a puppet of the host's enemy; my hits kill the real one ----
            EnemyAI puppet = null;
            yield return WaitUntil(() =>
            {
                foreach (EnemyAI e in EnemyAI.All)
                {
                    if (e != null && e.IsPuppet && !e.IsDead) { puppet = e; return true; }
                }
                return false;
            }, 90f, "the host's enemy to appear here");
            Assert.AreNotEqual(0, puppet.NetId);
            Vector3 seenAt = puppet.transform.position;
            yield return WaitUntil(() => puppet == null || (puppet.transform.position - seenAt).sqrMagnitude > 0.25f, 15f,
                "the enemy to move on my screen as it walks on the host");

            int killsBefore = GameManager.Instance.ZombiesKilled;
            int dropsBefore = CountDrops(bag);
            puppet.TakeDamage(500f, Vector3.zero);
            yield return WaitUntil(() => puppet == null || puppet.IsDead, 10f, "the enemy to die on my side");
            Assert.AreEqual(killsBefore + 1, GameManager.Instance.ZombiesKilled, "The kill is counted here too.");
            yield return WaitUntil(() => CountDrops(bag) == dropsBefore + 1, 10f, "the drop for my kill");
            Step("enemy killed");

            // ---- Done: tell the host by unlocking Tech Tier 2 for the crew ----
            NetSession.UnlockTier(2);
            yield return WaitUntil(() => GameManager.Instance.UnlockedTechTier == 2 && shared.TechTier.Value == 2, 10f, "Tech Tier 2");

            Application.logMessageReceived -= RecordLog;
            FailIfProblems("client");

            Step("PASSED");

            // Stay connected while the host verifies its side; it ends the session when done.
            float leaveAt = Time.realtimeSinceStartup + 60f;
            while (nm.IsConnectedClient && Time.realtimeSinceStartup < leaveAt) yield return null;
            if (nm.IsListening) nm.Shutdown();
            yield return WaitSeconds(0.5f);
        }
    }
}
