using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Train;
using TrainSimulator.World;

namespace TrainSimulator.EditorTools
{
    public static class AssembleBoxcarAndStation
    {
        private const string ScenePath = "Assets/_Project/Scenes/Stage1_TrainPrototype.unity";

        private const string GevoFbxPath = "Assets/_Project/Models/Train/Locomotive/Gevo.fbx";
        private const string BoxcarFbxPath = "Assets/_Project/Models/Train/Boxcar/boxcart.FBX";
        private const string PolesFolderPath = "Assets/_Project/Models/Props/modular_electricity_poles_1k";
        private const string PolesFbxPath = "Assets/_Project/Models/Props/modular_electricity_poles_1k/modular_electricity_poles_1k.fbx";
        private const string LanternFbxPath = "Assets/_Project/Models/Props/Lantern_01_1k.fbx/Lantern_01_1k.fbx";
        private const string WoodenCratePrefabPath = "Assets/_Project/Prefabs/Props/PF_Prop_WoodenCrate.prefab";
        private const string CrystalObjPath = "Assets/_Project/Models/SM_CrystalCluster.obj";

        private const string StationProjectRoot = "Assets/_Project/Models/Station";
        private const string StationLegacyRoot = "Assets/Japanese_Station";

        private const string BoxcarPrefabPath = "Assets/_Project/Prefabs/Train/BoxcarWagon_Prefab.prefab";
        private const string StationPrefabPath = "Assets/_Project/Prefabs/World/JapaneseStation_Prefab.prefab";
        private const string PropsPrefabsRoot = "Assets/_Project/Prefabs/Props";

        private static readonly Color WarmAmberColor = new Color(1.0f, 0.6196f, 0.2667f, 1f); // #FF9E44
        private static readonly Color ColdFogColor = new Color(0.20f, 0.28f, 0.36f, 1f);
        private static readonly Color ColdDayLightColor = new Color(0.58f, 0.70f, 0.85f, 1f);

        [MenuItem("Tools/Assemble Boxcar And Daily Station")]
        public static void AssembleAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[AssembleBoxcarAndStation] Cannot run while in Play Mode.");
                return;
            }

            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (File.Exists(ScenePath))
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[AssembleBoxcarAndStation] Shader 'Universal Render Pipeline/Lit' not found.");
                return;
            }

            AssetDatabase.Refresh();

            // 1. Convert Materials for Boxcar, Poles, Props, and Japanese Station to URP Lit
            ConvertAllTargetMaterialsToUrpLit(urpLit);

            // 2. Update BoxcarWagon_Prefab.prefab and replace scene CargoCar shell + add rear lantern
            GameObject boxcarPrefab = BuildOrUpdateBoxcarPrefab();
            UpgradeSceneCargoBoxcar(boxcarPrefab);

            // 3. Package JapaneseStation_Prefab.prefab & place Day 1 station + poles + cold fog + clearing props
            GameObject stationPrefab = BuildJapaneseStationPrefab();
            GameObject day1Station = PlaceDay1Station(stationPrefab);
            RelocateConflictingTrackProps(day1Station);

            GameObject[] polePrefabs = EnsureElectricityPolePrefabs();
            PlaceElectricityPolesBehindStation(polePrefabs);
            ApplyCoolFogAndWarmContrastLighting();
            BuildStop0ResourceClearingAndBarricade();

            // 4. Wire StationArrivalController onto _Core + TrackSystem + Train + TimeManager
            WireStationArrivalSystem(stationPrefab, day1Station);

            // 5. Hard-save assets and open scene
            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveOpenScenes();

            Debug.Log($"[AssembleBoxcarAndStation] Complete! BoxcarPrefab={(boxcarPrefab != null ? BoxcarPrefabPath : "null")}, StationPrefab={(stationPrefab != null ? StationPrefabPath : "null")}, Day1Station={(day1Station != null ? day1Station.name : "null")}, SceneSaved={saved}");
        }

        // =====================================================================
        // 1. URP LIT MATERIAL CONVERSION
        // =====================================================================
        private static void ConvertAllTargetMaterialsToUrpLit(Shader urpLit)
        {
            ConvertModelMaterialsToUrpLit(GevoFbxPath, urpLit, false);
            ConvertModelMaterialsToUrpLit(BoxcarFbxPath, urpLit, false);
            ConfigureNormalMaps(PolesFolderPath);
            ConvertModelMaterialsToUrpLit(PolesFbxPath, urpLit, true);
            EnsureFolderMaterialsUrpLit("Assets/_Project/Models/Train", urpLit);
            EnsureFolderMaterialsUrpLit(PolesFolderPath, urpLit);
            EnsureFolderMaterialsUrpLit("Assets/_Project/Models/Props", urpLit);

            // Japanese Station under Assets/_Project/Models/Station (and legacy folder if present)
            if (AssetDatabase.IsValidFolder(StationProjectRoot))
            {
                ConfigureJapaneseStationFolderMaterials(StationProjectRoot, urpLit);
            }
            if (AssetDatabase.IsValidFolder(StationLegacyRoot))
            {
                ConfigureJapaneseStationFolderMaterials(StationLegacyRoot, urpLit);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ConfigureJapaneseStationFolderMaterials(string rootFolder, Shader urpLit)
        {
            string matDir = $"{rootFolder}/Materials";
            if (!AssetDatabase.IsValidFolder(matDir))
                AssetDatabase.CreateFolder(rootFolder, "Materials");

            Texture2D atlasTex = FindStationTexture(rootFolder, "texture_atlass")
                              ?? FindStationTexture(StationLegacyRoot, "texture_atlass");
            Texture2D imagesTex = FindStationTexture(rootFolder, "images")
                               ?? FindStationTexture(StationLegacyRoot, "images");

            Material matMain = EnsureStationUrpMaterial($"{matDir}/M_Japanese_Station.mat", urpLit, atlasTex);
            Material matImages = EnsureStationUrpMaterial($"{matDir}/M_iamges.mat", urpLit, imagesTex);

            EnsureFolderMaterialsUrpLit(rootFolder, urpLit);

            string modelsDir = $"{rootFolder}/Models";
            if (Directory.Exists(modelsDir))
            {
                foreach (string rawFbx in Directory.GetFiles(modelsDir, "*.fbx", SearchOption.AllDirectories))
                {
                    string fbxPath = rawFbx.Replace("\\", "/");
                    ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                    if (importer == null) continue;

                    var externalMap = importer.GetExternalObjectMap();
                    bool dirty = false;
                    foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                    {
                        Material embedded = obj as Material;
                        if (embedded == null) continue;

                        bool useImages = embedded.name.IndexOf("iamge", StringComparison.OrdinalIgnoreCase) >= 0
                                      || embedded.name.IndexOf("image", StringComparison.OrdinalIgnoreCase) >= 0;
                        Material targetMat = useImages ? matImages : matMain;
                        if (targetMat == null) continue;

                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                        if (!externalMap.TryGetValue(id, out UnityEngine.Object existingMap) || existingMap != targetMat)
                        {
                            importer.AddRemap(id, targetMat);
                            dirty = true;
                        }
                    }

                    if (dirty) importer.SaveAndReimport();
                }
            }
        }

        private static Texture2D FindStationTexture(string rootFolder, string namePrefix)
        {
            string texDir = $"{rootFolder}/Textures";
            if (!Directory.Exists(texDir)) return null;
            foreach (string raw in Directory.GetFiles(texDir, "*.*", SearchOption.AllDirectories))
            {
                if (raw.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string fn = Path.GetFileNameWithoutExtension(raw);
                if (fn.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(raw.Replace("\\", "/"));
                    if (tex != null) return tex;
                }
            }
            return null;
        }

        private static Material EnsureStationUrpMaterial(string matPath, Shader urpLit, Texture2D mainTex)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = Path.GetFileNameWithoutExtension(matPath) };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetFloat("_Surface", 0f);
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 2000;
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.25f);
            if (mainTex != null)
            {
                mat.SetTexture("_BaseMap", mainTex);
                mat.SetTexture("_MainTex", mainTex);
                mat.SetTextureScale("_BaseMap", Vector2.one);
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureNormalMaps(string rootDir)
        {
            if (!Directory.Exists(rootDir)) return;
            foreach (string raw in Directory.GetFiles(rootDir, "*.*", SearchOption.AllDirectories))
            {
                if (raw.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (Path.GetFileName(raw).IndexOf("nor_gl", StringComparison.OrdinalIgnoreCase) < 0) continue;

                string assetPath = raw.Replace("\\", "/");
                TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
            }
        }

        private static void ConvertModelMaterialsToUrpLit(string fbxPath, Shader urpLit, bool bindPolePbrTextures)
        {
            if (!File.Exists(fbxPath)) return;
            string modelDir = Path.GetDirectoryName(fbxPath)?.Replace("\\", "/");
            if (string.IsNullOrEmpty(modelDir)) return;

            string matDir = $"{modelDir}/Materials";
            if (!AssetDatabase.IsValidFolder(matDir))
                AssetDatabase.CreateFolder(modelDir, "Materials");

            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            var externalMap = importer.GetExternalObjectMap();
            bool dirtyImporter = false;

            foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                Material srcMat = obj as Material;
                if (srcMat == null) continue;

                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), srcMat.name);
                Material mat = null;
                if (externalMap.TryGetValue(id, out UnityEngine.Object existingObj))
                    mat = existingObj as Material;

                string matPath = $"{matDir}/{srcMat.name}.mat";
                if (mat == null) mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

                if (mat == null)
                {
                    mat = new Material(urpLit) { name = srcMat.name };
                    if (srcMat.HasProperty("_Color")) mat.SetColor("_BaseColor", srcMat.color);
                    else if (srcMat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", srcMat.GetColor("_BaseColor"));
                    mat.SetFloat("_Smoothness", 0.35f);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else if (mat.shader != urpLit)
                {
                    Color prevColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                        : (mat.HasProperty("_Color") ? mat.color : Color.white);
                    Texture prevTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap")
                        : (mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null);
                    mat.shader = urpLit;
                    mat.SetColor("_BaseColor", prevColor);
                    if (prevTex != null) mat.SetTexture("_BaseMap", prevTex);
                }

                if (bindPolePbrTextures)
                {
                    BindPoleTexturesIfMissing(mat, modelDir);
                }

                EditorUtility.SetDirty(mat);
                if (!externalMap.TryGetValue(id, out UnityEngine.Object mapped) || mapped != mat)
                {
                    importer.AddRemap(id, mat);
                    dirtyImporter = true;
                }
            }

            if (dirtyImporter) importer.SaveAndReimport();
        }

        private static void BindPoleTexturesIfMissing(Material mat, string modelDir)
        {
            bool isPieces = mat.name.IndexOf("pieces", StringComparison.OrdinalIgnoreCase) >= 0;
            string prefix = isPieces ? "modular_electricity_poles_pieces" : "modular_electricity_poles";

            Texture2D diff = FindExactTexture(modelDir, prefix + "_diff");
            Texture2D norm = FindExactTexture(modelDir, prefix + "_nor_gl");
            Texture2D metal = FindExactTexture(modelDir, prefix + "_metal");

            if (diff != null && mat.GetTexture("_BaseMap") == null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTexture("_MainTex", diff);
                mat.SetColor("_BaseColor", Color.white);
            }
            if (norm != null && mat.GetTexture("_BumpMap") == null)
            {
                mat.SetTexture("_BumpMap", norm);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metal != null && mat.GetTexture("_MetallicGlossMap") == null)
            {
                mat.SetTexture("_MetallicGlossMap", metal);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
        }

        private static Texture2D FindExactTexture(string dir, string startsWithToken)
        {
            if (!Directory.Exists(dir)) return null;
            foreach (string raw in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                if (raw.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string fn = Path.GetFileNameWithoutExtension(raw);
                if (fn.StartsWith(startsWithToken, StringComparison.OrdinalIgnoreCase))
                {
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(raw.Replace("\\", "/"));
                    if (tex != null) return tex;
                }
            }
            return null;
        }

        private static void EnsureFolderMaterialsUrpLit(string folder, Shader urpLit)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (mat != null && mat.shader != urpLit)
                {
                    Color col = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                        : (mat.HasProperty("_Color") ? mat.color : Color.white);
                    Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap")
                        : (mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null);
                    mat.shader = urpLit;
                    mat.SetColor("_BaseColor", col);
                    if (tex != null)
                    {
                        mat.SetTexture("_BaseMap", tex);
                        mat.SetTexture("_MainTex", tex);
                    }
                    EditorUtility.SetDirty(mat);
                }
            }
        }

        // =====================================================================
        // 2. BOXCAR PREFAB & SCENE CAR REPLACEMENT
        // =====================================================================
        private static GameObject BuildOrUpdateBoxcarPrefab()
        {
            EnsureAssetFolder("Assets/_Project/Prefabs");
            EnsureAssetFolder("Assets/_Project/Prefabs/Train");

            GameObject boxcarAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BoxcarFbxPath);
            if (boxcarAsset == null)
            {
                Debug.LogError($"[AssembleBoxcarAndStation] Could not load {BoxcarFbxPath}");
                return null;
            }

            GameObject root = new GameObject("BoxcarWagon_Prefab");
            PopulateBoxcarGeometryAndColliders(root.transform, boxcarAsset);

            GameObject frontCoupler = new GameObject("FrontCoupler");
            frontCoupler.transform.SetParent(root.transform, false);
            frontCoupler.transform.localPosition = new Vector3(0f, 1f, 6.7597437f);

            GameObject rearCoupler = new GameObject("RearCoupler");
            rearCoupler.transform.SetParent(root.transform, false);
            rearCoupler.transform.localPosition = new Vector3(0f, 1f, -6.7461023f);

            // Warm interior ceiling light
            GameObject warmLight = new GameObject("BoxcarWarmLight");
            warmLight.transform.SetParent(root.transform, false);
            warmLight.transform.localPosition = new Vector3(0f, 2.9714708f, -0.40552998f);
            Light pl = warmLight.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = WarmAmberColor;
            pl.intensity = 2.4f;
            pl.range = 8.5f;
            SanityLightZone slz = warmLight.AddComponent<SanityLightZone>();
            slz.SetRadius(6.5f);

            // Rear corner Lantern_01_1k with warm #FF9E44 PointLight
            AttachRearCornerLantern(root.transform, new Vector3(1.68f, 2.75f, -6.15f));

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, BoxcarPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static void PopulateBoxcarGeometryAndColliders(Transform parent, GameObject boxcarAsset)
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(boxcarAsset, parent);
            model.name = "Model";
            model.transform.localPosition = new Vector3(3.1143148f, 0.055520713f, 8.16f);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = new Vector3(1.173f, 0.88f, 1.0f);

            foreach (string hiddenName in new[] { "Layer0_001", "Tracks_001" })
            {
                Transform sub = model.transform.Find(hiddenName);
                if (sub != null) sub.gameObject.SetActive(false);
            }

            int trainFloorLayer = LayerMask.NameToLayer("TrainFloor");
            if (trainFloorLayer < 0) trainFloorLayer = 0;

            CreateColliderChild(parent, "Collider_Floor", trainFloorLayer,
                new Vector3(0f, 1.1314707f, 0.15623617f), new Vector3(3.4721465f, 0.28f, 13.069072f));
            CreateColliderChild(parent, "Collider_Roof", 0,
                new Vector3(0f, 3.6253104f, 0.04269266f), new Vector3(3.718244f, 0.8076792f, 13.105337f));

            // Side walls split around >= 2.2m (2.98m) sliding doorway opening [-1.87 .. +1.11]
            CreateColliderChild(parent, "Collider_LeftWall_Rear", 0,
                new Vector3(-1.650822f, 2.1987872f, -4.124006f), new Vector3(0.18f, 1.8546332f, 4.508588f));
            CreateColliderChild(parent, "Collider_LeftWall_Front", 0,
                new Vector3(-1.650822f, 2.1987872f, 3.89925f), new Vector3(0.18f, 1.8546332f, 5.583044f));
            CreateColliderChild(parent, "Collider_RightWall_Rear", 0,
                new Vector3(1.6613244f, 2.1987872f, -4.124006f), new Vector3(0.18f, 1.8546332f, 4.508588f));
            CreateColliderChild(parent, "Collider_RightWall_Front", 0,
                new Vector3(1.6613244f, 2.1987872f, 3.89925f), new Vector3(0.18f, 1.8546332f, 5.583044f));

            CreateColliderChild(parent, "Collider_FrontWall", 0,
                new Vector3(0f, 2.1987872f, 5.5672398f), new Vector3(3.4721465f, 1.8546332f, 0.2f));
            CreateColliderChild(parent, "Collider_RearWall", 0,
                new Vector3(0f, 2.1987872f, -6.2783f), new Vector3(3.4721465f, 1.8546332f, 0.2f));
        }

        private static void UpgradeSceneCargoBoxcar(GameObject boxcarPrefab)
        {
            GameObject train = GameObject.Find("Train");
            GameObject cargoCar = GameObject.Find("Train/CargoCar");
            if (train == null || cargoCar == null)
            {
                Debug.LogWarning("[AssembleBoxcarAndStation] Train/CargoCar not found in scene.");
                return;
            }

            // Hide MeshRenderers and disable old blocking cube wall/floor colliders on legacy primitives
            foreach (Transform child in cargoCar.transform)
            {
                if (child.name == "Boxcar_Shell" || child.name == "CargoWarmLight" || child.name == "CargoRearCoupler")
                    continue;

                foreach (MeshRenderer mr in child.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Undo.RecordObject(mr, "Hide legacy CargoCar MeshRenderer");
                    mr.enabled = false;
                    EditorUtility.SetDirty(mr);
                }

                if (child.name != "Cargo_RearRamp")
                {
                    foreach (Collider col in child.GetComponentsInChildren<Collider>(true))
                    {
                        Undo.RecordObject(col, "Disable legacy CargoCar Collider");
                        col.enabled = false;
                        EditorUtility.SetDirty(col);
                    }
                }
            }

            // Adjust rear ramp slightly so player steps smoothly up to the new Boxcar floor (y = 1.27)
            Transform rearRamp = cargoCar.transform.Find("Cargo_RearRamp");
            if (rearRamp != null)
            {
                rearRamp.localPosition = new Vector3(0f, 0.58f, -19.85f);
                rearRamp.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                rearRamp.localScale = new Vector3(2.4f, 0.14f, 2.65f);
                EditorUtility.SetDirty(rearRamp);
            }

            Transform existingShell = cargoCar.transform.Find("Boxcar_Shell");
            if (existingShell != null) UnityEngine.Object.DestroyImmediate(existingShell.gameObject);

            GameObject boxcarAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BoxcarFbxPath);
            if (boxcarAsset != null)
            {
                GameObject shell = new GameObject("Boxcar_Shell");
                shell.transform.SetParent(cargoCar.transform, false);
                shell.transform.localPosition = new Vector3(0f, 0f, -12.60f);
                PopulateBoxcarGeometryAndColliders(shell.transform, boxcarAsset);
                AttachRearCornerLantern(shell.transform, new Vector3(1.68f, 2.75f, -6.15f));
                EditorUtility.SetDirty(shell);
            }

            // Lift existing CargoCar onboard props to rest cleanly on the new Boxcar floor (y = 1.27)
            GameObject onboardProps = GameObject.Find("TrainAndTrackProps/TrainOnboardProps");
            if (onboardProps != null)
            {
                foreach (Transform prop in onboardProps.transform)
                {
                    if (prop.name.StartsWith("Cargo_", StringComparison.Ordinal))
                    {
                        Vector3 p = prop.position;
                        if (prop.name == "Cargo_PlasticCrate_01")
                            p.y = 1.71f;
                        else if (p.y < 1.20f)
                            p.y = 1.27f;
                        prop.position = p;
                        EditorUtility.SetDirty(prop);
                    }
                    else if (prop.name == "Prop_Lantern_Cargo")
                    {
                        prop.position = new Vector3(-1.35f, 2.85f, -18.30f);
                        EditorUtility.SetDirty(prop);
                    }
                }
            }

            // Re-wire TrainCarBuilder station to updated BoxcarWagon_Prefab
            Transform rearCoupler = cargoCar.transform.Find("CargoRearCoupler");
            TrainCarBuilder builder = train.GetComponentInChildren<TrainCarBuilder>(true);
            if (builder != null)
            {
                SerializedObject so = new SerializedObject(builder);
                if (boxcarPrefab != null) so.FindProperty("boxcarPrefab").objectReferenceValue = boxcarPrefab;
                if (rearCoupler != null) so.FindProperty("currentTailCoupler").objectReferenceValue = rearCoupler;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(builder);
            }

            // Ensure TrainController maxTrackZ supports multi-day 06:00 AM station approaches
            TrainController tc = train.GetComponent<TrainController>();
            if (tc != null)
            {
                SerializedObject soTc = new SerializedObject(tc);
                SerializedProperty maxTrackProp = soTc.FindProperty("maxTrackZ");
                if (maxTrackProp != null && maxTrackProp.floatValue < 5000f)
                {
                    maxTrackProp.floatValue = 5000f;
                    soTc.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(tc);
                }
            }
        }

        private static void AttachRearCornerLantern(Transform parent, Vector3 localPos)
        {
            GameObject lanternHolder = new GameObject("BoxcarRearLantern");
            lanternHolder.transform.SetParent(parent, false);
            lanternHolder.transform.localPosition = localPos;

            // Small iron mounting bracket
            Material ironMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_TrainIron.mat");
            GameObject bracket = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bracket.name = "LanternBracket";
            bracket.transform.SetParent(lanternHolder.transform, false);
            bracket.transform.localPosition = new Vector3(-0.08f, 0.28f, 0f);
            bracket.transform.localScale = new Vector3(0.24f, 0.05f, 0.06f);
            if (ironMat != null) bracket.GetComponent<Renderer>().sharedMaterial = ironMat;
            UnityEngine.Object.DestroyImmediate(bracket.GetComponent<Collider>());

            GameObject lanternAsset = AssetDatabase.LoadAssetAtPath<GameObject>(LanternFbxPath);
            if (lanternAsset != null)
            {
                GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(lanternAsset, lanternHolder.transform);
                vis.name = "Lantern_01_1k";
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localScale = Vector3.one * 1.45f;
            }

            GameObject lightObj = new GameObject("LanternWarmPointLight");
            lightObj.transform.SetParent(lanternHolder.transform, false);
            lightObj.transform.localPosition = new Vector3(0.14f, 0.16f, 0f);
            Light pl = lightObj.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = WarmAmberColor;
            pl.intensity = 5.2f;
            pl.range = 11.5f;
            pl.shadows = LightShadows.Soft;

            SanityLightZone slz = lightObj.AddComponent<SanityLightZone>();
            slz.SetRadius(7.0f);
        }

        private static void CreateColliderChild(Transform parent, string childName, int layer, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject(childName);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        // =====================================================================
        // 3. JAPANESE STATION PREFAB & DAY 1 SCENE ASSEMBLY
        // =====================================================================
        private static GameObject BuildJapaneseStationPrefab()
        {
            EnsureAssetFolder("Assets/_Project/Prefabs");
            EnsureAssetFolder("Assets/_Project/Prefabs/World");

            GameObject root = new GameObject("JapaneseStation_Prefab");
            GameObject layout = new GameObject("StationLayout");
            layout.transform.SetParent(root.transform, false);

            // Demo reference origin: Station_Platform at (0.9074615, 0, -0.54566836) rotated 180 deg Y.
            // Mapping to trackside (+X facing train, +Z forward along rails):
            // mappedPos = (-demoDeltaZ, demoDeltaY, +demoDeltaX), rotY = 90 deg.
            Vector3 demoPlatOrigin = new Vector3(0.9074615f, 0f, -0.54566836f);

            GameObject platform = InstantiateStationModel("Station_Platform", layout.transform, Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            if (platform == null)
            {
                Debug.LogError($"[AssembleBoxcarAndStation] Missing Station_Platform.fbx under {StationProjectRoot}/Models/");
                UnityEngine.Object.DestroyImmediate(root);
                return null;
            }

            // Compute platform bounds in root space and align front curb (max.x) to local x = 0, bottom (min.y) to 0, center Z to 0
            Bounds platBounds = ComputeHierarchyBounds(platform);
            Vector3 layoutShift = new Vector3(-platBounds.max.x, -platBounds.min.y, -platBounds.center.z);
            layout.transform.localPosition = layoutShift;

            Bounds alignedPlatBounds = ComputeHierarchyBounds(platform);
            float deckY = alignedPlatBounds.max.y;

            // Add solid deck BoxCollider so Player can walk across platform without falling through
            GameObject deckColGo = new GameObject("PlatformDeckCollider");
            deckColGo.transform.SetParent(root.transform, false);
            BoxCollider deckCol = deckColGo.AddComponent<BoxCollider>();
            deckCol.center = alignedPlatBounds.center;
            deckCol.size = alignedPlatBounds.size;

            // Add smooth front/rear step ramps so Player can walk off both ends of the platform to ground (y = 0)
            CreateRampCollider(root.transform, "PlatformRamp_Front",
                new Vector3(alignedPlatBounds.center.x, deckY * 0.45f, alignedPlatBounds.max.z + 1.05f),
                new Vector3(3.0f, 0.25f, 2.5f), Quaternion.Euler(26f, 0f, 0f));
            CreateRampCollider(root.transform, "PlatformRamp_Rear",
                new Vector3(alignedPlatBounds.center.x, deckY * 0.45f, alignedPlatBounds.min.z - 1.05f),
                new Vector3(3.0f, 0.25f, 2.5f), Quaternion.Euler(-26f, 0f, 0f));

            // Shelter (Wooden_Shelter_Gabled_02)
            GameObject shelter = InstantiateMappedDemoPiece("Wooden_Shelter_Gabled_02", layout.transform, demoPlatOrigin,
                new Vector3(3.2980638f, 1.23f, -0.8481269f), 90f);
            if (shelter != null)
            {
                Bounds sb = ComputeHierarchyBounds(shelter);
                // Seat shelter flush onto platform deck
                shelter.transform.position += new Vector3(0f, deckY - sb.min.y, 0f);
                AddBoxColliderToBounds(root.transform, "ShelterRoofCollider",
                    new Vector3(sb.center.x, deckY + (sb.max.y - sb.min.y) * 0.82f, sb.center.z),
                    new Vector3(sb.size.x, 0.45f, sb.size.z));
                AddBoxColliderToBounds(root.transform, "ShelterBackWallCollider",
                    new Vector3(sb.min.x + 0.14f, deckY + 1.25f, sb.center.z),
                    new Vector3(0.28f, 2.5f, sb.size.z * 0.92f));
            }

            // Benches
            PlaceStationPropOnDeck("SM_Bench_01", layout.transform, demoPlatOrigin,
                new Vector3(1.33f, 1.21f, -0.94f), 90f, deckY, true, root.transform);
            PlaceStationPropOnDeck("SM_bench_02", layout.transform, demoPlatOrigin,
                new Vector3(5.02f, 1.223f, -0.88f), 90f, deckY, true, root.transform);

            // Back fences along outer platform edge
            foreach (Vector3 fPos in new[] {
                new Vector3(9.68f, 1.89f, 1.6f),
                new Vector3(5.72f, 1.89f, 1.6f),
                new Vector3(1.76f, 1.89f, 1.6f),
                new Vector3(-2.26f, 1.89f, 1.6f)
            })
            {
                PlaceStationPropOnDeck("SM_Fence", layout.transform, demoPlatOrigin, fPos, 90f, deckY, true, root.transform);
            }

            // Signs, Clock, Ticket Machine, Trash Cans
            InstantiateMappedDemoPiece("SM_Clock_01", layout.transform, demoPlatOrigin, new Vector3(3.39f, 3.84f, -1.02f), 90f);
            InstantiateMappedDemoPiece("SM_Sign_Horizontal", layout.transform, demoPlatOrigin, new Vector3(1.3082409f, 4.54f, 0.8281498f), 90f);
            InstantiateMappedDemoPiece("SM_Sign_Horizontal", layout.transform, demoPlatOrigin, new Vector3(4.79f, 4.54f, 0.83f), 90f);
            InstantiateMappedDemoPiece("SM_Sign_Vertical", layout.transform, demoPlatOrigin, new Vector3(6.791f, 4.641f, -1.58f), 90f);
            InstantiateMappedDemoPiece("SM_Sign_Vertical", layout.transform, demoPlatOrigin, new Vector3(-0.29f, 4.641f, -1.58f), 90f);

            PlaceStationPropOnDeck("SM_Ticket_Machine", layout.transform, demoPlatOrigin,
                new Vector3(-3.7301826f, 1.21f, 0.17f), 72f, deckY, true, root.transform);
            PlaceStationPropOnDeck("SM_TrashCan_01", layout.transform, demoPlatOrigin,
                new Vector3(7.59f, 1.22f, 0.74f), 90f, deckY, true, root.transform);
            PlaceStationPropOnDeck("SM_TrashCan_02", layout.transform, demoPlatOrigin,
                new Vector3(8.77f, 1.26f, -0.34f), 90f, deckY, true, root.transform);

            // Station Lamp Posts & Warm Lights (shelter lamp + front/rear standing lamp posts)
            CreateStationLampPost(root.transform, "StationLampPost_Front", new Vector3(-0.38f, deckY, 7.4f), 3.1f);
            CreateStationLampPost(root.transform, "StationLampPost_Rear", new Vector3(-0.38f, deckY, -7.2f), 3.1f);
            CreateStationShelterLight(root.transform, "StationShelter_WarmLight",
                new Vector3(alignedPlatBounds.center.x + 0.35f, deckY + 2.70f, 2.35f));

            // Interactive Repair & Boxcar Coupling Terminals on platform (Layer Interactable)
            int interLayer = LayerMask.NameToLayer("Interactable");
            CreateStationServiceTerminal(root.transform, "StationRepairTerminal", StationServiceKind.RepairTrain,
                new Vector3(-0.95f, deckY, -3.5f), new Color(0.88f, 0.56f, 0.18f), interLayer);
            CreateStationServiceTerminal(root.transform, "StationBoxcarCouplerTerminal", StationServiceKind.CoupleBoxcar,
                new Vector3(-0.95f, deckY, -6.0f), new Color(0.28f, 0.68f, 0.92f), interLayer);

            // Daytime Station Sanity Aura
            GameObject safeAura = new GameObject("StationSafeLightZone");
            safeAura.transform.SetParent(root.transform, false);
            safeAura.transform.localPosition = new Vector3(alignedPlatBounds.center.x, deckY + 1.5f, 0f);
            safeAura.AddComponent<SanityLightZone>().SetRadius(24f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, StationPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject InstantiateStationModel(string modelName, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            string fbxPath = $"{StationProjectRoot}/Models/{modelName}.fbx";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null)
            {
                asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{StationLegacyRoot}/Models/{modelName}.fbx");
            }
            if (asset == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            inst.name = modelName;
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
            return inst;
        }

        private static GameObject InstantiateMappedDemoPiece(string modelName, Transform layoutParent, Vector3 demoPlatOrigin, Vector3 demoWorldPos, float rotY)
        {
            Vector3 d = demoWorldPos - demoPlatOrigin;
            Vector3 mappedLocalPos = new Vector3(-d.z, d.y, d.x);
            return InstantiateStationModel(modelName, layoutParent, mappedLocalPos, Quaternion.Euler(0f, rotY, 0f));
        }

        private static void PlaceStationPropOnDeck(string modelName, Transform layoutParent, Vector3 demoPlatOrigin,
            Vector3 demoWorldPos, float rotY, float deckY, bool addCollider, Transform colliderParent)
        {
            GameObject prop = InstantiateMappedDemoPiece(modelName, layoutParent, demoPlatOrigin, demoWorldPos, rotY);
            if (prop == null) return;

            Bounds b = ComputeHierarchyBounds(prop);
            prop.transform.position += new Vector3(0f, deckY - b.min.y, 0f);
            if (addCollider)
            {
                Bounds nb = ComputeHierarchyBounds(prop);
                AddBoxColliderToBounds(colliderParent, $"{modelName}_Collider", nb.center, nb.size);
            }
        }

        private static void CreateRampCollider(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rot;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static void AddBoxColliderToBounds(Transform parent, string name, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        private static void CreateStationLampPost(Transform parent, string name, Vector3 basePos, float height)
        {
            GameObject postRoot = new GameObject(name);
            postRoot.transform.SetParent(parent, false);
            postRoot.transform.localPosition = basePos;

            Material woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_TrackTie.mat");
            Material ironMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_TrainIron.mat");

            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "TimberPost";
            pole.transform.SetParent(postRoot.transform, false);
            pole.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            pole.transform.localScale = new Vector3(0.14f, height * 0.5f, 0.14f);
            if (woodMat != null) pole.GetComponent<Renderer>().sharedMaterial = woodMat;

            GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = "CrossArm";
            arm.transform.SetParent(postRoot.transform, false);
            arm.transform.localPosition = new Vector3(0.22f, height - 0.12f, 0f);
            arm.transform.localScale = new Vector3(0.55f, 0.08f, 0.08f);
            if (ironMat != null) arm.GetComponent<Renderer>().sharedMaterial = ironMat;
            UnityEngine.Object.DestroyImmediate(arm.GetComponent<Collider>());

            // Station lamp fixture (SM_Lamp_01 + Lantern_01_1k)
            InstantiateStationModel("SM_Lamp_01", postRoot.transform, new Vector3(0.38f, height - 0.18f, 0f), Quaternion.Euler(0f, 90f, 0f));

            GameObject lanternAsset = AssetDatabase.LoadAssetAtPath<GameObject>(LanternFbxPath);
            if (lanternAsset != null)
            {
                GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(lanternAsset, postRoot.transform);
                vis.name = "StationLantern";
                vis.transform.localPosition = new Vector3(0.42f, height - 0.52f, 0f);
                vis.transform.localScale = Vector3.one * 1.45f;
            }

            GameObject lightGo = new GameObject("WarmLampLight");
            lightGo.transform.SetParent(postRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0.45f, height - 0.35f, 0f);
            Light pl = lightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = WarmAmberColor;
            pl.intensity = 5.5f;
            pl.range = 14f;
            pl.shadows = LightShadows.Soft;
        }

        private static void CreateStationShelterLight(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;

            InstantiateStationModel("SM_Lamp_01", go.transform, new Vector3(0f, 0.15f, 0f), Quaternion.Euler(0f, 90f, 0f));

            Light pl = go.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = WarmAmberColor;
            pl.intensity = 6.2f;
            pl.range = 14.5f;
            pl.shadows = LightShadows.Soft;
        }

        private static void CreateStationServiceTerminal(Transform parent, string name, StationServiceKind kind,
            Vector3 basePos, Color beaconCol, int layer)
        {
            GameObject term = new GameObject(name);
            if (layer >= 0) term.layer = layer;
            term.transform.SetParent(parent, false);
            term.transform.localPosition = basePos;

            BoxCollider bc = term.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.72f, 0f);
            bc.size = new Vector3(0.95f, 1.45f, 0.95f);

            Material ironMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_TrainIron.mat");
            Material brassMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_TrainBrass.mat");

            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pedestal.name = "Pedestal";
            if (layer >= 0) pedestal.layer = layer;
            pedestal.transform.SetParent(term.transform, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            pedestal.transform.localScale = new Vector3(0.56f, 0.96f, 0.56f);
            if (ironMat != null) pedestal.GetComponent<Renderer>().sharedMaterial = ironMat;
            UnityEngine.Object.DestroyImmediate(pedestal.GetComponent<Collider>());

            GameObject console = GameObject.CreatePrimitive(PrimitiveType.Cube);
            console.name = "Console";
            if (layer >= 0) console.layer = layer;
            console.transform.SetParent(term.transform, false);
            console.transform.localPosition = new Vector3(0f, 1.02f, 0f);
            console.transform.localScale = new Vector3(0.68f, 0.22f, 0.52f);
            if (brassMat != null) console.GetComponent<Renderer>().sharedMaterial = brassMat;
            UnityEngine.Object.DestroyImmediate(console.GetComponent<Collider>());

            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "Beacon";
            if (layer >= 0) beacon.layer = layer;
            beacon.transform.SetParent(term.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 1.20f, 0f);
            beacon.transform.localScale = new Vector3(0.24f, 0.08f, 0.24f);
            Material warmMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_WarmLamp.mat");
            if (warmMat != null)
            {
                beacon.GetComponent<Renderer>().sharedMaterial = warmMat;
            }
            else
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (urpLit != null)
                {
                    Material m = new Material(urpLit);
                    m.SetColor("_BaseColor", beaconCol);
                    beacon.GetComponent<Renderer>().sharedMaterial = m;
                }
            }
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());

            StationServicePoint sp = term.AddComponent<StationServicePoint>();
            sp.Configure(kind, true);
        }

        private static GameObject PlaceDay1Station(GameObject stationPrefab)
        {
            if (stationPrefab == null) return null;

            GameObject existing = GameObject.Find("JapaneseStation_Day1");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            // Placed flush to left edge of track (-2.18m) right alongside the Gevo Locomotive (z = 14.5m)
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(stationPrefab);
            inst.name = "JapaneseStation_Day1";
            inst.transform.position = new Vector3(-2.18f, 0f, 14.5f);
            inst.transform.rotation = Quaternion.identity;
            EditorUtility.SetDirty(inst);
            return inst;
        }

        private static void RelocateConflictingTrackProps(GameObject day1Station)
        {
            if (day1Station == null) return;

            // Keep supply crates & veins clear of the Day 1 station footprint (X in [-7.6..-1.9], Z in [4.5..24.5])
            GameObject trackProps = GameObject.Find("TrainAndTrackProps/TracksideProps");
            if (trackProps != null)
            {
                foreach (Transform t in trackProps.transform)
                {
                    Vector3 p = t.position;
                    if (p.x >= -7.8f && p.x <= -1.8f && p.z >= 4.0f && p.z <= 24.5f)
                    {
                        p.x = -9.1f;
                        t.position = p;
                        EditorUtility.SetDirty(t);
                    }
                }
            }

            GameObject resNodes = GameObject.Find("ResourceNodes");
            if (resNodes != null)
            {
                foreach (Transform t in resNodes.transform)
                {
                    Vector3 p = t.position;
                    if (p.x >= -7.6f && p.x <= -1.8f && p.z >= 4.0f && p.z <= 24.5f)
                    {
                        p.x = -9.2f;
                        t.position = p;
                        EditorUtility.SetDirty(t);
                    }
                }
            }

            GameObject forestProps = GameObject.Find("Environment/PineForestProps");
            if (forestProps != null)
            {
                foreach (Transform t in forestProps.transform)
                {
                    Vector3 p = t.position;
                    if (p.x >= -8.4f && p.x <= -1.8f && p.z >= 3.5f && p.z <= 25.0f)
                    {
                        p.x = -9.8f;
                        t.position = p;
                        EditorUtility.SetDirty(t);
                    }
                }
            }
        }

        private static GameObject[] EnsureElectricityPolePrefabs()
        {
            EnsureAssetFolder("Assets/_Project/Prefabs");
            EnsureAssetFolder(PropsPrefabsRoot);

            GameObject polesModel = AssetDatabase.LoadAssetAtPath<GameObject>(PolesFbxPath);
            if (polesModel == null) return Array.Empty<GameObject>();

            var results = new List<GameObject>(3);
            for (int preset = 1; preset <= 3; preset++)
            {
                string pfName = $"PF_Prop_ElectricityPole_{preset:00}";
                string outPath = $"{PropsPrefabsRoot}/{pfName}.prefab";
                GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(outPath);
                if (existing != null)
                {
                    results.Add(existing);
                    continue;
                }

                string prefix = $"preset_{preset:00}_";
                GameObject root = new GameObject(pfName);
                root.transform.localScale = new Vector3(1.38f, 1.38f, 1.38f);

                GameObject fbxInst = (GameObject)PrefabUtility.InstantiatePrefab(polesModel);
                var matches = new List<Transform>();
                foreach (Transform t in fbxInst.transform)
                {
                    if (t.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        matches.Add(t);
                }

                foreach (Transform m in matches) m.SetParent(root.transform, false);
                UnityEngine.Object.DestroyImmediate(fbxInst);

                CapsuleCollider cc = root.AddComponent<CapsuleCollider>();
                cc.radius = 0.14f;
                cc.height = 6.1f;
                cc.direction = 1;
                cc.center = new Vector3(0f, 3.05f, 0f);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
                UnityEngine.Object.DestroyImmediate(root);
                if (saved != null) results.Add(saved);
            }

            return results.ToArray();
        }

        private static void PlaceElectricityPolesBehindStation(GameObject[] polePrefabs)
        {
            if (polePrefabs == null || polePrefabs.Length == 0) return;

            GameObject env = GameObject.Find("Environment") ?? new GameObject("Environment");
            Transform oldGroup = env.transform.Find("TrackElectricityPoles");
            if (oldGroup != null) UnityEngine.Object.DestroyImmediate(oldGroup.gameObject);

            GameObject polesGroup = new GameObject("TrackElectricityPoles");
            polesGroup.transform.SetParent(env.transform, false);

            Terrain terr = GameObject.Find("Environment/PineValleyTerrain")?.GetComponent<Terrain>();
            Material wireMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_TrainIron.mat");

            Vector3? prevWireAnchorA = null;
            Vector3? prevWireAnchorB = null;
            int index = 0;

            for (float z = -36f; z <= 956f; z += 28f)
            {
                GameObject pf = polePrefabs[index % polePrefabs.Length];
                index++;

                // x = -7.85 places poles cleanly behind the station platform (-2.18 .. -7.01)
                Vector3 pos = new Vector3(-7.85f, -0.02f, z);
                if (terr != null)
                {
                    pos.y = Mathf.Max(0f, terr.SampleHeight(pos) + terr.transform.position.y - 0.02f);
                }

                GameObject pole = (GameObject)PrefabUtility.InstantiatePrefab(pf, polesGroup.transform);
                pole.name = $"ElectricityPole_{index:00}";
                pole.transform.position = pos;
                pole.transform.rotation = Quaternion.identity;

                // Subtle overhead power lines across Stop_0 station skyline
                if (z >= -36f && z <= 76f)
                {
                    Vector3 anchorA = pos + new Vector3(-0.55f, 5.75f, 0f);
                    Vector3 anchorB = pos + new Vector3(0.55f, 5.75f, 0f);
                    if (prevWireAnchorA.HasValue)
                    {
                        CreateOverheadWire(polesGroup.transform, prevWireAnchorA.Value, anchorA, wireMat);
                        CreateOverheadWire(polesGroup.transform, prevWireAnchorB.Value, anchorB, wireMat);
                    }
                    prevWireAnchorA = anchorA;
                    prevWireAnchorB = anchorB;
                }
            }
        }

        private static void CreateOverheadWire(Transform parent, Vector3 a, Vector3 b, Material mat)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.05f) return;

            GameObject wire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wire.name = "OverheadWire";
            wire.transform.SetParent(parent, false);
            wire.transform.position = (a + b) * 0.5f;
            wire.transform.up = dir.normalized;
            wire.transform.localScale = new Vector3(0.025f, len * 0.5f, 0.025f);
            if (mat != null) wire.GetComponent<Renderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(wire.GetComponent<Collider>());
        }

        private static void ApplyCoolFogAndWarmContrastLighting()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ColdFogColor;
            RenderSettings.fogDensity = 0.044f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.19f, 0.25f);
            RenderSettings.ambientEquatorColor = new Color(0.09f, 0.13f, 0.17f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.048f, 0.052f);
            RenderSettings.ambientIntensity = 0.22f;

            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                GameObject dl = GameObject.Find("Directional Light");
                if (dl != null) sun = dl.GetComponent<Light>();
            }
            if (sun != null)
            {
                sun.color = ColdDayLightColor;
                sun.intensity = 0.75f;
                sun.shadows = LightShadows.Soft;
                EditorUtility.SetDirty(sun);
            }

            TimeManager tm = UnityEngine.Object.FindAnyObjectByType<TimeManager>();
            if (tm != null)
            {
                SerializedObject soTm = new SerializedObject(tm);
                soTm.FindProperty("dayFogColor").colorValue = ColdFogColor;
                soTm.FindProperty("dayLightColor").colorValue = ColdDayLightColor;
                soTm.FindProperty("dayFogDensity").floatValue = 0.044f;
                soTm.FindProperty("ambientIntensity").floatValue = 0.22f;
                soTm.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tm);
            }
        }

        private static void BuildStop0ResourceClearingAndBarricade()
        {
            GameObject existing = GameObject.Find("Stop_0_ResourceClearing");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            GameObject root = new GameObject("Stop_0_ResourceClearing");
            int resLayer = LayerMask.NameToLayer("Resource");
            int interLayer = LayerMask.NameToLayer("Interactable");

            // 1. Blue Crystal Cluster beside Boxcar (+X clearing)
            GameObject crystalObj = AssetDatabase.LoadAssetAtPath<GameObject>(CrystalObjPath);
            ResourceNodeData crystalData = AssetDatabase.LoadAssetAtPath<ResourceNodeData>("Assets/_Project/ScriptableObjects/Node_BlueCrystal.asset");
            Material matCrystal = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_BlueCrystal.mat");
            Material matRock = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Rock.mat");

            if (crystalObj != null)
            {
                GameObject cluster = new GameObject("Stop0_BlueCrystalCluster");
                if (resLayer >= 0) cluster.layer = resLayer;
                cluster.transform.SetParent(root.transform, false);
                cluster.transform.position = new Vector3(4.95f, 0f, -13.0f);
                cluster.transform.rotation = Quaternion.Euler(0f, -28f, 0f);

                GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(crystalObj, cluster.transform);
                vis.transform.localScale = Vector3.one * 1.35f;
                foreach (MeshRenderer mr in vis.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (resLayer >= 0) mr.gameObject.layer = resLayer;
                    if (mr.name.IndexOf("Crystal", StringComparison.OrdinalIgnoreCase) >= 0 && matCrystal != null)
                        mr.sharedMaterial = matCrystal;
                    else if (matRock != null)
                        mr.sharedMaterial = matRock;
                }

                BoxCollider bc = cluster.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.0f, 0f);
                bc.size = new Vector3(2.1f, 2.2f, 2.0f);

                if (crystalData != null)
                {
                    cluster.AddComponent<ResourceNode>().Initialize(crystalData);
                }

                GameObject glow = new GameObject("CrystalBlueGlow");
                glow.transform.SetParent(cluster.transform, false);
                glow.transform.localPosition = new Vector3(0f, 1.25f, 0f);
                Light cl = glow.AddComponent<Light>();
                cl.type = LightType.Point;
                cl.color = new Color(0.18f, 0.78f, 1.0f, 1f);
                cl.intensity = 4.2f;
                cl.range = 8.5f;
            }

            // 2. Stacked Timber Log Pile beside Boxcar
            BuildStackedLogPile(root.transform, new Vector3(5.85f, 0f, -7.2f), resLayer);

            // 3. Wooden Crates (wooden_crate_01_1k) beside Log Pile & Boxcar
            GameObject cratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WoodenCratePrefabPath);
            if (cratePrefab != null)
            {
                InstantiateClearingCrate(cratePrefab, root.transform, "Stop0_WoodenCrate_01", new Vector3(4.15f, 0f, -8.8f), 14f, interLayer, true);
                InstantiateClearingCrate(cratePrefab, root.transform, "Stop0_WoodenCrate_02", new Vector3(4.75f, 0f, -9.8f), 78f, 0, false);
                InstantiateClearingCrate(cratePrefab, root.transform, "Stop0_WoodenCrate_03", new Vector3(4.18f, 0.48f, -8.82f), 26f, 0, false);
            }

            // 4. Wooden Stake Barricade across the tracks behind the Boxcar tail
            BuildRearTrackStakeBarricade(root.transform, new Vector3(0f, 0f, -22.2f));
        }

        private static void BuildStackedLogPile(Transform parent, Vector3 worldPos, int resLayer)
        {
            GameObject pile = new GameObject("Stop0_LogPile");
            if (resLayer >= 0) pile.layer = resLayer;
            pile.transform.SetParent(parent, false);
            pile.transform.position = worldPos;
            pile.transform.rotation = Quaternion.Euler(0f, 18f, 0f);

            Material barkMat = EnsureLogBarkMaterial();
            float logRadius = 0.20f;
            float logHalfLen = 1.45f;
            int[] rowCounts = { 4, 3, 2, 1 };

            for (int row = 0; row < rowCounts.Length; row++)
            {
                int count = rowCounts[row];
                float y = logRadius + row * (logRadius * 1.72f);
                float xStart = -((count - 1) * logRadius * 2.05f) * 0.5f;

                for (int i = 0; i < count; i++)
                {
                    float x = xStart + i * (logRadius * 2.05f);
                    GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    log.name = $"Log_{row}_{i}";
                    if (resLayer >= 0) log.layer = resLayer;
                    log.transform.SetParent(pile.transform, false);
                    log.transform.localPosition = new Vector3(x, y, 0f);
                    log.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    log.transform.localScale = new Vector3(logRadius * 2f, logHalfLen, logRadius * 2f);
                    if (barkMat != null) log.GetComponent<Renderer>().sharedMaterial = barkMat;
                    UnityEngine.Object.DestroyImmediate(log.GetComponent<Collider>());
                }
            }

            BoxCollider bc = pile.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.72f, 0f);
            bc.size = new Vector3(1.85f, 1.45f, 3.0f);

            ResourceNodeData treeData = AssetDatabase.LoadAssetAtPath<ResourceNodeData>("Assets/_Project/ScriptableObjects/Node_Tree.asset");
            if (treeData != null)
            {
                pile.AddComponent<ResourceNode>().Initialize(treeData);
            }
        }

        private static Material EnsureLogBarkMaterial()
        {
            const string matPath = "Assets/_Project/Materials/Mat_LogBark.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null) return existing;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Wood.mat");

            Material mat = new Material(urpLit) { name = "Mat_LogBark" };
            Texture2D diff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/T_Bark_D.png");
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/T_Bark_N.png");
            if (diff != null) { mat.SetTexture("_BaseMap", diff); mat.SetTexture("_MainTex", diff); }
            if (norm != null) { mat.SetTexture("_BumpMap", norm); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetColor("_BaseColor", new Color(0.82f, 0.72f, 0.64f, 1f));
            mat.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        private static void InstantiateClearingCrate(GameObject prefab, Transform parent, string name,
            Vector3 pos, float yaw, int layer, bool interactiveSupply)
        {
            GameObject crate = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            crate.name = name;
            crate.transform.position = pos;
            crate.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (interactiveSupply && layer >= 0)
            {
                foreach (Transform t in crate.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = layer;
                if (crate.GetComponent<SupplyChest>() == null)
                    crate.AddComponent<SupplyChest>().Initialize(false);
            }
        }

        private static void BuildRearTrackStakeBarricade(Transform parent, Vector3 worldPos)
        {
            GameObject barricade = new GameObject("Stop0_RearTrackBarricade");
            barricade.transform.SetParent(parent, false);
            barricade.transform.position = worldPos;

            Material woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Wood.mat")
                            ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_TrackTie.mat");

            // Horizontal timber crossbeam across track
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = "BarricadeBeam";
            beam.transform.SetParent(barricade.transform, false);
            beam.transform.localPosition = new Vector3(0f, 0.38f, 0f);
            beam.transform.localScale = new Vector3(3.4f, 0.16f, 0.20f);
            if (woodMat != null) beam.GetComponent<Renderer>().sharedMaterial = woodMat;
            UnityEngine.Object.DestroyImmediate(beam.GetComponent<Collider>());

            // Crossed diagonal sharpened wooden stakes (Cheval-de-frise style)
            for (int i = -3; i <= 3; i++)
            {
                float x = i * 0.48f;
                CreateBarricadeStake(barricade.transform, $"StakeA_{i}", new Vector3(x, 0.62f, 0.14f), Quaternion.Euler(34f, 0f, (i % 2 == 0 ? 7f : -7f)), woodMat);
                CreateBarricadeStake(barricade.transform, $"StakeB_{i}", new Vector3(x + 0.12f, 0.56f, -0.16f), Quaternion.Euler(-32f, 0f, (i % 2 == 0 ? -6f : 6f)), woodMat);
            }

            BoxCollider bc = barricade.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.65f, 0f);
            bc.size = new Vector3(3.5f, 1.3f, 1.1f);

            WoodenSpikes ws = barricade.AddComponent<WoodenSpikes>();
            ws.Initialize(180f, 25f);
        }

        private static void CreateBarricadeStake(Transform parent, string name, Vector3 lpos, Quaternion lrot, Material mat)
        {
            GameObject stake = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stake.name = name;
            stake.transform.SetParent(parent, false);
            stake.transform.localPosition = lpos;
            stake.transform.localRotation = lrot;
            stake.transform.localScale = new Vector3(0.11f, 0.85f, 0.11f);
            if (mat != null) stake.GetComponent<Renderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(stake.GetComponent<Collider>());
        }

        // =====================================================================
        // 4. WIRE STATION ARRIVAL CONTROLLER
        // =====================================================================
        private static void WireStationArrivalSystem(GameObject stationPrefab, GameObject day1Station)
        {
            GameObject core = GameObject.Find("_Core") ?? new GameObject("_Core");
            TimeManager tm = core.GetComponent<TimeManager>() ?? UnityEngine.Object.FindAnyObjectByType<TimeManager>();
            TrackGenerator trackGen = UnityEngine.Object.FindAnyObjectByType<TrackGenerator>();
            TrainController tc = UnityEngine.Object.FindAnyObjectByType<TrainController>();
            TrainCarBuilder carBuilder = UnityEngine.Object.FindAnyObjectByType<TrainCarBuilder>();

            StationArrivalController arrival = core.GetComponent<StationArrivalController>();
            if (arrival == null) arrival = core.AddComponent<StationArrivalController>();

            arrival.EditorAssignReferences(
                tm,
                trackGen,
                tc,
                carBuilder,
                tc != null ? tc.transform : null,
                stationPrefab,
                day1Station
            );
            EditorUtility.SetDirty(arrival);

            if (trackGen != null)
            {
                SerializedObject soTg = new SerializedObject(trackGen);
                SerializedProperty sp = soTg.FindProperty("stationArrival");
                if (sp != null)
                {
                    sp.objectReferenceValue = arrival;
                    soTg.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(trackGen);
                }
            }
        }

        // =====================================================================
        // HELPERS
        // =====================================================================
        private static Bounds ComputeHierarchyBounds(GameObject go)
        {
            Bounds worldBounds = new Bounds(go.transform.position, Vector3.zero);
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
            return worldBounds;
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace("\\", "/");
            string name = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureAssetFolder(parent);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
