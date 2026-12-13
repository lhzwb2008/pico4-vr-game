// Level 3: the Lonely Angler (孤独的鮟鱇). It is not an enemy. Its little lantern has gone dark; rest your light on the
// lantern and it warms up, its face softens, and at the end it becomes a gentle whale of light.
using UnityEngine;

namespace OrbBlaster
{
    public sealed class Boss
    {
        enum S { Idle, Intro, Watch, Dying, Dead }

        readonly OrbBlasterGame g;
        readonly Transform root, lure, haloT, auraT;
        readonly Material bodyMat, lureMat, haloMat, auraMat, teethMat, stalkMat;
        readonly LineRenderer stalk;
        readonly GameObject teeth;

        static readonly Vector3 BodyPos = new Vector3(0f, 2.5f, 14.8f);
        static readonly Vector3 LureBase = new Vector3(0f, 4.2f, 10.4f);

        S s = S.Idle;
        float sT, aliveT, warmth, warmthShown, pulseT;
        int milestone;
        Vector3 lurePos = LureBase;

        public bool Active => s != S.Idle;
        public float Warmth => warmth;
        public bool Finished => s == S.Dead || s == S.Dying;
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

            lureMat = new Material(Resources.Load<Material>("OB_Lure"));
            lure = Part("Lure", ico, lureMat, LureBase, Vector3.one * 0.95f);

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
            var b = new MeshBuilder();
            void Tooth(Vector3 p, float dirY, float w, float h)
            {
                var c = new Color32(250, 246, 235, 255);
                int k0 = b.Add(p + new Vector3(-w, 0, -w), Vector3.up, c, Vector2.zero), k1 = b.Add(p + new Vector3(w, 0, -w), Vector3.up, c, Vector2.zero);
                int k2 = b.Add(p + new Vector3(w, 0, w), Vector3.up, c, Vector2.zero), k3 = b.Add(p + new Vector3(-w, 0, w), Vector3.up, c, Vector2.zero);
                int k4 = b.Add(p + new Vector3(0, dirY * h, 0), Vector3.up, c, Vector2.zero);
                b.Tri(k0, k1, k4); b.Tri(k1, k2, k4); b.Tri(k2, k3, k4); b.Tri(k3, k0, k4);
            }
            // Small, rounded-looking teeth: a shy smile rather than a threat.
            for (int i = 0; i < 9; i++)
            {
                float x = Mathf.Lerp(-2.2f, 2.2f, i / 8f);
                Tooth(new Vector3(x, 2.4f, 11.78f - 0.35f * (1f - (x / 2.5f) * (x / 2.5f))), -1f, 0.15f, 0.32f);
            }
            var m = b.ToMesh("Teeth");
            return m;
        }

        // ---------- lifecycle ----------
        public void Begin()
        {
            root.gameObject.SetActive(true);
            warmth = warmthShown = 0f; aliveT = 0f; milestone = 0; pulseT = 0f;
            bodyMat.SetColor("_Color", new Color(0.26f, 0.32f, 0.58f, 1f));
            bodyMat.SetFloat("_Emission", 0f);
            bodyMat.SetFloat("_Face", 4f); // sleepy, a little sad
            teeth.SetActive(true);
            teethMat.color = Color.white;
            auraT.localScale = Vector3.zero;
            lure.gameObject.SetActive(true);
            root.position = new Vector3(0f, -4f, 3f);
            s = S.Intro; sT = 0f;
            g.SetBossBar(0f);
        }

        public void End()
        {
            s = S.Idle;
            root.gameObject.SetActive(false);
        }

        /// <summary>Does a light ray rest on the lantern? (generous radius so a gentle aim is enough)</summary>
        public bool RayLure(Ray ray, float slop, out float t)
        {
            t = 0f;
            if (s != S.Watch) return false;
            var oc = lurePos - ray.origin;
            float along = Vector3.Dot(oc, ray.direction);
            if (along < 0.5f) return false;
            float perp = (oc - ray.direction * along).magnitude;
            t = along;
            return perp < 0.5f * slop + along * 0.03f;
        }

        /// <summary>Called every frame the light rests on the lantern; ~22 seconds of light warms it fully.</summary>
        public void Warm(float dt) { AddWarmth(dt / 22f); pulseT = 0.2f; }

        /// <summary>A pulse of light landed on the lantern: it brightens for a moment.</summary>
        public void Pulse() { pulseT = 0.35f; }

        public void AddWarmth(float amount)
        {
            if (s != S.Watch) return;
            warmth = Mathf.Min(1f, warmth + amount);
            g.SetBossBar(warmth);
            if (milestone < 1 && warmth >= 0.33f) { milestone = 1; g.Toast("它的小灯亮了一点点。 Its little lantern is warming up."); g.PlaySfx(g.Sound.Heal); }
            else if (milestone < 2 && warmth >= 0.66f) { milestone = 2; g.Toast("它好像在微笑了。 It seems to be smiling."); g.PlaySfx(g.Sound.Heal); }
            if (warmth >= 1f) Finish();
        }

        void Finish()
        {
            s = S.Dying; sT = 0f;
            g.ClearCreatures();
            g.PlaySfx(g.Sound.Defeat);
            g.Burst(lurePos, new Color(1f, 0.95f, 0.7f), 90);
        }

        // ---------- per frame ----------
        public void Tick(float dt, float t)
        {
            if (s == S.Idle) return;
            sT += dt; aliveT += dt;
            pulseT = Mathf.Max(0f, pulseT - dt);
            warmthShown = Mathf.MoveTowards(warmthShown, warmth, dt * 0.4f);
            float w = warmthShown;

            float bob = Mathf.Sin(aliveT * 0.5f) * 0.2f;
            if (s == S.Watch) root.position = new Vector3(0f, bob, 0f);

            switch (s)
            {
                case S.Intro:
                {
                    float u = Mathf.Clamp01(sT / 5f);
                    float e = u * u * (3f - 2f * u);
                    root.position = Vector3.Lerp(new Vector3(0f, -4f, 3f), Vector3.zero, e);
                    if (sT >= 5.5f) { s = S.Watch; sT = 0f; g.Toast("它在看着你。往它的小灯送一团团光吧。 It is watching you. Send pulses of light to its lantern."); }
                    break;
                }
                case S.Dying:
                {
                    float u = Mathf.Clamp01(sT / 6.5f);
                    bodyMat.SetColor("_Color", Color.Lerp(new Color(0.5f, 0.85f, 0.9f), new Color(0.65f, 0.98f, 1f), u));
                    bodyMat.SetFloat("_Emission", 0.45f + u * 0.45f);
                    bodyMat.SetFloat("_Face", 2f);
                    teethMat.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - u * 2f));
                    root.position = new Vector3(0f, bob + u * 2.5f, u * 3f);
                    auraT.localScale = Vector3.one * (u * 24f);
                    auraMat.SetColor("_TintColor", new Color(0.4f, 1f, 0.9f, 1f) * (0.5f * u));
                    if (Random.value < dt * 9f)
                        g.Burst(BodyPos + new Vector3(Random.Range(-4f, 4f), Random.Range(-1.5f, 2.5f), Random.Range(-3f, 3f)), new Color(0.6f, 1f, 0.95f), 10);
                    if (sT >= 6.5f) { s = S.Dead; g.OnBossDefeated(); }
                    break;
                }
                case S.Dead:
                    root.position += new Vector3(0f, dt * 0.15f, dt * 0.4f);
                    break;
            }

            // The body brightens and relaxes with the lantern's warmth.
            if (s == S.Watch || s == S.Intro)
            {
                bodyMat.SetColor("_Color", Color.Lerp(new Color(0.26f, 0.32f, 0.58f), new Color(0.45f, 0.78f, 0.88f), w));
                bodyMat.SetFloat("_Emission", w * 0.4f);
                bodyMat.SetFloat("_Face", w > 0.5f ? 2f : 4f);
                teethMat.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - (w - 0.3f) * 2f));
            }

            // Lantern and stalk.
            lurePos = LureBase + root.position + new Vector3(Mathf.Sin(aliveT * 0.45f) * 0.5f, Mathf.Sin(aliveT * 0.9f) * 0.12f, 0f);
            lure.position = lurePos;
            float glowAmt = Mathf.Clamp01(0.18f + 0.82f * w + (pulseT > 0f ? 0.15f : 0f)) * (s == S.Dying ? Mathf.Clamp01(1f - sT / 6.5f) + 0.4f : 1f);
            float breathe = 1f + 0.08f * Mathf.Sin(aliveT * (1.2f + w * 2f));
            lure.localScale = Vector3.one * (0.95f * breathe);
            var warm = new Color(1f, 0.85f, 0.45f);
            var dim = new Color(0.16f, 0.22f, 0.36f);
            lureMat.SetColor("_Color", Color.Lerp(dim, warm, glowAmt));
            lureMat.SetFloat("_Emission", Mathf.Lerp(0.05f, 1.3f, glowAmt));
            haloT.position = lurePos;
            haloT.rotation = g.Cam.transform.rotation;
            haloT.localScale = Vector3.one * Mathf.Lerp(1.6f, 5.2f, glowAmt) * breathe;
            haloMat.SetColor("_TintColor", Color.Lerp(new Color(0.35f, 0.5f, 0.75f), new Color(1f, 0.9f, 0.55f), glowAmt) * Mathf.Lerp(0.3f, 0.85f, glowAmt));
            auraT.rotation = g.Cam.transform.rotation;

            var p0 = new Vector3(0f, 4.9f, 13.0f) + root.position;
            var p1 = new Vector3(0f, 6.9f, 12.0f) + root.position;
            for (int i = 0; i < 14; i++)
            {
                float u = i / 13f;
                var a = Vector3.Lerp(p0, p1, u); var b = Vector3.Lerp(p1, lurePos, u);
                stalk.SetPosition(i, Vector3.Lerp(a, b, u));
            }
        }
    }
}
