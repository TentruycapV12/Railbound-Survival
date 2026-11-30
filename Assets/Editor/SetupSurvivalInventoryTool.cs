using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TrainSimulator.Core;
using TrainSimulator.Player;
using TrainSimulator.UI.Inventory;

namespace TrainSimulator.EditorTools
{
    public static class SetupSurvivalInventoryTool
    {
        private const string IconFolder = "Assets/_Project/Textures/UI/Icons";
        private const string ItemsFolder = "Assets/_Project/ScriptableObjects/Items";
        private const string ScenePath = "Assets/_Project/Scenes/Stage1_TrainPrototype.unity";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player_NetworkPrefab.prefab";

        [MenuItem("Tools/Setup Survival Inventory UI")]
        public static void SetupAll()
        {
            EnsureFolder("Assets/_Project");
            EnsureFolder("Assets/_Project/Textures");
            EnsureFolder("Assets/_Project/Textures/UI");
            EnsureFolder(IconFolder);
            EnsureFolder("Assets/_Project/ScriptableObjects");
            EnsureFolder(ItemsFolder);

            // 1. Generate 2D PNG Icons & UI Sprites
            Dictionary<string, Sprite> sprites = GenerateAllIconsAndSprites();

            // 2. Create ScriptableObject Item Assets
            List<InventoryItemData> items = CreateItemAssets(sprites);

            // 3. Wire into Stage1_TrainPrototype.unity
            if (SceneManager.GetActiveScene().path != ScenePath && File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            PlayerInventorySystem scenePlayerInv = SetupScenePlayerInventory(items);
            SetupPlayerPrefabInventory(items);
            BuildHudUi(sprites, scenePlayerInv);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[SetupSurvivalInventoryTool] Completed generating icons, ScriptableObjects, and SurvivalInventoryUI on HUDCanvas.");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        // =====================================================================
        // 1. Procedural 2D Dark-Survival Icon & Sprite Generation
        // =====================================================================

        private static Dictionary<string, Sprite> GenerateAllIconsAndSprites()
        {
            var paths = new List<string>();

            paths.Add(SavePng("ui_ring_glow.png", DrawRingTexture(128, 0.37f, 0.48f)));
            paths.Add(SavePng("ui_circle_bg.png", DrawDiscTexture(128, new Color(0.08f, 0.09f, 0.10f, 0.96f), new Color(0.24f, 0.22f, 0.19f, 1f))));

            paths.Add(SavePng("icon_chest_armor.png", DrawChestArmorIcon(128)));
            paths.Add(SavePng("icon_backpack.png", DrawBackpackIcon(128)));
            paths.Add(SavePng("icon_gloves.png", DrawGlovesIcon(128)));
            paths.Add(SavePng("icon_scrap_axe.png", DrawScrapAxeIcon(128)));
            paths.Add(SavePng("icon_musket.png", DrawMusketIcon(128)));
            paths.Add(SavePng("icon_ammo_brass_silver.png", DrawAmmoIcon(128)));
            paths.Add(SavePng("icon_iron_ore.png", DrawOreChunkIcon(128, new Color(0.32f, 0.35f, 0.38f), new Color(0.62f, 0.66f, 0.70f))));
            paths.Add(SavePng("icon_coal.png", DrawOreChunkIcon(128, new Color(0.11f, 0.12f, 0.14f), new Color(0.28f, 0.30f, 0.34f))));
            paths.Add(SavePng("icon_scrap_metal.png", DrawScrapMetalIcon(128)));
            paths.Add(SavePng("icon_blood_crystal.png", DrawCrystalIcon(128)));

            paths.Add(SavePng("icon_stat_health.png", DrawHeartIcon(128)));
            paths.Add(SavePng("icon_stat_stamina.png", DrawRunnerIcon(128)));
            paths.Add(SavePng("icon_stat_hunger.png", DrawBreadIcon(128)));
            paths.Add(SavePng("icon_stat_sanity.png", DrawBrainIcon(128)));
            paths.Add(SavePng("icon_players.png", DrawPlayersIcon(64)));
            paths.Add(SavePng("icon_moon.png", DrawMoonIcon(64)));
            paths.Add(SavePng("sketch_forge_anvil.png", DrawForgeAnvilSketch(512, 256)));

            AssetDatabase.Refresh();

            var result = new Dictionary<string, Sprite>();
            foreach (string assetPath in paths)
            {
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 100f;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.alphaIsTransparency = true;
                    importer.SaveAndReimport();
                }

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sp != null)
                {
                    result[Path.GetFileNameWithoutExtension(assetPath)] = sp;
                }
            }
            return result;
        }

        private static string SavePng(string fileName, Texture2D tex)
        {
            string assetPath = $"{IconFolder}/{fileName}";
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(assetPath, png);
            Object.DestroyImmediate(tex);
            return assetPath;
        }

        private static Texture2D CreateBlank(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] clear = new Color[w * h];
            tex.SetPixels(clear);
            return tex;
        }

        private static void FillRect(Texture2D tex, int x0, int y0, int w, int h, Color col)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(tex.height, y0 + h); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(tex.width, x0 + w); x++)
                    BlendPixel(tex, x, y, col);
        }

        private static void FillCircle(Texture2D tex, float cx, float cy, float r, Color col)
        {
            int xMin = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1));
            int xMax = Mathf.Min(tex.width - 1, Mathf.CeilToInt(cx + r + 1));
            int yMin = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1));
            int yMax = Mathf.Min(tex.height - 1, Mathf.CeilToInt(cy + r + 1));

            for (int y = yMin; y <= yMax; y++)
            {
                for (int x = xMin; x <= xMax; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (d <= r)
                    {
                        float aa = Mathf.Clamp01((r - d) * 1.5f);
                        Color c = col;
                        c.a *= aa;
                        BlendPixel(tex, x, y, c);
                    }
                }
            }
        }

        private static void DrawLine(Texture2D tex, Vector2 a, Vector2 b, float thickness, Color col)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 2f) + 1;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                FillCircle(tex, p.x, p.y, thickness * 0.5f, col);
            }
        }

        private static void BlendPixel(Texture2D tex, int x, int y, Color src)
        {
            Color dst = tex.GetPixel(x, y);
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0.0001f) return;
            Color outC = (src * src.a + dst * dst.a * (1f - src.a)) / a;
            outC.a = a;
            tex.SetPixel(x, y, outC);
        }

        private static Texture2D DrawRingTexture(int size, float innerNorm, float outerNorm)
        {
            Texture2D tex = CreateBlank(size, size);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / size;
                    if (d >= innerNorm - 0.03f && d <= outerNorm + 0.03f)
                    {
                        float mid = (innerNorm + outerNorm) * 0.5f;
                        float half = (outerNorm - innerNorm) * 0.5f;
                        float distFromMid = Mathf.Abs(d - mid);
                        float alpha = Mathf.Clamp01(1f - Mathf.Max(0f, distFromMid - half * 0.72f) / (half * 0.45f + 0.02f));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawDiscTexture(int size, Color fill, Color rim)
        {
            Texture2D tex = CreateBlank(size, size);
            FillCircle(tex, size * 0.5f, size * 0.5f, size * 0.48f, rim);
            FillCircle(tex, size * 0.5f, size * 0.5f, size * 0.43f, fill);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawChestArmorIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color leather = new Color(0.28f, 0.21f, 0.16f);
            Color iron = new Color(0.42f, 0.44f, 0.46f);
            Color rivet = new Color(0.75f, 0.72f, 0.65f);
            FillRect(tex, 32, 24, 64, 72, leather);
            FillRect(tex, 26, 68, 22, 26, iron);
            FillRect(tex, 80, 68, 22, 26, iron);
            FillRect(tex, 38, 36, 52, 42, iron);
            FillRect(tex, 48, 84, 32, 16, new Color(0, 0, 0, 0));
            FillCircle(tex, 64, 96, 16, new Color(0.10f, 0.10f, 0.11f, 0.9f));
            FillCircle(tex, 42, 72, 3, rivet);
            FillCircle(tex, 86, 72, 3, rivet);
            FillCircle(tex, 42, 42, 3, rivet);
            FillCircle(tex, 86, 42, 3, rivet);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawBackpackIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color canvas = new Color(0.32f, 0.30f, 0.23f);
            Color dark = new Color(0.18f, 0.16f, 0.12f);
            Color strap = new Color(0.45f, 0.32f, 0.20f);
            FillRect(tex, 30, 22, 68, 78, canvas);
            FillRect(tex, 34, 68, 60, 28, dark);
            FillRect(tex, 38, 26, 52, 32, new Color(0.24f, 0.22f, 0.17f));
            FillRect(tex, 42, 26, 8, 68, strap);
            FillRect(tex, 78, 26, 8, 68, strap);
            FillRect(tex, 54, 98, 20, 8, strap);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawGlovesIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color leather = new Color(0.34f, 0.27f, 0.21f);
            Color dark = new Color(0.22f, 0.17f, 0.13f);
            // Left glove
            FillRect(tex, 24, 24, 30, 48, leather);
            FillRect(tex, 20, 42, 10, 20, dark);
            FillRect(tex, 25, 70, 6, 22, leather);
            FillRect(tex, 33, 72, 6, 26, leather);
            FillRect(tex, 41, 72, 6, 24, leather);
            FillRect(tex, 49, 68, 5, 20, leather);
            // Right glove
            FillRect(tex, 70, 20, 30, 48, dark);
            FillRect(tex, 98, 38, 10, 20, leather);
            FillRect(tex, 71, 66, 6, 22, dark);
            FillRect(tex, 79, 68, 6, 26, dark);
            FillRect(tex, 87, 68, 6, 24, dark);
            FillRect(tex, 95, 64, 5, 20, dark);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawScrapAxeIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            DrawLine(tex, new Vector2(24, 20), new Vector2(96, 98), 10f, new Color(0.38f, 0.25f, 0.16f));
            DrawLine(tex, new Vector2(72, 82), new Vector2(104, 62), 26f, new Color(0.48f, 0.50f, 0.52f));
            DrawLine(tex, new Vector2(96, 54), new Vector2(108, 72), 6f, new Color(0.65f, 0.18f, 0.14f));
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawMusketIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color wood = new Color(0.42f, 0.26f, 0.15f);
            Color steel = new Color(0.45f, 0.48f, 0.52f);
            DrawLine(tex, new Vector2(14, 34), new Vector2(54, 62), 14f, wood);
            DrawLine(tex, new Vector2(46, 58), new Vector2(114, 86), 8f, steel);
            DrawLine(tex, new Vector2(46, 52), new Vector2(92, 71), 6f, wood);
            FillCircle(tex, 56, 52, 6f, steel);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawAmmoIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color brass = new Color(0.72f, 0.56f, 0.24f);
            Color silver = new Color(0.80f, 0.84f, 0.88f);
            for (int i = 0; i < 4; i++)
            {
                int x = 26 + i * 20;
                FillRect(tex, x, 26, 12, 46, brass);
                FillRect(tex, x + 1, 72, 10, 18, silver);
                FillCircle(tex, x + 6, 90, 5f, silver);
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawOreChunkIcon(int s, Color baseCol, Color hiCol)
        {
            Texture2D tex = CreateBlank(s, s);
            FillCircle(tex, 54, 52, 26f, baseCol);
            FillCircle(tex, 74, 58, 22f, baseCol);
            FillCircle(tex, 62, 72, 20f, hiCol);
            FillCircle(tex, 44, 64, 14f, hiCol * 0.85f);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawScrapMetalIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color metal = new Color(0.48f, 0.45f, 0.42f);
            Color rust = new Color(0.46f, 0.28f, 0.18f);
            DrawLine(tex, new Vector2(24, 42), new Vector2(102, 76), 12f, metal);
            DrawLine(tex, new Vector2(30, 82), new Vector2(96, 36), 10f, rust);
            FillRect(tex, 48, 44, 34, 34, metal);
            FillCircle(tex, 64, 60, 9f, new Color(0.15f, 0.15f, 0.16f));
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawCrystalIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color darkRed = new Color(0.55f, 0.08f, 0.10f);
            Color brightRed = new Color(0.95f, 0.22f, 0.24f);
            DrawLine(tex, new Vector2(64, 22), new Vector2(64, 104), 22f, darkRed);
            DrawLine(tex, new Vector2(46, 26), new Vector2(34, 82), 14f, brightRed);
            DrawLine(tex, new Vector2(82, 26), new Vector2(94, 82), 14f, brightRed);
            DrawLine(tex, new Vector2(64, 30), new Vector2(64, 96), 10f, new Color(1f, 0.55f, 0.55f));
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawHeartIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color red = new Color(0.92f, 0.36f, 0.26f);
            FillCircle(tex, 46, 74, 20f, red);
            FillCircle(tex, 82, 74, 20f, red);
            DrawLine(tex, new Vector2(30, 66), new Vector2(64, 28), 26f, red);
            DrawLine(tex, new Vector2(98, 66), new Vector2(64, 28), 26f, red);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawRunnerIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color green = new Color(0.55f, 0.96f, 0.45f);
            FillCircle(tex, 74, 96, 10f, green);
            DrawLine(tex, new Vector2(68, 84), new Vector2(56, 56), 10f, green);
            DrawLine(tex, new Vector2(56, 56), new Vector2(36, 30), 8f, green);
            DrawLine(tex, new Vector2(58, 56), new Vector2(84, 34), 8f, green);
            DrawLine(tex, new Vector2(64, 76), new Vector2(92, 68), 7f, green);
            DrawLine(tex, new Vector2(64, 76), new Vector2(40, 66), 7f, green);
            DrawLine(tex, new Vector2(18, 78), new Vector2(42, 78), 4f, green);
            DrawLine(tex, new Vector2(12, 64), new Vector2(36, 64), 4f, green);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawBreadIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color crust = new Color(0.88f, 0.54f, 0.22f);
            Color score = new Color(0.45f, 0.22f, 0.08f);
            DrawLine(tex, new Vector2(30, 42), new Vector2(98, 82), 34f, crust);
            DrawLine(tex, new Vector2(44, 60), new Vector2(56, 48), 5f, score);
            DrawLine(tex, new Vector2(60, 70), new Vector2(72, 58), 5f, score);
            DrawLine(tex, new Vector2(76, 80), new Vector2(88, 68), 5f, score);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawBrainIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color cyan = new Color(0.45f, 0.85f, 0.98f);
            FillCircle(tex, 48, 68, 22f, cyan);
            FillCircle(tex, 80, 68, 22f, cyan);
            FillCircle(tex, 46, 48, 16f, cyan);
            FillCircle(tex, 82, 48, 16f, cyan);
            DrawLine(tex, new Vector2(64, 34), new Vector2(64, 90), 4f, new Color(0.10f, 0.28f, 0.38f));
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawPlayersIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color c = new Color(0.90f, 0.88f, 0.82f);
            FillCircle(tex, 24, 44, 8f, c);
            FillRect(tex, 14, 16, 20, 18, c);
            FillCircle(tex, 42, 42, 7f, c * 0.8f);
            FillRect(tex, 34, 16, 18, 16, c * 0.8f);
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawMoonIcon(int s)
        {
            Texture2D tex = CreateBlank(s, s);
            Color moon = new Color(0.60f, 0.78f, 0.96f);
            FillCircle(tex, 32, 32, 20f, moon);
            FillCircle(tex, 40, 36, 16f, new Color(0.10f, 0.12f, 0.16f));
            tex.Apply();
            return tex;
        }

        private static Texture2D DrawForgeAnvilSketch(int w, int h)
        {
            Texture2D tex = CreateBlank(w, h);
            Color ink = new Color(0.20f, 0.14f, 0.10f, 0.88f);

            // Left: Stone Furnace / Forge
            DrawLine(tex, new Vector2(40, 36), new Vector2(180, 36), 4f, ink);
            DrawLine(tex, new Vector2(56, 36), new Vector2(56, 130), 4f, ink);
            DrawLine(tex, new Vector2(164, 36), new Vector2(164, 130), 4f, ink);
            DrawLine(tex, new Vector2(56, 130), new Vector2(88, 170), 4f, ink);
            DrawLine(tex, new Vector2(164, 130), new Vector2(132, 170), 4f, ink);
            DrawLine(tex, new Vector2(88, 170), new Vector2(88, 224), 4f, ink);
            DrawLine(tex, new Vector2(132, 170), new Vector2(132, 224), 4f, ink);
            DrawLine(tex, new Vector2(82, 224), new Vector2(138, 224), 5f, ink);
            // Firebox arch
            DrawLine(tex, new Vector2(88, 36), new Vector2(88, 86), 4f, ink);
            DrawLine(tex, new Vector2(132, 36), new Vector2(132, 86), 4f, ink);
            DrawLine(tex, new Vector2(88, 86), new Vector2(110, 102), 4f, ink);
            DrawLine(tex, new Vector2(132, 86), new Vector2(110, 102), 4f, ink);

            // Center: Arrow
            DrawLine(tex, new Vector2(204, 128), new Vector2(280, 128), 4f, ink);
            DrawLine(tex, new Vector2(264, 140), new Vector2(280, 128), 4f, ink);
            DrawLine(tex, new Vector2(264, 116), new Vector2(280, 128), 4f, ink);

            // Right: Anvil
            DrawLine(tex, new Vector2(300, 42), new Vector2(410, 42), 5f, ink);
            DrawLine(tex, new Vector2(320, 42), new Vector2(334, 86), 4f, ink);
            DrawLine(tex, new Vector2(390, 42), new Vector2(376, 86), 4f, ink);
            DrawLine(tex, new Vector2(292, 106), new Vector2(422, 106), 6f, ink);
            DrawLine(tex, new Vector2(292, 106), new Vector2(266, 94), 4f, ink);
            DrawLine(tex, new Vector2(266, 94), new Vector2(324, 86), 4f, ink);
            DrawLine(tex, new Vector2(422, 106), new Vector2(414, 86), 4f, ink);
            DrawLine(tex, new Vector2(324, 86), new Vector2(414, 86), 4f, ink);

            // Hammer above anvil
            DrawLine(tex, new Vector2(356, 136), new Vector2(426, 200), 6f, ink);
            DrawLine(tex, new Vector2(404, 214), new Vector2(448, 178), 18f, ink);

            tex.Apply();
            return tex;
        }

        // =====================================================================
        // 2. ScriptableObject Items Creation
        // =====================================================================

        private static List<InventoryItemData> CreateItemAssets(Dictionary<string, Sprite> sprites)
        {
            var list = new List<InventoryItemData>();

            InventoryItemData ironOre = CreateOrUpdateItem("Item_IronOre.asset", "mat_iron_ore", "Quặng sắt",
                ItemCategory.Material, EquipSlotType.None, sprites["icon_iron_ore"], 99, "",
                "Quặng sắt thô khai thác từ mỏ đá. Dùng để luyện thép và đúc vũ khí.", true, ResourceType.IronOre);

            InventoryItemData coal = CreateOrUpdateItem("Item_Coal.asset", "mat_coal", "Than đá",
                ItemCategory.Material, EquipSlotType.None, sprites["icon_coal"], 99, "",
                "Nhiên liệu cháy lâu cho nồi hơi đầu máy và lò rèn.", true, ResourceType.Coal);

            InventoryItemData scrapMetal = CreateOrUpdateItem("Item_ScrapMetal.asset", "mat_scrap_metal", "Phế liệu kim loại",
                ItemCategory.Material, EquipSlotType.None, sprites["icon_scrap_metal"], 99, "",
                "Mảnh sắt vụn, ống thép và bu-lông thu nhặt từ các toa tàu bỏ hoang.", false, ResourceType.IronIngot);

            InventoryItemData bloodCrystal = CreateOrUpdateItem("Item_BloodCrystal.asset", "mat_blood_crystal", "Huyết tinh thạch",
                ItemCategory.Material, EquipSlotType.None, sprites["icon_blood_crystal"], 99, "",
                "Tinh thể năng lượng đỏ rực chỉ xuất hiện vào đêm Trăng Đỏ.", true, ResourceType.BlueCrystal);

            InventoryItemData chestArmor = CreateOrUpdateItem("Item_ChestArmor.asset", "chest_armor_leather_iron", "Giáp ngực Da-Sắt",
                ItemCategory.Equipment, EquipSlotType.ChestArmor, sprites["icon_chest_armor"], 1, "",
                "Giáp ngực gia cố tấm thép giúp giảm 25% sát thương nhận vào.", false, ResourceType.IronIngot);

            InventoryItemData backpack = CreateOrUpdateItem("Item_Backpack.asset", "backpack_survival", "Ba lô",
                ItemCategory.Equipment, EquipSlotType.Backpack, sprites["icon_backpack"], 1, "",
                "Ba lô sinh tồn dã chiến, mở rộng thêm 4 ô chứa hành trang.", false, ResourceType.Wood);

            InventoryItemData gloves = CreateOrUpdateItem("Item_Gloves.asset", "gloves_leather", "Găng tay",
                ItemCategory.Equipment, EquipSlotType.Gloves, sprites["icon_gloves"], 1, "",
                "Găng tay da dày tăng 35% tốc độ thu thập tài nguyên và thao tác.", false, ResourceType.Wood);

            InventoryItemData scrapAxe = CreateOrUpdateItem("Item_ScrapAxe.asset", "weapon_scrap_axe", "Rìu phế liệu",
                ItemCategory.CraftedWeapon, EquipSlotType.None, sprites["icon_scrap_axe"], 1, "",
                "Rìu chiến cận chiến rèn từ phế liệu thép, chặt gỗ và hạ gục xác sống.", false, ResourceType.Wood);
            scrapAxe.craftIngredients = new List<CraftIngredient>
            {
                new CraftIngredient { item = scrapMetal, amount = 2 },
                new CraftIngredient { item = ironOre, amount = 1 }
            };
            EditorUtility.SetDirty(scrapAxe);

            InventoryItemData musket = CreateOrUpdateItem("Item_HandcraftedMusket.asset", "weapon_handcrafted_musket", "Súng kíp tự chế",
                ItemCategory.CraftedWeapon, EquipSlotType.None, sprites["icon_musket"], 1, "",
                "Súng trường nòng đôi tự chế tầm trung, uy lực mạnh với đạn đồng - bạc.", false, ResourceType.Wood);
            musket.craftIngredients = new List<CraftIngredient>
            {
                new CraftIngredient { item = scrapMetal, amount = 4 },
                new CraftIngredient { item = ironOre, amount = 2 },
                new CraftIngredient { item = coal, amount = 1 }
            };
            EditorUtility.SetDirty(musket);

            InventoryItemData ammo = CreateOrUpdateItem("Item_BrassSilverAmmo.asset", "ammo_brass_silver", "Đạn đồng - bạc",
                ItemCategory.CraftedWeapon, EquipSlotType.None, sprites["icon_ammo_brass_silver"], 64, "CŨ",
                "Đạn vỏ đồng đầu bọc bạc, gây sát thương chí mạng lên sinh vật Trăng Đỏ.", true, ResourceType.ShotgunAmmo);
            ammo.craftOutputCount = 6;
            ammo.craftIngredients = new List<CraftIngredient>
            {
                new CraftIngredient { item = ironOre, amount = 1 },
                new CraftIngredient { item = coal, amount = 1 }
            };
            EditorUtility.SetDirty(ammo);

            list.Add(chestArmor);
            list.Add(backpack);
            list.Add(gloves);
            list.Add(scrapAxe);
            list.Add(musket);
            list.Add(ammo);
            list.Add(ironOre);
            list.Add(coal);
            list.Add(scrapMetal);
            list.Add(bloodCrystal);

            return list;
        }

        private static InventoryItemData CreateOrUpdateItem(
            string fileName, string id, string displayName,
            ItemCategory category, EquipSlotType equipSlot, Sprite icon,
            int maxStack, string condLabel, string desc,
            bool syncCore, ResourceType mappedCore)
        {
            string assetPath = $"{ItemsFolder}/{fileName}";
            InventoryItemData asset = AssetDatabase.LoadAssetAtPath<InventoryItemData>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<InventoryItemData>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            asset.itemId = id;
            asset.itemName = displayName;
            asset.category = category;
            asset.equipSlot = equipSlot;
            asset.icon = icon;
            asset.maxStack = maxStack;
            asset.conditionLabel = condLabel;
            asset.description = desc;
            asset.syncWithCoreResource = syncCore;
            asset.mappedResource = mappedCore;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // =====================================================================
        // 3. Player & Prefab Setup
        // =====================================================================

        private static PlayerInventorySystem SetupScenePlayerInventory(List<InventoryItemData> items)
        {
            GameObject playerGo = GameObject.Find("Player");
            if (playerGo == null)
            {
                PlayerStats ps = Object.FindAnyObjectByType<PlayerStats>(FindObjectsInactive.Include);
                if (ps != null) playerGo = ps.gameObject;
            }

            if (playerGo == null) return null;

            PlayerInventorySystem sys = playerGo.GetComponent<PlayerInventorySystem>();
            if (sys == null) sys = playerGo.AddComponent<PlayerInventorySystem>();
            sys.SetItemDatabase(items);
            sys.PopulateDefaultLoadout();
            EditorUtility.SetDirty(playerGo);
            return sys;
        }

        private static void SetupPlayerPrefabInventory(List<InventoryItemData> items)
        {
            if (!File.Exists(PlayerPrefabPath)) return;
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (prefabRoot == null) return;

            PlayerInventorySystem sys = prefabRoot.GetComponent<PlayerInventorySystem>();
            if (sys == null) sys = prefabRoot.AddComponent<PlayerInventorySystem>();
            sys.SetItemDatabase(items);
            sys.PopulateDefaultLoadout();

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        // =====================================================================
        // 4. Build UI on HUDCanvas
        // =====================================================================

        private static void BuildHudUi(Dictionary<string, Sprite> sprites, PlayerInventorySystem scenePlayerInv)
        {
            Canvas hudCanvas = null;
            GameObject hudGo = GameObject.Find("HUDCanvas");
            if (hudGo != null) hudCanvas = hudGo.GetComponent<Canvas>();

            if (hudCanvas == null)
            {
                hudGo = new GameObject("HUDCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                hudCanvas = hudGo.GetComponent<Canvas>();
                hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                CanvasScaler scaler = hudGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
            }

            Transform existing = hudCanvas.transform.Find("SurvivalInventoryRoot");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            Transform oldBottomLeft = hudCanvas.transform.Find("PlayerHUD_BottomLeft");
            if (oldBottomLeft != null) oldBottomLeft.gameObject.SetActive(false);

            Font font = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Arial" }, 18);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject root = CreateRect("SurvivalInventoryRoot", hudCanvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Overlay (toggled by Tab / I, hidden by default)
            GameObject overlay = CreateRect("InventoryOverlay", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image overlayDim = overlay.AddComponent<Image>();
            overlayDim.color = new Color(0.02f, 0.02f, 0.03f, 0.45f);

            // --- TOP LEFT: Info & 3 Equipment Slots ---
            GameObject topLeft = CreateRect("TopLeftPanel", overlay.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -24), new Vector2(360, 420));
            SetPivot(topLeft, 0, 1);

            Text playersTxt = CreateIconInfoRow("PlayersRow", topLeft.transform, sprites["icon_players"], "4-10 NGƯỜI CHƠI", new Vector2(0, -10), font, 17);
            Text dayTxt = CreateIconInfoRow("DayRow", topLeft.transform, sprites["icon_moon"], "Ngày 1: Trăng Xanh", new Vector2(0, -44), font, 16);

            InventorySlotUI chestSlot = CreateEquipSlot("Equip_ChestArmor", topLeft.transform, "GIÁP NGỰC DA-SẮT", new Vector2(68, -155), new Vector2(114, 114), font);
            InventorySlotUI packSlot = CreateEquipSlot("Equip_Backpack", topLeft.transform, "BA LÔ", new Vector2(204, -155), new Vector2(114, 114), font);
            InventorySlotUI glovesSlot = CreateEquipSlot("Equip_Gloves", topLeft.transform, "GĂNG TAY", new Vector2(68, -312), new Vector2(114, 114), font);

            // --- BOTTOM LEFT: Mechanical Survival Gauges (Visible on HUD) ---
            GameObject gaugesRoot = CreateRect("GaugesCluster", root.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 24), new Vector2(450, 320));
            SetPivot(gaugesRoot, 0, 0);

            CreatePipeBar(gaugesRoot.transform, new Vector2(138, 172), new Vector2(96, 12), 18f);
            CreatePipeBar(gaugesRoot.transform, new Vector2(174, 102), new Vector2(72, 12), 48f);
            CreatePipeBar(gaugesRoot.transform, new Vector2(286, 102), new Vector2(72, 12), -48f);

            (Image stamRing, Text stamTxt) = CreateGauge("Gauge_Stamina", gaugesRoot.transform, new Vector2(236, 176), 166,
                sprites["ui_circle_bg"], sprites["ui_ring_glow"], sprites["icon_stat_stamina"],
                new Color(0.35f, 0.92f, 0.34f), "THỂ LỰC\n(STAMINA)", true, "78", font);

            (Image hpRing, Text hpTxt) = CreateGauge("Gauge_Health", gaugesRoot.transform, new Vector2(82, 166), 98,
                sprites["ui_circle_bg"], sprites["ui_ring_glow"], sprites["icon_stat_health"],
                new Color(0.92f, 0.28f, 0.22f), "MÁU\n(HEALTH)", true, "100", font);

            (Image hungRing, Text hungTxt) = CreateGauge("Gauge_Hunger", gaugesRoot.transform, new Vector2(142, 62), 90,
                sprites["ui_circle_bg"], sprites["ui_ring_glow"], sprites["icon_stat_hunger"],
                new Color(0.92f, 0.56f, 0.18f), "ĐÓI\n(HUNGER)", false, "100", font);

            (Image sanRing, Text sanTxt) = CreateGauge("Gauge_Sanity", gaugesRoot.transform, new Vector2(332, 62), 90,
                sprites["ui_circle_bg"], sprites["ui_ring_glow"], sprites["icon_stat_sanity"],
                new Color(0.28f, 0.78f, 0.96f), "TINH THẦN\n(SANITY)", false, "100", font);

            // --- BOTTOM CENTER: Survival Notebook ---
            GameObject notebook = CreateRect("SurvivalNotebook", overlay.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-115, 16), new Vector2(490, 390));
            SetPivot(notebook, 0.5f, 0);
            Image nbBg = notebook.AddComponent<Image>();
            nbBg.color = new Color(0.74f, 0.65f, 0.52f, 0.96f);
            AddOutline(notebook, new Color(0.18f, 0.10f, 0.08f, 0.95f), new Vector2(3, -3));

            GameObject nbHeader = CreateRect("NotebookHeader", notebook.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -14), new Vector2(230, 38));
            SetPivot(nbHeader, 0, 1);
            nbHeader.AddComponent<Image>().color = new Color(0.28f, 0.11f, 0.09f, 0.96f);
            CreateLabel("Title", nbHeader.transform, "SỔ TAY SINH TỒN", font, 17, FontStyle.Bold, new Color(0.96f, 0.90f, 0.80f), TextAnchor.MiddleCenter);

            GameObject memLabelGo = CreateRect("MemoryTitle", notebook.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -90), new Vector2(-22, -62));
            SetPivot(memLabelGo, 0.5f, 1);
            CreateLabel("Txt", memLabelGo.transform, "GHI NHỚ LÂU (LONG-TERM MEMORY)", font, 15, FontStyle.Bold, new Color(0.18f, 0.12f, 0.08f), TextAnchor.MiddleLeft);

            GameObject barBg = CreateRect("MemoryBarBg", notebook.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -118), new Vector2(-22, -96));
            SetPivot(barBg, 0.5f, 1);
            barBg.AddComponent<Image>().color = new Color(0.22f, 0.17f, 0.13f, 0.95f);

            GameObject barFillGo = CreateRect("MemoryBarFill", barBg.transform, Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));
            Image memFill = barFillGo.AddComponent<Image>();
            memFill.color = new Color(0.70f, 0.45f, 0.20f, 1f);
            memFill.type = Image.Type.Filled;
            memFill.fillMethod = Image.FillMethod.Horizontal;
            memFill.fillAmount = 0.65f;

            GameObject memPctGo = CreateRect("MemoryPercent", notebook.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -150), new Vector2(-22, -122));
            SetPivot(memPctGo, 0.5f, 1);
            Text memPctTxt = CreateLabel("Txt", memPctGo.transform, "Độ nhớ: 65%", font, 16, FontStyle.Bold, new Color(0.16f, 0.11f, 0.07f), TextAnchor.MiddleLeft);

            GameObject sketchGo = CreateRect("ForgeSketch", notebook.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(440, 210));
            SetPivot(sketchGo, 0.5f, 0);
            Image sketchImg = sketchGo.AddComponent<Image>();
            sketchImg.sprite = sprites["sketch_forge_anvil"];
            sketchImg.preserveAspect = true;

            // --- RIGHT PANEL: Dark Metal Frame with 4 Tabs & 4x2 Grids ---
            GameObject rightPanel = CreateRect("RightInventoryPanel", overlay.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-36, 0), new Vector2(640, 880));
            SetPivot(rightPanel, 1, 0.5f);
            rightPanel.AddComponent<Image>().color = new Color(0.07f, 0.07f, 0.08f, 0.94f);
            AddOutline(rightPanel, new Color(0.32f, 0.24f, 0.18f, 0.95f), new Vector2(3, -3));

            // 4 Tabs
            string[] tabNames = { "KHO ĐỒ", "HÀNH TRANG", "NÂNG CẤP", "TRI THỨC" };
            Button[] tabBtns = new Button[4];
            Image[] tabBgs = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject tGo = CreateRect($"Tab_{i}", rightPanel.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12 + i * 154, -10), new Vector2(148, 48));
                SetPivot(tGo, 0, 1);
                Image tImg = tGo.AddComponent<Image>();
                tImg.color = i == 0 ? new Color(0.28f, 0.23f, 0.18f, 0.98f) : new Color(0.11f, 0.12f, 0.14f, 0.92f);
                AddOutline(tGo, new Color(0.28f, 0.24f, 0.20f, 0.9f), new Vector2(1.5f, -1.5f));
                Button tBtn = tGo.AddComponent<Button>();
                CreateLabel("Label", tGo.transform, tabNames[i], font, 16, FontStyle.Bold, new Color(0.92f, 0.88f, 0.80f), TextAnchor.MiddleCenter);
                tabBtns[i] = tBtn;
                tabBgs[i] = tImg;
            }

            // Tab 0: KHO ĐỒ (2 x 4x2 grids)
            GameObject storageView = CreateRect("StorageTabContent", rightPanel.transform, Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -70));
            CreateSectionHeader("Header_Crafted", storageView.transform, "Đồ chế tạo", new Vector2(0, -6), font);
            InventorySlotUI[] craftedUI = CreateGrid4x2("CraftedGrid", storageView.transform, new Vector2(0, -48), font);
            CreateSectionHeader("Header_Materials", storageView.transform, "Nguyên liệu", new Vector2(0, -396), font);
            InventorySlotUI[] materialUI = CreateGrid4x2("MaterialGrid", storageView.transform, new Vector2(0, -438), font);

            // Tab 1: HÀNH TRANG
            GameObject backpackView = CreateRect("BackpackTabContent", rightPanel.transform, Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -70));
            GameObject bpSumGo = CreateRect("Summary", backpackView.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -120), new Vector2(0, -10));
            SetPivot(bpSumGo, 0.5f, 1);
            Text bpSummary = CreateLabel("Txt", bpSumGo.transform, "", font, 16, FontStyle.Normal, new Color(0.88f, 0.85f, 0.78f), TextAnchor.UpperLeft);
            InventorySlotUI[] extraUI = CreateGrid4x2("ExtraBackpackGrid", backpackView.transform, new Vector2(0, -140), font);
            backpackView.SetActive(false);

            // Tab 2: NÂNG CẤP (Quick Craft)
            GameObject upgradeView = CreateRect("UpgradeTabContent", rightPanel.transform, Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -70));
            VerticalLayoutGroup vlg = upgradeView.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            upgradeView.SetActive(false);

            // Tab 3: TRI THỨC
            GameObject knowledgeView = CreateRect("KnowledgeTabContent", rightPanel.transform, Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -70));
            Text knowText = CreateLabel("KnowledgeBody", knowledgeView.transform, "", font, 17, FontStyle.Normal, new Color(0.90f, 0.87f, 0.80f), TextAnchor.UpperLeft);
            knowledgeView.SetActive(false);

            // Tooltip
            GameObject tipRoot = CreateRect("InventoryTooltip", overlay.transform, new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(280, 120));
            SetPivot(tipRoot, 0, 1);
            tipRoot.AddComponent<Image>().color = new Color(0.06f, 0.06f, 0.08f, 0.96f);
            AddOutline(tipRoot, new Color(0.45f, 0.34f, 0.22f, 0.95f), new Vector2(2, -2));
            GameObject tipTitleGo = CreateRect("Title", tipRoot.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -34), new Vector2(-10, -6));
            SetPivot(tipTitleGo, 0.5f, 1);
            Text tipTitle = CreateLabel("Txt", tipTitleGo.transform, "", font, 15, FontStyle.Bold, new Color(0.96f, 0.78f, 0.42f), TextAnchor.MiddleLeft);
            GameObject tipBodyGo = CreateRect("Body", tipRoot.transform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(10, 8), new Vector2(-10, -38));
            Text tipBody = CreateLabel("Txt", tipBodyGo.transform, "", font, 13, FontStyle.Normal, new Color(0.86f, 0.84f, 0.80f), TextAnchor.UpperLeft);
            tipRoot.SetActive(false);

            // Default hidden state for overlay
            overlay.SetActive(false);

            SurvivalInventoryUI invUi = hudCanvas.GetComponent<SurvivalInventoryUI>();
            if (invUi == null) invUi = hudCanvas.gameObject.AddComponent<SurvivalInventoryUI>();

            invUi.InitializeRefs(
                overlay, gaugesRoot,
                playersTxt, dayTxt,
                chestSlot, packSlot, glovesSlot,
                stamRing, stamTxt, hpRing, hpTxt, hungRing, hungTxt, sanRing, sanTxt,
                memFill, memPctTxt, sketchImg,
                tabBtns, tabBgs,
                storageView, backpackView, upgradeView, knowledgeView,
                craftedUI, materialUI, extraUI,
                bpSummary, upgradeView.transform, knowText,
                tipRoot, tipRoot.GetComponent<RectTransform>(), tipTitle, tipBody,
                scenePlayerInv,
                Object.FindAnyObjectByType<PlayerStats>(),
                Object.FindAnyObjectByType<TimeManager>());

            EditorUtility.SetDirty(hudCanvas.gameObject);
        }

        // =====================================================================
        // UI Construction Helpers
        // =====================================================================

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosOrOffsetMin, Vector2 sizeOrOffsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            if (anchorMin == anchorMax)
            {
                rt.anchoredPosition = anchoredPosOrOffsetMin;
                rt.sizeDelta = sizeOrOffsetMax;
            }
            else
            {
                rt.offsetMin = anchoredPosOrOffsetMin;
                rt.offsetMax = sizeOrOffsetMax;
            }
            return go;
        }

        private static void SetPivot(GameObject go, float x, float y)
        {
            go.GetComponent<RectTransform>().pivot = new Vector2(x, y);
        }

        private static void AddOutline(GameObject go, Color col, Vector2 dist)
        {
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = col;
            ol.effectDistance = dist;
        }

        private static Text CreateLabel(string name, Transform parent, string content, Font font, int size, FontStyle style, Color col, TextAnchor align)
        {
            GameObject go = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = col;
            txt.alignment = align;
            txt.text = content;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private static Text CreateIconInfoRow(string name, Transform parent, Sprite icon, string defaultText, Vector2 pos, Font font, int fontSize)
        {
            GameObject row = CreateRect(name, parent, new Vector2(0, 1), new Vector2(0, 1), pos, new Vector2(320, 30));
            SetPivot(row, 0, 1);

            GameObject ico = CreateRect("Icon", row.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(24, 24));
            Image img = ico.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;

            GameObject txtGo = CreateRect("Text", row.transform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(36, 0), Vector2.zero);
            Text txt = CreateLabel("Txt", txtGo.transform, defaultText, font, fontSize, FontStyle.Bold, new Color(0.92f, 0.90f, 0.85f), TextAnchor.MiddleLeft);
            AddOutline(txt.gameObject, new Color(0, 0, 0, 0.9f), new Vector2(1.2f, -1.2f));
            return txt;
        }

        private static InventorySlotUI CreateEquipSlot(string name, Transform parent, string label, Vector2 centerPos, Vector2 size, Font font)
        {
            GameObject root = CreateRect(name, parent, new Vector2(0, 1), new Vector2(0, 1), centerPos, size);
            Image frame = root.AddComponent<Image>();
            frame.color = new Color(0.10f, 0.10f, 0.12f, 0.90f);
            AddOutline(root, new Color(0.32f, 0.28f, 0.24f, 0.95f), new Vector2(2f, -2f));

            GameObject lblGo = CreateRect("Label", root.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 20), new Vector2(140, 26));
            Text titleTxt = CreateLabel("Txt", lblGo.transform, label, font, 12, FontStyle.Bold, new Color(0.92f, 0.88f, 0.82f), TextAnchor.MiddleCenter);
            AddOutline(titleTxt.gameObject, Color.black, new Vector2(1, -1));

            GameObject icoGo = CreateRect("Icon", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.x - 22f, size.y - 22f));
            Image iconImg = icoGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            GameObject cntGo = CreateRect("Count", root.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-6, 4), new Vector2(54, 22));
            SetPivot(cntGo, 1, 0);
            Text countTxt = CreateLabel("Txt", cntGo.transform, "", font, 12, FontStyle.Bold, Color.white, TextAnchor.LowerRight);
            countTxt.raycastTarget = false;

            InventorySlotUI slotUI = root.AddComponent<InventorySlotUI>();
            slotUI.InitializeRefs(frame, iconImg, titleTxt, countTxt);
            return slotUI;
        }

        private static void CreatePipeBar(Transform parent, Vector2 pos, Vector2 size, float angle)
        {
            GameObject pipe = CreateRect("Pipe", parent, new Vector2(0, 0), new Vector2(0, 0), pos, size);
            pipe.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0, 0, angle);
            pipe.AddComponent<Image>().color = new Color(0.24f, 0.21f, 0.18f, 0.95f);
            AddOutline(pipe, new Color(0.08f, 0.06f, 0.05f, 0.95f), new Vector2(1.5f, -1.5f));
        }

        private static (Image ring, Text valText) CreateGauge(
            string name, Transform parent, Vector2 pos, float diameter,
            Sprite bgSprite, Sprite ringSprite, Sprite iconSprite,
            Color ringColor, string labelText, bool labelAbove, string defaultVal, Font font)
        {
            GameObject root = CreateRect(name, parent, new Vector2(0, 0), new Vector2(0, 0), pos, new Vector2(diameter, diameter));

            Image bg = root.AddComponent<Image>();
            bg.sprite = bgSprite;

            GameObject ringGo = CreateRect("Ring", root.transform, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            Image ring = ringGo.AddComponent<Image>();
            ring.sprite = ringSprite;
            ring.color = ringColor;
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillClockwise = true;
            ring.fillAmount = 1f;

            float iconSize = diameter * 0.42f;
            GameObject icoGo = CreateRect("Icon", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, diameter * 0.12f), new Vector2(iconSize, iconSize));
            Image ico = icoGo.AddComponent<Image>();
            ico.sprite = iconSprite;
            ico.preserveAspect = true;

            GameObject valGo = CreateRect("Value", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -diameter * 0.18f), new Vector2(diameter * 0.7f, 34));
            Text valTxt = CreateLabel("Txt", valGo.transform, defaultVal, font, diameter > 120 ? 32 : 16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            AddOutline(valTxt.gameObject, Color.black, new Vector2(1.4f, -1.4f));

            float lblY = labelAbove ? (diameter * 0.5f + 22f) : (-diameter * 0.5f - 22f);
            GameObject lblGo = CreateRect("Label", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, lblY), new Vector2(130, 40));
            Text lblTxt = CreateLabel("Txt", lblGo.transform, labelText, font, 12, FontStyle.Bold, new Color(0.94f, 0.90f, 0.84f), TextAnchor.MiddleCenter);
            AddOutline(lblTxt.gameObject, Color.black, new Vector2(1.2f, -1.2f));

            return (ring, valTxt);
        }

        private static void CreateSectionHeader(string name, Transform parent, string text, Vector2 pos, Font font)
        {
            GameObject go = CreateRect(name, parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pos.x, pos.y - 36f), new Vector2(0, pos.y));
            SetPivot(go, 0.5f, 1);
            Text t = CreateLabel("Txt", go.transform, text, font, 22, FontStyle.Bold, new Color(0.92f, 0.88f, 0.80f), TextAnchor.MiddleLeft);
            AddOutline(t.gameObject, Color.black, new Vector2(1.4f, -1.4f));
        }

        private static InventorySlotUI[] CreateGrid4x2(string name, Transform parent, Vector2 topLeftPos, Font font)
        {
            InventorySlotUI[] result = new InventorySlotUI[8];
            GameObject gridGo = CreateRect(name, parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(topLeftPos.x, topLeftPos.y - 310f), new Vector2(0, topLeftPos.y));
            SetPivot(gridGo, 0.5f, 1);

            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(142, 148);
            grid.spacing = new Vector2(10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;

            for (int i = 0; i < 8; i++)
            {
                GameObject cell = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(Image), typeof(InventorySlotUI));
                cell.transform.SetParent(gridGo.transform, false);
                Image frame = cell.GetComponent<Image>();
                frame.color = new Color(0.11f, 0.12f, 0.14f, 0.88f);
                AddOutline(cell, new Color(0.30f, 0.26f, 0.22f, 0.92f), new Vector2(2f, -2f));

                GameObject titleGo = CreateRect("Title", cell.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), new Vector2(-4, -4));
                Text titleTxt = CreateLabel("Txt", titleGo.transform, "", font, 12, FontStyle.Bold, new Color(0.90f, 0.86f, 0.78f), TextAnchor.UpperCenter);
                titleTxt.raycastTarget = false;

                GameObject icoGo = CreateRect("Icon", cell.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -4), new Vector2(88, 88));
                Image iconImg = icoGo.AddComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                GameObject cntGo = CreateRect("Count", cell.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-6, 4), new Vector2(70, 24));
                SetPivot(cntGo, 1, 0);
                Text countTxt = CreateLabel("Txt", cntGo.transform, "", font, 13, FontStyle.Bold, new Color(0.95f, 0.85f, 0.65f), TextAnchor.LowerRight);
                countTxt.raycastTarget = false;

                InventorySlotUI slotUI = cell.GetComponent<InventorySlotUI>();
                slotUI.InitializeRefs(frame, iconImg, titleTxt, countTxt);
                result[i] = slotUI;
            }

            return result;
        }
    }
}
