// Abyssal Glow (深海萤光): a calm underwater light-shooter for PICO. Unity port + extension of web/main.js.
// The scene is built from code at startup. Units are metres, floor is y = 0, eye height 1.6, the player faces +Z.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OrbBlaster
{
    public enum Stage { Title, Select, Intro, Playing, Won, Lost, Ending }

    public sealed class Orb
    {
        public GameObject Go;
        public Transform Tr, Halo;
        public GameObject Shell;
        public MeshRenderer Rend, HaloRend;
        public bool Active;
        public OrbKind Kind;
        public int Hp;
        public float Age, Life = 40f, Phase, Sway, Radius, Speed, U, R0, Az0, Az1, Y0, Y1, Arc;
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
        const int MaxOrbs = 30;
        const int MaxEnergy = 5;
        const float BeaconR = 1.0f; // an orb that gets this close to the player's Beacon hurts it

        struct KindDef
        {
            public Color Color; public int Points; public float Radius, SpeedMul; public bool Friendly; public int Hp;
        }
        static KindDef K(string hex, int pts, float r, float spd, bool friendly = false, int hp = 1)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return new KindDef { Color = c, Points = pts, Radius = r, SpeedMul = spd, Friendly = friendly, Hp = hp };
        }
        static readonly KindDef[] Kinds =
        {
            K("#7a8bff", 10, 0.17f, 1.0f),            // Murk bubble
            K("#ffd36b", 30, 0.12f, 1.8f),            // Gold: fast stray glow
            K("#ff8fb8", -20, 0.19f, 0.7f, true),     // Jelly: friendly, heals the Beacon
            K("#7a8bff", 25, 0.21f, 0.85f, false, 2), // Shielded bubble
            K("#b66bff", 15, 0.19f, 1.0f),            // Splitter
        };
        static readonly string[] MatNames = { "OB_Orb_Murk", "OB_Orb_Gold", "OB_Orb_Jelly", "OB_Orb_Shield", "OB_Orb_Split" };

        // ---------- state ----------
        Stage stage = Stage.Title;
        float stageT;
        int levelIdx;
        LevelDef lvl;
        int score, combo, energy = MaxEnergy;
        float timeLeft, levelClock, spawnTimer, toastT;
        bool lostByEnergy;
        readonly int[] stars = new int[3];
        readonly int[] bests = new int[3];
        bool unlockAll;

        readonly List<Orb> orbs = new List<Orb>();
        readonly List<MenuOrb> menu = new List<MenuOrb>();
        Material[] orbMats;
        Material[] haloMats;
        Material shellMat;
        Mesh orbMesh, quadMesh;

        Camera cam;
        Transform rig;
        ParticleSystem particles;
        AudioSource sfxSrc, musicSrc;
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
        float bloom = 1f, bloomTarget = 1f;

        public Camera Cam => cam;
        public Sfx Sound => sfx;
        public IReadOnlyList<Orb> Orbs => orbs;
        int Multiplier => 1 + Mathf.Min(3, combo / 5);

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
            for (int i = 0; i < 3; i++) { stars[i] = PlayerPrefs.GetInt("ob2_s" + i, 0); bests[i] = PlayerPrefs.GetInt("ob2_b" + i, 0); }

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
            musicSrc = gameObject.AddComponent<AudioSource>(); musicSrc.spatialBlend = 0f; musicSrc.loop = true; musicSrc.volume = 0.55f;
            sfx = new Sfx();

            env = new Environment(cam);
            BuildOrbPool();
            BuildParticles();
            aim = new AimSource(this, cam, rig);
            hud = new PlayHud(cam);
            panel = new UiPanel("Panel", cam, 3.4f);
            toast = new UiPanel("Toast", cam, 2.8f, 1100f);
            floats = new FloatTexts(cam);
            boss = new Boss(this);
            tracers = new Tracers(cam);

            EnterTitle();
        }

        // ---------- orb pool ----------
        Mesh jellyMesh;
        Material[] jellyMats;

        void BuildOrbPool()
        {
            orbMats = new Material[Kinds.Length];
            haloMats = new Material[Kinds.Length];
            float[] faces = { 1f, 2f, 2f, 1f, 4f };
            for (int i = 0; i < Kinds.Length; i++)
            {
                var m = Glow.Toon(Kinds[i].Color, true, i == 1 ? 0.45f : 0.12f);
                m.SetFloat("_Face", faces[i]);
                m.SetFloat("_OutlineWidth", 0.01f);
                m.SetColor("_ShadeColor", new Color(0.62f, 0.66f, 0.9f));
                m.SetColor("_RimColor", new Color(1f, 1f, 1f, 0.55f));
                m.SetColor("_OutlineColor", new Color(0.12f, 0.12f, 0.28f));
                m.SetFloat("_Mottle", 0.08f);
                orbMats[i] = m;
                haloMats[i] = Glow.Halo(Kinds[i].Color, 0.35f);
            }
            shellMat = new Material(Resources.Load<Material>("OB_Bubble"));
            shellMat.SetColor("_Color", new Color(0.6f, 0.95f, 1f, 1f));
            orbMesh = MeshFactory.Sphere(0.5f, 14, 20);
            quadMesh = MeshFactory.Quad(1f);
            jellyMesh = MeshFactory.JellyB(3, new Color32(255, 255, 255, 255), 6).ToMesh("JellyOrb");
            for (int i = 0; i < MaxOrbs; i++)
            {
                var go = new GameObject("Orb" + i);
                go.AddComponent<MeshFilter>().sharedMesh = orbMesh;
                var rend = go.AddComponent<MeshRenderer>();
                var halo = new GameObject("Halo");
                halo.transform.SetParent(go.transform, false);
                halo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                var hr = halo.AddComponent<MeshRenderer>();
                var shell = new GameObject("Shell");
                shell.transform.SetParent(go.transform, false);
                shell.AddComponent<MeshFilter>().sharedMesh = orbMesh;
                shell.AddComponent<MeshRenderer>().sharedMaterial = shellMat;
                shell.transform.localScale = Vector3.one * 1.45f;
                go.SetActive(false);
                orbs.Add(new Orb { Go = go, Tr = go.transform, Rend = rend, Halo = halo.transform, HaloRend = hr, Shell = shell });
            }
        }

        public Orb SpawnPath(OrbKind kind, float r0, float az0, float az1, float y0, float y1, float speed, float arc)
        {
            Orb o = null;
            for (int i = 0; i < orbs.Count; i++) if (!orbs[i].Active) { o = orbs[i]; break; }
            if (o == null) return null;
            var def = Kinds[(int)kind];
            o.Kind = kind; o.Hp = def.Hp; o.Radius = def.Radius;
            o.R0 = r0; o.Az0 = az0; o.Az1 = az1; o.Y0 = y0; o.Y1 = y1; o.Arc = arc; o.Speed = speed;
            o.U = 0f; o.Age = 0f; o.Life = 40f;
            o.Phase = UnityEngine.Random.value * Mathf.PI * 2f;
            o.Sway = 0.1f + UnityEngine.Random.value * 0.25f;
            o.Active = true;
            o.Rend.sharedMaterial = orbMats[(int)kind];
            o.Go.GetComponent<MeshFilter>().sharedMesh = kind == OrbKind.Jelly ? jellyMesh : orbMesh;
            o.HaloRend.sharedMaterial = haloMats[(int)kind];
            o.Shell.SetActive(kind == OrbKind.Shield);
            o.Tr.localScale = Vector3.one * 0.001f;
            o.Tr.position = new Vector3(Mathf.Sin(az0) * r0, y0, Mathf.Cos(az0) * r0);
            o.Go.SetActive(true);
            return o;
        }

        void SpawnRandom(float progress)
        {
            float roll = UnityEngine.Random.value, clock = levelClock;
            OrbKind k = OrbKind.Murk;
            float acc = 0f;
            if (lvl.ShieldAt >= 0f && clock >= lvl.ShieldAt && roll < (acc += lvl.PShield)) k = OrbKind.Shield;
            else if (lvl.SplitAt >= 0f && clock >= lvl.SplitAt && roll < (acc += lvl.PSplit)) k = OrbKind.Splitter;
            else if (lvl.GoldAt >= 0f && clock >= lvl.GoldAt && roll < (acc += lvl.PGold)) k = OrbKind.Gold;
            else if (lvl.JellyAt >= 0f && clock >= lvl.JellyAt && roll < (acc += lvl.PJelly)) k = OrbKind.Jelly;

            float spread = Mathf.Deg2Rad * (aim.IsXR ? 65f : aim.PointerSpreadDeg);
            float az0 = (UnityEngine.Random.value * 2f - 1f) * spread;
            float az1 = az0 + (lvl.Arc > 0f ? (UnityEngine.Random.value * 2f - 1f) * lvl.Arc * 0.6f : 0f);
            float y0 = 0.9f + UnityEngine.Random.value * 1.6f;
            float y1 = Mathf.Clamp(y0 + (UnityEngine.Random.value - 0.5f) * 0.5f, 0.7f, 2.7f);
            float spd = (lvl.SpeedBase + lvl.SpeedGain * progress) * Kinds[(int)k].SpeedMul;
            SpawnPath(k, 4.6f + UnityEngine.Random.value * 2.6f, az0, az1, y0, y1, spd, lvl.Arc * (UnityEngine.Random.value - 0.5f) * 2f);
        }

        int ActiveCount()
        {
            int n = 0;
            for (int i = 0; i < orbs.Count; i++) if (orbs[i].Active) n++;
            return n;
        }

        void KillOrb(Orb o) { o.Active = false; o.Go.SetActive(false); }
        public void ClearOrbs() { for (int i = 0; i < orbs.Count; i++) KillOrb(orbs[i]); }

        void UpdateOrbs(float dt, float t, float pulse)
        {
            var camRot = cam.transform.rotation;
            for (int i = 0; i < orbs.Count; i++)
            {
                var o = orbs[i];
                if (!o.Active) continue;
                o.Age += dt;
                float total = Mathf.Max(0.5f, o.R0 - BeaconR);
                o.U += o.Speed * dt / total;
                float u = Mathf.Clamp01(o.U);
                float r = Mathf.Lerp(o.R0, BeaconR, u);
                float az = Mathf.Lerp(o.Az0, o.Az1, u) + o.Arc * Mathf.Sin(u * Mathf.PI);
                float y = Mathf.Lerp(o.Y0, o.Y1, u) + Mathf.Cos(t * 1.7f + o.Phase) * o.Sway * 0.6f;
                o.Tr.position = new Vector3(Mathf.Sin(az) * r + Mathf.Sin(t * 1.3f + o.Phase) * o.Sway, y, Mathf.Cos(az) * r);
                float grow = Mathf.Min(1f, o.Age / 0.25f);
                float s = o.Radius * 2f * grow * (1f + pulse * 0.09f);
                o.Tr.localScale = Vector3.one * s;
                var toCam = cam.transform.position - o.Tr.position;
                if (o.Kind == OrbKind.Jelly) { toCam.y = 0f; o.Tr.rotation = Quaternion.LookRotation(toCam) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2f + o.Phase) * 8f); }
                else o.Tr.rotation = Quaternion.LookRotation(toCam) * Quaternion.Euler(Mathf.Sin(t * 1.7f + o.Phase) * 6f, 0f, Mathf.Sin(t * 1.3f + o.Phase) * 10f);
                o.Halo.rotation = camRot;
                o.Halo.localScale = Vector3.one * 2.6f;
                if (o.U >= 1f || o.Age > o.Life) Reach(o);
            }
        }

        void Reach(Orb o)
        {
            var pos = o.Tr.position;
            var def = Kinds[(int)o.Kind];
            KillOrb(o);
            if (stage != Stage.Playing) return;
            if (def.Friendly)
            {
                if (energy < MaxEnergy) energy++;
                score += 20;
                Play(sfx.Heal);
                Float(new Vector3(pos.x, 0.9f, pos.z), "+1 能量 Energy", UiKit.Hex("#ffb3d1"), 1.1f);
                Burst(new Vector3(pos.x, 0.5f, pos.z), def.Color, 30);
            }
            else
            {
                energy--;
                combo = 0;
                Play(sfx.Hurt);
                aim.Haptic(-1, 0.9f, 0.3f);
                Float(new Vector3(pos.x, 0.9f, pos.z), "-1 能量 Energy", UiKit.Hex("#9fb0ff"), 1.1f);
                Burst(new Vector3(pos.x, 0.4f, pos.z), new Color(0.3f, 0.35f, 0.6f), 22);
                if (energy <= 0) { energy = 0; lostByEnergy = true; hud.SetEnergy(0); env.SetEnergy(0); Lose(); return; }
            }
            hud.SetEnergy(energy);
            env.SetEnergy(energy);
        }

        // ---------- particles / floating text / audio ----------
        void BuildParticles()
        {
            var go = new GameObject("Particles");
            particles = go.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false; main.loop = false;
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.04f; // light things drift up
            main.startSize = 0.07f;
            var em = particles.emission; em.enabled = false;
            var shape = particles.shape; shape.enabled = false;
            var sol = particles.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow.Halo(Color.white, 0.9f, Glow.StarTex);
            var rot = particles.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            particles.Play();
        }

        public void Burst(Vector3 point, Color color, int count)
        {
            var ep = new ParticleSystem.EmitParams { position = point, startColor = Color.Lerp(color, Color.white, 0.35f), startSize = 0.11f };
            for (int k = 0; k < count; k++)
            {
                ep.velocity = UnityEngine.Random.onUnitSphere * (0.8f + UnityEngine.Random.value * 1.8f) + Vector3.up * 0.4f;
                ep.startLifetime = 0.8f + UnityEngine.Random.value * 0.9f;
                particles.Emit(ep, 1);
            }
        }

        public void Float(Vector3 pos, string text, Color color, float size = 1f) { floats.Spawn(pos, text, color, size); }
        public void Play(AudioClip c) { if (c != null) sfxSrc.PlayOneShot(c, 1f); }
        public void PlaySfx(AudioClip c) { Play(c); }
        public void SetBossBar(float v) { hud.SetBoss(v); }
        public void Toast(string text)
        {
            if (stage != Stage.Playing) return;
            toast.Show(new Vector3(0f, 4.4f, 4.6f), (text, 44, "#e8f6ff"));
            toastT = 2.6f;
        }

        Palette musicPal;

        void PlayMusic(Palette p)
        {
            int idx = p.MusicIndex;
            var clip = Resources.Load<AudioClip>("Music/bgm_" + idx); // Suno tracks
            if (clip == null)
            {
                if (musicClips[Mathf.Min(idx, 2)] == null) musicClips[Mathf.Min(idx, 2)] = Music.Make("bgm" + idx, p);
                clip = musicClips[Mathf.Min(idx, 2)];
            }
            musicPal = p;
            if (musicSrc.clip == clip && musicSrc.isPlaying) return;
            musicSrc.clip = clip;
            musicSrc.Play();
            musicStart = Time.time;
        }

        float BeatPhase()
        {
            float bpm = musicPal != null ? musicPal.Bpm : Music.Bpm;
            float off = musicPal != null ? musicPal.BeatOffset : 0f;
            float t = musicSrc.isPlaying ? musicSrc.time : Time.time - musicStart;
            return Mathf.Repeat((t - off) * bpm / 60f, 1f);
        }

        // ---------- stage flow ----------
        string Shoot => aim != null && aim.IsXR ? "扣扳机 Pull the trigger" : "点击 Click or tap";

        void ClearMenu()
        {
            foreach (var m in menu) Destroy(m.Go);
            menu.Clear();
        }

        void SetStage(Stage s) { stage = s; stageT = 0f; }

        void EnterTitle()
        {
            SetStage(Stage.Title);
            ClearMenu(); ClearOrbs(); hud.Hide(); boss.End();
            env.Apply(Levels.Title, 11);
            PlayMusic(Levels.Title);
            bloomTarget = 1f;
            panel.Show(new Vector3(0f, 4.0f, 3.8f),
                ("深海萤光", 150, "#c8f6ff"),
                ("Abyssal Glow", 70, "#8fd0ff"),
                ("最后的萤光守护者  ·  The Last Lightkeeper", 34, "#8fb9d6"));
            AddMenuOrb(new Vector3(0f, 1.35f, 3.4f), 0.24f, 1, "开始", "Start", "", EnterSelect);
        }

        void EnterSelect()
        {
            bool fromTitle = stage == Stage.Title;
            ClearMenu(); ClearOrbs(); hud.Hide(); boss.End();
            if (!fromTitle) { env.Apply(Levels.Title, 11); PlayMusic(Levels.Title); }
            SetStage(Stage.Select);
            bloomTarget = 1f;
            panel.Show(new Vector3(0f, 3.8f, 3.8f),
                ("选择海域", 84, "#c8f6ff"),
                ("Choose a depth", 46, "#8fd0ff"));
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                bool open = unlockAll || i == 0 || stars[i - 1] > 0;
                string star = open ? new string('★', stars[i]) + new string('☆', 3 - stars[i]) : "锁定 Locked";
                var def = Levels.All[i];
                AddMenuOrb(new Vector3(-1.5f + i * 1.5f, 1.35f, 3.4f), 0.24f, open ? (i == 2 ? 2 : 0) : -1,
                           def.ZhName, def.EnName, star, () => { if (open) EnterIntro(idx); else Play(sfx.Oops); });
            }
        }

        void EnterIntro(int idx)
        {
            levelIdx = idx; lvl = Levels.All[idx];
            SetStage(Stage.Intro);
            ClearMenu(); ClearOrbs(); hud.Hide(); boss.End();
            env.Apply(lvl.Pal, 100 + idx);
            PlayMusic(lvl.Pal);
            bloomTarget = 0.3f; bloom = 0.3f; env.SetBloom(bloom);
            panel.Show(new Vector3(0f, 4.1f, 3.6f),
                ($"第 {idx + 1} 关  Level {idx + 1}", 38, "#8fd0ff"),
                (lvl.ZhName + "  " + lvl.EnName, 68, "#c8f6ff"),
                (lvl.ZhStory, 40, "#e8f6ff"),
                (lvl.EnStory, 28, "#9fc4dd"),
                (lvl.ZhHint, 32, "#ffe3a8"),
                (lvl.EnHint, 24, "#d9c58f"),
                ($"{Shoot} 开始", 30, "#8fd0ff"));
        }

        void StartLevel()
        {
            SetStage(Stage.Playing);
            panel.Hide(); ClearMenu(); ClearOrbs();
            score = 0; combo = 0; energy = MaxEnergy; lostByEnergy = false;
            levelClock = 0f; timeLeft = lvl.Duration; spawnTimer = 1.0f;
            hud.Show(lvl); hud.SetEnergy(energy); hud.SetScore(0, 1); hud.SetTime(1f, lvl.Duration);
            env.SetEnergy(energy);
            Play(sfx.Start);
            if (lvl.Boss) boss.Begin();
            else Toast(lvl.ZhHint + "\n" + lvl.EnHint);
        }

        void Advance()
        {
            if (stage == Stage.Intro) StartLevel();
            else if (stage == Stage.Ending) EnterResult(true);
        }

        void Lose()
        {
            if (stage != Stage.Playing) return;
            ClearOrbs();
            Play(sfx.Lose);
            EnterResult(false);
        }

        void Win()
        {
            if (stage != Stage.Playing) return;
            ClearOrbs();
            Play(sfx.Win);
            EnterResult(true);
        }

        public void OnBossDefeated()
        {
            if (stage != Stage.Playing) return;
            ClearOrbs(); hud.Hide(); toast.Hide();
            SetStage(Stage.Ending);
            env.Apply(Levels.Ending, 300);
            PlayMusic(Levels.Ending);
            bloomTarget = 1f;
            panel.Show(new Vector3(0f, 4.0f, 3.6f),
                ("深渊亮了  The Deep Is Lit", 62, "#c8f6ff"),
                (lvl.ZhWin, 42, "#e8f6ff"),
                (lvl.EnWin, 28, "#9fc4dd"),
                ("感谢你守护这片海  ·  Thank you for guarding the sea", 30, "#ffe3a8"),
                ($"{Shoot} 继续", 30, "#8fd0ff"));
        }

        int StarsFor()
        {
            if (lvl.Boss) return energy >= 4 ? 3 : energy >= 2 ? 2 : 1;
            return score >= lvl.Goal * 2 ? 3 : score >= (int)(lvl.Goal * 1.5f) ? 2 : 1;
        }

        void EnterResult(bool won)
        {
            hud.Hide(); toast.Hide(); ClearMenu(); ClearOrbs(); boss.End(); toastT = 0f;
            SetStage(won ? Stage.Won : Stage.Lost);
            bloomTarget = won ? 1f : 0.25f;
            var top = new Vector3(0f, 4.0f, 3.8f);
            bool next = false;
            if (won)
            {
                int s = StarsFor();
                stars[levelIdx] = Mathf.Max(stars[levelIdx], s);
                bests[levelIdx] = Mathf.Max(bests[levelIdx], score);
                PlayerPrefs.SetInt("ob2_s" + levelIdx, stars[levelIdx]);
                PlayerPrefs.SetInt("ob2_b" + levelIdx, bests[levelIdx]);
                PlayerPrefs.Save();
                next = levelIdx < 2;
                var lines = new List<(string, int, string)>
                {
                    ("通关  Cleared!", 80, "#c8f6ff"),
                    (new string('★', s) + new string('☆', 3 - s), 90, "#ffd36b"),
                };
                if (!lvl.Boss)
                {
                    lines.Add((lvl.ZhWin, 40, "#e8f6ff"));
                    lines.Add((lvl.EnWin, 28, "#9fc4dd"));
                    lines.Add(($"得分 Score {score}    最高 Best {bests[levelIdx]}", 42, "#ffe3a8"));
                }
                else lines.Add(($"剩余能量 Energy left {energy}/{MaxEnergy}", 42, "#ffe3a8"));
                panel.Show(top, lines.ToArray());
            }
            else
            {
                string zh = lostByEnergy ? "灯塔的光熄灭了……" : "光还不够，再试一次？";
                string en = lostByEnergy ? "The Beacon ran out of light…" : $"Not enough light yet (goal {lvl.Goal}). Try again?";
                panel.Show(top,
                    ("暗了……  Dimmed", 76, "#9fb0ff"),
                    (zh, 44, "#e8f6ff"),
                    (en, 30, "#9fc4dd"),
                    ($"得分 Score {score}", 42, "#ffe3a8"));
            }
            float x0 = next ? -1.5f : -0.75f;
            AddMenuOrb(new Vector3(x0, 1.35f, 3.4f), 0.24f, 0, "重玩", "Retry", "", () => EnterIntro(levelIdx));
            AddMenuOrb(new Vector3(x0 + 1.5f, 1.35f, 3.4f), 0.24f, 1, "选关", "Levels", "", EnterSelect);
            if (next) AddMenuOrb(new Vector3(x0 + 3f, 1.35f, 3.4f), 0.24f, 2, "下一关", "Next", "", () => EnterIntro(levelIdx + 1));
        }

        // ---------- menu orbs ----------
        void AddMenuOrb(Vector3 pos, float radius, int kind, string zh, string en, string extra, Action onHit)
        {
            var go = new GameObject("MenuOrb");
            go.transform.position = pos;
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = orbMesh;
            var rend = body.AddComponent<MeshRenderer>();
            rend.sharedMaterial = kind < 0 ? Resources.Load<Material>("OB_Orb_Locked") : orbMats[kind];
            body.transform.localScale = Vector3.one * radius * 2f;
            var halo = new GameObject("Halo");
            halo.transform.SetParent(go.transform, false);
            halo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            halo.AddComponent<MeshRenderer>().sharedMaterial = kind < 0 ? haloMats[0] : haloMats[kind];
            halo.transform.localScale = Vector3.one * radius * 6.5f;

            var cv = UiKit.MakeCanvas("Label", new Vector2(600f, 240f), 1.9f, new Vector2(0.5f, 0f));
            cv.transform.SetParent(go.transform, false);
            cv.transform.localPosition = new Vector3(0f, radius + 0.18f, 0f);
            UiKit.MakeText(cv.transform, "Zh", 60, new Vector2(0f, 150f), new Vector2(600f, 70f), TextAnchor.MiddleCenter, UiKit.Hex("#e8f6ff"), new Vector2(0.5f, 0f)).text = zh;
            UiKit.MakeText(cv.transform, "En", 34, new Vector2(0f, 92f), new Vector2(600f, 44f), TextAnchor.MiddleCenter, UiKit.Hex("#9fc4dd"), new Vector2(0.5f, 0f)).text = en;
            if (!string.IsNullOrEmpty(extra))
                UiKit.MakeText(cv.transform, "Extra", 42, new Vector2(0f, 38f), new Vector2(600f, 54f), TextAnchor.MiddleCenter, UiKit.Hex("#ffd36b"), new Vector2(0.5f, 0f)).text = extra;
            menu.Add(new MenuOrb { Go = go, Tr = go.transform, Halo = halo.transform, Label = cv.transform, Radius = radius, OnHit = onHit });
        }

        // ---------- input ----------
        public void Fire(Ray ray, float hitSlop, int hand)
        {
            if (stage == Stage.Playing || stage == Stage.Select || stage == Stage.Title || stage == Stage.Won || stage == Stage.Lost)
            {
                float d = NearestHit(ray);
                tracers.Shoot(aim.IsXR ? ray.origin : ray.origin + cam.transform.TransformDirection(new Vector3(0.12f, -0.18f, 0.1f)),
                              ray.origin + ray.direction * (d < float.MaxValue ? d : 12f), lvl != null && stage == Stage.Playing ? lvl.Pal.Glow : Levels.Title.Glow);
            }
            switch (stage)
            {
                case Stage.Playing: FirePlaying(ray, hitSlop, hand); break;
                case Stage.Intro:
                case Stage.Ending:
                    if (stageT > 0.8f) Advance();
                    break;
                default: FireMenu(ray, hitSlop); break;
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

        /// <summary>Nearest thing the ray touches (orbs, menu orbs, boss lure); used for the aim reticle.</summary>
        public float NearestHit(Ray ray)
        {
            float best = float.MaxValue;
            if (stage == Stage.Playing)
            {
                for (int i = 0; i < orbs.Count; i++)
                    if (orbs[i].Active && RaySphere(ray, orbs[i].Tr.position, orbs[i].Radius, out float t) && t < best) best = t;
                if (boss.Active && boss.RayLure(ray, 1f, out float tl) && tl < best) best = tl;
            }
            else
            {
                foreach (var m in menu)
                    if (RaySphere(ray, m.Tr.position, m.Radius, out float t) && t < best) best = t;
            }
            return best;
        }

        void FireMenu(Ray ray, float slop)
        {
            MenuOrb hit = null; float hitT = float.MaxValue;
            foreach (var m in menu)
                if (RaySphere(ray, m.Tr.position, m.Radius * Mathf.Max(slop, 1.6f), out float t) && t < hitT) { hitT = t; hit = m; }
            if (hit == null) return;
            Play(sfx.Select);
            aim.Haptic(-1, 0.5f, 0.05f);
            Burst(hit.Tr.position, new Color(0.6f, 0.9f, 1f), 28);
            hit.OnHit?.Invoke();
        }

        void FirePlaying(Ray ray, float slop, int hand)
        {
            Play(sfx.Shot);
            aim.Haptic(hand, 0.2f, 0.03f);
            float ph = BeatPhase();
            bool perfect = ph < 0.1f || ph > 0.9f;

            Orb hit = null; float hitT = float.MaxValue;
            for (int i = 0; i < orbs.Count; i++)
            {
                var o = orbs[i];
                if (!o.Active) continue;
                if (RaySphere(ray, o.Tr.position, o.Radius * slop, out float t) && t < hitT) { hitT = t; hit = o; }
            }
            bool lure = boss.Active && boss.RayLure(ray, slop * 1.5f, out float tl) && tl < hitT;
            if (lure)
            {
                if (boss.HitLure(perfect)) { combo++; score += 15 * Multiplier; aim.Haptic(hand, 0.9f, 0.15f); }
                return;
            }
            if (hit == null) { combo = 0; return; }

            var def = Kinds[(int)hit.Kind];
            var point = ray.origin + ray.direction * hitT;
            if (def.Friendly)
            {
                score = Mathf.Max(0, score + def.Points);
                combo = 0;
                Play(sfx.Oops);
                aim.Haptic(hand, 0.8f, 0.12f);
                Float(point + Vector3.up * 0.3f, "-20 小水母 Jelly!", UiKit.Hex("#ff9fc4"), 1f);
                Burst(point, def.Color, 24);
                KillOrb(hit);
                return;
            }

            if (hit.Kind == OrbKind.Shield && hit.Hp > 1)
            {
                hit.Hp--;
                hit.Shell.SetActive(false);
                combo++;
                score += 5 * Multiplier;
                Play(sfx.Clink);
                Burst(point, new Color(0.5f, 0.95f, 1f), 18);
                return;
            }

            combo++;
            int pts = Mathf.RoundToInt(def.Points * Multiplier * (perfect ? 1.5f : 1f));
            score += pts;
            Play(hit.Kind == OrbKind.Gold ? sfx.Gold : sfx.Hit(Multiplier));
            if (perfect) { Play(sfx.Perfect); Float(point + Vector3.up * 0.45f, "完美 Perfect!", UiKit.Hex("#ffe9b0"), 1.1f); }
            Float(point + Vector3.up * 0.15f, "+" + pts, def.Color, 1f);
            aim.Haptic(hand, 0.7f, 0.06f);
            Burst(point, def.Color, hit.Kind == OrbKind.Gold ? 44 : 28);

            if (hit.Kind == OrbKind.Splitter)
            {
                Vector3 p = hit.Tr.position;
                float az = Mathf.Atan2(p.x, p.z), r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                for (int s = -1; s <= 1; s += 2)
                {
                    var c = SpawnPath(OrbKind.Murk, r, az, az + s * 0.3f, p.y, Mathf.Clamp(p.y + s * 0.2f, 0.7f, 2.7f), hit.Speed * 1.1f, 0f);
                    if (c != null) { c.Radius = 0.11f; c.Tr.position = p; }
                }
            }
            KillOrb(hit);
        }

        // ---------- loop ----------
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float t = Time.time;
            stageT += dt;

            aim.Tick(dt);
            float ph = BeatPhase();
            float pulse = Mathf.Exp(-ph * 5f);

            if (stage == Stage.Playing)
            {
                TickPlaying(dt, t, pulse);
                bloomTarget = lvl.Boss ? 0.3f + 0.7f * (1f - boss.Hp01) : 0.3f + 0.7f * Mathf.Clamp01(score / (float)lvl.Goal);
            }
            else if (stage == Stage.Intro && stageT > 20f) Advance();
            bloom = Mathf.MoveTowards(bloom, bloomTarget, dt * 0.35f);
            env.SetBloom(bloom);

            if (boss.Active) boss.Tick(dt, t);
            env.Tick(dt, t, pulse);
            floats.Tick(dt);
            tracers.Tick(dt);
            for (int i = 0; i < menu.Count; i++)
            {
                var m = menu[i];
                float s = 1f + pulse * 0.08f + Mathf.Sin(t * 1.5f + i) * 0.03f;
                var body = m.Tr.GetChild(0);
                body.localScale = Vector3.one * m.Radius * 2f * s;
                body.rotation = Quaternion.LookRotation(cam.transform.position - m.Tr.position) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.2f + i) * 8f);
                var look = m.Tr.position - cam.transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    m.Label.rotation = Quaternion.LookRotation(look);
                    m.Halo.rotation = cam.transform.rotation;
                }
            }
            if (panel.Root.gameObject.activeSelf) panel.Face();
            if (toastT > 0f) { toastT -= dt; toast.Face(); if (toastT <= 0f) toast.Hide(); }
            hud.Face();
            aim.UpdateVisuals(dt);
        }

        void TickPlaying(float dt, float t, float pulse)
        {
            levelClock += dt;
            if (!lvl.Boss)
            {
                timeLeft -= dt;
                float progress = 1f - Mathf.Max(0f, timeLeft) / lvl.Duration;
                hud.SetTime(timeLeft / lvl.Duration, timeLeft);
                spawnTimer -= dt;
                int maxActive = Mathf.FloorToInt(Mathf.Lerp(lvl.ActiveStart, lvl.ActiveEnd, progress));
                if (spawnTimer <= 0f && ActiveCount() < maxActive)
                {
                    SpawnRandom(progress);
                    spawnTimer = Mathf.Lerp(lvl.IntervalStart, lvl.IntervalEnd, progress);
                }
                UpdateOrbs(dt, t, pulse);
                if (stage == Stage.Playing && timeLeft <= 0f)
                {
                    if (score >= lvl.Goal) Win(); else Lose();
                }
            }
            else
            {
                UpdateOrbs(dt, t, pulse);
            }
            if (stage == Stage.Playing) hud.SetScore(score, Multiplier);
        }

        // ---------- test hooks (browser builds opened with ?debug) ----------
        /// <summary>Fire at the nearest hostile orb, or the boss lure when it glows. Used by automated play-tests.</summary>
        public void DebugShootNearest()
        {
            if (Application.absoluteURL == null || !Application.absoluteURL.Contains("debug")) return;
            var eye = cam.transform.position;
            if (boss.Active && boss.Exposed) { Fire(new Ray(eye, (boss.LurePos - eye).normalized), 1f, -1); return; }
            Orb best = null; float bd = float.MaxValue;
            foreach (var o in orbs)
                if (o.Active && !Kinds[(int)o.Kind].Friendly) { float d = (o.Tr.position - eye).sqrMagnitude; if (d < bd) { bd = d; best = o; } }
            if (best != null) Fire(new Ray(eye, (best.Tr.position - eye).normalized), 1f, -1);
        }
        public void DebugLog() { Debug.Log("[OB] " + DebugState()); }

        public string DebugState() =>
            $"stage={stage} level={levelIdx} score={score} combo={combo} energy={energy} time={timeLeft:F1} active={ActiveCount()} xr={aim.IsXR}";
    }
}
