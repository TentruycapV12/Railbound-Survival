using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TrainSimulator.Train;

namespace TrainSimulator.EditorTools
{
    public static class AutoAssembleTrain
    {
        private const string GevoFbxPath = "Assets/_Project/Models/Train/Locomotive/Gevo.fbx";
        private const string BoxcarFbxPath = "Assets/_Project/Models/Train/Boxcar/boxcart.FBX";
        private const string PolesFolderPath = "Assets/_Project/Models/Props/modular_electricity_poles_1k";
        private const string PolesFbxPath = "Assets/_Project/Models/Props/modular_electricity_poles_1k/modular_electricity_poles_1k.fbx";
        private const string BoxcarPrefabPath = "Assets/_Project/Prefabs/Train/BoxcarWagon_Prefab.prefab";
        private const string PropsPrefabsRoot = "Assets/_Project/Prefabs/Props";

        [MenuItem("Tools/Assemble Train And Boxcar")]
        public static void AssembleAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[AutoAssembleTrain] Cannot run while in Play Mode.");
                return;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[AutoAssembleTrain] Could not find shader 'Universal Render Pipeline/Lit'.");
                return;
            }

            // 1. Convert materials for Gevo, boxcart, and electricity poles to URP Lit
            ConvertModelMaterialsToUrpLit(GevoFbxPath, urpLit, false);
            ConvertModelMaterialsToUrpLit(BoxcarFbxPath, urpLit, false);
            ConfigureNormalMaps(PolesFolderPath);
            ConvertModelMaterialsToUrpLit(PolesFbxPath, urpLit, true);
            EnsureFolderMaterialsUrpLit("Assets/_Project/Models/Train", urpLit);
            EnsureFolderMaterialsUrpLit(PolesFolderPath, urpLit);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 2. Replace Locomotive visual shell with Gevo.fbx (hide old primitive MeshRenderers)
            SetupLocomotiveShell();

            // 3. Build hollow BoxcarWagon_Prefab.prefab from boxcart.FBX
            GameObject boxcarPrefab = BuildBoxcarPrefab();

            // 4. Attach TrainCarBuilder "[E] Build Boxcar Wagon" station at the train tail
            Transform rearCoupler = GameObject.Find("Train/CargoCar/CargoRearCoupler")?.transform;
            SetupTrainCarBuilderStation(boxcarPrefab, rearCoupler);

            // 5. Build electricity pole prefabs & place along one side of the railway track
            GameObject[] polePrefabs = EnsureElectricityPolePrefabs();
            PlaceElectricityPolesAlongTrack(polePrefabs);

            // 6. Mark scene dirty and hard-save open scenes
            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveOpenScenes();

            Debug.Log($"[AutoAssembleTrain] Completed assembly! boxcarPrefab={(boxcarPrefab != null ? BoxcarPrefabPath : "null")}, saved={saved}");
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
            if (!File.Exists(fbxPath))
            {
                Debug.LogWarning($"[AutoAssembleTrain] Model file not found: {fbxPath}");
                return;
            }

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
                if (mat == null)
                    mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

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
                    Color col = mat.HasProperty("_Color") ? mat.color : Color.white;
                    Texture tex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    mat.shader = urpLit;
                    mat.SetColor("_BaseColor", col);
                    if (tex != null) mat.SetTexture("_BaseMap", tex);
                    EditorUtility.SetDirty(mat);
                }
            }
        }

        private static void SetupLocomotiveShell()
        {
            GameObject train = GameObject.Find("Train");
            GameObject loco = GameObject.Find("Train/Locomotive");
            if (loco == null)
            {
                Debug.LogWarning("[AutoAssembleTrain] Train/Locomotive not found in active scene.");
                return;
            }

            // Hide old primitive MeshRenderers on Locomotive (preserve colliders & interactive stations)
            foreach (Transform child in loco.transform)
            {
                if (child.name == "Gevo_Model") continue;
                if (child.name == "ThrottleLever" || child.name == "PressureValve" ||
                    child.name == "FuelFirebox" || child.name == "RouteMapTable" ||
                    child.name.StartsWith("Barricade_", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (MeshRenderer mr in child.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Undo.RecordObject(mr, "Hide old Locomotive MeshRenderer");
                    mr.enabled = false;
                    EditorUtility.SetDirty(mr);
                }
            }

            // Also hide old primitive TrainWheels under the Locomotive section (z > 6)
            if (train != null)
            {
                foreach (Transform child in train.transform)
                {
                    if (child.name.IndexOf("TrainWheel", StringComparison.OrdinalIgnoreCase) >= 0 && child.localPosition.z > 6f)
                    {
                        foreach (MeshRenderer mr in child.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            mr.enabled = false;
                            EditorUtility.SetDirty(mr);
                        }
                    }
                }
            }

            // Attach Gevo.fbx as child of Locomotive aligned along +Z track forward
            GameObject gevoAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GevoFbxPath);
            if (gevoAsset == null)
            {
                Debug.LogError($"[AutoAssembleTrain] Could not load {GevoFbxPath}");
                return;
            }

            Transform existingGevo = loco.transform.Find("Gevo_Model");
            GameObject gevoInst = existingGevo != null
                ? existingGevo.gameObject
                : (GameObject)PrefabUtility.InstantiatePrefab(gevoAsset, loco.transform);

            gevoInst.name = "Gevo_Model";
            gevoInst.transform.localPosition = new Vector3(0f, 0.17f, 15.30f);
            gevoInst.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
            gevoInst.transform.localScale = new Vector3(0.65f, 0.85f, 1.16f);
            EditorUtility.SetDirty(gevoInst);
        }

        private static GameObject BuildBoxcarPrefab()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs"))
                AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs/Train"))
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Train");

            GameObject boxcarAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BoxcarFbxPath);
            if (boxcarAsset == null)
            {
                Debug.LogError($"[AutoAssembleTrain] Could not load {BoxcarFbxPath}");
                return null;
            }

            GameObject root = new GameObject("BoxcarWagon_Prefab");
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(boxcarAsset, root.transform);
            model.name = "Model";
            model.transform.localPosition = new Vector3(3.1143148f, 0.055520713f, 8.16f);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = new Vector3(1.173f, 0.88f, 1.0f);

            // Disable stray helper/track submeshes included in the FBX
            foreach (string hiddenName in new[] { "Layer0_001", "Tracks_001" })
            {
                Transform sub = model.transform.Find(hiddenName);
                if (sub != null) sub.gameObject.SetActive(false);
            }

            int trainFloorLayer = LayerMask.NameToLayer("TrainFloor");
            if (trainFloorLayer < 0) trainFloorLayer = 0;

            CreateColliderChild(root.transform, "Collider_Floor", trainFloorLayer,
                new Vector3(0f, 1.1314707f, 0.15623617f), new Vector3(3.4721465f, 0.28f, 13.069072f));
            CreateColliderChild(root.transform, "Collider_Roof", 0,
                new Vector3(0f, 3.6253104f, 0.04269266f), new Vector3(3.718244f, 0.8076792f, 13.105337f));

            // Left & right walls split around a 2.98m (>= 2.2m) sliding doorway opening [-1.87 .. +1.11]
            CreateColliderChild(root.transform, "Collider_LeftWall_Rear", 0,
                new Vector3(-1.650822f, 2.1987872f, -4.124006f), new Vector3(0.18f, 1.8546332f, 4.508588f));
            CreateColliderChild(root.transform, "Collider_LeftWall_Front", 0,
                new Vector3(-1.650822f, 2.1987872f, 3.89925f), new Vector3(0.18f, 1.8546332f, 5.583044f));
            CreateColliderChild(root.transform, "Collider_RightWall_Rear", 0,
                new Vector3(1.6613244f, 2.1987872f, -4.124006f), new Vector3(0.18f, 1.8546332f, 4.508588f));
            CreateColliderChild(root.transform, "Collider_RightWall_Front", 0,
                new Vector3(1.6613244f, 2.1987872f, 3.89925f), new Vector3(0.18f, 1.8546332f, 5.583044f));

            CreateColliderChild(root.transform, "Collider_FrontWall", 0,
                new Vector3(0f, 2.1987872f, 5.5672398f), new Vector3(3.4721465f, 1.8546332f, 0.2f));
            CreateColliderChild(root.transform, "Collider_RearWall", 0,
                new Vector3(0f, 2.1987872f, -6.2783f), new Vector3(3.4721465f, 1.8546332f, 0.2f));

            GameObject frontCoupler = new GameObject("FrontCoupler");
            frontCoupler.transform.SetParent(root.transform, false);
            frontCoupler.transform.localPosition = new Vector3(0f, 1f, 6.7597437f);

            GameObject rearCoupler = new GameObject("RearCoupler");
            rearCoupler.transform.SetParent(root.transform, false);
            rearCoupler.transform.localPosition = new Vector3(0f, 1f, -6.7461023f);

            GameObject warmLight = new GameObject("BoxcarWarmLight");
            warmLight.transform.SetParent(root.transform, false);
            warmLight.transform.localPosition = new Vector3(0f, 2.9714708f, -0.40552998f);
            Light pl = warmLight.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1f, 0.72f, 0.38f, 1f);
            pl.intensity = 2f;
            pl.range = 8f;
            SanityLightZone slz = warmLight.AddComponent<SanityLightZone>();
            SerializedObject soSlz = new SerializedObject(slz);
            soSlz.FindProperty("radius").floatValue = 6.5f;
            soSlz.ApplyModifiedPropertiesWithoutUndo();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, BoxcarPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return savedPrefab;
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

        private static void SetupTrainCarBuilderStation(GameObject boxcarPrefab, Transform tailCoupler)
        {
            GameObject train = GameObject.Find("Train");
            if (train == null)
            {
                Debug.LogWarning("[AutoAssembleTrain] Train root not found in scene.");
                return;
            }

            TrainController tc = train.GetComponent<TrainController>();
            Transform stationTr = train.transform.Find("BoxcarBuilderStation");
            GameObject station = stationTr != null ? stationTr.gameObject : new GameObject("BoxcarBuilderStation");
            if (stationTr == null) station.transform.SetParent(train.transform, false);

            int interLayer = LayerMask.NameToLayer("Interactable");
            if (interLayer >= 0) station.layer = interLayer;

            Vector3 offset = new Vector3(-2.30f, -0.22f, 0.10f);
            Vector3 couplerPos = tailCoupler != null ? tailCoupler.position : new Vector3(0f, 1f, -19.25f);
            station.transform.position = couplerPos + offset;
            station.transform.localRotation = Quaternion.identity;

            BoxCollider col = station.GetComponent<BoxCollider>();
            if (col == null) col = station.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.05f, 0f);
            col.size = new Vector3(1.06f, 1.50f, 1.04f);

            EnsureStationVisualPrimitive(station.transform, "StationPedestal", PrimitiveType.Cube,
                new Vector3(0f, -0.35f, 0f), new Vector3(0.55f, 0.85f, 0.55f), "Assets/_Project/Materials/Mat_TrainIron.mat");
            EnsureStationVisualPrimitive(station.transform, "StationConsole", PrimitiveType.Cube,
                new Vector3(0f, 0.16f, 0f), new Vector3(0.68f, 0.22f, 0.48f), "Assets/_Project/Materials/Mat_TrainBrass.mat");
            EnsureStationVisualPrimitive(station.transform, "StationBeacon", PrimitiveType.Cylinder,
                new Vector3(0f, 0.34f, 0f), new Vector3(0.22f, 0.10f, 0.22f), "Assets/_Project/Materials/Mat_WarmLamp.mat");

            TrainCarBuilder builder = station.GetComponent<TrainCarBuilder>();
            if (builder == null) builder = station.AddComponent<TrainCarBuilder>();

            SerializedObject so = new SerializedObject(builder);
            so.FindProperty("boxcarPrefab").objectReferenceValue = boxcarPrefab;
            so.FindProperty("woodCost").intValue = 15;
            so.FindProperty("oreCost").intValue = 5;
            so.FindProperty("trainController").objectReferenceValue = tc;
            so.FindProperty("currentTailCoupler").objectReferenceValue = tailCoupler;
            so.FindProperty("stationOffsetFromCoupler").vector3Value = offset;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(builder);
            EditorUtility.SetDirty(station);
        }

        private static void EnsureStationVisualPrimitive(Transform parent, string name, PrimitiveType type, Vector3 lpos, Vector3 lscale, string matPath)
        {
            Transform existing = parent.Find(name);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(parent, false);
                Collider c = go.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            }

            go.transform.localPosition = lpos;
            go.transform.localScale = lscale;
            go.layer = parent.gameObject.layer;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mat != null && mr != null) mr.sharedMaterial = mat;
        }

        private static GameObject[] EnsureElectricityPolePrefabs()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs"))
                AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PropsPrefabsRoot))
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Props");

            GameObject polesModel = AssetDatabase.LoadAssetAtPath<GameObject>(PolesFbxPath);
            if (polesModel == null)
            {
                Debug.LogWarning($"[AutoAssembleTrain] Could not load {PolesFbxPath}");
                return Array.Empty<GameObject>();
            }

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

                foreach (Transform m in matches)
                {
                    m.SetParent(root.transform, false);
                }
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

        private static void PlaceElectricityPolesAlongTrack(GameObject[] polePrefabs)
        {
            if (polePrefabs == null || polePrefabs.Length == 0) return;

            GameObject env = GameObject.Find("Environment") ?? new GameObject("Environment");
            Transform oldGroup = env.transform.Find("TrackElectricityPoles");
            if (oldGroup != null) UnityEngine.Object.DestroyImmediate(oldGroup.gameObject);

            GameObject polesGroup = new GameObject("TrackElectricityPoles");
            polesGroup.transform.SetParent(env.transform, false);

            Terrain terr = GameObject.Find("Environment/PineValleyTerrain")?.GetComponent<Terrain>();
            int index = 0;
            for (float z = -36f; z <= 956f; z += 32f)
            {
                GameObject pf = polePrefabs[index % polePrefabs.Length];
                index++;

                Vector3 pos = new Vector3(-3.85f, -0.04f, z);
                if (terr != null)
                {
                    pos.y = terr.SampleHeight(pos) + terr.transform.position.y - 0.02f;
                }

                GameObject pole = (GameObject)PrefabUtility.InstantiatePrefab(pf, polesGroup.transform);
                pole.name = $"ElectricityPole_{index:00}";
                pole.transform.position = pos;
                pole.transform.rotation = Quaternion.identity;
            }
        }
    }
}
