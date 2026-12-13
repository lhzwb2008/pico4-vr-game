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
            bg = UiKit.Panel(Root, "Bg", Vector2.zero, new Vector2(pxWidth, 400f), new Color(0.04f, 0.3f, 0.42f, 0.88f),
                                 new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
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

    /// <summary>Score, combo, timer and energy shown above the play area, plus the boss health bar.</summary>
    public sealed class PlayHud
    {
        readonly Camera cam;
        readonly Canvas main, boss;
        readonly Text scoreVal, comboVal, levelName, timeText, bossName, bossHp;
        readonly Image timeFill, bossFill;
        readonly Image[] pearls = new Image[5];
        readonly RectTransform timeTrack;
        static readonly Vector3 MainPos = new Vector3(0f, 3.2f, 4.6f);
        static readonly Vector3 BossPos = new Vector3(0f, 4.35f, 4.6f);
        float lastScore = -1, lastCombo = -1;

        public PlayHud(Camera cam)
        {
            this.cam = cam;
            main = UiKit.MakeCanvas("PlayHud", new Vector2(1200f, 300f), 3.4f, new Vector2(0.5f, 0.5f));
            var r = main.transform;
            UiKit.Panel(r, "Bg", Vector2.zero, new Vector2(1200f, 300f), new Color(0.04f, 0.3f, 0.42f, 0.8f));
            UiKit.MakeText(r, "ScoreLbl", 40, new Vector2(-400f, 100f), new Vector2(360f, 50f), TextAnchor.MiddleCenter, UiKit.Hex("#8fb9d6")).text = "分数 Score";
            scoreVal = UiKit.MakeText(r, "Score", 96, new Vector2(-400f, 10f), new Vector2(360f, 120f), TextAnchor.MiddleCenter, Color.white);
            UiKit.MakeText(r, "ComboLbl", 40, new Vector2(400f, 100f), new Vector2(360f, 50f), TextAnchor.MiddleCenter, UiKit.Hex("#8fb9d6")).text = "连击 Combo";
            comboVal = UiKit.MakeText(r, "Combo", 96, new Vector2(400f, 10f), new Vector2(360f, 120f), TextAnchor.MiddleCenter, Color.white);
            levelName = UiKit.MakeText(r, "Level", 40, new Vector2(0f, 100f), new Vector2(440f, 50f), TextAnchor.MiddleCenter, UiKit.Hex("#bfe9ff"));
            var track = UiKit.Panel(r, "TimeTrack", new Vector2(0f, 40f), new Vector2(380f, 20f), new Color(1f, 1f, 1f, 0.15f));
            timeTrack = track.rectTransform;
            timeFill = UiKit.Panel(track.transform, "Fill", Vector2.zero, new Vector2(380f, 20f), UiKit.Hex("#5fe3d0"),
                                       new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            timeText = UiKit.MakeText(r, "Time", 40, new Vector2(0f, 4f), new Vector2(300f, 44f), TextAnchor.MiddleCenter, UiKit.Hex("#bfe9ff"));
            UiKit.MakeText(r, "EnergyLbl", 38, new Vector2(-170f, -84f), new Vector2(300f, 44f), TextAnchor.MiddleRight, UiKit.Hex("#8fb9d6")).text = "能量 Energy";
            for (int i = 0; i < 5; i++)
                pearls[i] = UiKit.Panel(r, "Pearl" + i, new Vector2(-10f + i * 48f, -84f), new Vector2(38f, 38f), Color.white);

            boss = UiKit.MakeCanvas("BossHud", new Vector2(1200f, 150f), 3.4f, new Vector2(0.5f, 0.5f));
            var b = boss.transform;
            UiKit.Panel(b, "Bg", Vector2.zero, new Vector2(1200f, 150f), new Color(0.12f, 0.12f, 0.3f, 0.75f));
            bossName = UiKit.MakeText(b, "Name", 38, new Vector2(0f, 38f), new Vector2(1100f, 56f), TextAnchor.MiddleCenter, UiKit.Hex("#ffe9b0"));
            bossName.text = "深渊鮟鱇 The Abyssal Angler";
            var bt = UiKit.Panel(b, "Track", new Vector2(0f, -20f), new Vector2(1000f, 26f), new Color(1f, 1f, 1f, 0.15f));
            bossFill = UiKit.Panel(bt.transform, "Fill", Vector2.zero, new Vector2(1000f, 26f), UiKit.Hex("#ff9f6b"),
                                       new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            bossHp = UiKit.MakeText(b, "Hp", 32, new Vector2(0f, -56f), new Vector2(400f, 36f), TextAnchor.MiddleCenter, UiKit.Hex("#bfe9ff"));
            main.gameObject.SetActive(false);
            boss.gameObject.SetActive(false);
        }

        public void Show(LevelDef def)
        {
            main.transform.position = MainPos;
            boss.transform.position = BossPos;
            main.gameObject.SetActive(true);
            boss.gameObject.SetActive(def.Boss);
            levelName.text = def.ZhName + " " + def.EnName;
            timeTrack.gameObject.SetActive(!def.Boss);
            timeText.gameObject.SetActive(!def.Boss);
            lastScore = lastCombo = -1;
            Face();
        }

        public void Hide() { main.gameObject.SetActive(false); boss.gameObject.SetActive(false); }

        public void SetScore(int score, int mult)
        {
            if (score != lastScore) { scoreVal.text = score.ToString(); lastScore = score; }
            if (mult != lastCombo)
            {
                comboVal.text = "×" + mult;
                comboVal.color = mult > 1 ? UiKit.Hex("#ffd36b") : Color.white;
                lastCombo = mult;
            }
        }

        public void SetTime(float frac, float secondsLeft)
        {
            timeFill.rectTransform.sizeDelta = new Vector2(380f * Mathf.Clamp01(frac), 20f);
            timeText.text = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft)) + "s";
        }

        public void SetEnergy(int e)
        {
            for (int i = 0; i < 5; i++) pearls[i].color = i < e ? UiKit.Hex("#7ff3ff") : new Color(1f, 1f, 1f, 0.18f);
        }

        public void SetBoss(float hp01)
        {
            bossFill.rectTransform.sizeDelta = new Vector2(1000f * Mathf.Clamp01(hp01), 26f);
            bossHp.text = Mathf.CeilToInt(hp01 * 100f) + "%";
        }

        public void Face()
        {
            FaceOne(main.transform);
            FaceOne(boss.transform);
        }

        void FaceOne(Transform t)
        {
            var look = t.position - cam.transform.position;
            look.y *= 0.35f;
            t.rotation = Quaternion.LookRotation(look);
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
