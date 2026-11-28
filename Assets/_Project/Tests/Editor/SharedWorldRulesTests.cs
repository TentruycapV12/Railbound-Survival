using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;
using TrainSimulator.Train;
using TrainSimulator.World;

namespace TrainSimulator.Tests
{
    /// <summary>
    /// Rules of the shared world that the host applies and clients mirror:
    /// barricades, resource nodes, supply chests, the boiler/hull and the clock.
    /// These run without a network session, where this machine is the authority.
    /// </summary>
    public class SharedWorldRulesTests
    {
        private readonly List<Object> created = new List<Object>();
        private readonly List<string> notifications = new List<string>();
        private readonly List<string> gameOvers = new List<string>();
        private readonly List<bool> phaseChanges = new List<bool>();

        [SetUp]
        public void SetUp()
        {
            notifications.Clear();
            gameOvers.Clear();
            phaseChanges.Clear();
            EventBus.OnNotification += RecordNotification;
            EventBus.OnGameOver += RecordGameOver;
            EventBus.OnDayPhaseChanged += RecordPhaseChange;
            ResourceNode.ResetKnownState();
            SupplyChest.ResetKnownState();
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.OnNotification -= RecordNotification;
            EventBus.OnGameOver -= RecordGameOver;
            EventBus.OnDayPhaseChanged -= RecordPhaseChange;
            foreach (Object o in created)
            {
                if (o != null) Object.DestroyImmediate(o);
            }
            created.Clear();
            ResourceNode.ResetKnownState();
            SupplyChest.ResetKnownState();
        }

        private void RecordNotification(string message) => notifications.Add(message);
        private void RecordGameOver(string reason) => gameOvers.Add(reason);
        private void RecordPhaseChange(bool isNight) => phaseChanges.Add(isNight);

        private T NewComponent<T>(string name, Vector3 position = default) where T : Component
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            created.Add(go);
            return go.AddComponent<T>();
        }

        private T NewAsset<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            created.Add(asset);
            return asset;
        }

        private ToolItemData NewTool(bool wood, bool ore, float power)
        {
            ToolItemData tool = NewAsset<ToolItemData>();
            tool.canHarvestWood = wood;
            tool.canHarvestOre = ore;
            tool.harvestPower = power;
            return tool;
        }

        private ResourceNode NewNode(ResourceType type, float health, int yield, Vector3 position)
        {
            ResourceNodeData data = NewAsset<ResourceNodeData>();
            data.nodeName = type.ToString();
            data.resourceType = type;
            data.maxHealth = health;
            data.yieldAmount = yield;

            ResourceNode node = NewComponent<ResourceNode>("Node_" + type, position);
            node.Initialize(data);
            node.RegisterNetKey();
            return node;
        }

        // ------------------------------------------------------------------
        // Session defaults
        // ------------------------------------------------------------------

        [Test]
        public void WithoutASession_ThisMachineIsTheAuthority()
        {
            Assert.IsFalse(NetSession.IsOnline);
            Assert.IsFalse(NetSession.IsReplica);
            Assert.IsTrue(NetSession.IsAuthority);
            Assert.IsFalse(NetSession.Ready);
            Assert.AreEqual(NetSession.NoClient, NetSession.LocalClientId);
        }

        // ------------------------------------------------------------------
        // Barricades
        // ------------------------------------------------------------------

        [Test]
        public void Barricade_WalksThroughBuildDamageRepairUpgrade()
        {
            BarricadeSlot slot = NewComponent<BarricadeSlot>("Slot");
            Inventory inv = NewComponent<Inventory>("Bag");
            inv.AddResource(ResourceType.Wood, 3);
            inv.AddResource(ResourceType.IronIngot, 3);

            Assert.AreEqual(BarricadeAction.BuildWood, slot.DetermineAction(out ResourceType cost, out int amount));
            Assert.AreEqual(ResourceType.Wood, cost);
            Assert.AreEqual(2, amount);

            Assert.IsTrue(slot.TryBuildOrRepair(inv));
            Assert.AreEqual(BarricadeTier.Wood, slot.CurrentTier);
            Assert.AreEqual(100f, slot.CurrentHP);
            Assert.AreEqual(1, inv.GetCount(ResourceType.Wood));

            slot.TakeDamage(40f);
            Assert.AreEqual(60f, slot.CurrentHP);
            Assert.AreEqual(BarricadeAction.RepairWood, slot.DetermineAction(out _, out _));

            Assert.IsTrue(slot.TryBuildOrRepair(inv));
            Assert.AreEqual(100f, slot.CurrentHP);
            Assert.AreEqual(0, inv.GetCount(ResourceType.Wood));

            Assert.AreEqual(BarricadeAction.UpgradeIron, slot.DetermineAction(out cost, out amount));
            Assert.AreEqual(ResourceType.IronIngot, cost);
            Assert.AreEqual(2, amount);

            Assert.IsTrue(slot.TryBuildOrRepair(inv));
            Assert.AreEqual(BarricadeTier.Iron, slot.CurrentTier);
            Assert.AreEqual(300f, slot.CurrentHP);
            Assert.AreEqual(1, inv.GetCount(ResourceType.IronIngot));

            Assert.AreEqual(BarricadeAction.None, slot.DetermineAction(out _, out _));
            Assert.IsFalse(slot.TryBuildOrRepair(inv), "a full iron barricade needs nothing");
            Assert.AreEqual(1, inv.GetCount(ResourceType.IronIngot), "nothing is charged when nothing is done");
        }

        [Test]
        public void Barricade_WithoutMaterials_IsNotBuiltAndNothingIsCharged()
        {
            BarricadeSlot slot = NewComponent<BarricadeSlot>("Slot");
            Inventory inv = NewComponent<Inventory>("Bag");
            inv.AddResource(ResourceType.Wood, 1);

            Assert.IsFalse(slot.TryBuildOrRepair(inv));
            Assert.AreEqual(BarricadeTier.None, slot.CurrentTier);
            Assert.AreEqual(1, inv.GetCount(ResourceType.Wood));
        }

        [Test]
        public void Barricade_HostRejectsAnActionThatNoLongerFits()
        {
            // Two clients swing at an empty slot at once: both ask for BuildWood, only the first may win.
            BarricadeSlot slot = NewComponent<BarricadeSlot>("Slot");

            Assert.IsTrue(slot.ApplyAction(BarricadeAction.BuildWood));
            Assert.IsFalse(slot.ApplyAction(BarricadeAction.BuildWood), "second identical request must be rejected");
            Assert.IsFalse(slot.ApplyAction(BarricadeAction.RepairIron));
            Assert.AreEqual(BarricadeTier.Wood, slot.CurrentTier);
            Assert.AreEqual(100f, slot.CurrentHP);
        }

        [Test]
        public void Barricade_ActionCost_MatchesWhatThePlayerPaid()
        {
            // The host refunds through GetActionCost, so it must agree with DetermineAction.
            BarricadeSlot slot = NewComponent<BarricadeSlot>("Slot");

            BarricadeAction action = slot.DetermineAction(out ResourceType paidType, out int paidAmount);
            BarricadeSlot.GetActionCost(action, out ResourceType refundType, out int refundAmount);
            Assert.AreEqual(paidType, refundType);
            Assert.AreEqual(paidAmount, refundAmount);

            slot.ApplyAction(BarricadeAction.BuildWood);
            action = slot.DetermineAction(out paidType, out paidAmount);
            BarricadeSlot.GetActionCost(action, out refundType, out refundAmount);
            Assert.AreEqual(BarricadeAction.UpgradeIron, action);
            Assert.AreEqual(paidType, refundType);
            Assert.AreEqual(paidAmount, refundAmount);
        }

        [Test]
        public void Barricade_Destroyed_GoesBackToEmpty()
        {
            BarricadeSlot slot = NewComponent<BarricadeSlot>("Slot");
            slot.ApplyAction(BarricadeAction.BuildWood);

            slot.TakeDamage(500f);

            Assert.IsFalse(slot.HasBarricade);
            Assert.AreEqual(BarricadeTier.None, slot.CurrentTier);
            Assert.AreEqual(BarricadeAction.BuildWood, slot.DetermineAction(out _, out _));
        }

        [Test]
        public void Barricade_ClientAdoptsHostState()
        {
            BarricadeSlot slot = NewComponent<BarricadeSlot>("Slot");

            slot.ApplyNetworkState(BarricadeTier.Iron, 220f, 300f);

            Assert.AreEqual(BarricadeTier.Iron, slot.CurrentTier);
            Assert.AreEqual(220f, slot.CurrentHP);
            Assert.AreEqual(300f, slot.MaxHP);
            Assert.IsTrue(slot.HasBarricade);
            Assert.AreEqual(BarricadeAction.RepairIron, slot.DetermineAction(out _, out _));
        }

        // ------------------------------------------------------------------
        // Resource nodes
        // ------------------------------------------------------------------

        [Test]
        public void Node_RightTool_DealsFullDamage_WrongTool_AQuarter()
        {
            ResourceNode tree = NewNode(ResourceType.Wood, 100f, 3, new Vector3(10f, 0f, 160f));
            ToolItemData axe = NewTool(true, false, 40f);
            ToolItemData pickaxe = NewTool(false, true, 40f);

            Assert.AreEqual(40f, tree.ComputeHarvestDamage(axe));
            Assert.AreEqual(10f, tree.ComputeHarvestDamage(pickaxe));
        }

        [Test]
        public void Node_YieldsOnlyOnTheFinishingHit()
        {
            ResourceNode tree = NewNode(ResourceType.Wood, 100f, 3, new Vector3(10f, 0f, 160f));

            Assert.IsTrue(tree.ApplyHarvestDamage(60f, out ResourceType type, out int amount));
            Assert.AreEqual(0, amount);
            Assert.IsFalse(tree.IsDepleted);
            Assert.AreEqual(40f, tree.CurrentHealth);

            Assert.IsTrue(tree.ApplyHarvestDamage(60f, out type, out amount));
            Assert.AreEqual(ResourceType.Wood, type);
            Assert.AreEqual(3, amount);
            Assert.IsTrue(tree.IsDepleted);

            Assert.IsFalse(tree.ApplyHarvestDamage(60f, out _, out amount), "a depleted node cannot be hit again");
            Assert.AreEqual(0, amount);
        }

        [Test]
        public void Node_IsFoundByItsPositionKey_OnEveryMachine()
        {
            Vector3 position = new Vector3(8f, 0f, 164f);
            ResourceNode node = NewNode(ResourceType.Coal, 80f, 2, position);

            Assert.AreEqual(NetKeys.PositionKey(position), node.NetKey);
            Assert.IsTrue(ResourceNode.TryGetByKey(node.NetKey, out ResourceNode found));
            Assert.AreSame(node, found);
        }

        [Test]
        public void Node_ClientAppliesHostHealthAndDepletion()
        {
            ResourceNode node = NewNode(ResourceType.IronOre, 80f, 2, new Vector3(-8f, 0f, 166f));

            node.ApplyNetworkState(35f, false);
            Assert.AreEqual(35f, node.CurrentHealth);
            Assert.IsFalse(node.IsDepleted);

            ResourceNode.MarkDepletedByKey(node.NetKey);
            Assert.IsTrue(node.IsDepleted);
            CollectionAssert.Contains(ResourceNode.GetDepletedKeys(), node.NetKey);
        }

        [Test]
        public void Node_DepletedOnHost_IsListedForLateJoiners()
        {
            ResourceNode node = NewNode(ResourceType.Wood, 50f, 3, new Vector3(12f, 0f, 170f));

            node.ApplyHarvestDamage(50f, out _, out _);

            CollectionAssert.Contains(ResourceNode.GetDepletedKeys(), node.NetKey);

            ResourceNode.ResetKnownState();
            Assert.IsEmpty(ResourceNode.GetDepletedKeys(), "a restarted run forgets harvested nodes");
        }

        // ------------------------------------------------------------------
        // Supply chests
        // ------------------------------------------------------------------

        [Test]
        public void Chest_CanOnlyBeClaimedOnce()
        {
            SupplyChest chest = NewComponent<SupplyChest>("Chest", new Vector3(10.5f, 0f, 420.5f));

            Assert.IsTrue(chest.TryMarkLooted(), "first player gets it");
            Assert.IsFalse(chest.TryMarkLooted(), "second player finds it empty");
            Assert.IsTrue(chest.IsLooted);
        }

        [Test]
        public void Chest_Loot_GoesIntoOnePlayersBag()
        {
            Inventory inv = NewComponent<Inventory>("Bag");

            SupplyChest.GrantLoot(inv);

            Assert.AreEqual(2, inv.GetCount(ResourceType.Food));
            Assert.AreEqual(1, inv.GetCount(ResourceType.Medkit));
            Assert.AreEqual(4, inv.GetCount(ResourceType.ShotgunAmmo));
            Assert.AreEqual(2, inv.GetCount(ResourceType.IronIngot));
        }

        // ------------------------------------------------------------------
        // Train boiler and hull
        // ------------------------------------------------------------------

        [Test]
        public void TrainStats_Fuel_IsAddedAndCappedAtMax()
        {
            TrainStats stats = NewComponent<TrainStats>("Train");
            stats.ApplyNetworkState(90f, 30f, 1000f);

            Assert.IsTrue(stats.AddFuel(ResourceType.Coal));
            Assert.AreEqual(100f, stats.Fuel);
            Assert.IsFalse(stats.AddFuel(ResourceType.Wood), "a full firebox refuses more fuel");
            Assert.IsFalse(stats.AddFuel(ResourceType.Food), "food is not fuel");
        }

        [Test]
        public void TrainStats_ClientAdoptsHostValues()
        {
            TrainStats stats = NewComponent<TrainStats>("Train");

            stats.ApplyNetworkState(12.5f, 77f, 640f);

            Assert.AreEqual(12.5f, stats.Fuel);
            Assert.AreEqual(77f, stats.Pressure);
            Assert.AreEqual(640f, stats.Durability);
        }

        [Test]
        public void TrainStats_HullAtZero_EndsTheRun()
        {
            TrainStats stats = NewComponent<TrainStats>("Train");
            stats.ApplyNetworkState(50f, 50f, 30f);

            stats.ApplyDamage(20f, "test hit");
            Assert.AreEqual(10f, stats.Durability);
            Assert.IsEmpty(gameOvers);

            stats.ApplyDamage(20f, "test hit");
            Assert.AreEqual(0f, stats.Durability);
            Assert.AreEqual(1, gameOvers.Count);
        }

        [Test]
        public void TrainStats_Repair_StopsAtMaxDurability()
        {
            TrainStats stats = NewComponent<TrainStats>("Train");
            stats.ApplyNetworkState(50f, 50f, 950f);

            Assert.IsTrue(stats.Repair(150f));
            Assert.AreEqual(1000f, stats.Durability);
            Assert.IsFalse(stats.Repair(150f), "nothing to repair at full hull");
        }

        // ------------------------------------------------------------------
        // Clock
        // ------------------------------------------------------------------

        [Test]
        public void Clock_ClientShowsTheHostsTime()
        {
            TimeManager clock = NewComponent<TimeManager>("Clock");

            // Half-way through the 240 s day is noon.
            clock.ApplyNetworkState(2, 120f, false, false);
            Assert.AreEqual(2, clock.CurrentDay);
            Assert.IsFalse(clock.IsNight);
            Assert.AreEqual(12f, clock.CurrentHour24, 0.001f);

            // Half-way through the 120 s night is midnight.
            clock.ApplyNetworkState(2, 60f, true, false);
            Assert.IsTrue(clock.IsNight);
            Assert.AreEqual(0f, clock.CurrentHour24, 0.001f);
        }

        [Test]
        public void Clock_PhaseEvent_FiresOncePerFlip()
        {
            TimeManager clock = NewComponent<TimeManager>("Clock");

            clock.ApplyNetworkState(1, 100f, false, false); // still day: no event
            clock.ApplyNetworkState(1, 110f, false, false);
            Assert.IsEmpty(phaseChanges);

            clock.ApplyNetworkState(1, 0f, true, false);    // nightfall
            clock.ApplyNetworkState(1, 5f, true, false);
            Assert.AreEqual(new List<bool> { true }, phaseChanges);

            clock.ApplyNetworkState(2, 0f, false, false);   // dawn of day 2
            Assert.AreEqual(new List<bool> { true, false }, phaseChanges);
        }

        // ------------------------------------------------------------------
        // Players
        // ------------------------------------------------------------------

        [Test]
        public void Player_DamageToARemoteCopy_IsForwardedNotApplied()
        {
            PlayerStats remoteCopy = NewComponent<PlayerStats>("RemotePlayer");
            float forwarded = 0f;
            remoteCopy.RemoteDamageRouter = amount => forwarded += amount;

            remoteCopy.TakeDamage(12f);

            Assert.AreEqual(12f, forwarded);
            Assert.AreEqual(100f, remoteCopy.Health, "the host must not change another player's health itself");
        }

        [Test]
        public void Player_Offline_DeathEndsTheRun()
        {
            PlayerStats player = NewComponent<PlayerStats>("Player");

            player.TakeDamage(150f);

            Assert.AreEqual(0f, player.Health);
            Assert.AreEqual(1, gameOvers.Count);
        }

        [Test]
        public void Player_Revive_RestoresPartialStats()
        {
            PlayerStats player = NewComponent<PlayerStats>("Player");
            player.SetDeadRemote(true);

            player.Revive();

            Assert.IsFalse(player.IsDead);
            Assert.AreEqual(50f, player.Health);
            Assert.GreaterOrEqual(player.Hunger, 50f);
        }

        [Test]
        public void EnemyTargeting_PicksNearestLivingPlayer()
        {
            PlayerStats near = NewComponent<PlayerStats>("Near", new Vector3(2f, 0f, 0f));
            PlayerStats far = NewComponent<PlayerStats>("Far", new Vector3(20f, 0f, 0f));
            PlayerRegistry.Register(near);
            PlayerRegistry.Register(far);
            try
            {
                Assert.AreSame(near, PlayerRegistry.FindNearestAlive(Vector3.zero, out float distance));
                Assert.AreEqual(2f, distance, 0.001f);

                near.SetDeadRemote(true);
                Assert.AreSame(far, PlayerRegistry.FindNearestAlive(Vector3.zero, out distance));
                Assert.AreEqual(20f, distance, 0.001f);

                far.SetDeadRemote(true);
                Assert.IsNull(PlayerRegistry.FindNearestAlive(Vector3.zero, out _));
            }
            finally
            {
                PlayerRegistry.Unregister(near);
                PlayerRegistry.Unregister(far);
            }
        }

        // ------------------------------------------------------------------
        // Stable ordering of scene objects across machines
        // ------------------------------------------------------------------

        [Test]
        public void SceneKey_IsTheSame_WhereverTheTrainStands()
        {
            GameObject train = new GameObject("Train");
            created.Add(train);
            GameObject window = new GameObject("WindowSlot");
            window.transform.SetParent(train.transform, false);
            window.transform.localPosition = new Vector3(1.2f, 1.5f, -4f);

            string atStart = SharedTrainNetworkManager.StableSceneKey(window.transform, train.transform);
            train.transform.position = new Vector3(0f, 0f, 1234.5f);
            string afterMoving = SharedTrainNetworkManager.StableSceneKey(window.transform, train.transform);

            Assert.AreEqual(atStart, afterMoving);
        }

        [Test]
        public void SceneKey_TellsApartSlotsWithTheSameName()
        {
            GameObject train = new GameObject("Train");
            created.Add(train);
            GameObject left = new GameObject("WindowSlot");
            left.transform.SetParent(train.transform, false);
            left.transform.localPosition = new Vector3(-1.2f, 1.5f, -4f);
            GameObject right = new GameObject("WindowSlot");
            right.transform.SetParent(train.transform, false);
            right.transform.localPosition = new Vector3(1.2f, 1.5f, -4f);

            Assert.AreNotEqual(
                SharedTrainNetworkManager.StableSceneKey(left.transform, train.transform),
                SharedTrainNetworkManager.StableSceneKey(right.transform, train.transform));
        }
    }
}
