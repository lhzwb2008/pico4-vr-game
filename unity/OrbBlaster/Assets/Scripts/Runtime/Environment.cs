// The hand-drawn cartoon sea: sky dome with a rippling surface, sandy dunes with caustics, outlined rocks,
// coral that regains its colour as you play (_OB_Bloom), swaying kelp, fish schools, jellyfish and bubbles.
// Static scenery is merged per material, fish are GPU-instanced, so the scene stays around 20 draw calls.
using System.Collections.Generic;
using UnityEngine;

namespace OrbBlaster
{
    public static class Glow
    {
        static Texture2D soft, bubble, star;

        static Texture2D Make(int n, System.Func<float, float, float> f)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    byte v = (byte)(Mathf.Clamp01(f(dx, dy)) * 255f);
                    px[y * n + x] = new Color32(v, v, v, v);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Soft across the width, uniform along the length: for laser-like beams on LineRenderers.</summary>
        public static Texture2D BeamTex => beam != null ? beam : (beam = Make(32, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(y)), 1.5f)));
        static Texture2D beam;

        public static Texture2D SoftTex => soft != null ? soft : (soft = Make(64, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2.2f)));
        /// <summary>Cartoon bubble: bright ring with a highlight.</summary>
        public static Texture2D BubbleTex => bubble != null ? bubble : (bubble = Make(64, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.12f);
            float hl = Mathf.Clamp01(1f - Mathf.Sqrt((x + 0.35f) * (x + 0.35f) + (y - 0.35f) * (y - 0.35f)) / 0.2f);
            return Mathf.Max(ring, hl) + (d < 0.8f ? 0.12f : 0f);
        }));
        /// <summary>Four-point sparkle used for "light flower" hit bursts.</summary>
        public static Texture2D StarTex => star != null ? star : (star = Make(64, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Abs(x) * Mathf.Abs(y);
            float rays = Mathf.Clamp01(1f - (Mathf.Min(Mathf.Abs(x), Mathf.Abs(y)) * 9f + d * 0.6f));
            return Mathf.Max(rays, Mathf.Pow(Mathf.Clamp01(1f - d * 2.2f), 1.5f)) * Mathf.Clamp01(1.2f - d) - a * 0.2f;
        }));

        /// <summary>Additive soft material tinted with the given colour.</summary>
        public static Material Halo(Color c, float strength = 0.5f, Texture2D tex = null)
        {
            var m = new Material(Resources.Load<Material>("OB_Particle")) { mainTexture = tex ?? SoftTex };
            m.SetColor("_TintColor", new Color(c.r, c.g, c.b, 1f) * strength);
            return m;
        }

        public static Material Toon(Color c, bool outline, float emission = 0f, float revive = 0f)
        {
            var m = new Material(Resources.Load<Material>(outline ? "OB_ToonOutline" : "OB_Toon"));
            m.SetColor("_Color", c);
            m.SetFloat("_Emission", emission);
            m.SetFloat("_Revive", revive);
            return m;
        }
    }

    public sealed class Environment
    {
        readonly Camera cam;
        readonly Transform root, sky;
        readonly Material skyMat, seabedMat, rockMat, coralMat, kelpMat, petalMat, pearlOn, pearlOff, shaftMat, jellyMat, fishMat;
        readonly MeshFilter seabedMf, rockMf, coralMf, kelpMf;
        readonly ParticleSystem snow, bubbles;
        readonly MeshRenderer[] pearlRends = new MeshRenderer[5];
        readonly Transform petals;
        readonly List<Transform> jellies = new List<Transform>();
        readonly List<Vector3> jellyHome = new List<Vector3>();
        Palette pal;

        // fish schools (instanced)
        Mesh fishMesh;
        readonly Matrix4x4[] fishMx = new Matrix4x4[40];
        readonly Vector4[] fishCol = new Vector4[40];
        readonly float[] fishR = new float[40], fishY = new float[40], fishPh = new float[40], fishSp = new float[40], fishS = new float[40];
        MaterialPropertyBlock fishProps;

        public Environment(Camera cam)
        {
            this.cam = cam;
            root = new GameObject("Environment").transform;

            sky = Child("SkyDome", MeshFactory.Sphere(48f, 24, 32), skyMat = new Material(Resources.Load<Material>("OB_Sky"))).transform;
            seabedMf = Child("Seabed", null, seabedMat = new Material(Resources.Load<Material>("OB_Seabed"))).GetComponent<MeshFilter>();
            rockMf = Child("Rocks", null, rockMat = Glow.Toon(Color.white, true)).GetComponent<MeshFilter>();
            rockMat.SetFloat("_OutlineWidth", 0.03f);
            rockMat.SetFloat("_Mottle", 0.3f);
            coralMf = Child("Corals", null, coralMat = Glow.Toon(Color.white, true, 0.0f, 1f)).GetComponent<MeshFilter>();
            coralMat.SetFloat("_OutlineWidth", 0.012f);
            kelpMf = Child("Kelp", null, kelpMat = Glow.Toon(Color.white, false, 0.05f, 1f)).GetComponent<MeshFilter>();
            kelpMat.SetFloat("_SwayMode", 1f); kelpMat.SetFloat("_SwayAmp", 0.35f); kelpMat.SetFloat("_SwayFreq", 0.9f);
            kelpMat.SetColor("_RimColor", new Color(0.9f, 1f, 0.9f, 0.35f));

            // The Beacon: an anemone of petals around the player's feet with five energy pearls.
            petalMat = Glow.Toon(Color.white, true, 0.15f);
            petalMat.SetFloat("_OutlineWidth", 0.008f);
            petalMat.SetFloat("_SwayMode", 1f); petalMat.SetFloat("_SwayAmp", 0.05f); petalMat.SetFloat("_SwayFreq", 1.6f);
            petals = Child("BeaconPetals", MakePetals(), petalMat).transform;
            pearlOn = Glow.Toon(Color.white, true, 0.9f);
            pearlOn.SetFloat("_OutlineWidth", 0.006f);
            pearlOff = Glow.Toon(new Color(0.35f, 0.4f, 0.5f), true, 0f);
            pearlOff.SetFloat("_OutlineWidth", 0.006f);
            var pearlMesh = MeshFactory.Sphere(0.5f, 10, 14);
            for (int i = 0; i < 5; i++)
            {
                var p = Child("Pearl" + i, pearlMesh, pearlOn);
                float a = (i / 5f) * Mathf.PI * 2f + Mathf.PI / 5f;
                p.transform.position = new Vector3(Mathf.Sin(a) * 0.62f, 0.16f, Mathf.Cos(a) * 0.62f);
                p.transform.localScale = Vector3.one * 0.12f;
                pearlRends[i] = p.GetComponent<MeshRenderer>();
            }

            // Light shafts.
            shaftMat = new Material(Resources.Load<Material>("OB_Particle")) { mainTexture = Glow.SoftTex };
            Child("Shafts", MakeShaftMesh(), shaftMat);

            // Jellyfish drifting in the distance (soap-bubble bells).
            jellyMat = new Material(Resources.Load<Material>("OB_Bubble"));
            for (int i = 0; i < 7; i++)
            {
                var j = Child("BgJelly" + i, MeshFactory.JellyB(i, new Color32(255, 255, 255, 255)).ToMesh("Jelly"), jellyMat).transform;
                float a = (i / 7f) * Mathf.PI * 2f + 0.4f;
                float r = 8.5f + (i % 3) * 2.8f;
                var home = new Vector3(Mathf.Sin(a) * r, 3.2f + (i % 4) * 1.2f, Mathf.Cos(a) * r);
                j.position = home;
                j.localScale = Vector3.one * (1.0f + (i % 3) * 0.55f);
                jellies.Add(j); jellyHome.Add(home);
            }

            snow = MakeParticles("MarineSnow", 280, 22f, Glow.SoftTex, 0.55f, new Vector3(26f, 8f, 26f), new Vector3(0f, 4f, 0f),
                                 new Vector2(0.02f, 0.06f), new Vector2(0.02f, 0.12f), 16f);
            bubbles = MakeParticles("Bubbles", 90, 6f, Glow.BubbleTex, 0.9f, new Vector3(18f, 0.2f, 18f), new Vector3(0f, 0.2f, 0f),
                                    new Vector2(0.05f, 0.14f), new Vector2(0.35f, 0.7f), 12f);

            // Fish.
            fishMat = new Material(Resources.Load<Material>("OB_Toon")) { enableInstancing = true };
            fishMat.SetFloat("_Face", 3f); fishMat.SetFloat("_SwayMode", 2f); fishMat.SetFloat("_SwayAmp", 0.09f); fishMat.SetFloat("_SwayFreq", 9f);
            fishMat.SetColor("_RimColor", new Color(1f, 1f, 1f, 0.5f));
            fishMesh = MeshFactory.Fish(new Color32(255, 255, 255, 255), new Color32(235, 245, 255, 255));
            fishProps = new MaterialPropertyBlock();
            var rnd = new System.Random(5);
            for (int i = 0; i < fishMx.Length; i++)
            {
                bool big = i >= 28;
                fishR[i] = big ? 7.5f + (float)rnd.NextDouble() * 1.5f : 5.2f + (float)rnd.NextDouble() * 1.6f;
                fishY[i] = big ? 3.4f + (float)rnd.NextDouble() * 1.2f : 2.4f + (float)rnd.NextDouble() * 1.4f;
                fishPh[i] = big ? (float)rnd.NextDouble() * 0.6f + 3f : (float)rnd.NextDouble() * 0.9f;
                fishSp[i] = big ? -0.07f : 0.11f;
                fishS[i] = big ? 0.55f + (float)rnd.NextDouble() * 0.15f : 0.26f + (float)rnd.NextDouble() * 0.1f;
            }
        }

        GameObject Child(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var mf = go.AddComponent<MeshFilter>();
            if (mesh != null) mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        ParticleSystem MakeParticles(string name, int max, float rate, Texture2D tex, float strength, Vector3 box, Vector3 pos,
                                     Vector2 size, Vector2 rise, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.maxParticles = max;
            main.startLifetime = life; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            vel.y = new ParticleSystem.MinMaxCurve(rise.x, rise.y);
            vel.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow.Halo(Color.white, strength, tex);
            ps.Play();
            return ps;
        }

        // ---------- palette ----------
        public void Apply(Palette p, int seed)
        {
            pal = p;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = p.SkyDeep;
            Shader.SetGlobalVector("_OB_LightDir", new Vector4(0.35f, 0.85f, -0.4f, 0f).normalized);
            Shader.SetGlobalColor("_OB_LightCol", p.Light);
            Shader.SetGlobalColor("_OB_SkyAmb", p.AmbSky);
            Shader.SetGlobalColor("_OB_GroundAmb", p.AmbGround);
            Shader.SetGlobalColor("_OB_FogCol", p.Fog);
            Shader.SetGlobalVector("_OB_FogParams", new Vector4(p.FogNear, p.FogFar, p.FogMax, 0f));
            RenderSettings.fogColor = Color.black; // only legacy additive particles use built-in fog; they fade to black
            RenderSettings.fogStartDistance = p.FogNear; RenderSettings.fogEndDistance = p.FogFar + 6f;

            skyMat.SetColor("_TopCol", p.SkyTop); skyMat.SetColor("_MidCol", p.SkyMid); skyMat.SetColor("_DeepCol", p.SkyDeep);
            skyMat.SetColor("_SunCol", p.Sun); skyMat.SetFloat("_RayStrength", p.Rays);
            seabedMat.SetColor("_Color", p.Sand * 0.86f);
            seabedMat.SetColor("_ShadeColor", Color.Lerp(p.AmbGround, p.SkyMid, 0.6f));
            seabedMat.SetColor("_CausticCol", Color.Lerp(p.Sun, Color.white, 0.3f));
            seabedMat.SetFloat("_Caustic", p.Caustic * 0.55f);
            seabedMat.SetFloat("_Pool", 0.12f);
            seabedMat.SetColor("_PoolCol", p.Accent);

            var shade = Color.Lerp(p.AmbGround, p.SkyMid, 0.5f);
            foreach (var m in new[] { rockMat, coralMat, kelpMat, petalMat, pearlOn, pearlOff })
            {
                m.SetColor("_ShadeColor", Color.Lerp(shade, Color.white, 0.25f));
                m.SetColor("_OutlineColor", Color.Lerp(p.SkyDeep, Color.black, 0.45f));
            }
            rockMat.SetColor("_RimColor", new Color(p.SkyTop.r, p.SkyTop.g, p.SkyTop.b, 0.35f));
            coralMat.SetColor("_RimColor", new Color(1f, 1f, 1f, 0.25f));
            petalMat.SetColor("_Color", Color.Lerp(p.CoralA, Color.white, 0.25f));
            petalMat.SetColor("_RimColor", new Color(p.Glow.r, p.Glow.g, p.Glow.b, 0.7f));
            pearlOn.SetColor("_Color", Color.Lerp(p.Accent, Color.white, 0.4f));
            shaftMat.SetColor("_TintColor", new Color(p.Sun.r, p.Sun.g, p.Sun.b, 1f) * (0.12f + p.Rays * 0.3f));
            jellyMat.SetColor("_Color", Color.Lerp(p.Accent2, p.CoralA, 0.35f));
            var sm = snow.main; sm.startColor = new Color(p.Plankton.r, p.Plankton.g, p.Plankton.b, 0.7f);
            var bm = bubbles.main; bm.startColor = new Color(1f, 1f, 1f, 0.8f);

            seabedMf.sharedMesh = MeshFactory.Dunes(34f, 90, new Color32(255, 255, 255, 255), seed);
            rockMf.sharedMesh = MakeRocks(p, seed);
            coralMf.sharedMesh = MakeCorals(p, seed);
            kelpMf.sharedMesh = MakeKelp(p, seed);

            var rnd = new System.Random(seed);
            for (int i = 0; i < fishCol.Length; i++)
            {
                Color c = i >= 28 ? Color.Lerp(p.Accent2, Color.white, 0.2f) : (i % 3 == 0 ? p.CoralB : Color.Lerp(p.CoralB, p.Glow, 0.5f));
                fishCol[i] = c;
            }
            fishProps.SetVectorArray("_Color", fishCol);
            SetEnergy(5);
        }

        public void SetBloom(float b) { Shader.SetGlobalFloat("_OB_Bloom", Mathf.Clamp01(b)); }

        public void SetEnergy(int e)
        {
            for (int i = 0; i < 5; i++) pearlRends[i].sharedMaterial = i < e ? pearlOn : pearlOff;
        }

        public void Tick(float dt, float t, float beatPulse)
        {
            sky.position = cam.transform.position;
            petals.localScale = Vector3.one * (1f + beatPulse * 0.04f);
            for (int i = 0; i < jellies.Count; i++)
            {
                var h = jellyHome[i];
                float bob = Mathf.Sin(t * 0.55f + i * 1.7f);
                jellies[i].position = h + new Vector3(Mathf.Sin(t * 0.13f + i) * 1.2f, bob * 0.7f, Mathf.Cos(t * 0.11f + i) * 1.2f);
                float pulse = 1f + Mathf.Sin(t * 1.3f + i) * 0.08f;
                float s = 1.0f + (i % 3) * 0.55f;
                jellies[i].localScale = new Vector3(s * (2f - pulse), s * pulse, s * (2f - pulse));
            }
            // fish: two schools circling in opposite directions with gentle bobbing
            for (int i = 0; i < fishMx.Length; i++)
            {
                float a = t * fishSp[i] + fishPh[i];
                float r = fishR[i] + Mathf.Sin(t * 0.3f + i) * 0.4f;
                var pos = new Vector3(Mathf.Sin(a) * r, fishY[i] + Mathf.Sin(t * 0.8f + i * 0.7f) * 0.25f, Mathf.Cos(a) * r);
                var fwd = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * Mathf.Sign(fishSp[i]);
                fishMx[i] = Matrix4x4.TRS(pos, Quaternion.LookRotation(fwd), Vector3.one * fishS[i]);
            }
            Graphics.DrawMeshInstanced(fishMesh, 0, fishMat, fishMx, fishMx.Length, fishProps,
                                       UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }

        // ---------- procedural scenery ----------
        static Mesh MakeShaftMesh()
        {
            var b = new MeshBuilder();
            var rnd = new System.Random(77);
            for (int i = 0; i < 8; i++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2f), r = 4.5f + (float)rnd.NextDouble() * 10f;
                var top = new Vector3(Mathf.Sin(a) * r + 3f, 16f, Mathf.Cos(a) * r + 2f);
                var bot = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                var side = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * (0.5f + (float)rnd.NextDouble() * 0.7f);
                var top0 = new Color32(255, 255, 255, 90); var bot0 = new Color32(255, 255, 255, 0);
                int k0 = b.Add(top - side * 1.5f, Vector3.up, top0, new Vector2(0.5f, 0.5f));
                int k1 = b.Add(top + side * 1.5f, Vector3.up, top0, new Vector2(0.5f, 0.5f));
                int k2 = b.Add(bot + side, Vector3.up, bot0, new Vector2(0.5f, 0.5f));
                int k3 = b.Add(bot - side, Vector3.up, bot0, new Vector2(0.5f, 0.5f));
                b.Quad(k0, k1, k2, k3); b.Quad(k0, k3, k2, k1);
            }
            var m = b.ToMesh("Shafts");
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 60f);
            return m;
        }

        static Mesh MakePetals()
        {
            var b = new MeshBuilder();
            const int n = 14;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var pts = new Vector3[5];
                for (int k = 0; k < 5; k++)
                {
                    float u = k / 4f;
                    pts[k] = dir * (0.8f + u * 0.35f) + Vector3.up * (Mathf.Sin(u * Mathf.PI * 0.8f) * 0.32f);
                }
                MeshFactory.Tube(b, pts, 0.07f, 0.035f, 7, new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 120));
            }
            return b.ToMesh("Petals");
        }

        static Color32 Col(Color c, float mul = 1f, byte a = 255) => new Color32((byte)(Mathf.Clamp01(c.r * mul) * 255), (byte)(Mathf.Clamp01(c.g * mul) * 255), (byte)(Mathf.Clamp01(c.b * mul) * 255), a);

        static float GroundY(float x, float z, int seed)
        {
            // matches MeshFactory.Dunes so props sit on the sand
            float o = seed * 13.1f, d = Mathf.Sqrt(x * x + z * z);
            float h = (Mathf.PerlinNoise(x * 0.12f + o, z * 0.12f + o) - 0.45f) * 1.4f + (Mathf.PerlinNoise(x * 0.3f, z * 0.3f) - 0.5f) * 0.06f;
            h *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.2f, 7f, d));
            h += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16f, 34f, d)) * 3.5f;
            return h;
        }

        static Mesh MakeRocks(Palette p, int seed)
        {
            var b = new MeshBuilder();
            var rnd = new System.Random(seed * 3 + 1);
            for (int i = 0; i < 34; i++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2.0);
                bool far = i >= 22;
                float r = far ? 17f + (float)rnd.NextDouble() * 9f : 4.6f + (float)rnd.NextDouble() * 9f;
                if (!far && Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 0f)) < 28f && r < 7f) r += 3f; // keep the front clear
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                float s = far ? 2.5f + (float)rnd.NextDouble() * 4f : 0.5f + (float)rnd.NextDouble() * 1.3f;
                var rock = MeshFactory.RockB(seed * 100 + i, Col(Color.Lerp(p.Rock, p.SkyMid, (float)rnd.NextDouble() * 0.25f)));
                var m = Matrix4x4.TRS(new Vector3(x, GroundY(x, z, seed) - 0.05f * s, z), Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f),
                                      new Vector3(s * (1f + (float)rnd.NextDouble() * 0.6f), s * (0.6f + (float)rnd.NextDouble() * 0.5f), s));
                b.Append(rock, m);
            }
            return b.ToMesh("Rocks");
        }

        static Mesh MakeCorals(Palette p, int seed)
        {
            var b = new MeshBuilder();
            var rnd = new System.Random(seed * 7 + 2);
            Color[] cols = { p.CoralA, p.CoralB, p.CoralC };
            var ball = MeshFactory.SphereB(0.5f, 8, 12);
            for (int n = 0; n < 40; n++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2.0), r = 3.4f + (float)rnd.NextDouble() * 10f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 0f)) < 22f && r < 6.5f) r += 2.5f;
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r, gy = GroundY(x, z, seed);
                var c = cols[rnd.Next(cols.Length)];
                int kind = rnd.Next(3);
                if (kind == 0)
                {
                    // branching coral with glowing round tips
                    int branches = 3 + rnd.Next(4);
                    for (int k = 0; k < branches; k++)
                    {
                        float h = 0.35f + (float)rnd.NextDouble() * 0.7f;
                        var o = new Vector3(x + (float)(rnd.NextDouble() - 0.5) * 0.35f, gy, z + (float)(rnd.NextDouble() - 0.5) * 0.35f);
                        var lean = new Vector3((float)(rnd.NextDouble() - 0.5) * 0.5f, 0f, (float)(rnd.NextDouble() - 0.5) * 0.5f);
                        var pts = new Vector3[5];
                        for (int i = 0; i < 5; i++) { float u = i / 4f; pts[i] = o + lean * (u * u) + Vector3.up * (h * u); }
                        MeshFactory.Tube(b, pts, 0.06f, 0.035f, 7, Col(c, 0.75f), Col(c));
                        b.Append(ball, Matrix4x4.TRS(pts[4], Quaternion.identity, Vector3.one * 0.12f), Col(Color.Lerp(c, p.Glow, 0.35f), 1f, 90));
                    }
                }
                else if (kind == 1)
                {
                    // round brain coral
                    float s = 0.4f + (float)rnd.NextDouble() * 0.45f;
                    b.Append(ball, Matrix4x4.TRS(new Vector3(x, gy + s * 0.25f, z), Quaternion.identity, new Vector3(s, s * 0.7f, s)), Col(c));
                }
                else
                {
                    // tube sponges in a cluster
                    int tubes = 3 + rnd.Next(3);
                    for (int k = 0; k < tubes; k++)
                    {
                        float h = 0.3f + (float)rnd.NextDouble() * 0.55f;
                        var o = new Vector3(x + (float)(rnd.NextDouble() - 0.5) * 0.4f, gy, z + (float)(rnd.NextDouble() - 0.5) * 0.4f);
                        MeshFactory.Tube(b, new[] { o, o + Vector3.up * h * 0.5f, o + Vector3.up * h }, 0.08f, 0.1f, 8, Col(c, 0.75f), Col(c, 1.05f, 200));
                    }
                }
            }
            return b.ToMesh("Corals");
        }

        static Mesh MakeKelp(Palette p, int seed)
        {
            var b = new MeshBuilder();
            var rnd = new System.Random(seed * 11 + 3);
            for (int n = 0; n < 26; n++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2.0), r = 6.5f + (float)rnd.NextDouble() * 11f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 0f)) < 40f && r < 11f) r += 5f; // keep the play area in front open
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                int blades = 2 + rnd.Next(3);
                for (int k = 0; k < blades; k++)
                {
                    var o = new Vector3(x + (float)(rnd.NextDouble() - 0.5) * 0.5f, GroundY(x, z, seed), z + (float)(rnd.NextDouble() - 0.5) * 0.5f);
                    float h = 1.2f + (float)rnd.NextDouble() * 2.2f;
                    MeshFactory.Ribbon(b, o, h, 0.16f + (float)rnd.NextDouble() * 0.08f, (float)rnd.NextDouble() * 3f,
                                       Col(p.Kelp, 0.65f), Col(Color.Lerp(p.Kelp, p.Glow, 0.25f)), 10);
                }
            }
            return b.ToMesh("Kelp");
        }
    }
}
