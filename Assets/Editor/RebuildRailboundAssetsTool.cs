using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TrainSimulator.AI;
using TrainSimulator.Core;
using TrainSimulator.Train;
using TrainSimulator.UI;
using TrainSimulator.World;

namespace TrainSimulator.EditorTools
{
    /// <summary>
    /// Editor baking utility for rebuilding Train prefabs/scene cars, Mutant Zombie prefabs,
    /// Sculpted Rock & Material prefabs, and attaching the HUD Bridge.
    /// Runtime builders also run automatically on scene load, and this tool persists generated
    /// Mesh/Material assets to disk so saved prefabs have clean asset references.
    /// </summary>
    public static class RebuildRailboundAssetsTool
    {
        private const string GeneratedModelsDir = "Assets/_Project/Models/Generated";
        private const string GeneratedMaterialsDir = "Assets/_Project/Materials/Generated";
        private const string GeneratedPrefabsMaterialsDir = "Assets/_Project/Prefabs/Materials";

        [MenuItem("Tools/Railbound/Rebuild All Models & Prefabs")]
        public static void RebuildAllModelsAndPrefabs()
        {
            EnsureFolders();

            var meshCache = new Dictionary<Object, Mesh>();
            var matCache = new Dictionary<Object, Material>();

            RebuildBoxcarPrefab(meshCache, matCache);
            RebuildZombiePrefabs(meshCache, matCache);
            RebuildBasicRockPrefab(meshCache, matCache);
            RebuildMaterialAndRockPrefabs(meshCache, matCache);
            RebuildSceneTrainResourcesAndHUD(meshCache, matCache);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RebuildRailboundAssetsTool] Completed full rebuild of Train, Zombie, Rock/Material prefabs, and active scene.");
        }

        [MenuItem("Tools/Railbound/Rebuild Scene Train & Resources Only")]
        public static void RebuildSceneOnly()
        {
            EnsureFolders();
            var meshCache = new Dictionary<Object, Mesh>();
            var matCache = new Dictionary<Object, Material>();
            RebuildSceneTrainResourcesAndHUD(meshCache, matCache);
            AssetDatabase.SaveAssets();
            Debug.Log("[RebuildRailboundAssetsTool] Rebuilt active scene train visuals, resource nodes, and HUD bridge.");
        }

        private static void RebuildBoxcarPrefab(Dictionary<Object, Mesh> meshCache, Dictionary<Object, Material> matCache)
        {
            const string path = "Assets/_Project/Prefabs/Train/BoxcarWagon_Prefab.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[RebuildRailboundAssetsTool] Missing prefab at {path}");
                return;
            }

            GameObject instance = PrefabUtility.LoadPrefabContents(path);
            try
            {
                TrainVisualRebuilder.RebuildBoxcarWagon(instance);
                PersistGeneratedAssets(instance, meshCache, matCache);
                PrefabUtility.SaveAsPrefabAsset(instance, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(instance);
            }
        }

        private static void RebuildZombiePrefabs(Dictionary<Object, Mesh> meshCache, Dictionary<Object, Material> matCache)
        {
            // Keep the original Zombie models & materials untouched; only ensure offscreen culling / Animator flags cleanly.
            const string path = "Assets/_Project/Prefabs/PF_ZombieMale_AAB.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;

            GameObject instance = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ZombieModelRebuilder.UpgradeZombieInstance(instance);
                PrefabUtility.SaveAsPrefabAsset(instance, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(instance);
            }
        }

        private static void RebuildBasicRockPrefab(Dictionary<Object, Mesh> meshCache, Dictionary<Object, Material> matCache)
        {
            const string path = "Assets/_Project/Prefabs/PF_BasicRock.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;

            GameObject instance = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var toRemove = new List<GameObject>();
                foreach (Transform ch in instance.transform)
                {
                    MeshFilter mf = ch.GetComponent<MeshFilter>();
                    if (ch.name == "SculptedRockVisual" || (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Cube"))
                        toRemove.Add(ch.gameObject);
                }

                MeshFilter rootMf = instance.GetComponent<MeshFilter>();
                if (rootMf != null && rootMf.sharedMesh != null && rootMf.sharedMesh.name == "Cube")
                {
                    Object.DestroyImmediate(rootMf);
                    MeshRenderer rootMr = instance.GetComponent<MeshRenderer>();
                    if (rootMr != null) Object.DestroyImmediate(rootMr);
                }

                for (int i = 0; i < toRemove.Count; i++)
                    Object.DestroyImmediate(toRemove[i]);

                GameObject vis = new GameObject("SculptedRockVisual");
                vis.transform.SetParent(instance.transform, false);
                vis.layer = instance.layer;
                ResourceModelBuilder.BuildRockBoulderVisual(vis.transform, 0, instance.layer);

                PersistGeneratedAssets(instance, meshCache, matCache);
                PrefabUtility.SaveAsPrefabAsset(instance, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(instance);
            }
        }

        private static void RebuildMaterialAndRockPrefabs(Dictionary<Object, Mesh> meshCache, Dictionary<Object, Material> matCache)
        {
            SaveMaterialPickupPrefab("PF_Mat_Wood", ResourceType.Wood, meshCache, matCache);
            SaveMaterialPickupPrefab("PF_Mat_Coal", ResourceType.Coal, meshCache, matCache);
            SaveMaterialPickupPrefab("PF_Mat_IronOre", ResourceType.IronOre, meshCache, matCache);
            SaveMaterialPickupPrefab("PF_Mat_IronIngot", ResourceType.IronIngot, meshCache, matCache);
            SaveMaterialPickupPrefab("PF_Mat_BloodCrystal", ResourceType.BlueCrystal, meshCache, matCache);

            for (int v = 0; v < 3; v++)
            {
                string rockName = $"PF_Rock_Boulder_0{v + 1}";
                GameObject go = new GameObject(rockName);
                try
                {
                    ResourceModelBuilder.BuildRockBoulderVisual(go.transform, v, 0);
                    SphereCollider sc = go.AddComponent<SphereCollider>();
                    sc.center = new Vector3(0f, 0.45f, 0f);
                    sc.radius = 0.88f;

                    PersistGeneratedAssets(go, meshCache, matCache);
                    PrefabUtility.SaveAsPrefabAsset(go, $"{GeneratedPrefabsMaterialsDir}/{rockName}.prefab");
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        private static void SaveMaterialPickupPrefab(
            string prefabName,
            ResourceType type,
            Dictionary<Object, Mesh> meshCache,
            Dictionary<Object, Material> matCache)
        {
            GameObject go = ResourceModelBuilder.CreateMaterialPickupObject(prefabName, type);
            try
            {
                PersistGeneratedAssets(go, meshCache, matCache);
                PrefabUtility.SaveAsPrefabAsset(go, $"{GeneratedPrefabsMaterialsDir}/{prefabName}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void RebuildSceneTrainResourcesAndHUD(
            Dictionary<Object, Mesh> meshCache,
            Dictionary<Object, Material> matCache)
        {
            TrainController tc = Object.FindAnyObjectByType<TrainController>();
            if (tc != null)
            {
                TrainVisualRebuilder.RebuildTrain(tc.gameObject);
                PersistGeneratedAssets(tc.gameObject, meshCache, matCache);
                EditorUtility.SetDirty(tc.gameObject);
            }

            ResourceModelBuilder.UpgradeAllSceneResourceNodes();
            ResourceNode[] nodes = Object.FindObjectsByType<ResourceNode>(FindObjectsInactive.Include);
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] == null) continue;
                PersistGeneratedAssets(nodes[i].gameObject, meshCache, matCache);
                EditorUtility.SetDirty(nodes[i].gameObject);
            }

            RailboundHUDBridge.AttachToScene();
            if (RailboundHUDBridge.Instance != null)
                EditorUtility.SetDirty(RailboundHUDBridge.Instance.gameObject);

            if (!Application.isPlaying)
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        private static void PersistGeneratedAssets(
            GameObject root,
            Dictionary<Object, Mesh> meshCache,
            Dictionary<Object, Material> matCache)
        {
            if (root == null) return;

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                mf.sharedMesh = PersistAsset(mf.sharedMesh, GeneratedModelsDir, "asset", meshCache);
            }

            SkinnedMeshRenderer[] skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                SkinnedMeshRenderer smr = skinned[i];
                if (smr == null) continue;
                if (smr.sharedMesh != null)
                    smr.sharedMesh = PersistAsset(smr.sharedMesh, GeneratedModelsDir, "asset", meshCache);
                PersistRendererMaterials(smr, matCache);
            }

            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                PersistRendererMaterials(renderers[i], matCache);
            }
        }

        private static void PersistRendererMaterials(Renderer renderer, Dictionary<Object, Material> matCache)
        {
            if (renderer == null) return;
            Material[] mats = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                Material persisted = PersistAsset(mats[i], GeneratedMaterialsDir, "mat", matCache);
                if (persisted != mats[i])
                {
                    mats[i] = persisted;
                    changed = true;
                }
            }
            if (changed) renderer.sharedMaterials = mats;
        }

        private static T PersistAsset<T>(T asset, string folder, string extension, Dictionary<Object, T> cache) where T : Object
        {
            if (asset == null) return null;

            string existingPath = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(existingPath))
                return asset;

            if (cache.TryGetValue(asset, out T cached) && cached != null)
                return cached;

            string safeName = SanitizeFileName(string.IsNullOrEmpty(asset.name) ? typeof(T).Name : asset.name);
            string assetPath = $"{folder}/{safeName}.{extension}";

            T existingOnDisk = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existingOnDisk != null)
            {
                EditorUtility.CopySerialized(asset, existingOnDisk);
                EditorUtility.SetDirty(existingOnDisk);
                cache[asset] = existingOnDisk;
                return existingOnDisk;
            }

            T clone = Object.Instantiate(asset);
            clone.name = safeName;
            AssetDatabase.CreateAsset(clone, assetPath);
            cache[asset] = clone;
            return clone;
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Replace(' ', '_');
        }

        private static void EnsureFolders()
        {
            CreateFolderRecursive("Assets/_Project/Models/Generated");
            CreateFolderRecursive("Assets/_Project/Materials/Generated");
            CreateFolderRecursive("Assets/_Project/Prefabs/Materials");
        }

        private static void CreateFolderRecursive(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
