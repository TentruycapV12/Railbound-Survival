using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using TrainSimulator.AI;

namespace TrainSimulator.Network
{
    // Enemies: the host runs the AI, clients show puppets driven by snapshots.
    public partial class SharedTrainNetworkManager
    {
        private const float EnemySnapshotInterval = 0.1f;

        private readonly Dictionary<int, EnemyAI> puppetsById = new Dictionary<int, EnemyAI>();
        private readonly List<EnemyNetState> snapshotBuffer = new List<EnemyNetState>();
        private readonly HashSet<int> snapshotIds = new HashSet<int>();
        private readonly List<int> staleIds = new List<int>();

        private float enemySnapshotTimer = 0f;
        private int nextEnemyId = 0;
        private bool lastSnapshotWasEmpty = true;

        // ------------------------------------------------------------------
        // Host
        // ------------------------------------------------------------------

        private void ServerEnemyTick(float dt)
        {
            enemySnapshotTimer -= dt;
            if (enemySnapshotTimer > 0f) return;
            enemySnapshotTimer = EnemySnapshotInterval;

            snapshotBuffer.Clear();
            IReadOnlyList<EnemyAI> all = EnemyAI.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyAI enemy = all[i];
                if (enemy == null || enemy.IsDead || enemy.IsPuppet) continue;

                if (enemy.NetId == 0)
                {
                    nextEnemyId++;
                    if (nextEnemyId <= 0) nextEnemyId = 1;
                    enemy.NetId = nextEnemyId;
                }

                snapshotBuffer.Add(new EnemyNetState
                {
                    Id = enemy.NetId,
                    Position = enemy.transform.position,
                    Yaw = enemy.transform.eulerAngles.y,
                    Health = enemy.CurrentHP,
                    Moving = enemy.IsMovingNow,
                    AttackSeq = enemy.AttackSeq
                });
            }

            // One empty snapshot is enough to tell clients the field is clear.
            if (snapshotBuffer.Count == 0 && lastSnapshotWasEmpty) return;
            lastSnapshotWasEmpty = snapshotBuffer.Count == 0;

            EnemySnapshotClientRpc(new EnemySnapshot { States = snapshotBuffer.ToArray() });
        }

        /// <summary>Host only: an enemy died; clients play its death and count the kill.</summary>
        public void BroadcastEnemyDied(int enemyId)
        {
            if (!IsServer || enemyId == 0) return;
            EnemyDiedClientRpc(enemyId);
        }

        /// <summary>A client's weapon hit a puppet; the host applies it to the real enemy.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestDamageEnemyServerRpc(int enemyId, float damage, Vector3 knockImpulse, ServerRpcParams rpcParams = default)
        {
            if (enemyId == 0) return;

            IReadOnlyList<EnemyAI> all = EnemyAI.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyAI enemy = all[i];
                if (enemy == null || enemy.IsPuppet || enemy.IsDead || enemy.NetId != enemyId) continue;

                enemy.TakeDamage(Mathf.Clamp(damage, 0f, 500f), Vector3.ClampMagnitude(knockImpulse, 3f),
                    rpcParams.Receive.SenderClientId);
                return;
            }
        }

        // ------------------------------------------------------------------
        // Clients
        // ------------------------------------------------------------------

        [ClientRpc]
        private void EnemySnapshotClientRpc(EnemySnapshot snapshot)
        {
            if (IsServer) return;
            ResolveSceneReferences();

            snapshotIds.Clear();
            EnemyNetState[] states = snapshot.States;
            int count = states != null ? states.Length : 0;

            for (int i = 0; i < count; i++)
            {
                EnemyNetState state = states[i];
                snapshotIds.Add(state.Id);

                if (!puppetsById.TryGetValue(state.Id, out EnemyAI puppet) || puppet == null)
                {
                    if (enemySpawner == null) continue;
                    puppet = enemySpawner.SpawnPuppet(state.Id, state.Position, state.Yaw);
                    if (puppet == null) continue;
                    puppetsById[state.Id] = puppet;
                }

                puppet.ApplyPuppetState(state.Position, state.Yaw, state.Health, state.Moving, state.AttackSeq);
            }

            // Anything the host no longer lists (and that did not die in front of us) is gone.
            staleIds.Clear();
            foreach (KeyValuePair<int, EnemyAI> entry in puppetsById)
            {
                if (!snapshotIds.Contains(entry.Key)) staleIds.Add(entry.Key);
            }
            for (int i = 0; i < staleIds.Count; i++)
            {
                EnemyAI stale = puppetsById[staleIds[i]];
                puppetsById.Remove(staleIds[i]);
                if (stale != null && !stale.IsDead) Destroy(stale.gameObject);
            }
        }

        [ClientRpc]
        private void EnemyDiedClientRpc(int enemyId)
        {
            if (IsServer) return;
            if (puppetsById.TryGetValue(enemyId, out EnemyAI puppet))
            {
                puppetsById.Remove(enemyId);
                if (puppet != null) puppet.DiePuppet();
            }
        }

        /// <summary>
        /// When this machine becomes a client it must not keep enemies it simulated itself.
        /// </summary>
        private void RemoveLocallySimulatedEnemies()
        {
            IReadOnlyList<EnemyAI> all = EnemyAI.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                EnemyAI enemy = all[i];
                if (enemy != null && !enemy.IsPuppet) Destroy(enemy.gameObject);
            }
        }
    }
}
