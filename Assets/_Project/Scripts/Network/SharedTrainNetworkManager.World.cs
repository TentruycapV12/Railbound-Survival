using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Player;
using TrainSimulator.Train;
using TrainSimulator.World;

namespace TrainSimulator.Network
{
    // Resource nodes, supply chests, barricades, wooden spikes and the daily station.
    public partial class SharedTrainNetworkManager
    {
        private BarricadeSlot[] barricadeSlots = Array.Empty<BarricadeSlot>();
        private readonly Dictionary<int, WoodenSpikes> spikesById = new Dictionary<int, WoodenSpikes>();
        private int nextSpikeId = 0;

        // ------------------------------------------------------------------
        // Resource nodes
        // ------------------------------------------------------------------

        /// <summary>A player swung at a node. The host owns its health and pays the yield to the finisher.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestHarvestHitServerRpc(int nodeKey, float damage, ServerRpcParams rpcParams = default)
        {
            if (!ResourceNode.TryGetByKey(nodeKey, out ResourceNode node) || node.IsDepleted) return;

            float clamped = Mathf.Clamp(damage, 0f, 500f);
            if (!node.ApplyHarvestDamage(clamped, out ResourceType type, out int amount)) return;

            NodeStateClientRpc(nodeKey, node.CurrentHealth, node.IsDepleted);
            if (amount > 0)
            {
                GrantResourceTo(rpcParams.Receive.SenderClientId, type, amount, true);
            }
        }

        [ClientRpc]
        private void NodeStateClientRpc(int nodeKey, float health, bool depleted)
        {
            if (IsServer) return;

            if (depleted)
            {
                ResourceNode.MarkDepletedByKey(nodeKey);
            }
            else if (ResourceNode.TryGetByKey(nodeKey, out ResourceNode node))
            {
                node.ApplyNetworkState(health, false);
            }
        }

        // ------------------------------------------------------------------
        // Supply chests
        // ------------------------------------------------------------------

        [ServerRpc(RequireOwnership = false)]
        public void RequestLootChestServerRpc(int chestKey, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!SupplyChest.TryGetByKey(chestKey, out SupplyChest chest) || !chest.TryMarkLooted())
            {
                NotifyPlayer(sender, "Supply Chest is already empty.");
                return;
            }

            ChestLootedClientRpc(chestKey);

            if (IsLocalClient(sender))
                SupplyChest.GrantLoot(NetSession.LocalInventory);
            else
                GrantChestLootClientRpc(TargetClient(sender));

            if (chest.ContainsBlueprint) ServerUnlockTier(2);
        }

        [ClientRpc]
        private void ChestLootedClientRpc(int chestKey)
        {
            if (IsServer) return;
            SupplyChest.MarkLootedByKey(chestKey);
        }

        [ClientRpc]
        private void GrantChestLootClientRpc(ClientRpcParams clientRpcParams = default)
        {
            if (IsServer) return;
            SupplyChest.GrantLoot(NetSession.LocalInventory);
        }

        // ------------------------------------------------------------------
        // Barricades
        // ------------------------------------------------------------------

        /// <summary>
        /// Gives every barricade slot the same index on every machine. Slots are ordered by
        /// their place in the scene hierarchy and their position on the train, which are identical
        /// everywhere because all machines load the same scene and build the same wagons.
        /// </summary>
        public void AssignBarricadeIndices()
        {
            BarricadeSlot[] found = FindObjectsByType<BarricadeSlot>(FindObjectsInactive.Include);
            Transform reference = trainController != null ? trainController.transform : null;

            string[] keys = new string[found.Length];
            for (int i = 0; i < found.Length; i++)
            {
                keys[i] = StableSceneKey(found[i].transform, reference);
            }
            Array.Sort(keys, found, StringComparer.Ordinal);

            barricadeSlots = found;
            for (int i = 0; i < barricadeSlots.Length; i++)
            {
                barricadeSlots[i].NetIndex = i;
            }
        }

        /// <summary>Hierarchy path plus position relative to the train, rounded to a centimetre.</summary>
        public static string StableSceneKey(Transform target, Transform reference)
        {
            string path = target.name;
            Transform current = target.parent;
            while (current != null)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }

            Vector3 local = reference != null ? reference.InverseTransformPoint(target.position) : target.position;
            int x = Mathf.RoundToInt(local.x * 100f);
            int y = Mathf.RoundToInt(local.y * 100f);
            int z = Mathf.RoundToInt(local.z * 100f);
            return path + "|" + x + "," + y + "," + z;
        }

        /// <summary>A client paid for a hammer action; the host applies it or refunds the cost.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestBarricadeActionServerRpc(int slotIndex, byte action, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            BarricadeAction requested = (BarricadeAction)action;

            BarricadeSlot slot = slotIndex >= 0 && slotIndex < barricadeSlots.Length ? barricadeSlots[slotIndex] : null;
            if (slot != null && slot.ApplyAction(requested))
            {
                BroadcastBarricadeState(slot);
                return;
            }

            // Someone else changed the slot first: give the materials back.
            BarricadeSlot.GetActionCost(requested, out ResourceType costType, out int costAmount);
            GrantResourceTo(sender, costType, costAmount);
            NotifyPlayer(sender, "That barricade just changed — materials refunded.");
        }

        /// <summary>Host only: tells clients the new state of one slot.</summary>
        public void BroadcastBarricadeState(BarricadeSlot slot)
        {
            if (!IsServer || slot == null || slot.NetIndex < 0) return;
            BarricadeStateClientRpc(slot.NetIndex, (byte)slot.CurrentTier, slot.CurrentHP, slot.MaxHP);
        }

        [ClientRpc]
        private void BarricadeStateClientRpc(int slotIndex, byte tier, float hp, float maxHp)
        {
            if (IsServer) return;
            if (slotIndex < 0 || slotIndex >= barricadeSlots.Length || barricadeSlots[slotIndex] == null) return;
            barricadeSlots[slotIndex].ApplyNetworkState((BarricadeTier)tier, hp, maxHp);
        }

        // ------------------------------------------------------------------
        // Wooden spikes
        // ------------------------------------------------------------------

        /// <summary>The client already paid the wood; the host places the spikes for everyone.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestPlaceSpikesServerRpc(Vector3 groundPos, float yaw)
        {
            int id = ++nextSpikeId;
            SpawnSpikesLocal(id, groundPos, yaw);
            SpikesPlacedClientRpc(id, groundPos, yaw);
        }

        [ClientRpc]
        private void SpikesPlacedClientRpc(int id, Vector3 groundPos, float yaw)
        {
            if (IsServer) return;
            SpawnSpikesLocal(id, groundPos, yaw);
        }

        private void SpawnSpikesLocal(int id, Vector3 groundPos, float yaw)
        {
            if (spikesById.TryGetValue(id, out WoodenSpikes existing) && existing != null) return;

            GameBalanceConfig cfg = GameManager.Instance != null ? GameManager.Instance.BalanceConfig : null;
            float hp = cfg != null ? cfg.spikesHP : 120f;
            float dmg = cfg != null ? cfg.spikesDamage : 25f;

            GameObject go = WoodenSpikes.SpawnSpikes(groundPos, Quaternion.Euler(0f, yaw, 0f),
                PlayerToolController.SharedSpikeMaterial, hp, dmg);
            WoodenSpikes spikes = go.GetComponent<WoodenSpikes>();
            spikes.NetId = id;
            spikesById[id] = spikes;
        }

        /// <summary>Host only: a set of spikes broke.</summary>
        public void BroadcastSpikesRemoved(int id)
        {
            if (!IsServer) return;
            spikesById.Remove(id);
            SpikesRemovedClientRpc(id);
        }

        [ClientRpc]
        private void SpikesRemovedClientRpc(int id)
        {
            if (IsServer) return;
            if (spikesById.TryGetValue(id, out WoodenSpikes spikes))
            {
                spikesById.Remove(id);
                if (spikes != null) Destroy(spikes.gameObject);
            }
        }

        // ------------------------------------------------------------------
        // Daily station
        // ------------------------------------------------------------------

        /// <summary>Host only: a new station was placed ahead of the train.</summary>
        public void BroadcastStationSpawned(int day, float stationZ)
        {
            if (!IsServer) return;
            StationStateClientRpc(day, stationZ, false);
        }

        /// <summary>Host only: the train stopped at the platform and the station services opened.</summary>
        public void BroadcastStationDocked(int day, float stationZ)
        {
            if (!IsServer) return;
            StationStateClientRpc(day, stationZ, true);
        }

        [ClientRpc]
        private void StationStateClientRpc(int day, float stationZ, bool docked)
        {
            if (IsServer) return;
            ResolveSceneReferences();
            if (stationArrivalController != null)
            {
                stationArrivalController.ApplyNetworkStation(day, stationZ, docked);
            }
        }

        // ------------------------------------------------------------------
        // Full state for players who join a running session
        // ------------------------------------------------------------------

        [ServerRpc(RequireOwnership = false)]
        private void RequestFullStateServerRpc(ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (IsLocalClient(sender)) return;
            FullStateClientRpc(BuildFullState(), TargetClient(sender));
        }

        private WorldFullState BuildFullState()
        {
            WorldFullState state = new WorldFullState
            {
                DepletedNodeKeys = ResourceNode.GetDepletedKeys(),
                LootedChestKeys = SupplyChest.GetLootedKeys(),
                BarricadeTiers = new byte[barricadeSlots.Length],
                BarricadeHealth = new float[barricadeSlots.Length],
                BarricadeMaxHealth = new float[barricadeSlots.Length]
            };

            for (int i = 0; i < barricadeSlots.Length; i++)
            {
                BarricadeSlot slot = barricadeSlots[i];
                if (slot == null) continue;
                state.BarricadeTiers[i] = (byte)slot.CurrentTier;
                state.BarricadeHealth[i] = slot.CurrentHP;
                state.BarricadeMaxHealth[i] = slot.MaxHP;
            }

            List<int> ids = new List<int>();
            List<Vector3> positions = new List<Vector3>();
            List<float> yaws = new List<float>();
            foreach (KeyValuePair<int, WoodenSpikes> entry in spikesById)
            {
                if (entry.Value == null) continue;
                ids.Add(entry.Key);
                positions.Add(entry.Value.transform.position);
                yaws.Add(entry.Value.transform.eulerAngles.y);
            }
            state.SpikeIds = ids.ToArray();
            state.SpikePositions = positions.ToArray();
            state.SpikeYaws = yaws.ToArray();

            if (stationArrivalController != null && stationArrivalController.ActiveStationInstance != null)
            {
                state.StationDay = stationArrivalController.CurrentStationDay;
                state.StationZ = stationArrivalController.CurrentStationZ;
                state.StationDocked = stationArrivalController.HasArrivedAtCurrentStation;
            }
            return state;
        }

        [ClientRpc]
        private void FullStateClientRpc(WorldFullState state, ClientRpcParams clientRpcParams = default)
        {
            if (IsServer) return;
            ResolveSceneReferences();

            if (state.DepletedNodeKeys != null)
            {
                for (int i = 0; i < state.DepletedNodeKeys.Length; i++)
                    ResourceNode.MarkDepletedByKey(state.DepletedNodeKeys[i]);
            }

            if (state.LootedChestKeys != null)
            {
                for (int i = 0; i < state.LootedChestKeys.Length; i++)
                    SupplyChest.MarkLootedByKey(state.LootedChestKeys[i]);
            }

            if (state.BarricadeTiers != null && state.BarricadeHealth != null && state.BarricadeMaxHealth != null)
            {
                int count = Mathf.Min(barricadeSlots.Length, state.BarricadeTiers.Length);
                count = Mathf.Min(count, Mathf.Min(state.BarricadeHealth.Length, state.BarricadeMaxHealth.Length));
                for (int i = 0; i < count; i++)
                {
                    if (barricadeSlots[i] == null) continue;
                    barricadeSlots[i].ApplyNetworkState((BarricadeTier)state.BarricadeTiers[i],
                        state.BarricadeHealth[i], state.BarricadeMaxHealth[i]);
                }
            }

            if (state.SpikeIds != null && state.SpikePositions != null && state.SpikeYaws != null)
            {
                int count = Mathf.Min(state.SpikeIds.Length, Mathf.Min(state.SpikePositions.Length, state.SpikeYaws.Length));
                for (int i = 0; i < count; i++)
                    SpawnSpikesLocal(state.SpikeIds[i], state.SpikePositions[i], state.SpikeYaws[i]);
            }

            if (state.StationDay > 0 && stationArrivalController != null)
            {
                stationArrivalController.ApplyNetworkStation(state.StationDay, state.StationZ, state.StationDocked);
            }
        }
    }
}
