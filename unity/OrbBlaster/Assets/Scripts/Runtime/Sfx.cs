// Procedurally synthesised sound effects and a gentle ambient music loop (no audio asset files needed).
// If an AudioClip named "Music/bgm_<n>" exists under Resources, the game plays that instead of the synth loop.
using UnityEngine;

namespace OrbBlaster
{
    public sealed class Sfx
    {
        enum Wave { Sine, Square, Triangle, Saw }

        readonly struct Note
        {
            public readonly float Freq, Dur, Vol, To, Delay, Attack;
            public readonly Wave Type;
            public Note(float freq, float dur, Wave type, float vol, float to = 0f, float delay = 0f, float attack = 0.004f)
            { Freq = freq; Dur = dur; Type = type; Vol = vol; To = to; Delay = delay; Attack = attack; }
        }

        const int Rate = 44100;

        public readonly AudioClip Shot, Gold, Oops, Hurt, Heal, Perfect, Select, LureOn, BossHit, Clink, Defeat, Start, Win, Lose, Pop, Hum, Wake;
        readonly AudioClip[] hit = new AudioClip[5];

        public Sfx()
        {
            Shot = Make("shot", new Note(420f, 0.22f, Wave.Sine, 0.24f, 760f, 0f, 0.025f), new Note(1290f, 0.26f, Wave.Sine, 0.07f, 1900f, 0.035f, 0.03f), new Note(640f, 0.3f, Wave.Triangle, 0.05f, 960f, 0.02f, 0.04f));
            Gold = Make("gold", new Note(880f, 0.14f, Wave.Triangle, 0.18f), new Note(1320f, 0.16f, Wave.Triangle, 0.18f, 0f, 0.07f), new Note(1760f, 0.22f, Wave.Sine, 0.14f, 0f, 0.14f));
            Oops = Make("oops", new Note(240f, 0.3f, Wave.Sine, 0.25f, 120f));
            Hurt = Make("hurt", new Note(220f, 0.5f, Wave.Sine, 0.28f, 110f), new Note(165f, 0.5f, Wave.Sine, 0.2f, 80f, 0.05f));
            Heal = Make("heal", new Note(523f, 0.2f, Wave.Triangle, 0.16f), new Note(659f, 0.2f, Wave.Triangle, 0.16f, 0f, 0.07f),
                        new Note(784f, 0.2f, Wave.Triangle, 0.16f, 0f, 0.14f), new Note(1046f, 0.35f, Wave.Sine, 0.14f, 0f, 0.21f));
            Perfect = Make("perfect", new Note(1568f, 0.14f, Wave.Sine, 0.16f), new Note(2093f, 0.22f, Wave.Sine, 0.13f, 0f, 0.05f));
            Select = Make("select", new Note(660f, 0.12f, Wave.Triangle, 0.2f, 990f));
            LureOn = Make("lureon", new Note(440f, 1.0f, Wave.Sine, 0.14f, 1760f));
            BossHit = Make("bosshit", new Note(130f, 0.4f, Wave.Saw, 0.2f, 60f), new Note(880f, 0.22f, Wave.Triangle, 0.2f, 1760f));
            Clink = Make("clink", new Note(1400f, 0.12f, Wave.Triangle, 0.14f, 2400f));
            Defeat = Make("defeat",
                new Note(262f, 1.4f, Wave.Triangle, 0.16f), new Note(330f, 1.4f, Wave.Triangle, 0.16f, 0f, 0.15f),
                new Note(392f, 1.4f, Wave.Triangle, 0.16f, 0f, 0.3f), new Note(523f, 1.6f, Wave.Triangle, 0.16f, 0f, 0.45f),
                new Note(659f, 2.0f, Wave.Sine, 0.16f, 0f, 0.6f));
            Start = Make("start", new Note(523f, 0.18f, Wave.Triangle, 0.18f), new Note(659f, 0.18f, Wave.Triangle, 0.18f, 0f, 0.1f),
                         new Note(784f, 0.3f, Wave.Triangle, 0.18f, 0f, 0.2f));
            Win = Make("win", new Note(523f, 0.3f, Wave.Triangle, 0.18f), new Note(659f, 0.3f, Wave.Triangle, 0.18f, 0f, 0.14f),
                       new Note(784f, 0.3f, Wave.Triangle, 0.18f, 0f, 0.28f), new Note(1046f, 0.8f, Wave.Sine, 0.18f, 0f, 0.42f));
            Lose = Make("lose", new Note(392f, 0.4f, Wave.Triangle, 0.16f), new Note(330f, 0.4f, Wave.Triangle, 0.16f, 0f, 0.2f),
                        new Note(262f, 0.8f, Wave.Sine, 0.16f, 0f, 0.4f));
            Pop = Make("pop", new Note(780f, 0.09f, Wave.Sine, 0.1f, 1180f, 0f, 0.012f));
            Wake = Make("wake", new Note(523f, 0.35f, Wave.Sine, 0.14f, 0f, 0f, 0.02f), new Note(784f, 0.45f, Wave.Sine, 0.12f, 0f, 0.1f, 0.02f), new Note(1046f, 0.7f, Wave.Sine, 0.1f, 0f, 0.2f, 0.02f));
            Hum = MakeHum();
            // Pentatonic pitches so rapid hits sound like a wind chime.
            float[] pent = { 523.25f, 587.33f, 659.25f, 783.99f };
            for (int m = 1; m <= 4; m++)
                hit[m] = Make("hit" + m, new Note(pent[m - 1], 0.22f, Wave.Triangle, 0.2f, pent[m - 1] * 1.5f), new Note(pent[m - 1] * 2f, 0.28f, Wave.Sine, 0.08f, 0f, 0.03f));
        }

        /// <summary>A soft glockenspiel-like bell at the given pitch.</summary>
        public static AudioClip Bell(string name, float f)
        {
            return Make(name, new Note(f, 1.6f, Wave.Sine, 0.22f, 0f, 0f, 0.006f), new Note(f * 2.01f, 1.1f, Wave.Sine, 0.07f, 0f, 0f, 0.006f), new Note(f * 3.0f, 0.5f, Wave.Sine, 0.025f, 0f, 0f, 0.006f));
        }

        // A two-second loop of a warm open fifth; all partials are whole numbers of Hz so it loops without a click.
        static AudioClip MakeHum()
        {
            int n = 2 * Rate;
            var d = new float[n];
            float[] fr = { 220f, 330f, 440f, 660f }, am = { 0.5f, 0.35f, 0.2f, 0.08f };
            for (int k = 0; k < fr.Length; k++)
                for (int i = 0; i < n; i++) d[i] += Mathf.Sin(2f * Mathf.PI * fr[k] * i / Rate) * am[k] * 0.5f;
            var c = AudioClip.Create("hum", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        public AudioClip Hit(int mult) => hit[Mathf.Clamp(mult, 1, 4)];

        static AudioClip Make(string name, params Note[] notes)
        {
            float total = 0f;
            foreach (var n in notes) total = Mathf.Max(total, n.Delay + n.Dur + 0.02f);
            int len = Mathf.CeilToInt(total * Rate);
            var data = new float[len];
            foreach (var n in notes)
            {
                int start = Mathf.RoundToInt(n.Delay * Rate);
                int count = Mathf.RoundToInt(n.Dur * Rate);
                double phase = 0.0;
                for (int i = 0; i < count && start + i < len; i++)
                {
                    float tt = i / (float)Rate;
                    float k = tt / n.Dur;
                    float f = n.To > 0f ? n.Freq * Mathf.Pow(n.To / n.Freq, k) : n.Freq;
                    phase += 2.0 * System.Math.PI * f / Rate;
                    float gain = n.Vol * Mathf.Pow(0.0001f / n.Vol, k);
                    float attack = Mathf.Min(1f, tt / n.Attack); // avoid clicks
                    data[start + i] += Osc(n.Type, phase) * gain * attack;
                }
            }
            for (int i = 0; i < len; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create(name, len, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Osc(Wave w, double phase)
        {
            double s = System.Math.Sin(phase);
            switch (w)
            {
                case Wave.Square: return s >= 0 ? 1f : -1f;
                case Wave.Triangle: return (float)(2.0 / System.Math.PI * System.Math.Asin(s));
                case Wave.Saw:
                    double x = phase / (2.0 * System.Math.PI);
                    return (float)(2.0 * (x - System.Math.Floor(x + 0.5)));
                default: return (float)s;
            }
        }
    }

    /// <summary>Seamless 8-bar ambient loop: slow pad swells, bell-like pentatonic arpeggio, soft echo. 72 BPM.</summary>
    public static class Music
    {
        public const float Bpm = 72f;
        const int Rate = 22050;

        public static AudioClip Make(string name, Palette p, int bars = 8)
        {
            float beat = 60f / Bpm;
            float loop = beat * 4f * bars;
            int n = Mathf.RoundToInt(loop * Rate);
            var dry = new float[n];

            // Pad: every partial gets an integer number of cycles in the loop so it wraps without a click.
            for (int ci = 0; ci < p.Chord.Length; ci++)
            {
                float f = Mathf.Round(p.Chord[ci] * loop) / loop;
                float phaseOff = ci * 1.7f;
                for (int d = -1; d <= 1; d += 2)
                {
                    float fd = Mathf.Round((f + d * 0.35f) * loop) / loop;
                    for (int i = 0; i < n; i++)
                    {
                        float tt = i / (float)Rate;
                        float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * tt / (beat * 8f) + phaseOff);
                        dry[i] += (Mathf.Sin(2f * Mathf.PI * fd * tt) + 0.25f * Mathf.Sin(4f * Mathf.PI * fd * tt)) * 0.035f * swell;
                    }
                }
            }

            // Arpeggio bells on beats and some off-beats.
            uint seed = 12345u + (uint)(p.Chord[0] * 10f);
            int eighths = bars * 8;
            int degree = 0;
            for (int e = 0; e < eighths; e++)
            {
                seed = seed * 1664525u + 1013904223u;
                bool onBeat = (e % 2) == 0;
                if (!onBeat && ((seed >> 16) & 3) != 0) continue; // 25% of off-beats
                seed = seed * 1664525u + 1013904223u;
                degree = Mathf.Clamp(degree + (int)((seed >> 16) % 3u) - 1, 0, p.Scale.Length - 1);
                float f = p.Scale[degree];
                int start = Mathf.RoundToInt(e * beat * 0.5f * Rate);
                int len = Mathf.RoundToInt(2.2f * Rate);
                float amp = onBeat ? 0.075f : 0.05f;
                for (int i = 0; i < len; i++)
                {
                    float tt = i / (float)Rate;
                    float env = Mathf.Min(1f, tt / 0.006f) * Mathf.Exp(-tt * 2.4f);
                    float s = Mathf.Sin(2f * Mathf.PI * f * tt) + 0.3f * Mathf.Sin(2f * Mathf.PI * f * 2.01f * tt) * Mathf.Exp(-tt * 3f);
                    dry[(start + i) % n] += s * env * amp;
                }
            }

            // Slow sub pulse for the boss track.
            if (p.Sub)
            {
                for (int b = 0; b < bars * 4; b++)
                {
                    int start = Mathf.RoundToInt(b * beat * Rate);
                    int len = Mathf.RoundToInt(0.5f * Rate);
                    for (int i = 0; i < len; i++)
                    {
                        float tt = i / (float)Rate;
                        dry[(start + i) % n] += Mathf.Sin(2f * Mathf.PI * 55f * tt) * Mathf.Exp(-tt * 7f) * 0.18f * ((b % 4 == 0) ? 1f : 0.55f);
                    }
                }
            }

            // Echo (circular so the loop stays seamless).
            var wet = new float[n];
            int dly = Mathf.RoundToInt(beat * 0.75f * Rate);
            for (int i = 0; i < n; i++)
                wet[i] = dry[i] + 0.34f * dry[(i - dly + n) % n] + 0.2f * dry[(i - 2 * dly + 2 * n) % n] + 0.1f * dry[(i - 3 * dly + 3 * n) % n];

            float peak = 0.0001f;
            for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(wet[i]));
            float g = 0.8f / peak;
            for (int i = 0; i < n; i++) wet[i] *= g;

            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(wet, 0);
            return clip;
        }
    }
}
