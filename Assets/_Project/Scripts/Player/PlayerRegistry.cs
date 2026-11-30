using System.Collections.Generic;
using UnityEngine;

namespace TrainSimulator.Player
{
    /// <summary>
    /// Every player body present on this machine: the single offline player, or the local
    /// player plus the remote copies of everyone else in a co-op session.
    /// Enemy AI uses it to pick targets instead of assuming there is exactly one player.
    /// </summary>
    public static class PlayerRegistry
    {
        private static readonly List<PlayerStats> players = new List<PlayerStats>();

        public static IReadOnlyList<PlayerStats> All => players;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            players.Clear();
        }

        public static void Register(PlayerStats stats)
        {
            if (stats != null && !players.Contains(stats)) players.Add(stats);
        }

        public static void Unregister(PlayerStats stats)
        {
            players.Remove(stats);
        }

        /// <summary>Drops entries whose GameObject was destroyed without unregistering.</summary>
        public static void Prune()
        {
            players.RemoveAll(p => p == null);
        }

        /// <summary>
        /// Nearest living player to a point, or null if nobody is alive.
        /// </summary>
        public static PlayerStats FindNearestAlive(Vector3 from, out float distance)
        {
            PlayerStats best = null;
            distance = float.MaxValue;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerStats p = players[i];
                if (p == null || p.IsDead || !p.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(from, p.transform.position);
                if (d < distance)
                {
                    distance = d;
                    best = p;
                }
            }
            return best;
        }
    }
}
