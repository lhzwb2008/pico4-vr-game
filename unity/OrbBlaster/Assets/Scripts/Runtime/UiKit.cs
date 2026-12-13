// World-space UI building blocks. Keep UI at least 1 m from the player (everything here sits 3+ m away).
// All visible strings are bilingual (Chinese + English); the font is a subset of Noto Sans SC (see unity/tools).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OrbBlaster
{
    public static class UiKit
    {
        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>("Fonts/UIFont");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // no CJK glyphs
                return font;
            }
        }

        // Soft "sticker" theme: cream panels, deep teal ink, pink and honey accents.
        public const string Ink = "#2c5d73", InkSoft = "#5f8ea3", Pink = "#e8789c", Honey = "#d98a2b", Teal = "#27a79e", Sky = "#4b9fd0";
        public static readonly Color Cream = new Color(1f, 0.975f, 0.93f, 0.97f);

        static Sprite round;
        /// <summary>9-sliced rounded "sticker" panel: soft fill with a brighter rim.</summary>
        public static Sprite Round
        {
            get
            {
                if (round != null) return round;
                const int n = 96, rad = 40;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, rad, n - rad), cy = Mathf.Clamp(y + 0.5f, rad, n - rad);
                        float d = rad - Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy)); // distance inside the edge
                        float a = Mathf.Clamp01(d);
                        float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 4f) / 2.2f);
                        byte v = (byte)(200 + 55 * rim);
                        px[y * n + x] = new Color32(v, v, v, (byte)(a * Mathf.Lerp(200f, 255f, rim)));
                    }
                t.SetPixels32(px); t.Apply(false);
                round = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(rad + 2, rad + 2, rad + 2, rad + 2));
                return round;
            }
        }

        public static Image Panel(Transform parent, string name, Vector2 pos, Vector2 size, Color color, Vector2? anchor = null, Vector2? pivot = null)
        {
            var img = MakeImage(parent, name, pos, size, color, anchor, pivot);
            img.sprite = Round;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 0.9f;
            return img;
        }

        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        public static Canvas MakeCanvas(string name, Vector2 pixels, float widthMeters, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            var cv = go.GetComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = pixels;
            rt.pivot = pivot;
            go.transform.localScale = Vector3.one * (widthMeters / pixels.x);
            return cv;
        }

        public static Image MakeImage(Transform parent, string name, Vector2 pos, Vector2 size, Color color, Vector2? anchor = null, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            var a = anchor ?? new Vector2(0.5f, 0.5f);
            rt.anchorMin = rt.anchorMax = a;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text MakeText(Transform parent, string name, int size, Vector2 pos, Vector2 box, TextAnchor align, Color color,
                                    Vector2? anchor = null, bool wrap = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            var a = anchor ?? new Vector2(0.5f, 0.5f);
            rt.anchorMin = rt.anchorMax = a;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = box;
            rt.anchoredPosition = pos;
            var t = go.GetComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = align;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.color = color;
            t.lineSpacing = 1.05f;
            return t;
        }
    }

    /// <summary>A vertically stacked text card. Its top-centre sits at the panel's world position.</summary>
    public sealed class UiPanel
    {
        public readonly Transform Root;
        readonly Image bg;
        readonly List<Text> texts = new List<Text>();
        readonly float width;
        readonly float pxWidth;
        readonly Camera cam;
        public readonly float Pad = 36f;

        public UiPanel(string name, Camera cam, float widthMeters, float pxWidth = 1300f)
        {
            this.cam = cam;
            this.width = widthMeters;
            this.pxWidth = pxWidth;
            var cv = UiKit.MakeCanvas(name, new Vector2(pxWidth, 400f), widthMeters, new Vector2(0.5f, 1f));
            Root = cv.transform;
            bg = UiKit.Panel(Root, "Bg", Vector2.zero, new Vector2(pxWidth, 400f), UiKit.Cream,
                                 new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            // three little bubbles in the corner
            var topLeft = new Vector2(0f, 1f);
            UiKit.Panel(Root, "Dot1", new Vector2(34f, -32f), new Vector2(26f, 26f), UiKit.Hex("#ffb3c8"), topLeft, new Vector2(0.5f, 0.5f));
            UiKit.Panel(Root, "Dot2", new Vector2(68f, -32f), new Vector2(20f, 20f), UiKit.Hex("#ffd98a"), topLeft, new Vector2(0.5f, 0.5f));
            UiKit.Panel(Root, "Dot3", new Vector2(97f, -32f), new Vector2(14f, 14f), UiKit.Hex("#9fe3d6"), topLeft, new Vector2(0.5f, 0.5f));
            Root.gameObject.SetActive(false);
        }

        public void Hide() { Root.gameObject.SetActive(false); }

        /// <summary>Lay out the given lines top to bottom and show the panel with its top-centre at 'top'.</summary>
        public void Show(Vector3 top, params (string text, int size, string hex)[] lines)
        {
            while (texts.Count < lines.Length)
            {
                var t = UiKit.MakeText(Root, "T" + texts.Count, 40, Vector2.zero, new Vector2(pxWidth - Pad * 2f, 100f), TextAnchor.UpperCenter,
                                       Color.white, new Vector2(0.5f, 1f), true);
                texts.Add(t);
            }
            float y = Pad;
            for (int i = 0; i < texts.Count; i++)
            {
                var t = texts[i];
                if (i >= lines.Length) { t.gameObject.SetActive(false); continue; }
                t.gameObject.SetActive(true);
                t.text = lines[i].text;
                t.fontSize = lines[i].size;
                t.color = UiKit.Hex(lines[i].hex);
                var rt = t.rectTransform;
                rt.pivot = new Vector2(0.5f, 1f);
                float h = Mathf.Max(lines[i].size * 1.3f, t.preferredHeight);
                rt.sizeDelta = new Vector2(pxWidth - Pad * 2f, h);
                rt.anchoredPosition = new Vector2(0f, -y);
                y += h + lines[i].size * 0.18f;
            }
            y += Pad;
            bg.rectTransform.sizeDelta = new Vector2(pxWidth, y);
            Root.GetComponent<RectTransform>().sizeDelta = new Vector2(pxWidth, y);
            Root.position = top;
            Face();
            Root.gameObject.SetActive(true);
        }

        public void Face()
        {
            var look = Root.position - cam.transform.position;
            look.y *= 0.35f; // tilt toward the player but stay mostly upright
            Root.rotation = Quaternion.LookRotation(look);
        }
    }

    /// <summary>A small calm pill above the play area: level name, a soft progress bar and the number of friends.</summary>
    public sealed class PlayHud
    {
        readonly Camera cam;
        readonly Canvas main;
        readonly Text levelName, friends, pct;
        readonly Image fill;
        static readonly Vector3 MainPos = new Vector3(0f, 3.3f, 4.6f);
        const float BarW = 520f;
        int lastFriends = -1, lastPct = -1;

        public PlayHud(Camera cam)
        {
            this.cam = cam;
            main = UiKit.MakeCanvas("PlayHud", new Vector2(1200f, 190f), 3.0f, new Vector2(0.5f, 0.5f));
            var r = main.transform;
            UiKit.Panel(r, "Bg", Vector2.zero, new Vector2(1200f, 190f), UiKit.Cream);
            levelName = UiKit.MakeText(r, "Level", 44, new Vector2(0f, 48f), new Vector2(1100f, 64f), TextAnchor.MiddleCenter, UiKit.Hex(UiKit.Ink));
            var track = UiKit.Panel(r, "Track", new Vector2(-10f, -34f), new Vector2(BarW, 30f), new Color(0.2f, 0.55f, 0.65f, 0.22f));
            fill = UiKit.Panel(track.transform, "Fill", Vector2.zero, new Vector2(BarW, 30f), UiKit.Hex("#ff9dbb"),
                               new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            pct = UiKit.MakeText(r, "Pct", 34, new Vector2(330f, -34f), new Vector2(120f, 48f), TextAnchor.MiddleLeft, UiKit.Hex(UiKit.InkSoft));
            friends = UiKit.MakeText(r, "Friends", 33, new Vector2(-440f, -34f), new Vector2(330f, 48f), TextAnchor.MiddleCenter, UiKit.Hex(UiKit.Pink));
            main.gameObject.SetActive(false);
        }

        public void Show(LevelDef def)
        {
            main.transform.position = MainPos;
            main.gameObject.SetActive(true);
            levelName.text = def.ZhName + "  " + def.EnName;
            lastFriends = lastPct = -1;
            SetProgress(0f, def.Boss ? "温暖 Warmth" : "");
            Face();
        }

        public void Hide() { main.gameObject.SetActive(false); }

        public void SetProgress(float p, string label = null)
        {
            p = Mathf.Clamp01(p);
            fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(30f, BarW * p), 30f);
            int v = Mathf.RoundToInt(p * 100f);
            if (v != lastPct) { pct.text = v + "%"; lastPct = v; }
        }

        public void SetFriends(int n, bool roam)
        {
            if (n == lastFriends && !roam) return;
            lastFriends = n;
            friends.text = (roam ? "自由漫游 Free roam" : "朋友 Friends " + n);
        }

        public void Face()
        {
            var look = main.transform.position - cam.transform.position;
            look.y *= 0.35f;
            main.transform.rotation = Quaternion.LookRotation(look);
        }
    }

    /// <summary>Pooled floating texts (+30, Perfect!, ...) that rise and fade.</summary>
    public sealed class FloatTexts
    {
        sealed class Item { public Text T; public float Life, Max; public Vector3 Pos; }
        readonly List<Item> items = new List<Item>();
        readonly Camera cam;
        int cursor;

        public FloatTexts(Camera cam, int count = 14)
        {
            this.cam = cam;
            var cv = UiKit.MakeCanvas("FloatTexts", new Vector2(100f, 100f), 0.2f, new Vector2(0.5f, 0.5f));
            for (int i = 0; i < count; i++)
            {
                var t = UiKit.MakeText(cv.transform, "F" + i, 64, Vector2.zero, new Vector2(700f, 130f), TextAnchor.MiddleCenter, Color.white);
                var ol = t.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0.1f, 0.3f, 0.4f, 0.55f); ol.effectDistance = new Vector2(3f, -3f);
                t.gameObject.SetActive(false);
                items.Add(new Item { T = t });
            }
        }

        public void Spawn(Vector3 pos, string text, Color color, float size = 1f)
        {
            var it = items[cursor];
            cursor = (cursor + 1) % items.Count;
            it.T.text = text;
            it.T.color = color;
            it.Pos = pos;
            it.Life = it.Max = 1.1f;
            it.T.transform.localScale = Vector3.one * (size * (0.7f + Vector3.Distance(cam.transform.position, pos) * 0.12f));
            it.T.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            foreach (var it in items)
            {
                if (it.Life <= 0f) continue;
                it.Life -= dt;
                if (it.Life <= 0f) { it.T.gameObject.SetActive(false); continue; }
                it.Pos += Vector3.up * (0.45f * dt);
                var tr = it.T.transform;
                tr.position = it.Pos;
                tr.rotation = Quaternion.LookRotation(it.Pos - cam.transform.position);
                var c = it.T.color; c.a = Mathf.Clamp01(it.Life / it.Max * 1.6f); it.T.color = c;
            }
        }
    }
}
