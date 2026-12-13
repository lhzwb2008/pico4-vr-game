// Level 3 boss: the Abyssal Angler (深渊鮟鱇).
// Loop: it spits waves of Murk bubbles, then its lure lights up for a few seconds. Hit the lure only while it glows.
// Three phases (by health) make waves faster and add shielded and splitting bubbles. When defeated it becomes a whale of light.
using System.Collections.Generic;
using UnityEngine;

namespace OrbBlaster
{
    public sealed class Boss
    {
        enum S { Idle, Intro, Attack, Telegraph, Exposed, Dying, Dead }

        readonly OrbBlasterGame g;
        readonly Transform root, lure, shell, haloT, auraT, eyeL, eyeR;
        readonly Material bodyMat, lureMat, haloMat, auraMat, eyeMat, shellMat, teethMat, stalkMat;
        readonly LineRenderer stalk;
        readonly GameObject teeth;

        static readonly Vector3 BodyPos = new Vector3(0f, 2.5f, 14.8f);
        static readonly Vector3 LureBase = new Vector3(0f, 4.2f, 10.4f);
        static readonly float[] AttackLen = { 7.5f, 6.5f, 6f };
        static readonly float[] ExposeLen = { 4.2f, 3.8f, 3.4f };
        static readonly float[] WaveGap = { 2.7f, 2.1f, 1.7f };

        S s = S.Idle;
        float sT, hp = 100f, waveT, flash, lureGlow, aliveT;
        int phase = 1, waveNo;
        Vector3 lurePos = LureBase;

        public bool Active => s != S.Idle;
        public bool Exposed => s == S.Exposed || (s == S.Telegraph && lureGlow > 0.6f);
        public float Hp01 => hp / 100f;
        public Vector3 LurePos => lurePos;

        public Boss(OrbBlasterGame game)
        {
            g = game;
            root = new GameObject("Boss").transform;
            var ico = MeshFactory.Sphere(0.5f, 18, 26);

            bodyMat = new Material(Resources.Load<Material>("OB_BossBody"));
            Part("Body", ico, bodyMat, BodyPos, new Vector3(7.2f, 4.7f, 6.6f)).rotation = Quaternion.Euler(0f, 180f, 0f); // face toward the player
            Part("Jaw", ico, bodyMat, new Vector3(0f, 1.15f, 12.5f), new Vector3(5.4f, 1.5f, 3.6f));
            Part("Fin L", ico, bodyMat, new Vector3(-4.2f, 2.2f, 14f), new Vector3(2.4f, 0.4f, 2.6f));
            Part("Fin R", ico, bodyMat, new Vector3(4.2f, 2.2f, 14f), new Vector3(2.4f, 0.4f, 2.6f));
            Part("Tail", ico, bodyMat, new Vector3(0f, 2.9f, 18.6f), new Vector3(2.4f, 2.6f, 3.4f));

            teethMat = new Material(Resources.Load<Material>("OB_Sprite"));
            teeth = new GameObject("Teeth");
            teeth.transform.SetParent(root, false);
            teeth.AddComponent<MeshFilter>().sharedMesh = MakeTeeth();
            teeth.AddComponent<MeshRenderer>().sharedMaterial = teethMat;

            eyeMat = new Material(Resources.Load<Material>("OB_Sprite")) { color = new Color(0.55f, 0.9f, 1f, 1f) };
            eyeL = Part("Eye L", ico, eyeMat, new Vector3(-2.1f, 3.7f, 11.9f), Vector3.one * 0.55f);
            eyeR = Part("Eye R", ico, eyeMat, new Vector3(2.1f, 3.7f, 11.9f), Vector3.one * 0.55f);

            lureMat = new Material(Resources.Load<Material>("OB_Lure"));
            lure = Part("Lure", ico, lureMat, LureBase, Vector3.one * 0.95f);
            shellMat = new Material(Resources.Load<Material>("OB_Bubble"));
            shellMat.SetColor("_Color", new Color(0.55f, 0.75f, 1f, 1f));
            shell = Part("LureShell", ico, shellMat, LureBase, Vector3.one * 1.3f);

            haloMat = Glow.Halo(new Color(1f, 0.9f, 0.6f), 0.6f);
            haloT = Quad("LureHalo", haloMat, 4f);
            auraMat = Glow.Halo(new Color(0.4f, 1f, 0.9f), 0.5f);
            auraT = Quad("Aura", auraMat, 1f);
            auraT.position = BodyPos + new Vector3(0f, 0.5f, 1.5f);

            stalkMat = new Material(Resources.Load<Material>("OB_Sprite")) { color = new Color(0.12f, 0.2f, 0.3f, 1f) };
            var sgo = new GameObject("Stalk");
            sgo.transform.SetParent(root, false);
            stalk = sgo.AddComponent<LineRenderer>();
            stalk.sharedMaterial = stalkMat;
            stalk.positionCount = 14;
            stalk.startWidth = 0.14f; stalk.endWidth = 0.06f;
            stalk.numCapVertices = 3;
            stalk.useWorldSpace = true;
            stalk.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            root.gameObject.SetActive(false);
        }

        Transform Part(string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.position = pos;
            go.transform.localScale = scale;
            return go.transform;
        }

        Transform Quad(string name, Material mat, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad(1f);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.localScale = Vector3.one * size;
            return go.transform;
        }

        static Mesh MakeTeeth()
        {
            var v = new List<Vector3>(); var c = new List<Color32>(); var t = new List<int>();
            void Tooth(Vector3 b, float dirY, float w, float h)
            {
                int k = v.Count;
                v.Add(b + new Vector3(-w, 0, -w)); v.Add(b + new Vector3(w, 0, -w)); v.Add(b + new Vector3(w, 0, w)); v.Add(b + new Vector3(-w, 0, w));
                v.Add(b + new Vector3(0, dirY * h, 0));
                for (int i = 0; i < 5; i++) c.Add(new Color32(232, 244, 255, 255));
                t.AddRange(new[] { k, k + 1, k + 4, k + 1, k + 2, k + 4, k + 2, k + 3, k + 4, k + 3, k, k + 4 });
            }
            for (int i = 0; i < 13; i++)
            {
                float x = Mathf.Lerp(-2.6f, 2.6f, i / 12f);
                float z = 11.75f - 0.4f * (1f - (x / 2.8f) * (x / 2.8f));
                Tooth(new Vector3(x, 2.45f, z), -1f, 0.13f, 0.5f + 0.12f * ((i % 2) == 0 ? 1 : 0));
            }
            for (int i = 0; i < 11; i++)
            {
                float x = Mathf.Lerp(-2.3f, 2.3f, i / 10f);
                float z = 10.95f - 0.25f * (1f - (x / 2.5f) * (x / 2.5f));
                Tooth(new Vector3(x, 1.35f, z), 1f, 0.12f, 0.42f);
            }
            var m = new Mesh { name = "Teeth", vertices = v.ToArray(), colors32 = c.ToArray(), triangles = t.ToArray() };
            m.RecalculateBounds();
            return m;
        }

        // ---------- lifecycle ----------
        public void Begin()
        {
            root.gameObject.SetActive(true);
            hp = 100f; phase = 1; waveNo = 0; flash = 0f; lureGlow = 0f; aliveT = 0f;
            bodyMat.SetColor("_Color", new Color(0.22f, 0.27f, 0.52f, 1f));
            bodyMat.SetFloat("_Emission", 0f);
            bodyMat.SetFloat("_Face", 1f);
            eyeL.gameObject.SetActive(false); eyeR.gameObject.SetActive(false);
            teeth.SetActive(true);
            teethMat.color = Color.white;
            eyeMat.color = new Color(0.55f, 0.9f, 1f, 1f);
            auraT.localScale = Vector3.zero;
            lure.gameObject.SetActive(true);
            shell.gameObject.SetActive(true);
            root.position = new Vector3(0f, -4f, 3f);
            s = S.Intro; sT = 0f;
            g.SetBossBar(1f);
        }

        public void End()
        {
            s = S.Idle;
            root.gameObject.SetActive(false);
        }

        // ---------- hits ----------
        public bool RayLure(Ray ray, float slop, out float t)
        {
            t = 0f;
            if (s == S.Idle || s == S.Intro || s == S.Dying || s == S.Dead) return false;
            var oc = ray.origin - lurePos;
            float b = Vector3.Dot(oc, ray.direction);
            float r = 0.5f * slop;
            float c = Vector3.Dot(oc, oc) - r * r;
            float disc = b * b - c;
            if (disc < 0f) return false;
            t = -b - Mathf.Sqrt(disc);
            if (t < 0f) t = -b + Mathf.Sqrt(disc);
            return t >= 0f;
        }

        /// <returns>true if the lure took damage.</returns>
        public bool HitLure(bool perfect)
        {
            if (!Exposed)
            {
                g.PlaySfx(g.Sound.Clink);
                g.Float(lurePos + Vector3.up * 0.6f, "护盾 Shielded", UiKit.Hex("#9fb6c8"), 0.8f);
                return false;
            }
            float dmg = perfect ? 12f : 8f;
            hp = Mathf.Max(0f, hp - dmg);
            flash = 1f;
            g.PlaySfx(g.Sound.BossHit);
            g.Burst(lurePos, new Color(1f, 0.9f, 0.55f), 36);
            g.Float(lurePos + Vector3.up * 0.7f, "-" + Mathf.RoundToInt(dmg), UiKit.Hex("#ffe9b0"), 1.2f);
            g.SetBossBar(hp / 100f);
            int np = hp > 66f ? 1 : hp > 33f ? 2 : 3;
            if (hp <= 0f) Die();
            else if (np != phase)
            {
                phase = np;
                g.Toast("它在颤抖…… It trembles…");
            }
            return true;
        }

        void Die()
        {
            s = S.Dying; sT = 0f;
            g.ClearOrbs();
            g.PlaySfx(g.Sound.Defeat);
            g.Burst(lurePos, new Color(1f, 0.95f, 0.7f), 90);
            shell.gameObject.SetActive(false);
        }

        // ---------- per frame ----------
        public void Tick(float dt, float t)
        {
            if (s == S.Idle) return;
            sT += dt; aliveT += dt;
            flash = Mathf.Max(0f, flash - dt * 3f);

            // Idle bob.
            float bob = Mathf.Sin(aliveT * 0.6f) * 0.2f;
            if (s != S.Intro && s != S.Dying && s != S.Dead) root.position = new Vector3(0f, bob, 0f);

            switch (s)
            {
                case S.Intro:
                {
                    float u = Mathf.Clamp01(sT / 4.5f);
                    float e = u * u * (3f - 2f * u);
                    root.position = Vector3.Lerp(new Vector3(0f, -4f, 3f), Vector3.zero, e);
                    if (sT >= 5f) { s = S.Attack; sT = 0f; waveT = 0.8f; g.Toast("它醒了！ It wakes!"); }
                    break;
                }
                case S.Attack:
                    lureGlow = Mathf.MoveTowards(lureGlow, 0f, dt * 2f);
                    waveT -= dt;
                    if (waveT <= 0f) { SpawnWave(); waveT = WaveGap[phase - 1]; }
                    if (sT >= AttackLen[phase - 1]) { s = S.Telegraph; sT = 0f; g.PlaySfx(g.Sound.LureOn); g.Toast("钓灯亮了！ The lure glows!"); }
                    break;
                case S.Telegraph:
                    lureGlow = Mathf.MoveTowards(lureGlow, 1f, dt * 1.2f);
                    if (sT >= 1f) { s = S.Exposed; sT = 0f; }
                    break;
                case S.Exposed:
                    lureGlow = 1f;
                    if (sT >= ExposeLen[phase - 1]) { s = S.Attack; sT = 0f; waveT = 0.7f; }
                    break;
                case S.Dying:
                {
                    float u = Mathf.Clamp01(sT / 6.5f);
                    bodyMat.SetColor("_Color", Color.Lerp(new Color(0.22f, 0.27f, 0.52f), new Color(0.55f, 0.95f, 1f), u));
                    bodyMat.SetFloat("_Emission", u * 0.8f);
                    if (u > 0.3f) bodyMat.SetFloat("_Face", 2f);
                    teethMat.color = new Color(1f, 1f, 1f, 1f - u);
                    lureGlow = 1f - u;
                    root.position = new Vector3(0f, bob + u * 2.5f, u * 3f);
                    auraT.localScale = Vector3.one * (u * 22f);
                    auraMat.SetColor("_TintColor", new Color(0.4f, 1f, 0.9f, 1f) * (0.5f * u));
                    if (Random.value < dt * 9f)
                        g.Burst(BodyPos + new Vector3(Random.Range(-4f, 4f), Random.Range(-1.5f, 2.5f), Random.Range(-3f, 3f)), new Color(0.5f, 1f, 0.95f), 10);
                    if (sT >= 6.5f) { s = S.Dead; g.OnBossDefeated(); }
                    break;
                }
                case S.Dead:
                    root.position += new Vector3(0f, dt * 0.15f, dt * 0.4f);
                    break;
            }

            // Lure and stalk.
            float swayAmp = phase == 1 ? 0.4f : phase == 2 ? 1.0f : 1.6f;
            lurePos = LureBase + root.position + new Vector3(Mathf.Sin(aliveT * 0.7f) * swayAmp, Mathf.Sin(aliveT * 1.1f) * 0.15f, 0f);
            lure.position = lurePos;
            shell.position = lurePos;
            float shellS = Mathf.Lerp(1.3f, 0.01f, lureGlow);
            shell.localScale = Vector3.one * shellS;
            shell.gameObject.SetActive(s != S.Dying && s != S.Dead && lureGlow < 0.98f);
            float pulse = 1f + 0.12f * Mathf.Sin(aliveT * 8f) * lureGlow;
            lure.localScale = Vector3.one * (0.95f * pulse * (1f + flash * 0.3f));
            var warm = new Color(1f, 0.85f, 0.45f);
            var dim = new Color(0.1f, 0.16f, 0.28f);
            lureMat.SetColor("_Color", Color.Lerp(dim, warm, lureGlow));
            lureMat.SetFloat("_Emission", Mathf.Lerp(0.1f, 1.3f, lureGlow));
            haloT.position = lurePos;
            haloT.rotation = g.Cam.transform.rotation;
            haloT.localScale = Vector3.one * Mathf.Lerp(1.2f, 4.2f, lureGlow) * (1f + 0.1f * Mathf.Sin(aliveT * 6f));
            haloMat.SetColor("_TintColor", Color.Lerp(new Color(0.35f, 0.5f, 0.75f), new Color(1f, 0.9f, 0.55f), lureGlow) * Mathf.Lerp(0.25f, 0.8f, lureGlow));
            auraT.rotation = g.Cam.transform.rotation;

            if (s != S.Dying && s != S.Dead)
            {
                bodyMat.SetFloat("_Emission", flash * 0.6f);
            }

            var p0 = new Vector3(0f, 4.9f, 13.0f) + root.position;
            var p1 = new Vector3(0f, 6.9f, 12.0f) + root.position;
            for (int i = 0; i < 14; i++)
            {
                float u = i / 13f;
                var a = Vector3.Lerp(p0, p1, u); var b = Vector3.Lerp(p1, lurePos, u);
                stalk.SetPosition(i, Vector3.Lerp(a, b, u));
            }
        }

        // ---------- attacks ----------
        void SpawnWave()
        {
            waveNo++;
            float spd = 2.1f + 0.45f * phase;
            const float r0 = 11.0f;
            float y0 = 2.0f + Random.value * 0.5f;

            void One(OrbKind k, float az1)
            {
                var o = g.SpawnPath(k, r0, 0f, az1, y0, 0.9f + Random.value * 1.5f, spd, 0f);
                if (o != null) o.Life = 20f;
            }
            void Fan(int n, System.Func<int, OrbKind> kindOf, float spread)
            {
                for (int i = 0; i < n; i++)
                    One(kindOf(i), n == 1 ? 0f : Mathf.Lerp(-spread, spread, i / (float)(n - 1)));
            }

            if (phase == 1)
            {
                Fan(3 + (waveNo % 2), i => OrbKind.Murk, 0.5f);
                if (waveNo % 3 == 0) One(OrbKind.Jelly, (Random.value < 0.5f ? -1f : 1f) * 0.9f);
            }
            else if (phase == 2)
            {
                if (waveNo % 2 == 0) Fan(5, i => i == 2 ? OrbKind.Shield : OrbKind.Murk, 0.6f);
                else Fan(4, i => OrbKind.Murk, 0.85f);
                if (waveNo % 4 == 0) One(OrbKind.Jelly, (Random.value < 0.5f ? -1f : 1f) * 0.9f);
            }
            else
            {
                if (waveNo % 2 == 0) Fan(5, i => (i == 1 || i == 3) ? OrbKind.Splitter : OrbKind.Murk, 0.65f);
                else Fan(7, i => i == 3 ? OrbKind.Shield : OrbKind.Murk, 0.95f);
                if (waveNo % 4 == 0) One(OrbKind.Jelly, (Random.value < 0.5f ? -1f : 1f) * 0.9f);
            }
        }
    }
}
