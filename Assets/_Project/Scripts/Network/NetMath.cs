using UnityEngine;

namespace TrainSimulator.Network
{
    /// <summary>
    /// Stable identifiers for world objects that every machine creates on its own
    /// (resource nodes, supply chests). The world is generated from fixed seeds, so the
    /// same object sits at the same position everywhere and its position can name it.
    /// </summary>
    public static class NetKeys
    {
        /// <summary>Key from the X/Z position rounded to 10 cm.</summary>
        public static int PositionKey(Vector3 worldPos)
        {
            int x = Mathf.RoundToInt(worldPos.x * 10f);
            int z = Mathf.RoundToInt(worldPos.z * 10f);
            unchecked
            {
                return (x * 73856093) ^ (z * 19349663);
            }
        }
    }

    /// <summary>
    /// Smooth client-side motion of the train between server samples.
    /// The train only moves along Z.
    /// </summary>
    public static class TrainReplicaMotion
    {
        /// <summary>Beyond this error the replica snaps instead of easing (join, teleport, long stall).</summary>
        public const float SnapDistance = 6f;

        /// <summary>
        /// Returns the replica's next Z.
        /// </summary>
        /// <param name="currentZ">Replica Z this frame.</param>
        /// <param name="serverZ">Last Z received from the server.</param>
        /// <param name="serverSpeed">Last speed received from the server (m/s, never negative).</param>
        /// <param name="sampleAge">Seconds since that sample arrived.</param>
        /// <param name="dt">Frame time.</param>
        /// <param name="correctionRate">How fast leftover error is removed (1/s).</param>
        public static float Step(float currentZ, float serverZ, float serverSpeed, float sampleAge, float dt, float correctionRate = 5f)
        {
            float target = serverZ + serverSpeed * Mathf.Max(0f, sampleAge);
            if (Mathf.Abs(target - currentZ) > SnapDistance)
            {
                return target;
            }

            float predicted = currentZ + serverSpeed * dt;
            float residual = target - predicted;
            float next = predicted + residual * Mathf.Clamp01(correctionRate * dt);

            // While the train is rolling forward never slide it backwards under the players' feet;
            // let the server catch up instead. Backward correction is only allowed once it has stopped.
            if (serverSpeed > 0.01f && next < currentZ)
            {
                next = currentZ;
            }
            return next;
        }
    }

    /// <summary>
    /// A player's position is sent relative to the train while they ride it, so remote
    /// players stay glued to the wagon floor instead of trailing behind a moving train.
    /// </summary>
    public static class PlayerNetPose
    {
        public static Vector3 Encode(Vector3 worldPos, Vector3 trainPos, bool onTrain)
        {
            return onTrain ? worldPos - trainPos : worldPos;
        }

        public static Vector3 Decode(Vector3 netPos, Vector3 trainPos, bool onTrain)
        {
            return onTrain ? trainPos + netPos : netPos;
        }
    }

    /// <summary>Rules of the crew's shared Wood/Ore stockpile.</summary>
    public static class SharedStockpileMath
    {
        /// <summary>
        /// How much a player hands over: only what is still missing, never more than they carry.
        /// </summary>
        public static int ComputeContribution(int playerHas, int sharedHas, int cost)
        {
            int missing = Mathf.Max(0, cost - Mathf.Max(0, sharedHas));
            return Mathf.Clamp(missing, 0, Mathf.Max(0, playerHas));
        }

        public static bool CanAfford(int sharedWood, int sharedOre, int woodCost, int oreCost)
        {
            return sharedWood >= woodCost && sharedOre >= oreCost;
        }
    }
}
