using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace TrainSimulator.UI
{
    /// <summary>
    /// Procedural industrial riveted-steel, tarnished-brass, and weathered-paper sprite
    /// and TMP font helper shared by MainMenuController and PauseMenuController.
    /// </summary>
    public static class RailboundMenuTheme
    {
        public static readonly Color GoldText = new Color(0.93f, 0.80f, 0.54f, 1f);
        public static readonly Color WarmIvory = new Color(0.91f, 0.87f, 0.78f, 1f);
        public static readonly Color MutedSubtext = new Color(0.70f, 0.67f, 0.60f, 1f);
        public static readonly Color CrimsonTitle = new Color(0.76f, 0.14f, 0.12f, 1f);
        public static readonly Color DarkSteelBg = new Color(0.08f, 0.09f, 0.10f, 0.94f);
        public static readonly Color BrassTrim = new Color(0.54f, 0.41f, 0.23f, 1f);

        private static TMP_FontAsset cachedFont;
        private static Sprite sprSteelPanel;
        private static Sprite sprBrassHeader;
        private static Sprite sprButtonNormal;
        private static Sprite sprButtonHover;
        private static Sprite sprCampaignCard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cachedFont = null;
            sprSteelPanel = null;
            sprBrassHeader = null;
            sprButtonNormal = null;
            sprButtonHover = null;
            sprCampaignCard = null;
        }

        public static TMP_FontAsset GetFont()
        {
            if (cachedFont != null) return cachedFont;

            Font osFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 36);
            if (osFont != null)
            {
                cachedFont = TMP_FontAsset.CreateFontAsset(
                    osFont, 36, 4, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (cachedFont != null)
                {
                    cachedFont.name = "Railbound_Vietnamese_TMP";
                    return cachedFont;
                }
            }

            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
            {
                cachedFont = TMP_Settings.defaultFontAsset;
                return cachedFont;
            }

            return null;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Object.DontDestroyOnLoad(es);
        }

        public static Canvas CreateMenuCanvas(string name, int sortingOrder)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortingOrder;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return c;
        }

        public static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform CreateStretch(string name, Transform parent, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static TMP_Text AddText(
            Transform parent, string name, string text, float size, FontStyles style,
            TextAlignmentOptions align, Color color, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rt = CreateStretch(name, parent, offsetMin, offsetMax);
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset f = GetFont();
            if (f != null) tmp.font = f;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.outlineWidth = 0.16f;
            tmp.outlineColor = new Color32(10, 8, 6, 225);
            return tmp;
        }

        public static UnityEngine.UI.Button CreateIndustrialButton(
            Transform parent, string name, string title, string subtitle,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size,
            UnityEngine.Events.UnityAction onClick)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            UnityEngine.UI.Image bg = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = GetButtonNormalSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = Color.white;

            UnityEngine.UI.Button btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            SpriteState ss = new SpriteState
            {
                highlightedSprite = GetButtonHoverSprite(),
                pressedSprite = GetButtonHoverSprite(),
                selectedSprite = GetButtonHoverSprite()
            };
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = ss;
            if (onClick != null) btn.onClick.AddListener(onClick);

            if (string.IsNullOrEmpty(subtitle))
            {
                AddText(rt, "Label", title, 28f, FontStyles.Bold, TextAlignmentOptions.Center, GoldText, new Vector2(14f, 6f), new Vector2(-14f, -6f));
            }
            else
            {
                AddText(rt, "Title", title, 30f, FontStyles.Bold, TextAlignmentOptions.Center, GoldText, new Vector2(14f, 28f), new Vector2(-14f, -8f));
                AddText(rt, "Subtitle", subtitle, 17f, FontStyles.Normal, TextAlignmentOptions.Center, WarmIvory, new Vector2(14f, 8f), new Vector2(-14f, -44f));
            }

            return btn;
        }

        // =====================================================================
        // PROCEDURAL RIVETED METAL & PAPER SPRITES
        // =====================================================================

        public static Sprite GetSteelPanelSprite()
        {
            if (sprSteelPanel != null) return sprSteelPanel;
            const int w = 256, h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];

            Color frameIron = new Color(0.17f, 0.19f, 0.21f, 0.98f);
            Color rustTint = new Color(0.38f, 0.21f, 0.12f, 0.98f);
            Color innerSlate = new Color(0.11f, 0.13f, 0.15f, 0.95f);
            Color brassBorder = new Color(0.46f, 0.35f, 0.19f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float n = Mathf.PerlinNoise(nx * 14f + 2f, ny * 14f + 7f);
                    float rust = Mathf.Clamp01((Mathf.PerlinNoise(nx * 9f + 11f, ny * 9f + 3f) - 0.56f) * 3.5f);

                    Color col;
                    if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3)
                    {
                        col = brassBorder;
                    }
                    else if (x < 28 || x >= w - 28 || y < 12 || y >= h - 12)
                    {
                        col = Color.Lerp(frameIron * (0.85f + n * 0.28f), rustTint, rust * 0.65f);
                        col.a = 0.98f;
                    }
                    else if (x < 32 || x >= w - 32)
                    {
                        col = new Color(0.04f, 0.05f, 0.06f, 1f);
                    }
                    else
                    {
                        float streak = Mathf.PerlinNoise(nx * 32f, ny * 5f) * 0.12f;
                        col = innerSlate * (0.88f + n * 0.18f + streak);
                        col = Color.Lerp(col, rustTint * 0.6f, rust * 0.22f);
                        col.a = 0.96f;
                    }

                    px[y * w + x] = col;
                }
            }

            // Rivets down side steel rails
            for (int ry = 20; ry <= h - 20; ry += 36)
            {
                DrawRivet(px, w, h, 15, ry);
                DrawRivet(px, w, h, w - 16, ry);
            }

            tex.SetPixels(px);
            tex.Apply();
            sprSteelPanel = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(36, 18, 36, 18));
            return sprSteelPanel;
        }

        public static Sprite GetBrassHeaderSprite()
        {
            if (sprBrassHeader != null) return sprBrassHeader;
            const int w = 256, h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];

            Color brassHi = new Color(0.45f, 0.35f, 0.19f, 1f);
            Color brassMid = new Color(0.26f, 0.20f, 0.12f, 0.98f);
            Color edge = new Color(0.72f, 0.56f, 0.30f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float n = Mathf.PerlinNoise(nx * 18f, ny * 8f);
                    if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3)
                        px[y * w + x] = edge;
                    else
                        px[y * w + x] = Color.Lerp(brassMid, brassHi, (1f - Mathf.Abs(ny - 0.5f) * 1.4f) * 0.65f + n * 0.25f);
                }
            }

            DrawRivet(px, w, h, 14, 14);
            DrawRivet(px, w, h, w - 15, 14);
            DrawRivet(px, w, h, 14, h - 15);
            DrawRivet(px, w, h, w - 15, h - 15);

            tex.SetPixels(px);
            tex.Apply();
            sprBrassHeader = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(22, 10, 22, 10));
            return sprBrassHeader;
        }

        public static Sprite GetButtonNormalSprite()
        {
            if (sprButtonNormal == null) sprButtonNormal = BuildButtonSprite(false);
            return sprButtonNormal;
        }

        public static Sprite GetButtonHoverSprite()
        {
            if (sprButtonHover == null) sprButtonHover = BuildButtonSprite(true);
            return sprButtonHover;
        }

        private static Sprite BuildButtonSprite(bool hover)
        {
            const int w = 256, h = 72;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];

            Color border = hover ? new Color(0.88f, 0.68f, 0.34f, 1f) : new Color(0.52f, 0.40f, 0.23f, 0.98f);
            Color frame = hover ? new Color(0.24f, 0.22f, 0.19f, 0.98f) : new Color(0.16f, 0.17f, 0.16f, 0.96f);
            Color interior = hover ? new Color(0.16f, 0.15f, 0.12f, 0.96f) : new Color(0.09f, 0.10f, 0.09f, 0.93f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float grime = Mathf.PerlinNoise(nx * 16f + 5f, ny * 10f + 1f);

                    Color col;
                    if (x < 2 || x >= w - 2 || y < 2 || y >= h - 2)
                        col = border;
                    else if (x < 10 || x >= w - 10 || y < 7 || y >= h - 7)
                        col = frame * (0.88f + grime * 0.22f);
                    else
                        col = interior * (0.88f + grime * 0.24f);

                    col.a = hover ? 0.98f : 0.95f;
                    px[y * w + x] = col;
                }
            }

            DrawRivet(px, w, h, 8, 8);
            DrawRivet(px, w, h, w - 9, 8);
            DrawRivet(px, w, h, 8, h - 9);
            DrawRivet(px, w, h, w - 9, h - 9);

            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16, 12, 16, 12));
        }

        public static Sprite GetCampaignCardSprite()
        {
            if (sprCampaignCard != null) return sprCampaignCard;
            const int w = 256, h = 192;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];

            Color paper = new Color(0.68f, 0.61f, 0.49f, 0.97f);
            Color paperEdge = new Color(0.36f, 0.29f, 0.21f, 0.98f);
            Color steelCorner = new Color(0.15f, 0.16f, 0.18f, 0.98f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float n = Mathf.PerlinNoise(nx * 14f, ny * 14f);
                    bool inMetalPlate = x < 34 || y < 22;
                    if (inMetalPlate)
                    {
                        px[y * w + x] = steelCorner * (0.85f + n * 0.25f);
                        px[y * w + x].a = 0.98f;
                    }
                    else
                    {
                        bool border = x < 37 || x >= w - 4 || y >= h - 4;
                        px[y * w + x] = border ? paperEdge : paper * (0.88f + n * 0.20f);
                        px[y * w + x].a = 0.97f;
                    }
                }
            }

            DrawRivet(px, w, h, 16, 48);
            DrawRivet(px, w, h, 16, 108);
            DrawRivet(px, w, h, 16, 164);

            tex.SetPixels(px);
            tex.Apply();
            sprCampaignCard = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return sprCampaignCard;
        }

        private static void DrawRivet(Color[] px, int w, int h, int cx, int cy)
        {
            for (int dy = -3; dy <= 3; dy++)
            {
                for (int dx = -3; dx <= 3; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d <= 3.1f)
                    {
                        Color rCol = d > 2.2f
                            ? new Color(0.06f, 0.05f, 0.04f, 1f)
                            : (dy > 0 ? new Color(0.55f, 0.45f, 0.34f, 1f) : new Color(0.28f, 0.22f, 0.16f, 1f));
                        px[y * w + x] = rCol;
                    }
                }
            }
        }
    }
}
