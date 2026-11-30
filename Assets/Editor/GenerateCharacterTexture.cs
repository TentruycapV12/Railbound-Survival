using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrainSimulator.EditorTools
{
    /// <summary>
    /// Paints a colour texture for Charfemale.fbx, which ships without one.
    /// Each vertex gets the colour of the body part it belongs to (hair, skin, jacket, trousers, boots,
    /// backpack, knee pads), worked out from the bone that moves it and its position on the body.
    /// The colours are then drawn into the model's own UV layout and saved as PNG files:
    /// a base colour map and a metallic/smoothness map, both assigned to Mat_SurvivorFemale.
    ///
    /// The result is flat colour blocking with light variation, not hand-painted detail. Replace the
    /// PNGs with real textures at any time; the material keeps whatever is assigned to it.
    /// </summary>
    public static class GenerateCharacterTexture
    {
        private const string ModelPath = "Assets/_Project/Models/Characters/Charfemale.fbx";
        private const string AvatarPrefabPath = "Assets/_Project/Prefabs/Player/PF_PlayerAvatar_Female.prefab";
        private const string MaterialPath = "Assets/_Project/Materials/Mat_SurvivorFemale.mat";
        private const string TextureFolder = "Assets/_Project/Models/Characters/Textures";
        private const string BaseColorPath = TextureFolder + "/Charfemale_BaseColor.png";
        private const string MaskPath = TextureFolder + "/Charfemale_MetallicSmoothness.png";
        private const int Size = 2048;

        private enum Part { Skin, Hair, Jacket, Pouch, Trousers, KneePad, Boots, Backpack }

        // Survivor palette: base colour and smoothness for each part.
        private static readonly Color[] PartColors =
        {
            new Color(0.80f, 0.62f, 0.52f), // Skin
            new Color(0.20f, 0.13f, 0.09f), // Hair
            new Color(0.31f, 0.33f, 0.22f), // Jacket (olive)
            new Color(0.25f, 0.26f, 0.17f), // Pouch / straps (darker olive)
            new Color(0.36f, 0.30f, 0.21f), // Trousers (khaki brown)
            new Color(0.13f, 0.13f, 0.13f), // Knee pads
            new Color(0.19f, 0.13f, 0.09f), // Boots (dark leather)
            new Color(0.50f, 0.43f, 0.30f), // Backpack / bedroll (canvas)
        };

        private static readonly float[] PartSmoothness = { 0.38f, 0.30f, 0.12f, 0.15f, 0.10f, 0.35f, 0.40f, 0.10f };

        [MenuItem("Tools/Generate Character Texture")]
        public static void Generate()
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            bool wasReadable = importer.isReadable;
            if (!wasReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            try
            {
                Paint();
            }
            finally
            {
                if (!wasReadable)
                {
                    importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
                    importer.isReadable = false;
                    importer.SaveAndReimport();
                }
            }
        }

        private static void Paint()
        {
            // The avatar prefab stands the model upright, 1.75 m tall, facing +Z: measure parts there.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AvatarPrefabPath));
            SkinnedMeshRenderer smr = avatar.GetComponentInChildren<SkinnedMeshRenderer>();
            Mesh mesh = smr.sharedMesh;

            Mesh posed = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            smr.BakeMesh(posed, false);
            Vector3[] local = posed.vertices;
            Vector3[] world = new Vector3[local.Length];
            for (int i = 0; i < local.Length; i++)
            {
                world[i] = smr.transform.position + smr.transform.rotation * local[i];
            }

            Vector2[] uv = mesh.uv;
            int[] tris = mesh.GetTriangles(0, 0, true);
            BoneWeight[] weights = mesh.boneWeights;
            Transform[] bones = smr.bones;

            Bounds body = new Bounds(world[0], Vector3.zero);
            foreach (Vector3 p in world) body.Encapsulate(p);
            Debug.Log($"[GenerateCharacterTexture] verts={world.Length} tris={tris.Length / 3} uvs={uv.Length} bones={bones.Length} body={body.min}..{body.max}");
            if (uv.Length != world.Length)
            {
                Debug.LogError("[GenerateCharacterTexture] The model has no UVs; a texture cannot be applied.");
                return;
            }

            Dictionary<string, Vector3> bonePos = new Dictionary<string, Vector3>();
            foreach (Transform b in bones) if (b != null) bonePos[b.name] = b.position;

            // Head bounds, used to separate hair from face.
            Bounds head = new Bounds();
            bool headFound = false;
            for (int i = 0; i < world.Length; i++)
            {
                if (DominantBone(weights[i], bones) != "Head") continue;
                if (!headFound) { head = new Bounds(world[i], Vector3.zero); headFound = true; }
                else head.Encapsulate(world[i]);
            }

            Color[] baseColor = new Color[world.Length];
            float[] smooth = new float[world.Length];
            int[] partCount = new int[PartColors.Length];
            for (int i = 0; i < world.Length; i++)
            {
                Part part = Classify(DominantBone(weights[i], bones), world[i], bonePos, head);
                partCount[(int)part]++;

                // Light, position-based variation so large areas are not perfectly flat.
                Vector3 p = world[i];
                float n = Mathf.PerlinNoise(p.x * 9f + p.z * 3f, p.y * 9f) * 0.6f + Mathf.PerlinNoise(p.z * 31f, p.y * 31f + p.x * 7f) * 0.4f;
                float shade = 0.88f + 0.22f * n;
                Color c = PartColors[(int)part] * shade;
                c.a = 1f;
                baseColor[i] = c;
                smooth[i] = PartSmoothness[(int)part];
            }

            string counts = "";
            for (int k = 0; k < partCount.Length; k++) counts += $"{(Part)k}={partCount[k]} ";
            Debug.Log("[GenerateCharacterTexture] vertices per part: " + counts);

            Color[] basePixels = new Color[Size * Size];
            Color[] maskPixels = new Color[Size * Size];
            bool[] filled = new bool[Size * Size];
            double uvArea = 0;
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                uvArea += Mathf.Abs((uv[b].x - uv[a].x) * (uv[c].y - uv[a].y) - (uv[c].x - uv[a].x) * (uv[b].y - uv[a].y)) * 0.5;
                RasterTriangle(uv[a], uv[b], uv[c], baseColor[a], baseColor[b], baseColor[c],
                    smooth[a], smooth[b], smooth[c], basePixels, maskPixels, filled);
            }

            int covered = 0;
            foreach (bool f in filled) if (f) covered++;
            Debug.Log($"[GenerateCharacterTexture] UV area sum={uvArea:0.000} (above 1 means overlapping UVs), texture coverage={(float)covered / filled.Length:P1}");

            // Grow the painted islands outward so texture filtering never samples the empty background.
            Dilate(basePixels, maskPixels, filled, 8);

            Directory.CreateDirectory(TextureFolder);
            WritePng(BaseColorPath, basePixels);
            WritePng(MaskPath, maskPixels);
            AssetDatabase.Refresh();
            ConfigureTexture(BaseColorPath, true);
            ConfigureTexture(MaskPath, false);
            AssignToMaterial();

            Object.DestroyImmediate(avatar);
            Debug.Log("[GenerateCharacterTexture] Wrote " + BaseColorPath + " and " + MaskPath);
        }

        private static string DominantBone(BoneWeight w, Transform[] bones)
        {
            int index = w.boneIndex0;
            float best = w.weight0;
            if (w.weight1 > best) { best = w.weight1; index = w.boneIndex1; }
            if (w.weight2 > best) { best = w.weight2; index = w.boneIndex2; }
            if (w.weight3 > best) { index = w.boneIndex3; }
            return index >= 0 && index < bones.Length && bones[index] != null ? bones[index].name : string.Empty;
        }

        private static Part Classify(string bone, Vector3 p, Dictionary<string, Vector3> bonePos, Bounds head)
        {
            Vector3 Pos(string name) => bonePos.TryGetValue(name, out Vector3 v) ? v : p;

            switch (bone)
            {
                case "Head":
                {
                    // Face: the middle of the front of the head, below the fringe. The fringe and the
                    // strands that hang beside the cheeks sit higher or further out, so they stay hair.
                    float up = Mathf.InverseLerp(head.min.y, head.max.y, p.y);
                    float front = Mathf.InverseLerp(head.min.z, head.max.z, p.z);
                    float lateral = Mathf.Abs(p.x - head.center.x) / Mathf.Max(0.001f, head.extents.x);
                    return (front > 0.5f && up < 0.68f && lateral < 0.66f) ? Part.Skin : Part.Hair;
                }
                case "Neck":
                {
                    // The bare neck is close to the neck bone; the collar stands further out.
                    Vector3 axis = Pos("Neck");
                    float radial = new Vector2(p.x - axis.x, p.z - axis.z).magnitude;
                    return radial < 0.065f ? Part.Skin : Part.Jacket;
                }
                case "LeftHand":
                case "RightHand":
                    return Part.Skin;

                case "LeftFoot":
                case "RightFoot":
                case "LeftToes":
                case "RightToes":
                    return Part.Boots;

                case "LeftLowerLeg":
                case "RightLowerLeg":
                case "LeftUpperLeg":
                case "RightUpperLeg":
                {
                    bool left = bone.StartsWith("Left");
                    Vector3 knee = Pos(left ? "LeftLowerLeg" : "RightLowerLeg");
                    Vector3 foot = Pos(left ? "LeftFoot" : "RightFoot");
                    // Boots reach about 40% of the way from ankle to knee.
                    if (p.y < Mathf.Lerp(foot.y, knee.y, 0.42f)) return Part.Boots;
                    // Knee pads sit on the front of the knee.
                    if (Mathf.Abs(p.y - knee.y) < 0.075f && p.z > knee.z + 0.02f) return Part.KneePad;
                    return Part.Trousers;
                }

                case "Hips":
                    return p.z < Pos("Hips").z - 0.12f ? Part.Backpack : Part.Trousers;

                case "Spine":
                case "Chest":
                case "UpperChest":
                case "LeftShoulder":
                case "RightShoulder":
                {
                    Vector3 spine = Pos(bone.Contains("Shoulder") ? "UpperChest" : bone);
                    // The backpack and bedroll stick out behind the torso; pouches stick out in front.
                    if (p.z < spine.z - 0.13f) return Part.Backpack;
                    if (p.z > spine.z + 0.13f) return Part.Pouch;
                    return Part.Jacket;
                }

                default:
                    // Upper and lower arms: long sleeves.
                    return Part.Jacket;
            }
        }

        private static void RasterTriangle(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc,
            float sa, float sb, float sc, Color[] basePixels, Color[] maskPixels, bool[] filled)
        {
            Vector2 pa = a * Size, pb = b * Size, pc = c * Size;
            int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x))), 0, Size - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x))), 0, Size - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y))), 0, Size - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y))), 0, Size - 1);

            float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
            if (Mathf.Abs(area) < 1e-8f)
            {
                // Smaller than a pixel: still mark the pixel it lands in.
                int x = Mathf.Clamp((int)pa.x, 0, Size - 1), y = Mathf.Clamp((int)pa.y, 0, Size - 1);
                Put(x, y, ca, sa, basePixels, maskPixels, filled);
                return;
            }

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float w0 = ((pb.x - p.x) * (pc.y - p.y) - (pc.x - p.x) * (pb.y - p.y)) / area;
                    float w1 = ((pc.x - p.x) * (pa.y - p.y) - (pa.x - p.x) * (pc.y - p.y)) / area;
                    float w2 = 1f - w0 - w1;
                    const float eps = -0.02f;
                    if (w0 < eps || w1 < eps || w2 < eps) continue;
                    Put(x, y, ca * w0 + cb * w1 + cc * w2, sa * w0 + sb * w1 + sc * w2, basePixels, maskPixels, filled);
                }
            }
        }

        private static void Put(int x, int y, Color color, float smoothness, Color[] basePixels, Color[] maskPixels, bool[] filled)
        {
            int i = y * Size + x;
            color.a = 1f;
            basePixels[i] = color;
            maskPixels[i] = new Color(0f, 0f, 0f, smoothness);
            filled[i] = true;
        }

        private static void Dilate(Color[] basePixels, Color[] maskPixels, bool[] filled, int passes)
        {
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };
            List<int> grow = new List<int>();
            for (int pass = 0; pass < passes; pass++)
            {
                grow.Clear();
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        int i = y * Size + x;
                        if (filled[i]) continue;
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = x + dx[k], ny = y + dy[k];
                            if (nx < 0 || ny < 0 || nx >= Size || ny >= Size) continue;
                            int j = ny * Size + nx;
                            if (!filled[j]) continue;
                            basePixels[i] = basePixels[j];
                            maskPixels[i] = maskPixels[j];
                            grow.Add(i);
                            break;
                        }
                    }
                }
                foreach (int i in grow) filled[i] = true;
            }

            // Fill the remaining background with the jacket colour so stray samples look like cloth.
            for (int i = 0; i < filled.Length; i++)
            {
                if (filled[i]) continue;
                basePixels[i] = PartColors[(int)Part.Jacket];
                maskPixels[i] = new Color(0f, 0f, 0f, PartSmoothness[(int)Part.Jacket]);
            }
        }

        private static void WritePng(string path, Color[] pixels)
        {
            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void ConfigureTexture(string path, bool isColor)
        {
            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = isColor;
            ti.alphaSource = isColor ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            ti.maxTextureSize = Size;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        private static void AssignToMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                Debug.LogWarning($"[GenerateCharacterTexture] {MaterialPath} not found; run Tools/Setup Player Character Model first.");
                return;
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(BaseColorPath));
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
        }
    }
}
