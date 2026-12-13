// Level and palette data for "Abyssal Glow" (深海萤光). All text is bilingual (zh + en).
using UnityEngine;

namespace OrbBlaster
{
    /// <summary>Colour script for one depth of the sea, in a soft hand-painted cartoon style.</summary>
    public sealed class Palette
    {
        public Color SkyTop, SkyMid, SkyDeep, Sun;     // sky dome
        public Color Fog; public float FogNear, FogFar, FogMax;
        public Color Light, AmbSky, AmbGround;         // toon lighting
        public Color Sand, Rock, CoralA, CoralB, CoralC, Kelp, Glow;
        public Color Accent, Accent2, Plankton;        // UI and particles
        public float Caustic, Rays;
        public int MusicIndex; public float Bpm, BeatOffset; // Suno track and its measured tempo
        public float[] Chord, Scale; public bool Sub;    // fallback synth loop
    }

    public sealed class LevelDef
    {
        public string ZhName, EnName, ZhStory, EnStory, ZhWin, EnWin;
        public string ZhTipXR, EnTipXR, ZhTipPtr, EnTipPtr;   // how-to line (headset / browser)
        public bool Boss;
        public int Goal;               // number of friends to wake (a mote counts a quarter); ignored for the boss
        public int MaxDim;             // sleeping creatures drifting around at once
        public float SpawnGap;         // seconds between new sleepers
        public int[] Mix;              // spawn weights: Sprite, Fish, Jelly, Seahorse, Turtle
        public Palette Pal;
    }

    public static class Levels
    {
        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        public static readonly LevelDef[] All = Build();

        /// <summary>Colours for the title screen and the ending (bright, sunlit shallows).</summary>
        public static Palette Title => All[0].Pal;
        public static readonly Palette Ending = new Palette
        {
            SkyTop = C("#fff4d6"), SkyMid = C("#7fd6e0"), SkyDeep = C("#2a7f9e"), Sun = C("#fff1c4"),
            Fog = C("#6fc4d4"), FogNear = 7f, FogFar = 34f, FogMax = 0.85f,
            Light = C("#fff3e0"), AmbSky = C("#e8fbff"), AmbGround = C("#b5d7e6"),
            Sand = C("#ecd6a2"), Rock = C("#7fa8bb"), CoralA = C("#ff7f97"), CoralB = C("#ffb35c"), CoralC = C("#5fd8b8"),
            Kelp = C("#6fcf97"), Glow = C("#fff1b8"), Accent = C("#ffe3a8"), Accent2 = C("#a8f0ff"), Plankton = C("#ffffff"),
            Caustic = 0.6f, Rays = 0.45f, MusicIndex = 3, Bpm = 68f, BeatOffset = 0f,
            Chord = new[] { 130.81f, 196.00f, 293.66f, 329.63f }, Scale = new[] { 523.25f, 587.33f, 659.25f, 783.99f, 880.00f },
        };

        static LevelDef[] Build()
        {
            var p1 = new Palette
            {
                SkyTop = C("#d9fbff"), SkyMid = C("#4cc0cf"), SkyDeep = C("#145f78"), Sun = C("#fffbe6"),
                Fog = C("#3fa9bd"), FogNear = 6f, FogFar = 30f, FogMax = 0.9f,
                Light = C("#fff8ea"), AmbSky = C("#e4fbff"), AmbGround = C("#a5cfdc"),
                Sand = C("#e8cf98"), Rock = C("#6f9bb0"), CoralA = C("#ff6f8e"), CoralB = C("#ffa24a"), CoralC = C("#4fd1b0"),
                Kelp = C("#5cbf8a"), Glow = C("#fff2b0"), Accent = C("#7ff3e0"), Accent2 = C("#a8e4ff"), Plankton = C("#f4ffff"),
                Caustic = 0.6f, Rays = 0.4f, MusicIndex = 0, Bpm = 70.75f, BeatOffset = 0.36f,
                Chord = new[] { 130.81f, 196.00f, 293.66f, 329.63f }, Scale = new[] { 523.25f, 587.33f, 659.25f, 783.99f, 880.00f },
            };
            var p2 = new Palette
            {
                SkyTop = C("#ffd9b8"), SkyMid = C("#8a7fd0"), SkyDeep = C("#2f2a6b"), Sun = C("#ffe0b8"),
                Fog = C("#5b55a8"), FogNear = 5f, FogFar = 27f, FogMax = 0.92f,
                Light = C("#ffe6d6"), AmbSky = C("#efe2ff"), AmbGround = C("#9d93c8"),
                Sand = C("#d9c6d9"), Rock = C("#6d6aa6"), CoralA = C("#ff7fbf"), CoralB = C("#ffa36b"), CoralC = C("#b58bff"),
                Kelp = C("#7f9fd6"), Glow = C("#ffd6f0"), Accent = C("#ff9fd6"), Accent2 = C("#b8a8ff"), Plankton = C("#ffe8f6"),
                Caustic = 0.45f, Rays = 0.35f, MusicIndex = 1, Bpm = 77.75f, BeatOffset = 0.697f,
                Chord = new[] { 110.00f, 164.81f, 246.94f, 261.63f }, Scale = new[] { 440.00f, 523.25f, 587.33f, 659.25f, 783.99f },
            };
            var p3 = new Palette
            {
                SkyTop = C("#3f6fa8"), SkyMid = C("#16245a"), SkyDeep = C("#060a22"), Sun = C("#9fd8ff"),
                Fog = C("#0b1238"), FogNear = 4f, FogFar = 24f, FogMax = 0.95f,
                Light = C("#b8d0ff"), AmbSky = C("#8fa6e6"), AmbGround = C("#3a3f7a"),
                Sand = C("#4a4f86"), Rock = C("#2f3570"), CoralA = C("#5fffe0"), CoralB = C("#b07bff"), CoralC = C("#ff8fd0"),
                Kelp = C("#3f7fa8"), Glow = C("#7ffff0"), Accent = C("#5fffe0"), Accent2 = C("#c3a6ff"), Plankton = C("#9ffff0"),
                Caustic = 0.18f, Rays = 0.15f, MusicIndex = 2, Bpm = 60.12f, BeatOffset = 0.731f,
                Chord = new[] { 73.42f, 110.00f, 164.81f, 174.61f }, Scale = new[] { 587.33f, 698.46f, 783.99f, 880.00f, 1046.50f }, Sub = true,
            };

            return new[]
            {
                new LevelDef
                {
                    ZhName = "浅海晨光", EnName = "Shallow Dawn",
                    ZhStory = "海水很安静，小伙伴们都睡着了，珊瑚也失去了颜色。\n它们只是需要一点能量。用你的光，一团一团送给它们吧。",
                    EnStory = "The water is quiet. Your little friends are asleep and the coral has lost its colour.\nThey only need a little energy. Send them your light, one pulse at a time.",
                    ZhTipXR = "扣动扳机，送一团光给沉睡的小伙伴。要连着送好几次，它才会醒来。",
                    EnTipXR = "Pull the trigger to send a pulse of light to a sleeping friend. It takes several pulses in a row to wake it.",
                    ZhTipPtr = "点击鼠标左键，送一团光给沉睡的小伙伴。要连着送好几次，它才会醒来。",
                    EnTipPtr = "Click to send a pulse of light to a sleeping friend. It takes several pulses in a row to wake it.",
                    ZhWin = "晨光回到了浅海，大家都醒啦。", EnWin = "Dawn is back in the shallows. Everyone is awake.",
                    Goal = 14, MaxDim = 6, SpawnGap = 2.8f, Mix = new[] { 40, 40, 20, 0, 0 }, Pal = p1,
                },
                new LevelDef
                {
                    ZhName = "暮光珊瑚礁", EnName = "Twilight Reef",
                    ZhStory = "暮光里的珊瑚礁睡得更沉。海马和海龟慢悠悠地飘着，等着被你轻轻叫醒。\n跟着音乐，慢慢来。",
                    EnStory = "The reef sleeps more deeply in the twilight. Seahorses and turtles drift by, waiting to be woken.\nFollow the music. Take it slow.",
                    ZhTipXR = "海马和海龟更大，需要更多的光。不急，一团一团地送。",
                    EnTipXR = "Seahorses and turtles are bigger and need more light. No hurry, one pulse at a time.",
                    ZhTipPtr = "海马和海龟更大，需要更多的光。不急，一团一团地送。",
                    EnTipPtr = "Seahorses and turtles are bigger and need more light. No hurry, one pulse at a time.",
                    ZhWin = "珊瑚礁亮起来了，像一片安静的星空。", EnWin = "The reef glows like a quiet field of stars.",
                    Goal = 18, MaxDim = 8, SpawnGap = 2.5f, Mix = new[] { 20, 25, 15, 20, 20 }, Pal = p2,
                },
                new LevelDef
                {
                    ZhName = "孤独的鮟鱇", EnName = "The Lonely Angler",
                    ZhStory = "深渊里住着一只孤独的鮟鱇，它的小灯很久没有亮过了。\n用你的光，陪陪它，让它暖起来。",
                    EnStory = "A lonely angler lives in the deep. Its little lantern has not glowed for a very long time.\nKeep it company with your light, and help it warm up.",
                    ZhTipXR = "往它的小灯送一团团光。多送一些，它会一点点暖起来，不用急。",
                    EnTipXR = "Send pulses of light to its little lantern. A few at a time, and it will slowly warm up.",
                    ZhTipPtr = "点击鼠标左键，往它的小灯送一团团光。不用急。",
                    EnTipPtr = "Click to send pulses of light to its little lantern. No hurry.",
                    ZhWin = "鮟鱇的灯亮了。它变成了一头温柔的光鲸，带着整片海，游向海面。\n谢谢你，萤光守护者。",
                    EnWin = "The angler's lantern glows. It becomes a gentle whale of light and carries the whole sea up to the surface.\nThank you, Lightkeeper.",
                    Boss = true, Goal = 0, MaxDim = 5, SpawnGap = 3.5f, Mix = new[] { 40, 30, 30, 0, 0 }, Pal = p3,
                },
            };
        }
    }
}
