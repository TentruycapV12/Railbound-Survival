using System.Collections.Generic;
using UnityEngine;

namespace TrainSimulator.AI
{
    /// <summary>
    /// Preserves the original Zombie character model & materials while ensuring
    /// SkinnedMeshRenderer bounds/offscreen culling and Animator culling behave cleanly
    /// (preventing body parts from disappearing near the camera), and strips any
    /// legacy mutant crystal overlays if present.
    /// </summary>
    public static class ZombieModelRebuilder
    {
        public static void UpgradeZombieInstance(GameObject zombieRoot)
        {
            if (zombieRoot == null) return;

            // 1. Prevent SkinnedMeshRenderer offscreen culling near the camera
            SkinnedMeshRenderer[] skinned = zombieRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                SkinnedMeshRenderer smr = skinned[i];
                if (smr != null) smr.updateWhenOffscreen = true;
            }

            // 2. Configure Animator for clean in-place locomotion without root drift
            Animator anim = zombieRoot.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            // 3. Remove any crystal mutation overlays if an older baked instance exists in scene
            var toRemove = new List<GameObject>();
            foreach (Transform t in zombieRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                if (t.name == "CrimsonMutations_Root" || t.name.StartsWith("MutantCrystals_"))
                    toRemove.Add(t.gameObject);
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                if (toRemove[i] == null) continue;
                if (Application.isPlaying) Object.Destroy(toRemove[i]);
                else Object.DestroyImmediate(toRemove[i]);
            }
        }
    }
}
