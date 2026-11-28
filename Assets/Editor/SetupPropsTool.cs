using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Player;
using TrainSimulator.World;

namespace TrainSimulator.EditorTools
{
    public static class SetupPropsTool
    {
        private const string PropsModelsRoot = "Assets/_Project/Models/Props";
        private const string PropsPrefabsRoot = "Assets/_Project/Prefabs/Props";

        [MenuItem("Tools/Train Simulator/Setup PBR Props (Auto)")]
        public static void RunSetup()
        {
            if (!Directory.Exists(PropsModelsRoot))
            {
                Debug.LogError($"[SetupPropsTool] Folder not found: {PropsModelsRoot}");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs"))
                AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PropsPrefabsRoot))
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Props");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[SetupPropsTool] Could not find shader 'Universal Render Pipeline/Lit'.");
                return;
            }

            // 1. Recursively locate all .fbx files inside Props/ (including folders named *.fbx)
            string[] fbxFiles = Directory.GetFiles(PropsModelsRoot, "*.fbx", SearchOption.AllDirectories);
            Dictionary<string, GameObject> modelAssets = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

            foreach (string rawPath in fbxFiles)
            {
                string fbxPath = rawPath.Replace("\\", "/");
                string modelDir = Path.GetDirectoryName(fbxPath)?.Replace("\\", "/");
                if (string.IsNullOrEmpty(modelDir)) continue;

                // Ensure any *_nor_gl* texture in this folder/subfolders is imported as NormalMap
                ConfigureNormalMaps(modelDir);

                // Extract/create Materials in <modelDir>/Materials/ with URP Lit & PBR maps
                ExtractAndConfigureMaterials(fbxPath, modelDir, urpLit);

                string key = Path.GetFileNameWithoutExtension(fbxPath);
                GameObject modelGo = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (modelGo != null && !modelAssets.ContainsKey(key))
                {
                    modelAssets[key] = modelGo;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 2. Build Prefabs with Mesh/BoxCollider in Assets/_Project/Prefabs/Props/
            GameObject pfStove = BuildStovePrefab(GetModel(modelAssets, "barrel_stove_1k"));
            GameObject pfLantern = BuildLanternPrefab(GetModel(modelAssets, "Lantern_01_1k"));
            GameObject pfWoodCrate = BuildBoxPropPrefab(GetModel(modelAssets, "wooden_crate_01_1k"), "PF_Prop_WoodenCrate", Vector3.one * 1.20f);
            GameObject pfPlasticCrate = BuildBoxPropPrefab(GetModel(modelAssets, "plastic_crate_01_1k"), "PF_Prop_PlasticCrate", Vector3.one * 1.50f);

            GameObject pfToolAxe = BuildToolPrefab(GetModel(modelAssets, "wooden_axe_02_1k"), "PF_Tool_WoodenAxe", Vector3.one * 0.78f, new Vector3(0f, 0.06f, 0f), false);
            GameObject pfToolPick = BuildToolPrefab(GetModel(modelAssets, "picke_dirty_01_1k"), "PF_Tool_Pickaxe", Vector3.one * 0.62f, new Vector3(0f, 0.02f, 0f), false);
            GameObject pfToolWrench = BuildToolPrefab(GetModel(modelAssets, "pipe_wrench_1k"), "PF_Tool_PipeWrench", Vector3.one * 1.15f, new Vector3(0f, 0.04f, 0f), false);
            GameObject pfToolTorch = BuildToolPrefab(GetModel(modelAssets, "small_plastic_torch_1k"), "PF_Tool_Flashlight", Vector3.one * 1.35f, Vector3.zero, true);

            AssetDatabase.SaveAssets();

            // 3. Place Props in active Stage1_TrainPrototype under root "TrainAndTrackProps"
            CleanupLegacyPropPlacements();

            GameObject rootObj = GameObject.Find("TrainAndTrackProps");
            if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
            rootObj = new GameObject("TrainAndTrackProps");
            rootObj.transform.position = Vector3.zero;

            GameObject onboardGroup = new GameObject("TrainOnboardProps");
            onboardGroup.transform.SetParent(rootObj.transform, false);

            GameObject trackGroup = new GameObject("TracksideProps");
            trackGroup.transform.SetParent(rootObj.transform, false);

            // Train world offsets (Train sits at 0,0,0 in Edit Mode)
            Transform trainTr = GameObject.Find("Train")?.transform;
            Vector3 trainOrigin = trainTr != null ? trainTr.position : Vector3.zero;

            // Barrel Stove on WorkshopCar floor (Y = 0.90)
            if (pfStove != null)
            {
                GameObject stove = (GameObject)PrefabUtility.InstantiatePrefab(pfStove, onboardGroup.transform);
                stove.name = "Prop_BarrelStove";
                stove.transform.position = trainOrigin + new Vector3(-1.28f, 0.90f, -2.50f);
                stove.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            }

            // Lanterns mounted on Locomotive, WorkshopCar, and CargoCar
            if (pfLantern != null)
            {
                InstantiateProp(pfLantern, "Prop_Lantern_Loco", trainOrigin + new Vector3(0f, 2.25f, 17.50f), Quaternion.identity, onboardGroup.transform);
                InstantiateProp(pfLantern, "Prop_Lantern_Workshop", trainOrigin + new Vector3(1.22f, 2.65f, -4.15f), Quaternion.identity, onboardGroup.transform);
                InstantiateProp(pfLantern, "Prop_Lantern_Cargo", trainOrigin + new Vector3(-1.22f, 2.65f, -16.65f), Quaternion.identity, onboardGroup.transform);
            }

            // Crates stacked inside CargoCar (aisle clear)
            if (pfWoodCrate != null && pfPlasticCrate != null)
            {
                InstantiateProp(pfWoodCrate, "Cargo_WoodenCrate_01", trainOrigin + new Vector3(-1.25f, 0.90f, -14.20f), Quaternion.Euler(0f, 90f, 0f), onboardGroup.transform);
                InstantiateProp(pfWoodCrate, "Cargo_WoodenCrate_02", trainOrigin + new Vector3(-1.25f, 0.90f, -12.60f), Quaternion.Euler(0f, 84f, 0f), onboardGroup.transform);
                InstantiateProp(pfWoodCrate, "Cargo_WoodenCrate_03", trainOrigin + new Vector3(1.28f, 0.90f, -9.20f), Quaternion.Euler(0f, 92f, 0f), onboardGroup.transform);
                InstantiateProp(pfPlasticCrate, "Cargo_PlasticCrate_01", trainOrigin + new Vector3(-1.22f, 1.34f, -14.20f), Quaternion.Euler(0f, 12f, 0f), onboardGroup.transform);
                InstantiateProp(pfPlasticCrate, "Cargo_PlasticCrate_02", trainOrigin + new Vector3(1.28f, 0.90f, -13.50f), Quaternion.Euler(0f, -8f, 0f), onboardGroup.transform);
            }

            // 8 Supply Crates scattered along both sides of railway track
            if (pfWoodCrate != null && pfPlasticCrate != null)
            {
                Terrain terr = GameObject.Find("Environment/PineValleyTerrain")?.GetComponent<Terrain>();
                int interLayer = LayerMask.NameToLayer("Interactable");
                Vector3[] trackSpots = {
                    new Vector3(4.8f, 0f, -13.0f),
                    new Vector3(-5.2f, 0f, -8.5f),
                    new Vector3(5.6f, 0f, 4.0f),
                    new Vector3(-5.4f, 0f, 10.5f),
                    new Vector3(6.0f, 0f, 18.0f),
                    new Vector3(-5.8f, 0f, 24.5f),
                    new Vector3(5.2f, 0f, 34.0f),
                    new Vector3(-6.2f, 0f, 42.0f)
                };

                for (int i = 0; i < trackSpots.Length; i++)
                {
                    Vector3 p = trackSpots[i];
                    if (terr != null) p.y = Mathf.Max(0f, terr.SampleHeight(p) + terr.transform.position.y);
                    GameObject pf = (i % 2 == 0) ? pfWoodCrate : pfPlasticCrate;
                    GameObject crate = InstantiateProp(pf, $"Track_SupplyCrate_{i + 1:00}", p, Quaternion.Euler(0f, (i * 47f) % 360f, 0f), trackGroup.transform);
                    if (interLayer >= 0)
                    {
                        foreach (Transform t in crate.GetComponentsInChildren<Transform>(true))
                            t.gameObject.layer = interLayer;
                    }
                    if (crate.GetComponent<SupplyChest>() == null)
                        crate.AddComponent<SupplyChest>().Initialize(i == 0);
                }
            }

            // Wire 4 handheld tools onto Player/CameraPivot/Main Camera/ToolHolder & PlayerToolController
            ConnectPlayerTools(pfToolAxe, pfToolPick, pfToolWrench, pfToolTorch);

            // Make distant pine valley trees within +-120m solid and harvestable (Wood / ResourceNode)
            int treeCount = SetupValleyHarvestableTrees();

            // 4. Hard-save open scene to disk
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveOpenScenes();

            Debug.Log($"[SetupPropsTool] Completed! Created prefabs & populated TrainAndTrackProps (onboard={onboardGroup.transform.childCount}, trackside={trackGroup.transform.childCount}, harvestableTrees={treeCount}). Scene saved={saved}.");
        }

        private static GameObject InstantiateProp(GameObject prefab, string name, Vector3 worldPos, Quaternion rot, Transform parent)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = worldPos;
            go.transform.rotation = rot;
            return go;
        }

        private static void CleanupLegacyPropPlacements()
        {
            foreach (string path in new[] {
                "Train/WorkshopCar/Prop_BarrelStove",
                "Train/Locomotive/Prop_Lantern_Loco",
                "Train/WorkshopCar/Prop_Lantern_Workshop",
                "Train/CargoCar/Prop_Lantern_Cargo",
                "Train/CargoCar/CargoStorageCrates",
                "Environment/TracksideSupplyProps"
            })
            {
                GameObject old = GameObject.Find(path);
                if (old != null) UnityEngine.Object.DestroyImmediate(old);
            }
        }

        private static void ConfigureNormalMaps(string modelDir)
        {
            string[] files = Directory.GetFiles(modelDir, "*.*", SearchOption.AllDirectories);
            foreach (string raw in files)
            {
                if (raw.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string lower = Path.GetFileName(raw).ToLowerInvariant();
                if (!lower.Contains("nor_gl")) continue;

                string assetPath = raw.Replace("\\", "/");
                TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
            }
        }

        private static void ExtractAndConfigureMaterials(string fbxPath, string modelDir, Shader urpLit)
        {
            string matDir = $"{modelDir}/Materials";
            if (!AssetDatabase.IsValidFolder(matDir))
                AssetDatabase.CreateFolder(modelDir, "Materials");

            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            Texture2D diff = FindTextureInDir(modelDir, "_diff");
            Texture2D norm = FindTextureInDir(modelDir, "_nor_gl");
            Texture2D metal = FindTextureInDir(modelDir, "_metal");
            Texture2D rough = FindTextureInDir(modelDir, "_rough");
            Texture2D arm = FindTextureInDir(modelDir, "_arm");

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            bool dirtyImporter = false;

            foreach (UnityEngine.Object obj in subAssets)
            {
                Material srcMat = obj as Material;
                if (srcMat == null) continue;

                string matPath = $"{matDir}/{srcMat.name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLit) { name = srcMat.name };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = urpLit;
                }

                bool isGlass = srcMat.name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isGlass)
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = 3000;
                    bool isLanternGlass = fbxPath.IndexOf("lantern", StringComparison.OrdinalIgnoreCase) >= 0;
                    mat.SetColor("_BaseColor", isLanternGlass ? new Color(1f, 0.85f, 0.55f, 0.35f) : new Color(0.85f, 0.92f, 1f, 0.32f));
                    mat.SetFloat("_Smoothness", 0.9f);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", isLanternGlass ? new Color(1f, 0.62f, 0.24f) * 1.4f : Color.black);
                }
                else
                {
                    mat.SetFloat("_Surface", 0f);
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = 2000;
                    mat.SetColor("_BaseColor", Color.white);
                    if (diff != null)
                    {
                        mat.SetTexture("_BaseMap", diff);
                        mat.SetTexture("_MainTex", diff);
                    }
                    if (norm != null)
                    {
                        mat.SetTexture("_BumpMap", norm);
                        mat.EnableKeyword("_NORMALMAP");
                        mat.SetFloat("_BumpScale", 1f);
                    }
                    Texture2D metMap = metal != null ? metal : (arm != null ? arm : rough);
                    if (metMap != null)
                    {
                        mat.SetTexture("_MetallicGlossMap", metMap);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                    if (arm != null && mat.HasProperty("_OcclusionMap"))
                        mat.SetTexture("_OcclusionMap", arm);

                    bool matte = fbxPath.IndexOf("crate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 fbxPath.IndexOf("axe", StringComparison.OrdinalIgnoreCase) >= 0;
                    mat.SetFloat("_Smoothness", matte ? 0.26f : 0.48f);
                }

                EditorUtility.SetDirty(mat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), srcMat.name), mat);
                dirtyImporter = true;
            }

            if (dirtyImporter) importer.SaveAndReimport();
        }

        private static Texture2D FindTextureInDir(string dir, string token)
        {
            string[] files = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories);
            foreach (string raw in files)
            {
                if (raw.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string fn = Path.GetFileNameWithoutExtension(raw).ToLowerInvariant();
                if (fn.Contains(token.ToLowerInvariant()))
                {
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(raw.Replace("\\", "/"));
                    if (tex != null) return tex;
                }
            }
            return null;
        }

        private static GameObject GetModel(Dictionary<string, GameObject> dict, string name)
        {
            return dict.TryGetValue(name, out GameObject go) ? go : null;
        }

        private static GameObject BuildStovePrefab(GameObject modelAsset)
        {
            if (modelAsset == null) return null;
            GameObject root = BuildBasePrefabRoot(modelAsset, "PF_Prop_BarrelStove", Vector3.one * 1.15f, true);

            GameObject fireLightGo = new GameObject("StoveFireLight");
            fireLightGo.transform.SetParent(root.transform, false);
            fireLightGo.transform.localPosition = new Vector3(0f, 0.55f, 0.25f);
            Light pl = fireLightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1f, 0.6196f, 0.2667f, 1f); // #FF9E44
            pl.intensity = 2.5f;
            pl.range = 6.0f;
            pl.shadows = LightShadows.Soft;

            GameObject psGo = new GameObject("StoveEmbers");
            psGo.transform.SetParent(root.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.98f, 0f);
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 1.4f;
            main.startSpeed = 0.65f;
            main.startSize = 0.08f;
            main.startColor = new Color(1f, 0.55f, 0.18f, 0.7f);
            main.maxParticles = 24;
            var emission = ps.emission; emission.rateOverTime = 8f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.08f;
            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Smoke.mat");

            return SaveAndDestroy(root, "PF_Prop_BarrelStove");
        }

        private static GameObject BuildLanternPrefab(GameObject modelAsset)
        {
            if (modelAsset == null) return null;
            GameObject root = BuildBasePrefabRoot(modelAsset, "PF_Prop_Lantern", Vector3.one * 1.35f, false);

            GameObject lightGo = new GameObject("LanternWarmLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            Light pl = lightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1f, 0.68f, 0.35f, 1f);
            pl.intensity = 2.3f;
            pl.range = 6.5f;

            return SaveAndDestroy(root, "PF_Prop_Lantern");
        }

        private static GameObject BuildBoxPropPrefab(GameObject modelAsset, string prefabName, Vector3 scale)
        {
            if (modelAsset == null) return null;
            GameObject root = BuildBasePrefabRoot(modelAsset, prefabName, scale, false);
            return SaveAndDestroy(root, prefabName);
        }

        private static GameObject BuildBasePrefabRoot(GameObject modelAsset, string name, Vector3 scale, bool convexMeshCollider)
        {
            GameObject root = new GameObject(name);
            GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = modelAsset.transform.localRotation;
            vis.transform.localScale = Vector3.Scale(modelAsset.transform.localScale, scale);

            bool hasBounds = TryComputeMeshBounds(vis, out Bounds b);
            if (hasBounds)
                vis.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);

            if (convexMeshCollider)
            {
                bool added = false;
                foreach (MeshFilter mf in vis.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = true;
                    added = true;
                    break;
                }
                if (!added && hasBounds)
                {
                    BoxCollider bc = root.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, b.size.y * 0.5f, 0f);
                    bc.size = b.size;
                }
            }
            else if (hasBounds)
            {
                BoxCollider bc = root.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, b.size.y * 0.5f, 0f);
                bc.size = b.size;
            }
            return root;
        }

        private static bool TryComputeMeshBounds(GameObject go, out Bounds worldBounds)
        {
            worldBounds = new Bounds();
            bool has = false;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iy = -1; iy <= 1; iy += 2)
                    {
                        for (int iz = -1; iz <= 1; iz += 2)
                        {
                            Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(ix, iy, iz));
                            Vector3 wc = m.MultiplyPoint3x4(corner);
                            if (!has) { worldBounds = new Bounds(wc, Vector3.zero); has = true; }
                            else worldBounds.Encapsulate(wc);
                        }
                    }
                }
            }
            return has;
        }

        private static GameObject BuildToolPrefab(GameObject modelAsset, string prefabName, Vector3 scale, Vector3 gripLocalPos, bool addSpotLight)
        {
            if (modelAsset == null) return null;
            GameObject root = new GameObject(prefabName);
            GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            vis.transform.localPosition = gripLocalPos;
            vis.transform.localRotation = modelAsset.transform.localRotation;
            vis.transform.localScale = Vector3.Scale(modelAsset.transform.localScale, scale);

            MeshFilter mf = vis.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
            }

            GameObject grip = new GameObject("Grip");
            grip.transform.SetParent(root.transform, false);
            grip.transform.localPosition = Vector3.zero;

            if (addSpotLight)
            {
                GameObject spotGo = new GameObject("TorchSpotLight");
                spotGo.transform.SetParent(root.transform, false);
                spotGo.transform.localPosition = new Vector3(0f, 0f, 0.16f);
                spotGo.transform.localRotation = Quaternion.identity;
                Light sl = spotGo.AddComponent<Light>();
                sl.type = LightType.Spot;
                sl.color = new Color(1f, 0.96f, 0.85f, 1f);
                sl.intensity = 5.5f;
                sl.range = 32f;
                sl.spotAngle = 48f;
                sl.innerSpotAngle = 22f;
                sl.shadows = LightShadows.Soft;
                sl.enabled = false;
            }

            return SaveAndDestroy(root, prefabName);
        }

        private static GameObject SaveAndDestroy(GameObject root, string prefabName)
        {
            string outPath = $"{PropsPrefabsRoot}/{prefabName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static ToolItemData EnsureFlashlightToolAsset()
        {
            const string path = "Assets/_Project/ScriptableObjects/Tool_Flashlight.asset";
            ToolItemData asset = AssetDatabase.LoadAssetAtPath<ToolItemData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<ToolItemData>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.toolType = ToolType.Flashlight;
            asset.displayName = "Flashlight";
            asset.tier = 1;
            asset.damage = 5f;
            asset.harvestPower = 5f;
            asset.repairAmount = 0f;
            asset.swingCooldown = 0.25f;
            asset.range = 4.0f;
            asset.canHarvestWood = false;
            asset.canHarvestOre = false;
            asset.canRepairTrain = false;
            asset.isWeapon = false;
            asset.isRanged = false;
            asset.visualColor = new Color(1f, 0.92f, 0.5f, 1f);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static void ConnectPlayerTools(GameObject pfAxe, GameObject pfPick, GameObject pfWrench, GameObject pfTorch)
        {
            GameObject player = GameObject.Find("Player");
            if (player == null) return;
            PlayerToolController ptc = player.GetComponent<PlayerToolController>();
            Inventory inv = player.GetComponent<Inventory>();
            if (ptc == null) return;

            SerializedObject soPtc = new SerializedObject(ptc);
            Transform toolHolder = soPtc.FindProperty("toolHolder").objectReferenceValue as Transform;
            Transform camTr = soPtc.FindProperty("cameraTransform").objectReferenceValue as Transform;
            if (toolHolder == null) toolHolder = player.transform.Find("CameraPivot/Main Camera/ToolHolder");
            if (camTr == null) camTr = player.transform.Find("CameraPivot/Main Camera");
            if (toolHolder == null || camTr == null) return;

            toolHolder.localPosition = new Vector3(0.34f, -0.26f, 0.56f);
            toolHolder.localRotation = Quaternion.identity;
            toolHolder.localScale = Vector3.one;

            // Remove old flashlight if placed directly on camera
            Transform oldCamTorch = camTr.Find("Visual_Flashlight");
            if (oldCamTorch != null) UnityEngine.Object.DestroyImmediate(oldCamTorch.gameObject);

            Func<GameObject, string, Vector3, Vector3, GameObject> replaceVis = (pref, objName, lPos, lRot) =>
            {
                if (pref == null) return null;
                Transform old = toolHolder.Find(objName);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pref, toolHolder);
                go.name = objName;
                go.transform.localPosition = lPos;
                go.transform.localRotation = Quaternion.Euler(lRot);
                foreach (Collider col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                return go;
            };

            GameObject vAxe = replaceVis(pfAxe, "Visual_Axe", new Vector3(0f, 0.04f, 0.02f), new Vector3(14f, -15f, 8f));
            GameObject vPick = replaceVis(pfPick, "Visual_Pickaxe", new Vector3(0f, 0.02f, 0.04f), new Vector3(14f, 75f, -6f));
            GameObject vHammer = replaceVis(pfWrench, "Visual_Hammer", new Vector3(0f, 0.05f, 0.02f), new Vector3(16f, -72f, 10f));
            GameObject vTorch = replaceVis(pfTorch, "Visual_Flashlight", new Vector3(0f, 0.13f, 0.04f), new Vector3(4f, -6f, 0f));

            Light tLight = vTorch != null ? vTorch.GetComponentInChildren<Light>(true) : null;
            if (tLight != null) tLight.enabled = false;

            if (vAxe != null) soPtc.FindProperty("visualAxe").objectReferenceValue = vAxe;
            if (vPick != null) soPtc.FindProperty("visualPickaxe").objectReferenceValue = vPick;
            if (vHammer != null) soPtc.FindProperty("visualHammer").objectReferenceValue = vHammer;
            if (vTorch != null) soPtc.FindProperty("visualTorch").objectReferenceValue = vTorch;
            if (tLight != null) soPtc.FindProperty("torchLight").objectReferenceValue = tLight;
            soPtc.ApplyModifiedProperties();
            EditorUtility.SetDirty(ptc);

            // Wire all 4 hotbar slots cleanly (1: Axe, 2: Pickaxe, 3: Pipe Wrench / Repair Hammer, 4: Flashlight)
            ToolItemData soAxe = AssetDatabase.LoadAssetAtPath<ToolItemData>("Assets/_Project/ScriptableObjects/Tool_Axe.asset");
            ToolItemData soPick = AssetDatabase.LoadAssetAtPath<ToolItemData>("Assets/_Project/ScriptableObjects/Tool_Pickaxe.asset");
            ToolItemData soHammer = AssetDatabase.LoadAssetAtPath<ToolItemData>("Assets/_Project/ScriptableObjects/Tool_RepairHammer.asset");
            ToolItemData soTorch = EnsureFlashlightToolAsset();

            if (inv != null)
            {
                SerializedObject soInv = new SerializedObject(inv);
                SerializedProperty hb = soInv.FindProperty("hotbar");
                hb.arraySize = 4;
                if (soAxe != null) hb.GetArrayElementAtIndex(0).objectReferenceValue = soAxe;
                if (soPick != null) hb.GetArrayElementAtIndex(1).objectReferenceValue = soPick;
                if (soHammer != null) hb.GetArrayElementAtIndex(2).objectReferenceValue = soHammer;
                if (soTorch != null) hb.GetArrayElementAtIndex(3).objectReferenceValue = soTorch;
                soInv.ApplyModifiedProperties();
                EditorUtility.SetDirty(inv);
            }
        }

        private static int SetupValleyHarvestableTrees()
        {
            GameObject pfp = GameObject.Find("Environment/PineForestProps");
            if (pfp == null) return 0;

            ResourceNodeData nodeTreeData = AssetDatabase.LoadAssetAtPath<ResourceNodeData>("Assets/_Project/ScriptableObjects/Node_Tree.asset");
            int resLayer = LayerMask.NameToLayer("Resource");
            if (resLayer < 0) resLayer = LayerMask.NameToLayer("Interactable");

            // 1. Promote painted Terrain tree instances within the walkable Stage 1 valley (|X| <= 120m, Z in [-80..160])
            GameObject terrGo = GameObject.Find("Environment/PineValleyTerrain");
            if (terrGo != null)
            {
                Terrain terr = terrGo.GetComponent<Terrain>();
                TerrainCollider tc = terrGo.GetComponent<TerrainCollider>();
                if (tc != null) tc.enabled = true;

                if (terr != null && terr.terrainData != null && terr.terrainData.treeInstances.Length > 0)
                {
                    TerrainData td = terr.terrainData;
                    TreePrototype[] protos = td.treePrototypes;
                    TreeInstance[] src = td.treeInstances;
                    List<TreeInstance> kept = new List<TreeInstance>(src.Length);

                    List<Vector2> existingXZ = new List<Vector2>();
                    foreach (Transform child in pfp.transform)
                    {
                        if (child.name.StartsWith("PF_Pine_Tree", StringComparison.OrdinalIgnoreCase))
                            existingXZ.Add(new Vector2(child.position.x, child.position.z));
                    }

                    Vector3 tOrigin = terrGo.transform.position;
                    Vector3 tSize = td.size;
                    int promoted = 0;

                    for (int i = 0; i < src.Length; i++)
                    {
                        TreeInstance ti = src[i];
                        Vector3 wp = new Vector3(
                            tOrigin.x + ti.position.x * tSize.x,
                            tOrigin.y + ti.position.y * tSize.y,
                            tOrigin.z + ti.position.z * tSize.z
                        );

                        bool inWalkableValley = Mathf.Abs(wp.x) <= 120f && wp.z >= -80f && wp.z <= 160f;
                        if (!inWalkableValley || ti.prototypeIndex < 0 || ti.prototypeIndex >= protos.Length || protos[ti.prototypeIndex].prefab == null)
                        {
                            kept.Add(ti);
                            continue;
                        }

                        // Avoid duplicating if already promoted near wp
                        bool dup = false;
                        for (int k = 0; k < existingXZ.Count; k++)
                        {
                            Vector2 d = existingXZ[k] - new Vector2(wp.x, wp.z);
                            if (d.sqrMagnitude < 1.2f) { dup = true; break; }
                        }
                        if (dup) continue;

                        GameObject pf = protos[ti.prototypeIndex].prefab;
                        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pf, pfp.transform);
                        go.name = $"{pf.name}_Valley_{promoted + 1:000}";
                        go.transform.position = wp;
                        go.transform.rotation = Quaternion.Euler(0f, ti.rotation * Mathf.Rad2Deg, 0f);
                        go.transform.localScale = new Vector3(ti.widthScale, ti.heightScale, ti.widthScale);
                        existingXZ.Add(new Vector2(wp.x, wp.z));
                        promoted++;
                    }

                    if (promoted > 0)
                    {
                        td.treeInstances = kept.ToArray();
                        EditorUtility.SetDirty(td);
                        AssetDatabase.SaveAssets();
                        Debug.Log($"[SetupPropsTool] Promoted {promoted} valley terrain trees into solid choppable Prefabs (remaining terrain trees={kept.Count}).");
                    }
                }
            }

            // 2. Attach non-trigger trunk CapsuleCollider + Layer Resource + ResourceNode (Wood) to every pine tree within |X| <= 120m
            int configured = 0;
            foreach (Transform c in pfp.transform)
            {
                if (!c.name.StartsWith("PF_Pine_Tree", StringComparison.OrdinalIgnoreCase)) continue;
                if (Mathf.Abs(c.position.x) > 120f) continue;

                bool isSmall = c.name.IndexOf("Small", StringComparison.OrdinalIgnoreCase) >= 0;

                CapsuleCollider rootCap = c.GetComponent<CapsuleCollider>();
                if (rootCap == null) rootCap = c.gameObject.AddComponent<CapsuleCollider>();
                rootCap.enabled = true;
                rootCap.isTrigger = false;
                rootCap.direction = 1;
                rootCap.center = isSmall ? new Vector3(0f, 1.9f, 0f) : new Vector3(0f, 2.8f, 0f);
                rootCap.radius = isSmall ? 0.36f : 0.48f;
                rootCap.height = isSmall ? 4.2f : 6.0f;

                // Disable oversized foliage/LOD CapsuleColliders (~4.5m radius) so player reaches the actual wood trunk
                foreach (Transform child in c)
                {
                    foreach (Collider subCol in child.GetComponentsInChildren<Collider>(true))
                        subCol.enabled = false;
                }

                if (resLayer >= 0)
                {
                    foreach (Transform t in c.GetComponentsInChildren<Transform>(true))
                        t.gameObject.layer = resLayer;
                }

                if (nodeTreeData != null)
                {
                    ResourceNode rn = c.GetComponent<ResourceNode>();
                    if (rn == null) rn = c.gameObject.AddComponent<ResourceNode>();
                    SerializedObject soRn = new SerializedObject(rn);
                    soRn.FindProperty("data").objectReferenceValue = nodeTreeData;
                    soRn.FindProperty("nodeCollider").objectReferenceValue = rootCap;
                    soRn.FindProperty("visualRoot").objectReferenceValue = c;
                    soRn.ApplyModifiedProperties();
                    EditorUtility.SetDirty(rn);
                }

                configured++;
            }

            // Also ensure original ResourceNodes trees are non-trigger & on Resource layer
            GameObject rnParent = GameObject.Find("ResourceNodes");
            if (rnParent != null)
            {
                foreach (Transform c in rnParent.transform)
                {
                    foreach (Collider col in c.GetComponentsInChildren<Collider>(true)) col.isTrigger = false;
                    if (resLayer >= 0 && c.name.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        foreach (Transform t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = resLayer;
                    }
                }
            }

            return configured;
        }
    }
}
