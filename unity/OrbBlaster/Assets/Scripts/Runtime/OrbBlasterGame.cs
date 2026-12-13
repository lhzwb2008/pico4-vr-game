// Abyssal Glow (深海萤光): a calm underwater light game. No shooting, no timer, no losing.
// Rest your light on sleeping sea creatures to wake them; they stay and swim around your Beacon. Little lights drift
// toward your glow. Every friend makes the sea and the music a little warmer. Units are metres, floor y = 0, eye 1.6, player faces +Z.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OrbBlaster
{
    public enum Stage { Title, Select, Intro, Playing, Done, Ending }
    public enum CKind { Sprite = 0, Fish = 1, Jelly = 2, Seahorse = 3, Turtle = 4 }
    enum CState { Dim, Companion, Leaving }

    sealed class Creature
    {
        public GameObject Go;
        public Transform Tr, Halo;
        public MeshFilter Mf;
        public MeshRenderer Rend, HaloRend;
        public Material Toon, Bubble, HaloRing, HaloSoft;
        public bool Active;
        public float Disp, LitT, FedAgo, Pop;
        public CKind Kind;
        public CState St;
        public float Wake, Size, Phase, Speed, Age, Blend, LeaveT, Retarget, LastWake = -1f;
        public Vector3 Vel, Target, Aim;
        public Color Bright;
        public float OrbR, OrbA, OrbH, OrbSp;
        public Vector3 LeaveDir;
        public bool IsJelly => Kind == CKind.Jelly;
    }

    sealed class MenuOrb
    {
        public GameObject Go;
        public Transform Tr, Halo, Label;
        public float Radius;
        public Action OnHit;
    }

    public sealed class OrbBlasterGame : MonoBehaviour
    {
        // ---------- tunables ----------
        const int MaxCreatures = 26;
        const int MaxCompanions = 14;
        const int Motes = 36;
        const float WakeTime = 1.7f;      // seconds of gentle light to wake a creature
        static readonly float[] Sizes = { 0.22f, 0.3f, 0.45f, 0.32f, 0.46f };    // lit radius basis
        static readonly float[] Scales = { 0.4f, 0.58f, 0.95f, 0.62f, 0.95f };   // mesh scale
        static readonly float[] Speeds = { 0.34f, 0.55f, 0.22f, 0.28f, 0.34f };
        static readonly int[] Need = { 5, 6, 7, 7, 9 };            // light pulses needed to wake each kind
        static readonly Color Dim = new Color(0.55f, 0.6f, 0.73f);
        static readonly string[] Cheers =
        {
            "谢谢你 Thank you", "好温暖 So warm", "咕噜咕噜 Blub blub", "嘿嘿 Hehe", "你好呀 Hello!", "亮晶晶 Sparkle", "好舒服 So cozy", "喜欢你 Love it",
        };

        // ---------- state ----------
        Stage stage = Stage.Title;
        float stageT;
        int levelIdx;
        LevelDef lvl;
        float units;                    // friends woken (+ a quarter for each little light)
        int totalFriends, feedStep;
        Creature lastFed;
        readonly float[] fireT = new float[2];
        bool completed, roam;
        float spawnTimer, idleT, hintT;
        int hintMask;
        float toastT;
        readonly bool[] done = new bool[3];
        bool unlockAll;

        readonly List<Creature> creatures = new List<Creature>();
        readonly List<Creature> companions = new List<Creature>();
        readonly List<MenuOrb> menu = new List<MenuOrb>();
        Mesh spriteMesh, fishMesh, jellyMesh, seahorseMesh, turtleMesh, quadMesh, orbMesh;
        Material[] menuMats, menuHalos;
        Material lockedMat;

        // little lights
        ParticleSystem motePS;
        ParticleSystem.Particle[] moteParts;
        readonly Vector3[] mPos = new Vector3[Motes], mVel = new Vector3[Motes];
        readonly float[] mPh = new float[Motes], mTug = new float[Motes];
        readonly int[] mHand = new int[Motes];
        bool motesOn;

        Camera cam;
        Transform rig;
        ParticleSystem sparkles;
        AudioSource sfxSrc, musicSrc, humSrc, bellSrc;
        Sfx sfx;
        AimSource aim;
        Environment env;
        PlayHud hud;
        UiPanel panel, toast;
        FloatTexts floats;
        Boss boss;
        Tracers tracers;
        readonly AudioClip[] musicClips = new AudioClip[3];
        float musicStart;
        float bloom = 0.3f, bloomTarget = 0.3f;
        Palette musicPal;

        // chimes: collecting plays notes of the current key, quantised to the music's beat grid
        AudioClip[] bells;
        int bellIdx = 2;
        readonly List<KeyValuePair<float, AudioClip>> chimeQueue = new List<KeyValuePair<float, AudioClip>>();
        readonly float[] hapticT = new float[3];

        public Camera Cam => cam;
        public Sfx Sound => sfx;
        float Progress => lvl == null ? 0f : lvl.Boss ? boss.Warmth : Mathf.Clamp01(units / lvl.Goal);

        // ---------- bootstrap ----------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<OrbBlasterGame>() != null) return;
            new GameObject("OrbBlasterGame").AddComponent<OrbBlasterGame>();
        }

        void Start()
        {
            Application.targetFrameRate = 90;
            unlockAll = Application.absoluteURL != null && Application.absoluteURL.Contains("unlock");
            for (int i = 0; i < 3; i++) done[i] = PlayerPrefs.GetInt("ob3_d" + i, 0) == 1;

            cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 100f;
            }
            // Parent the camera to a rig so XR tracking (which owns the camera pose) stays in rig space.
            rig = new GameObject("Rig").transform;
            cam.transform.SetParent(rig, false);
            cam.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            cam.transform.localRotation = Quaternion.identity;

            // PICO SDK manager (present only in Android builds with the PICO Integration SDK).
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var pxr = asm.GetType("Unity.XR.PXR.PXR_Manager", false);
                if (pxr != null) { new GameObject("PXR_Manager").AddComponent(pxr); break; }
            }
            sfxSrc = gameObject.AddComponent<AudioSource>(); sfxSrc.spatialBlend = 0f;
            bellSrc = gameObject.AddComponent<AudioSource>(); bellSrc.spatialBlend = 0f; bellSrc.volume = 0.8f;
            musicSrc = gameObject.AddComponent<AudioSource>(); musicSrc.spatialBlend = 0f; musicSrc.loop = true; musicSrc.volume = 0.6f;
            humSrc = gameObject.AddComponent<AudioSource>(); humSrc.spatialBlend = 0f; humSrc.loop = true; humSrc.volume = 0f;
            sfx = new Sfx();
            humSrc.clip = sfx.Hum; humSrc.Play();

            env = new Environment(cam);
            BuildAssets();
            BuildCreaturePool();
            BuildParticles();
            aim = new AimSource(this, cam, rig);
            hud = new PlayHud(cam);
            panel = new UiPanel("Panel", cam, 3.4f);
            toast = new UiPanel("Toast", cam, 3.0f, 1200f);
            floats = new FloatTexts(cam);
            boss = new Boss(this);
            tracers = new Tracers(cam);

            EnterTitle();
        }

        // ---------- assets and pools ----------
        void BuildAssets()
        {
            quadMesh = MeshFactory.Quad(1f);
            orbMesh = MeshFactory.Sphere(0.5f, 14, 20);
            spriteMesh = orbMesh;
            fishMesh = MeshFactory.Fish(new Color32(255, 255, 255, 255), new Color32(240, 248, 255, 255));
            jellyMesh = MeshFactory.JellyB(3, new Color32(255, 255, 255, 255), 6).ToMesh("JellyCreature");
            seahorseMesh = MeshFactory.Seahorse();
            turtleMesh = MeshFactory.Turtle();

            string[] cols = { "#ffd98a", "#ffa8c4", "#b9a8ff" };
            menuMats = new Material[3]; menuHalos = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                var c = UiKit.Hex(cols[i]);
                var m = Glow.Toon(c, true, 0.3f);
                m.SetFloat("_Face", 2f); m.SetFloat("_OutlineWidth", 0.012f);
                m.SetColor("_ShadeColor", new Color(0.7f, 0.7f, 0.9f)); m.SetColor("_RimColor", new Color(1f, 1f, 1f, 0.6f));
                m.SetColor("_OutlineColor", new Color(0.22f, 0.3f, 0.45f));
                menuMats[i] = m;
                menuHalos[i] = Glow.Halo(c, 0.5f);
            }
            lockedMat = Glow.Toon(Dim, true, 0f);
            lockedMat.SetFloat("_Face", 4f); lockedMat.SetFloat("_OutlineWidth", 0.012f);
            lockedMat.SetColor("_OutlineColor", new Color(0.22f, 0.3f, 0.45f));
        }

        void BuildCreaturePool()
        {
            for (int i = 0; i < MaxCreatures; i++)
            {
                var go = new GameObject("Creature" + i);
                var mf = go.AddComponent<MeshFilter>();
                var rend = go.AddComponent<MeshRenderer>();
                var toon = new Material(Resources.Load<Material>("OB_ToonOutline"));
                toon.SetFloat("_OutlineWidth", 0.012f);
                toon.SetColor("_ShadeColor", new Color(0.66f, 0.7f, 0.92f));
                toon.SetColor("_RimColor", new Color(1f, 1f, 1f, 0.55f));
                toon.SetColor("_OutlineColor", new Color(0.2f, 0.3f, 0.45f));
                toon.SetFloat("_Mottle", 0.06f);
                var bub = new Material(Resources.Load<Material>("OB_Bubble"));
                var halo = new GameObject("Halo");
                halo.transform.SetParent(go.transform, false);
                halo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                var hr = halo.AddComponent<MeshRenderer>();
                var ring = Glow.Halo(Color.white, 0.9f, Glow.BubbleTex);
                var soft = Glow.Halo(Color.white, 0.6f);
                hr.sharedMaterial = soft;
                go.SetActive(false);
                creatures.Add(new Creature { Go = go, Tr = go.transform, Mf = mf, Rend = rend, Halo = halo.transform, HaloRend = hr, Toon = toon, Bubble = bub, HaloRing = ring, HaloSoft = soft });
            }
        }

        void BuildParticles()
        {
            var go = new GameObject("Sparkles");
            sparkles = go.AddComponent<ParticleSystem>();
            var main = sparkles.main;
            main.playOnAwake = false; main.loop = false; main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.03f; // light things drift up
            main.startSize = 0.08f;
            var em = sparkles.emission; em.enabled = false;
            var sh = sparkles.shape; sh.enabled = false;
            var sol = sparkles.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var rot = sparkles.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow.Halo(Color.white, 0.9f, Glow.StarTex);
            sparkles.Play();

            var mgo = new GameObject("LittleLights");
            motePS = mgo.AddComponent<ParticleSystem>();
            var mm = motePS.main;
            mm.playOnAwake = false; mm.loop = false; mm.maxParticles = Motes + 4;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            var mem = motePS.emission; mem.enabled = false;
            var msh = motePS.shape; msh.enabled = false;
            mgo.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow.Halo(Color.white, 1f);
            motePS.Play();
            moteParts = new ParticleSystem.Particle[Motes];
        }

        // ---------- effects ----------
        public void Burst(Vector3 point, Color color, int count)
        {
            var ep = new ParticleSystem.EmitParams { position = point, startColor = Color.Lerp(color, Color.white, 0.4f), startSize = 0.11f };
            for (int k = 0; k < count; k++)
            {
                ep.velocity = UnityEngine.Random.onUnitSphere * (0.5f + UnityEngine.Random.value * 1.2f) + Vector3.up * 0.3f;
                ep.startLifetime = 1.0f + UnityEngine.Random.value * 1.0f;
                sparkles.Emit(ep, 1);
            }
        }

        public void Float(Vector3 pos, string text, Color color, float size = 1f) { floats.Spawn(pos, text, color, size); }
        public void Play(AudioClip c) { if (c != null) sfxSrc.PlayOneShot(c, 1f); }
        public void PlaySfx(AudioClip c) { Play(c); }
        public void SetBossBar(float v) { hud.SetProgress(v); }

        static void SplitBi(string both, out string zh, out string en)
        {
            for (int i = 1; i < both.Length; i++)
                if (both[i - 1] == ' ' && ((both[i] >= 'A' && both[i] <= 'Z') || (both[i] >= 'a' && both[i] <= 'z')) && both[i - 1 > 0 ? i - 2 : 0] > 0x7F)
                { zh = both.Substring(0, i - 1).Trim(); en = both.Substring(i).Trim(); return; }
            zh = both; en = "";
        }

        public void Toast(string both, float secs = 5f)
        {
            if (stage != Stage.Playing && stage != Stage.Intro) return;
            SplitBi(both, out var zh, out var en);
            Toast(zh, en, secs);
        }

        void Toast(string zh, string en, float secs)
        {
            if (stage != Stage.Playing) return;
            toast.Show(new Vector3(0f, 4.3f, 4.6f), (zh, 46, UiKit.Ink), (en, 30, UiKit.InkSoft));
            toastT = secs;
        }

        // ---------- music, chimes and sound ----------
        void PlayMusic(Palette p)
        {
            int idx = p.MusicIndex;
            var clip = Resources.Load<AudioClip>("Music/bgm_" + idx); // Suno tracks
            if (clip == null)
            {
                int k = Mathf.Min(idx, 2);
                if (musicClips[k] == null) musicClips[k] = Music.Make("bgm" + idx, p);
                clip = musicClips[k];
            }
            musicPal = p;
            BuildBells(p);
            if (musicSrc.clip == clip && musicSrc.isPlaying) return;
            musicSrc.clip = clip;
            musicSrc.Play();
            musicStart = Time.time;
        }

        float bellKey = -1f;
        void BuildBells(Palette p)
        {
            if (Mathf.Approximately(bellKey, p.Scale[0]) && bells != null) return;
            bellKey = p.Scale[0];
            bells = new AudioClip[p.Scale.Length * 2];
            for (int i = 0; i < p.Scale.Length; i++)
            {
                bells[i] = Sfx.Bell("bell" + i, p.Scale[i] * 0.5f);
                bells[i + p.Scale.Length] = Sfx.Bell("bellh" + i, p.Scale[i]);
            }
        }

        float BeatPhase()
        {
            float bpm = musicPal != null ? musicPal.Bpm : Music.Bpm;
            float off = musicPal != null ? musicPal.BeatOffset : 0f;
            float t = musicSrc.isPlaying ? musicSrc.time : Time.time - musicStart;
            return Mathf.Repeat((t - off) * bpm / 60f, 1f);
        }

        /// <summary>Soft pop now, and a bell of the current key on the next eighth-note of the music.</summary>
        void Chime(float vol = 1f)
        {
            Play(sfx.Pop);
            if (bells == null) return;
            bellIdx = Mathf.Clamp(bellIdx + UnityEngine.Random.Range(-2, 3), 0, bells.Length - 1);
            float bpm = musicPal != null ? musicPal.Bpm : Music.Bpm;
            float eighth = 60f / bpm * 0.5f;
            float frac = Mathf.Repeat(BeatPhase() * 2f, 1f);
            float delay = (1f - frac) * eighth;
            chimeQueue.Add(new KeyValuePair<float, AudioClip>(Time.time + delay, bells[bellIdx]));
        }

        // ---------- creatures ----------
        int ActiveDim()
        {
            int n = 0;
            foreach (var c in creatures) if (c.Active && c.St == CState.Dim) n++;
            return n;
        }

        CKind PickKind()
        {
            int total = 0;
            foreach (var w in lvl.Mix) total += w;
            int r = UnityEngine.Random.Range(0, Mathf.Max(1, total));
            for (int i = 0; i < lvl.Mix.Length; i++) { r -= lvl.Mix[i]; if (r < 0) return (CKind)i; }
            return CKind.Sprite;
        }

        Vector3 RandomSpot(CKind k)
        {
            float spread = Mathf.Deg2Rad * (aim.IsXR ? 105f : Mathf.Min(55f, aim.PointerSpreadDeg));
            float az = (UnityEngine.Random.value * 2f - 1f) * spread;
            float r = 3.8f + UnityEngine.Random.value * 5.5f;
            float y;
            switch (k)
            {
                case CKind.Jelly: y = 1.6f + UnityEngine.Random.value * 2.4f; break;
                case CKind.Seahorse: y = 0.8f + UnityEngine.Random.value * 1.6f; break;
                case CKind.Turtle: y = 1.2f + UnityEngine.Random.value * 2.0f; break;
                default: y = 0.9f + UnityEngine.Random.value * 2.0f; break;
            }
            return new Vector3(Mathf.Sin(az) * r, y, Mathf.Cos(az) * r);
        }

        Creature SpawnCreature(bool inPlace)
        {
            Creature c = null;
            foreach (var x in creatures) if (!x.Active) { c = x; break; }
            if (c == null) return null;
            var k = PickKind();
            c.Kind = k; c.St = CState.Dim; c.Wake = 0f; c.Disp = 0f; c.LastWake = -1f; c.Age = 0f; c.Blend = 0f; c.LitT = 0f; c.FedAgo = 0f; c.Pop = 0f;
            c.Size = Sizes[(int)k]; c.Speed = Speeds[(int)k]; c.Phase = UnityEngine.Random.value * 6.28f;
            var pal = lvl.Pal;
            Color[] picks = { pal.CoralA, pal.CoralB, pal.CoralC, pal.Accent2 };
            switch (k)
            {
                case CKind.Sprite: c.Bright = Color.Lerp(pal.Glow, Color.white, 0.25f); break;
                case CKind.Jelly: c.Bright = Color.Lerp(pal.Accent2, pal.CoralA, UnityEngine.Random.value * 0.6f); break;
                case CKind.Turtle: c.Bright = Color.Lerp(pal.Kelp, pal.CoralC, 0.5f); break;
                case CKind.Seahorse: c.Bright = Color.Lerp(pal.CoralB, Color.white, 0.2f); break;
                default: c.Bright = picks[UnityEngine.Random.Range(0, picks.Length)]; break;
            }
            c.Mf.sharedMesh = k == CKind.Fish ? fishMesh : k == CKind.Jelly ? jellyMesh : k == CKind.Seahorse ? seahorseMesh : k == CKind.Turtle ? turtleMesh : spriteMesh;
            c.Rend.sharedMaterial = k == CKind.Jelly ? c.Bubble : c.Toon;
            c.Toon.SetFloat("_Face", k == CKind.Sprite ? 4f : k == CKind.Fish ? 3f : 0f);
            c.Toon.SetFloat("_SwayMode", k == CKind.Fish ? 2f : 0f);
            c.Toon.SetFloat("_SwayAmp", 0.09f); c.Toon.SetFloat("_SwayFreq", 8f);
            var pos = RandomSpot(k);
            if (!inPlace) { var dir = pos.normalized; pos = dir * (pos.magnitude + 5f); } // drift in from farther away
            c.Tr.position = pos;
            c.Target = RandomSpot(k); c.Retarget = 3f + UnityEngine.Random.value * 4f;
            c.Vel = (c.Target - pos).normalized * c.Speed * 0.5f;
            c.Tr.rotation = Quaternion.LookRotation(c.Vel.sqrMagnitude > 0.001f ? c.Vel : Vector3.forward);
            c.Tr.localScale = Vector3.one * 0.001f;
            c.Halo.gameObject.SetActive(false);
            c.Active = true;
            c.Go.SetActive(true);
            ApplyLook(c);
            return c;
        }

        void ApplyLook(Creature c)
        {
            float w = Mathf.SmoothStep(0f, 1f, c.Disp);
            var col = Color.Lerp(Dim, c.Bright, w);
            if (c.IsJelly) c.Bubble.SetColor("_Color", col);
            else
            {
                c.Toon.SetColor("_Color", col);
                c.Toon.SetFloat("_Emission", w * 0.4f);
                if (c.Kind == CKind.Sprite) c.Toon.SetFloat("_Face", c.Disp > 0.55f ? 2f : 4f);
            }
        }

        public void ClearCreatures()
        {
            foreach (var c in creatures) { c.Active = false; c.Go.SetActive(false); }
            companions.Clear();
        }

        void Awaken(Creature c, int hand)
        {
            c.St = CState.Companion; c.Wake = 1f; c.Disp = 1f; c.Blend = 0f;
            units += 1f; totalFriends++;
            var idx = companions.Count;
            c.OrbR = 2.6f + (idx % 5) * 0.45f;
            c.OrbA = UnityEngine.Random.value * 6.28f;
            c.OrbH = (c.IsJelly ? 2.3f : 0.9f) + (idx % 4) * 0.42f + (c.Kind == CKind.Turtle ? 0.4f : 0f);
            c.OrbSp = (idx % 2 == 0 ? 1f : -1f) * (0.16f + (idx % 3) * 0.05f);
            companions.Add(c);
            if (companions.Count > MaxCompanions)
            {
                var old = companions[0]; companions.RemoveAt(0);
                old.St = CState.Leaving; old.LeaveT = 0f;
                var d = old.Tr.position; d.y = 0.2f; old.LeaveDir = d.sqrMagnitude > 0.1f ? d.normalized : Vector3.forward;
            }
            ApplyLook(c);
            ChimeStep(bells == null ? 0 : bells.Length - 1); Chime();
            Play(sfx.Wake);
            tracers.Bloom(c.Tr.position, Color.Lerp(c.Bright, Color.white, 0.3f));
            Burst(c.Tr.position, c.Bright, 36);
            Float(c.Tr.position + Vector3.up * 0.5f, Cheers[UnityEngine.Random.Range(0, Cheers.Length)], Color.Lerp(c.Bright, Color.white, 0.4f), 1.1f);
            aim.Haptic(hand, 0.55f, 0.14f);
            if (lvl.Boss) boss.AddWarmth(0.035f);
            if ((hintMask & 1) == 0) { hintMask |= 1; HintSoon("它醒了！它会一直陪着你。", "It's awake! It will stay with you."); }
        }

        void UpdateCreatures(float dt, float t, float pulse)
        {
            var camRot = cam.transform.rotation;
            var eye = cam.transform.position;
            foreach (var c in creatures)
            {
                if (!c.Active) continue;
                c.Age += dt;
                float grow = Mathf.Min(1f, c.Age / 1.0f);
                var pos = c.Tr.position;
                Quaternion want = c.Tr.rotation;

                if (c.St == CState.Dim)
                {
                    c.Retarget -= dt;
                    if (c.Retarget <= 0f || (c.Target - pos).sqrMagnitude < 0.4f) { c.Target = RandomSpot(c.Kind); c.Retarget = 4f + UnityEngine.Random.value * 4f; }
                    var desired = (c.Target - pos).normalized * c.Speed;
                    c.LitT = Mathf.Max(0f, c.LitT - dt); c.FedAgo += dt;
                    if (c.LitT > 0f) desired = (c.Aim - pos).normalized * c.Speed * 1.3f; // curious: drift toward your light
                    float toPlayer = new Vector2(pos.x, pos.z).magnitude;
                    if (toPlayer < 2.8f) desired += new Vector3(pos.x, 0f, pos.z).normalized * 0.4f; // keep a little distance
                    c.Vel = Vector3.Lerp(c.Vel, desired, dt * 0.9f);
                    pos += c.Vel * dt;
                    pos.y += Mathf.Sin(t * 0.9f + c.Phase) * 0.12f * dt;
                    pos.y = Mathf.Clamp(pos.y, 0.5f, 4.6f);
                    if (c.FedAgo > 14f) c.Wake = Mathf.Max(0f, c.Wake - dt * 0.03f); // forgets very slowly: no rush at all
                }
                else if (c.St == CState.Companion)
                {
                    c.Blend = Mathf.Min(1f, c.Blend + dt / 1.8f);
                    c.OrbA += c.OrbSp * dt;
                    var orbit = new Vector3(Mathf.Sin(c.OrbA) * c.OrbR, c.OrbH + Mathf.Sin(t * 0.8f + c.Phase) * 0.12f, Mathf.Cos(c.OrbA) * c.OrbR);
                    var np = Vector3.Lerp(pos, orbit, Mathf.SmoothStep(0f, 1f, c.Blend) * Mathf.Min(1f, dt * 3f + 0.02f));
                    c.Vel = (np - pos) / Mathf.Max(0.0001f, dt);
                    pos = np;
                }
                else
                {
                    c.LeaveT += dt;
                    pos += c.LeaveDir * (0.9f * dt) + Vector3.up * (0.25f * dt);
                    c.Vel = c.LeaveDir * 0.9f;
                    grow *= Mathf.Clamp01(1f - c.LeaveT / 4f);
                    if (c.LeaveT >= 4f) { c.Active = false; c.Go.SetActive(false); continue; }
                }
                c.Tr.position = pos;

                // orientation
                if (c.Kind == CKind.Sprite) want = Quaternion.LookRotation(eye - pos);
                else if (c.IsJelly) want = Quaternion.Euler(Mathf.Sin(t * 0.7f + c.Phase) * 6f, t * 6f + c.Phase * 20f, 0f);
                else
                {
                    var f = c.Vel; if (c.Kind == CKind.Seahorse) f.y = 0f;
                    if (f.sqrMagnitude > 0.0004f) want = Quaternion.LookRotation(f.normalized, Vector3.up);
                }
                c.Tr.rotation = Quaternion.Slerp(c.Tr.rotation, want, Mathf.Min(1f, dt * 3.5f));
                c.Disp = Mathf.MoveTowards(c.Disp, c.Wake, dt * 1.4f);
                c.Pop = Mathf.Max(0f, c.Pop - dt * 3.5f);
                c.Tr.localScale = Vector3.one * (Scales[(int)c.Kind] * grow * (1f + pulse * 0.05f + c.Pop * 0.2f));

                if (Mathf.Abs(c.Disp - c.LastWake) > 0.01f) { c.LastWake = c.Disp; ApplyLook(c); }

                // halo: a closing ring while waking, a soft glow once awake
                bool showHalo = c.St == CState.Companion || c.Disp > 0.03f;
                c.Halo.gameObject.SetActive(showHalo);
                if (showHalo)
                {
                    c.Halo.rotation = camRot;
                    if (c.St == CState.Dim)
                    {
                        c.HaloRend.sharedMaterial = c.HaloRing;
                        float s = Scales[(int)c.Kind] * (1.2f + (1f - c.Disp) * 0.9f);
                        c.Halo.localScale = Vector3.one * (s / Mathf.Max(0.001f, Scales[(int)c.Kind])) ;
                        c.HaloRing.SetColor("_TintColor", Color.Lerp(Color.white, c.Bright, 0.5f) * (0.3f + c.Disp * 0.9f + c.Pop * 0.5f));
                    }
                    else
                    {
                        c.HaloRend.sharedMaterial = c.HaloSoft;
                        c.Halo.localScale = Vector3.one * (c.IsJelly ? 2.2f : 2.6f);
                        c.HaloSoft.SetColor("_TintColor", c.Bright * 0.28f);
                    }
                }
            }
        }

        // ---------- little lights ----------
        void ResetMotes()
        {
            for (int i = 0; i < Motes; i++) { mPos[i] = RandomSpot(CKind.Sprite); mVel[i] = Vector3.zero; mPh[i] = UnityEngine.Random.value * 6.28f; mTug[i] = 0f; }
            motesOn = true;
        }

        void CollectMote(int i, int hand)
        {
            units += 0.25f;
            Chime();
            Burst(mPos[i], lvl.Pal.Glow, 8);
            aim.Haptic(hand, 0.3f, 0.05f);
            mPos[i] = RandomSpot(CKind.Sprite) + Vector3.up * 0.5f; mTug[i] = 0f;
            if ((hintMask & 2) == 0) { hintMask |= 2; HintSoon("光点喜欢你的光。", "The little lights love your glow."); }
            if (lvl.Boss) boss.AddWarmth(0.01f);
        }

        void UpdateMotes(float dt, float t)
        {
            var pal = lvl.Pal;
            for (int i = 0; i < Motes; i++)
            {
                var p = mPos[i];
                if (mTug[i] > 0f && aim.Valid(mHand[i]) && aim.Held(mHand[i]))
                {
                    mTug[i] -= dt;
                    var tip = aim.Tip(mHand[i]);
                    var d = tip - p; float dist = d.magnitude;
                    float spd = 0.9f + 3.2f / (dist + 0.6f);
                    var side = Vector3.Cross(d.normalized, Vector3.up) * Mathf.Sin(t * 5f + mPh[i]) * 0.5f;
                    p += (d.normalized * spd + side) * dt;
                    if (dist < 0.2f) { mPos[i] = p; CollectMote(i, mHand[i]); p = mPos[i]; }
                }
                else
                {
                    mTug[i] = Mathf.Max(0f, mTug[i] - dt);
                    p += new Vector3(Mathf.Sin(t * 0.3f + mPh[i]) * 0.05f, 0.06f + Mathf.Sin(t * 0.5f + mPh[i]) * 0.04f, Mathf.Cos(t * 0.27f + mPh[i]) * 0.05f) * dt * 3f;
                    if (p.y > 5f || p.magnitude > 13f || p.magnitude < 1.5f) p = RandomSpot(CKind.Sprite) + Vector3.down * 0.4f;
                }
                mPos[i] = p;
                float pulse = 0.65f + 0.35f * Mathf.Sin(t * 2.2f + mPh[i]);
                var col = Color.Lerp(pal.Glow, Color.white, 0.35f);
                float a = mTug[i] > 0f ? 1f : pulse;
                moteParts[i].position = p;
                moteParts[i].startColor = new Color(col.r, col.g, col.b, a);
                moteParts[i].startSize = mTug[i] > 0f ? 0.16f : 0.09f + 0.04f * pulse;
                moteParts[i].remainingLifetime = 1000f; moteParts[i].startLifetime = 1000f;
                moteParts[i].velocity = Vector3.zero;
            }
            motePS.SetParticles(moteParts, Motes);
        }

        // ---------- the light ----------
        /// <summary>While the trigger is held, little lights near the beam drift to the lantern in your hand.</summary>
        bool Illuminate(Ray ray, Vector3 tip, int hand, float dt)
        {
            bool any = false;
            for (int i = 0; i < Motes; i++)
            {
                if (mTug[i] > 0f) continue;
                var d = mPos[i] - ray.origin;
                float along = Vector3.Dot(d, ray.direction);
                if (along < 0.5f || along > 10f) continue;
                if (hand < 2 && (d - ray.direction * along).magnitude < 0.45f + along * 0.08f) { mTug[i] = 1.6f; mHand[i] = hand; any = true; }
            }
            return any;
        }

        // ---------- sending light ----------
        /// <summary>Send one soft pulse of light along the ray. A few pulses in a row wake a sleeping friend.</summary>
        void FirePulse(Ray ray, Vector3 tip, int hand)
        {
            if (stage != Stage.Playing) return;
            Play(sfx.Shot);
            aim.Haptic(hand, 0.3f, 0.06f);
            idleT = 0f;

            Creature best = null; float bt = float.MaxValue;
            foreach (var c in creatures)
            {
                if (!c.Active || c.St != CState.Dim) continue;
                var d = c.Tr.position - ray.origin;
                float along = Vector3.Dot(d, ray.direction);
                if (along < 0.4f || along > 14f || along > bt) continue;
                if ((d - ray.direction * along).magnitude < c.Size * 1.1f + 0.14f + along * 0.05f) { bt = along; best = c; }
            }
            float tl = 0f;
            int moteHit = -1;
            for (int i = 0; i < Motes; i++)
            {
                var dm = mPos[i] - ray.origin;
                float am = Vector3.Dot(dm, ray.direction);
                if (am < 0.5f || am > 10f || am > bt) continue;
                if ((dm - ray.direction * am).magnitude < 0.28f + am * 0.05f) { bt = am; moteHit = i; best = null; }
            }
            bool lure = boss.Active && boss.RayLure(ray, 2f, out tl) && tl < bt;
            float len = best != null && !lure ? bt : lure ? tl : 9f;
            var end = ray.origin + ray.direction * len;
            var pal = lvl.Pal;
            tracers.Shoot(tip, end, Color.Lerp(pal.Accent, pal.Glow, 0.4f));

            if (lure)
            {
                boss.AddWarmth(0.042f); boss.Pulse();
                feedStep = lastFed == null ? feedStep + 1 : 1; lastFed = null;
                ChimeStep(Mathf.Min(feedStep, 4));
                aim.Haptic(hand, 0.4f, 0.09f);
                Burst(end, new Color(1f, 0.9f, 0.55f), 14);
                if ((hintMask & 32) == 0) { hintMask |= 32; HintSoon("对，一团一团送给它。小灯在慢慢亮起来。", "Yes, pulse by pulse. Its lantern is slowly glowing."); }
            }
            else if (moteHit >= 0) { mPos[moteHit] = end; CollectMote(moteHit, hand); }
            else if (best != null) Feed(best, end, hand);
            else feedStep = 0;
        }

        void Feed(Creature c, Vector3 at, int hand)
        {
            c.Wake = Mathf.Min(1f, c.Wake + 1f / Need[(int)c.Kind]);
            c.Pop = 1f; c.LitT = 1.6f; c.FedAgo = 0f; c.Aim = at;
            feedStep = lastFed == c ? feedStep + 1 : 1; lastFed = c;
            ChimeStep(Mathf.Min(feedStep, 5));
            Burst(at, c.Bright, 10);
            aim.Haptic(hand, 0.38f, 0.08f);
            if ((hintMask & 64) == 0) { hintMask |= 64; HintSoon("对，一团一团地送，它在慢慢亮起来。", "Yes, one pulse at a time. It is slowly lighting up."); }
            if (c.Wake >= 0.999f) Awaken(c, hand);
        }

        /// <summary>Each pulse on the same friend climbs one note of the key, so waking a friend plays a little rising phrase.</summary>
        void ChimeStep(int step)
        {
            Play(sfx.Pop);
            if (bells == null) return;
            bellIdx = Mathf.Clamp(1 + step, 0, bells.Length - 1);
            float bpm = musicPal != null ? musicPal.Bpm : Music.Bpm;
            float eighth = 60f / bpm * 0.5f;
            float frac = Mathf.Repeat(BeatPhase() * 2f, 1f);
            chimeQueue.Add(new KeyValuePair<float, AudioClip>(Time.time + (1f - frac) * eighth, bells[bellIdx]));
        }

        // ---------- stage flow ----------
        string Tap => aim != null && aim.IsXR ? "扣一下扳机" : "点一下鼠标左键";
        string TapEn => aim != null && aim.IsXR ? "press the trigger" : "click the left mouse button";
        string Hold => aim != null && aim.IsXR ? "按住扳机" : "按住鼠标左键";

        void SetStage(Stage s) { stage = s; stageT = 0f; }

        void ClearMenu()
        {
            foreach (var m in menu) Destroy(m.Go);
            menu.Clear();
        }

        void ResetWorld()
        {
            ClearMenu(); ClearCreatures(); boss.End(); hud.Hide(); toast.Hide(); toastT = 0f;
            motesOn = false; motePS.Clear();
            chimeQueue.Clear();
        }

        void EnterTitle()
        {
            SetStage(Stage.Title);
            ResetWorld(); lvl = null;
            env.Apply(Levels.Title, 11);
            PlayMusic(Levels.Title);
            bloomTarget = 1f;
            panel.Show(new Vector3(0f, 4.1f, 3.8f),
                ("深海萤光", 130, UiKit.Ink),
                ("Abyssal Glow", 58, UiKit.Sky),
                ("一盏光，一片海，慢慢来", 42, UiKit.Pink),
                ("One light, one sea, take it slow", 28, UiKit.InkSoft),
                (aim.IsXR ? "深呼吸。准备好了，用光碰一碰下面的小球。  Take a deep breath, then touch the orb below." : "深呼吸。准备好了，点一点下面的小球。  Take a deep breath, then click the orb below.", 26, UiKit.Ink),
                (aim.IsXR ? "" : "右键拖动看四周  ·  Right-drag to look around", 24, UiKit.InkSoft));
            AddMenuOrb(new Vector3(0f, 1.05f, 3.4f), 0.24f, 0, "开始", "Start", "", EnterSelect);
        }

        void EnterSelect()
        {
            bool fromTitle = stage == Stage.Title;
            ResetWorld(); lvl = null;
            if (!fromTitle) { env.Apply(Levels.Title, 11); PlayMusic(Levels.Title); }
            SetStage(Stage.Select);
            bloomTarget = 1f;
            panel.Show(new Vector3(0f, 3.7f, 3.8f),
                ("选择一片海", 84, UiKit.Ink),
                ("Choose a sea to visit", 44, UiKit.Sky));
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                bool open = unlockAll || i == 0 || done[i - 1];
                string tag = !open ? "锁定 Locked" : done[i] ? "已唤醒 Awake ♥" : "";
                var def = Levels.All[i];
                AddMenuOrb(new Vector3(-2f + i * 2f, 1.05f, 3.4f), 0.24f, open ? i : -1, def.ZhName, def.EnName, tag,
                           () => { if (open) EnterIntro(idx); else Play(sfx.Oops); });
            }
        }

        void EnterIntro(int idx)
        {
            levelIdx = idx; lvl = Levels.All[idx];
            ResetWorld();
            SetStage(Stage.Intro);
            env.Apply(lvl.Pal, 100 + idx);
            PlayMusic(lvl.Pal);
            bloomTarget = 0.3f; bloom = 0.3f; env.SetBloom(bloom);
            bool xr = aim.IsXR;
            panel.Show(new Vector3(0f, 3.8f, 3.6f),
                ($"第 {idx + 1} 片海  Sea {idx + 1}", 38, UiKit.Sky),
                (lvl.ZhName + "  " + lvl.EnName, 66, UiKit.Ink),
                (lvl.ZhStory, 40, UiKit.Ink),
                (lvl.EnStory, 28, UiKit.InkSoft),
                (xr ? lvl.ZhTipXR : lvl.ZhTipPtr, 34, UiKit.Honey),
                (xr ? lvl.EnTipXR : lvl.EnTipPtr, 24, UiKit.InkSoft),
                ($"先深呼吸一次。准备好了，{Tap}。", 32, UiKit.Teal),
                ($"Breathe in, breathe out. When you're ready, {TapEn}.", 24, UiKit.InkSoft));
        }

        void StartLevel()
        {
            SetStage(Stage.Playing);
            panel.Hide(); ClearMenu(); ClearCreatures();
            units = 0f; completed = false; roam = false; idleT = 0f; hintT = 0f; hintMask = 0; spawnTimer = 0f;
            hud.Show(lvl); hud.SetFriends(0, false); totalFriends = 0; feedStep = 0; lastFed = null;
            env.SetEnergy(0);
            Play(sfx.Start);
            ResetMotes();
            for (int i = 0; i < Mathf.Min(3, lvl.MaxDim); i++) SpawnCreature(true);
            if (lvl.Boss) boss.Begin();
            else HintSoon(aim.IsXR ? lvl.ZhTipXR : lvl.ZhTipPtr, aim.IsXR ? lvl.EnTipXR : lvl.EnTipPtr, 2.2f, 8f);
        }

        float pendingHintT = -1f; string pendingZh, pendingEn; float pendingSecs;
        void HintSoon(string zh, string en, float delay = 0.6f, float secs = 5f)
        {
            pendingHintT = delay; pendingZh = zh; pendingEn = en; pendingSecs = secs;
        }

        void Advance()
        {
            if (stage == Stage.Intro) StartLevel();
            else if (stage == Stage.Ending) EnterDone();
        }

        public void OnBossDefeated()
        {
            if (stage != Stage.Playing) return;
            toast.Hide(); hud.Hide(); toastT = 0f;
            done[levelIdx] = true; PlayerPrefs.SetInt("ob3_d" + levelIdx, 1); PlayerPrefs.Save();
            SetStage(Stage.Ending);
            env.Apply(Levels.Ending, 300);
            PlayMusic(Levels.Ending);
            bloomTarget = 1f;
            panel.Show(new Vector3(0f, 3.8f, 3.6f),
                ("深渊亮了  The Deep Is Lit", 62, UiKit.Ink),
                (lvl.ZhWin, 40, UiKit.Ink),
                (lvl.EnWin, 28, UiKit.InkSoft),
                ($"谢谢你守护这片海。{Tap}继续。", 30, UiKit.Pink),
                ($"Thank you for caring for the sea. {char.ToUpper(TapEn[0]) + TapEn.Substring(1)} to continue.", 24, UiKit.InkSoft));
        }

        void Complete()
        {
            completed = true;
            done[levelIdx] = true;
            PlayerPrefs.SetInt("ob3_d" + levelIdx, 1); PlayerPrefs.Save();
            Play(sfx.Win);
            bloomTarget = 1f;
            Burst(new Vector3(0f, 1.6f, 2.5f), lvl.Pal.Glow, 80);
            EnterDone();
        }

        void EnterDone()
        {
            toast.Hide(); toastT = 0f; ClearMenu(); hud.Hide();
            SetStage(Stage.Done);
            if (lvl.Boss) boss.End();
            bool next = levelIdx < 2;
            panel.Show(new Vector3(0f, 3.8f, 3.8f),
                ("海亮起来了 ♥", 82, UiKit.Pink),
                ("The sea is glowing", 44, UiKit.Sky),
                (lvl.Boss ? "你唤醒了整片深海。" : lvl.ZhWin, 42, UiKit.Ink),
                (lvl.Boss ? "You woke the whole deep sea." : lvl.EnWin, 28, UiKit.InkSoft),
                ($"这片海里，你一共唤醒了 {totalFriends} 位朋友。", 32, UiKit.Honey),
                (totalFriends == 1 ? "You woke 1 friend." : $"You woke {totalFriends} friends.", 24, UiKit.InkSoft));
            float x0 = next ? -2f : -1f;
            AddMenuOrb(new Vector3(x0, 1.05f, 3.4f), 0.24f, 0, "继续漫游", "Keep exploring", "", () =>
            {
                panel.Hide(); ClearMenu(); roam = true; SetStage(Stage.Playing);
                if (lvl.Boss) { ResetMotes(); for (int i = 0; i < 4; i++) SpawnCreature(true); }
                hud.Show(lvl); hud.SetFriends(totalFriends, true); hud.SetProgress(1f);
                HintSoon("没有目标了，随便看看，听听音乐。", "No goals now. Just look around and listen.", 0.8f, 6f);
            });
            AddMenuOrb(new Vector3(x0 + 2f, 1.05f, 3.4f), 0.24f, 1, "选海", "Seas", "", EnterSelect);
            if (next) AddMenuOrb(new Vector3(x0 + 4f, 1.05f, 3.4f), 0.24f, 2, "下一片海", "Next sea", "", () => EnterIntro(levelIdx + 1));
        }

        // ---------- menu orbs ----------
        void AddMenuOrb(Vector3 pos, float radius, int kind, string zh, string en, string extra, Action onHit)
        {
            var go = new GameObject("MenuOrb");
            go.transform.position = pos;
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = orbMesh;
            body.AddComponent<MeshRenderer>().sharedMaterial = kind < 0 ? lockedMat : menuMats[kind % 3];
            body.transform.localScale = Vector3.one * radius * 2f;
            var halo = new GameObject("Halo");
            halo.transform.SetParent(go.transform, false);
            halo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            halo.AddComponent<MeshRenderer>().sharedMaterial = menuHalos[kind < 0 ? 0 : kind % 3];
            halo.transform.localScale = Vector3.one * radius * 6.5f;

            var cv = UiKit.MakeCanvas("Label", new Vector2(600f, 240f), 1.9f, new Vector2(0.5f, 0f));
            cv.transform.SetParent(go.transform, false);
            cv.transform.localPosition = new Vector3(0f, radius + 0.2f, 0f);
            bool hasExtra = !string.IsNullOrEmpty(extra);
            float h = hasExtra ? 215f : 160f;
            UiKit.Panel(cv.transform, "Bg", new Vector2(0f, 8f), new Vector2(560f, h), UiKit.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            UiKit.MakeText(cv.transform, "Zh", 54, new Vector2(0f, hasExtra ? 150f : 110f), new Vector2(560f, 66f), TextAnchor.MiddleCenter, UiKit.Hex(UiKit.Ink), new Vector2(0.5f, 0f)).text = zh;
            UiKit.MakeText(cv.transform, "En", 32, new Vector2(0f, hasExtra ? 98f : 58f), new Vector2(560f, 44f), TextAnchor.MiddleCenter, UiKit.Hex(UiKit.InkSoft), new Vector2(0.5f, 0f)).text = en;
            if (hasExtra)
                UiKit.MakeText(cv.transform, "Extra", 34, new Vector2(0f, 38f), new Vector2(560f, 50f), TextAnchor.MiddleCenter, UiKit.Hex(UiKit.Pink), new Vector2(0.5f, 0f)).text = extra;
            menu.Add(new MenuOrb { Go = go, Tr = go.transform, Halo = halo.transform, Label = cv.transform, Radius = radius, OnHit = onHit });
        }

        // ---------- input ----------
        /// <summary>Trigger pressed (or mouse clicked): picks menu orbs and turns story pages.</summary>
        public void Press(Ray ray, float slop, int hand)
        {
            switch (stage)
            {
                case Stage.Intro:
                case Stage.Ending:
                    if (stageT > 0.8f) Advance();
                    break;
                case Stage.Playing:
                    if (fireT[Mathf.Clamp(hand, 0, 1)] <= 0f)
                    {
                        FirePulse(ray, aim.Tip(hand), hand);
                        fireT[Mathf.Clamp(hand, 0, 1)] = 0.3f; // the light needs a moment to gather
                    }
                    break;
                default:
                    PressMenu(ray, slop);
                    break;
            }
        }

        static bool RaySphere(Ray ray, Vector3 c, float r, out float t)
        {
            t = 0f;
            Vector3 oc = ray.origin - c;
            float b = Vector3.Dot(oc, ray.direction);
            float cc = Vector3.Dot(oc, oc) - r * r;
            float disc = b * b - cc;
            if (disc < 0f) return false;
            float s = Mathf.Sqrt(disc);
            t = -b - s;
            if (t < 0f) t = -b + s;
            return t >= 0f;
        }

        public float NearestHit(Ray ray) => NearestHit(ray, out _);

        /// <param name="tag">0 nothing, 1 a sleeping creature or little light, 3 menu orb or the angler's lantern</param>
        public float NearestHit(Ray ray, out int tag)
        {
            float best = float.MaxValue; tag = 0;
            if (stage == Stage.Playing)
            {
                foreach (var c in creatures)
                {
                    if (!c.Active || c.St != CState.Dim) continue;
                    var d = c.Tr.position - ray.origin;
                    float along = Vector3.Dot(d, ray.direction);
                    if (along < 0.4f || along > best) continue;
                    if ((d - ray.direction * along).magnitude < c.Size * 1.25f + 0.16f + along * 0.06f) { best = along; tag = 1; }
                }
                if (boss.Active && boss.RayLure(ray, 2f, out float tl) && tl < best) { best = tl; tag = 3; }
            }
            else
            {
                foreach (var m in menu)
                    if (RaySphere(ray, m.Tr.position, m.Radius * 1.3f, out float t) && t < best) { best = t; tag = 3; }
            }
            return best;
        }

        void PressMenu(Ray ray, float slop)
        {
            MenuOrb hit = null; float hitT = float.MaxValue;
            foreach (var m in menu)
                if (RaySphere(ray, m.Tr.position, m.Radius * Mathf.Max(slop, 1.6f), out float t) && t < hitT) { hitT = t; hit = m; }
            if (hit == null) return;
            Play(sfx.Select);
            aim.Haptic(-1, 0.35f, 0.06f);
            Burst(hit.Tr.position, new Color(1f, 0.9f, 0.7f), 26);
            tracers.Bloom(hit.Tr.position, new Color(1f, 0.9f, 0.7f));
            hit.OnHit?.Invoke();
        }

        // ---------- loop ----------
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float t = Time.time;
            stageT += dt;

            aim.Tick(dt);
            float pulse = Mathf.Exp(-BeatPhase() * 4f);

            bool worldOn = lvl != null && (stage == Stage.Playing || stage == Stage.Done || stage == Stage.Ending);
            bool anyHeld = false, anyLit = false;
            if (stage == Stage.Playing)
            {
                for (int h = 0; h < 2; h++) fireT[h] = Mathf.Max(0f, fireT[h] - dt);
                TickPlaying(dt, t, false);
            }
            else if (stage == Stage.Intro && stageT > 40f) Advance();

            if (worldOn)
            {
                UpdateCreatures(dt, t, pulse);
                if (motesOn && stage == Stage.Playing) UpdateMotes(dt, t);
            }
            if (boss.Active) boss.Tick(dt, t);

            // bloom: the sea regains its colour as it wakes
            if (stage == Stage.Playing) bloomTarget = 0.3f + 0.7f * (roam ? 1f : Progress);
            bloom = Mathf.MoveTowards(bloom, bloomTarget, dt * 0.25f);
            env.SetBloom(bloom);
            env.Tick(dt, t, pulse);
            floats.Tick(dt);
            tracers.Tick(dt);

            // queued chimes (quantised to the beat), light hum, hints
            for (int i = chimeQueue.Count - 1; i >= 0; i--)
                if (Time.time >= chimeQueue[i].Key) { bellSrc.PlayOneShot(chimeQueue[i].Value, 0.9f); chimeQueue.RemoveAt(i); }
            humSrc.volume = 0f;
            humSrc.pitch = anyLit ? 1.05f : 1f;
            if (pendingHintT >= 0f) { pendingHintT -= dt; if (pendingHintT < 0f) Toast(pendingZh, pendingEn, pendingSecs); }

            for (int i = 0; i < menu.Count; i++)
            {
                var m = menu[i];
                float s = 1f + pulse * 0.06f + Mathf.Sin(t * 1.5f + i) * 0.03f;
                var body = m.Tr.GetChild(0);
                body.localScale = Vector3.one * m.Radius * 2f * s;
                body.rotation = Quaternion.LookRotation(cam.transform.position - m.Tr.position) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.2f + i) * 8f);
                var look = m.Tr.position - cam.transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) { m.Label.rotation = Quaternion.LookRotation(look); m.Halo.rotation = cam.transform.rotation; }
            }
            if (panel.Root.gameObject.activeSelf) panel.Face();
            if (toastT > 0f) { toastT -= dt; toast.Face(); if (toastT <= 0f) toast.Hide(); }
            hud.Face();
            aim.UpdateVisuals(dt);
        }

        void TickPlaying(float dt, float t, bool lit)
        {
            if (!roam)
            {
                // sleepers drift in gently and never run out
                spawnTimer -= dt;
                if (spawnTimer <= 0f && ActiveDim() < lvl.MaxDim) { SpawnCreature(false); spawnTimer = lvl.SpawnGap; }
                if (lvl.Boss) hud.SetProgress(boss.Warmth); else hud.SetProgress(Progress);
                env.SetEnergy(Mathf.FloorToInt(Progress * 5.001f));
                hud.SetFriends(totalFriends, false);

                // calm guidance
                idleT += dt;
                hintT += dt;
                if ((hintMask & 4) == 0 && idleT > 20f) { hintMask |= 4; HintSoon("不着急，它们等得起。一团一团送就好。", "No rush, they can wait. Just send light one pulse at a time."); }
                if ((hintMask & 8) == 0 && idleT > 45f) { hintMask |= 8; HintSoon("也可以抬头看看海面，听听音乐。", "Or just look up at the surface and listen to the music."); }
                if ((hintMask & 16) == 0 && Progress >= 0.5f) { hintMask |= 16; HintSoon("珊瑚在恢复颜色。你听，音乐也变暖了。", "The coral is waking up. Listen, the music feels warmer."); }
                if (!lvl.Boss && !completed && Progress >= 1f) Complete();
            }
            else
            {
                if (ActiveDim() < 4 && spawnTimer <= 0f) { SpawnCreature(false); spawnTimer = 4f; }
                spawnTimer -= dt;
                hud.SetFriends(totalFriends, true);
            }
        }

        // ---------- test hooks (browser builds opened with ?debug) ----------
        /// <summary>Send one pulse at the nearest sleeper (or the lantern). Used by automated play-tests.</summary>
        public void DebugShine()
        {
            if (Application.absoluteURL == null || !Application.absoluteURL.Contains("debug") || stage != Stage.Playing) return;
            var o = cam.transform.position;
            if (boss.Active) { FirePulse(new Ray(o, (boss.LurePos - o).normalized), o + new Vector3(0.2f, -0.3f, 0.5f), 2); return; }
            Creature n = null; float bd = 1e9f;
            foreach (var c in creatures) if (c.Active && c.St == CState.Dim) { float d = (c.Tr.position - o).sqrMagnitude; if (d < bd) { bd = d; n = c; } }
            if (n != null) FirePulse(new Ray(o, (n.Tr.position - o).normalized), o + new Vector3(0.2f, -0.3f, 0.5f), 2);
        }

        public void DebugFinish()
        {
            if (Application.absoluteURL == null || !Application.absoluteURL.Contains("debug") || stage != Stage.Playing) return;
            if (lvl.Boss) boss.AddWarmth(1f); else units = lvl.Goal;
        }

        public string DebugState() =>
            $"stage={stage} level={levelIdx} units={units:F2} friends={companions.Count} dim={ActiveDim()} progress={Progress:F2} xr={aim.IsXR}";
    }
}
