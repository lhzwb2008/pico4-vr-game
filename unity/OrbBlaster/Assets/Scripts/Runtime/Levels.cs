// Level and palette data for "Abyssal Glow" (深海萤光). All text is bilingual (zh + en).
using UnityEngine;

namespace OrbBlaster
{
    public enum OrbKind { Murk = 0, Gold = 1, Jelly = 2, Shield = 3, Splitter = 4 }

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
        public string ZhName, EnName, ZhStory, EnStory, ZhWin, EnWin, ZhHint, EnHint;
        public bool Boss;
        public float Duration;                 // seconds (ignored for boss)
        public int Goal;                       // score needed to clear (1 star); 1.5x = 2 stars, 2x = 3 stars
        public float SpeedBase, SpeedGain;     // radial speed in m/s, grows with progress
        public float ActiveStart, ActiveEnd;   // max simultaneous orbs
        public float IntervalStart, IntervalEnd;
        public float GoldAt = -1, JellyAt = -1, ShieldAt = -1, SplitAt = -1; // seconds when a kind unlocks, -1 = never
        public float PGold, PJelly, PShield, PSplit;                          // spawn probability once unlocked
        public float Arc;                                                     // sideways curve (radians) for flight paths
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
                    ZhStory = "暗潮悄悄漫过浅海，珊瑚失去了颜色。\n作为最后的萤光守护者，用你的光唤醒它们吧。",
                    EnStory = "The Murk has crept over the shallows and the coral has lost its colour.\nAs the last Lightkeeper, wake it with your light.",
                    ZhHint = "击碎气呼呼的暗影泡泡；别打粉色小水母，让它们游回灯塔。",
                    EnHint = "Pop the grumpy Murk bubbles. Spare the pink jellies, they heal the Beacon.",
                    ZhWin = "晨光回到了浅海，珊瑚又笑了。", EnWin = "Dawn has returned, and the coral smiles again.",
                    Duration = 60f, Goal = 500, SpeedBase = 0.42f, SpeedGain = 0.5f,
                    ActiveStart = 3, ActiveEnd = 6, IntervalStart = 1.4f, IntervalEnd = 0.85f,
                    GoldAt = 15f, PGold = 0.12f, JellyAt = 25f, PJelly = 0.10f,
                    Arc = 0f, Pal = p1,
                },
                new LevelDef
                {
                    ZhName = "暮光珊瑚礁", EnName = "Twilight Reef",
                    ZhStory = "暮光带的珊瑚礁一片寂静。更大的暗影泡泡裹着护盾，还会一分为二。\n别慌，跟着音乐的节拍，一个一个来。",
                    EnStory = "The reef in the twilight zone has gone quiet. Bigger bubbles wear shields and split in two.\nStay calm, follow the beat of the music, one at a time.",
                    ZhHint = "带护盾的泡泡要打两下；紫色泡泡会分裂。踩着节拍开火有加分！",
                    EnHint = "Shielded bubbles take two hits. Purple ones split. Fire on the beat for a bonus!",
                    ZhWin = "珊瑚礁重新亮起，像一片星空。", EnWin = "The reef glows again, like a field of stars.",
                    Duration = 75f, Goal = 1200, SpeedBase = 0.5f, SpeedGain = 0.55f,
                    ActiveStart = 4, ActiveEnd = 9, IntervalStart = 1.1f, IntervalEnd = 0.55f,
                    GoldAt = 10f, PGold = 0.10f, JellyAt = 20f, PJelly = 0.09f,
                    ShieldAt = 8f, PShield = 0.20f, SplitAt = 18f, PSplit = 0.16f,
                    Arc = 0.35f, Pal = p2,
                },
                new LevelDef
                {
                    ZhName = "深渊鮟鱇", EnName = "The Abyssal Angler",
                    ZhStory = "深渊里亮起一盏冰冷的钓灯。深渊鮟鱇吞下了海里最后的光。\n等它的钓灯发亮时，用你的光击中它。",
                    EnStory = "Deep below, a cold lure flickers. The Abyssal Angler has swallowed the last light of the sea.\nWhen its lure glows, strike it with your light.",
                    ZhHint = "钓灯发亮时才能打；其余时间击碎它吐出的暗影泡泡。",
                    EnHint = "Only hit the lure while it glows. Otherwise, pop the bubbles it spits out.",
                    ZhWin = "鮟鱇化作一头温柔的光鲸，游向海面。整片深海，重新亮了。",
                    EnWin = "The Angler becomes a gentle whale of light and swims to the surface. The whole ocean glows again.",
                    Boss = true, Duration = 0f, Goal = 0,
                    Pal = p3,
                },
            };
        }
    }
}
