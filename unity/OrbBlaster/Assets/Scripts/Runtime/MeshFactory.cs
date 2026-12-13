// Procedural meshes for the hand-drawn cartoon sea. Smooth normals everywhere so inverted-hull outlines have no gaps.
// GameObject.CreatePrimitive is avoided: it adds colliders, and the physics module is stripped from WebGL builds.
using System.Collections.Generic;
using UnityEngine;

namespace OrbBlaster
{
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Color32> C = new List<Color32>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> T = new List<int>();

        public int Add(Vector3 v, Vector3 n, Color32 c, Vector2 uv) { V.Add(v); N.Add(n); C.Add(c); UV.Add(uv); return V.Count - 1; }
        public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>Append another builder's geometry, transformed.</summary>
        public void Append(MeshBuilder o, Matrix4x4 m, Color32? tint = null)
        {
            int k = V.Count;
            for (int i = 0; i < o.V.Count; i++)
            {
                V.Add(m.MultiplyPoint3x4(o.V[i]));
                N.Add(m.MultiplyVector(o.N[i]).normalized);
                var c = o.C[i];
                if (tint.HasValue) { var t = tint.Value; c = new Color32((byte)(c.r * t.r / 255), (byte)(c.g * t.g / 255), (byte)(c.b * t.b / 255), (byte)(c.a * t.a / 255)); }
                C.Add(c);
                UV.Add(o.UV[i]);
            }
            for (int i = 0; i < o.T.Count; i++) T.Add(o.T[i] + k);
        }

        public Mesh ToMesh(string name, bool recalcNormals = false)
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(V); m.SetColors(C); m.SetUVs(0, UV); m.SetTriangles(T, 0);
            if (recalcNormals) m.RecalculateNormals(); else m.SetNormals(N);
            m.RecalculateBounds();
            return m;
        }
    }

    public static class MeshFactory
    {
        static readonly Color32 White = new Color32(255, 255, 255, 255);

        /// <summary>UV sphere with smooth normals. Faces +Z (front) for procedural faces.</summary>
        public static MeshBuilder SphereB(float radius, int lat = 14, int lon = 20, Vector3? squash = null)
        {
            var b = new MeshBuilder();
            var s = squash ?? Vector3.one;
            for (int y = 0; y <= lat; y++)
            {
                float v = y / (float)lat, th = v * Mathf.PI;
                for (int x = 0; x <= lon; x++)
                {
                    float u = x / (float)lon, ph = u * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Cos(ph));
                    var p = Vector3.Scale(n * radius, s);
                    var nn = new Vector3(n.x / s.x, n.y / s.y, n.z / s.z).normalized;
                    b.Add(p, nn, White, new Vector2(u, 1f - v));
                }
            }
            int row = lon + 1;
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * row + x, c = a + row;
                    b.Quad(a, c, c + 1, a + 1); // clockwise seen from outside
                }
            return b;
        }
        public static Mesh Sphere(float radius, int lat = 14, int lon = 20) => SphereB(radius, lat, lon).ToMesh("Sphere");

        /// <summary>Kept for older callers.</summary>
        public static Mesh IcoSphere(float radius) => Sphere(radius);

        /// <summary>Surface of revolution around +Z. profile: (z, radius) pairs from tail to nose.</summary>
        public static MeshBuilder LatheZ(Vector2[] profile, int seg, Color32 col, float flatten = 1f)
        {
            var b = new MeshBuilder();
            float zmin = profile[0].x, zmax = profile[profile.Length - 1].x;
            for (int i = 0; i < profile.Length; i++)
            {
                Vector2 prev = profile[Mathf.Max(0, i - 1)], next = profile[Mathf.Min(profile.Length - 1, i + 1)];
                float dz = next.x - prev.x, dr = next.y - prev.y;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a) * flatten, 0f);
                    var p = new Vector3(dir.x * profile[i].y, dir.y * profile[i].y, profile[i].x);
                    var n = new Vector3(Mathf.Sin(a) * dz, Mathf.Cos(a) * dz / Mathf.Max(0.2f, flatten), -dr).normalized;
                    // uv.x = tail weight for the fish wag (1 at the tail, 0 at the nose)
                    b.Add(p, n, col, new Vector2(1f - Mathf.InverseLerp(zmin, zmax, profile[i].x), s / (float)seg));
                }
            }
            int row = seg + 1;
            for (int i = 0; i < profile.Length - 1; i++)
                for (int s = 0; s < seg; s++)
                {
                    int a = i * row + s, c = a + row;
                    b.Quad(a, c, c + 1, a + 1);
                }
            return b;
        }

        /// <summary>Chubby cartoon fish facing +Z, ~1 unit long, with tail and fins.</summary>
        public static Mesh Fish(Color32 body, Color32 fin)
        {
            var prof = new[]
            {
                new Vector2(-0.42f, 0.0f), new Vector2(-0.34f, 0.07f), new Vector2(-0.18f, 0.16f), new Vector2(0.0f, 0.21f),
                new Vector2(0.16f, 0.2f), new Vector2(0.3f, 0.14f), new Vector2(0.38f, 0.07f), new Vector2(0.41f, 0.0f),
            };
            var b = LatheZ(prof, 14, body, 1.15f);
            // tail fin: a thin double-sided fan
            void Fin(Vector3 root, Vector3 a, Vector3 c, float wag)
            {
                var n = Vector3.Cross(a - root, c - root).normalized;
                int i0 = b.Add(root, n, fin, new Vector2(wag, 0)), i1 = b.Add(a, n, fin, new Vector2(1, 0)), i2 = b.Add(c, n, fin, new Vector2(1, 0));
                b.Tri(i0, i1, i2);
                int j0 = b.Add(root, -n, fin, new Vector2(wag, 0)), j1 = b.Add(a, -n, fin, new Vector2(1, 0)), j2 = b.Add(c, -n, fin, new Vector2(1, 0));
                b.Tri(j0, j2, j1);
            }
            Fin(new Vector3(0, 0, -0.36f), new Vector3(0, 0.24f, -0.62f), new Vector3(0, -0.24f, -0.62f), 0.9f);
            Fin(new Vector3(0, 0.2f, 0.02f), new Vector3(0, 0.36f, -0.12f), new Vector3(0, 0.19f, -0.2f), 0.5f);
            return b.ToMesh("Fish");
        }

        /// <summary>Jellyfish bell (+Y up) with ribbon tentacles. Tentacle tips are marked glowing (alpha 0).</summary>
        public static MeshBuilder JellyB(int seed, Color32 bell, int tentacles = 7)
        {
            var b = SphereB(0.5f, 10, 18, new Vector3(1f, 0.72f, 1f));
            // flatten the lower half into a skirt
            for (int i = 0; i < b.V.Count; i++)
            {
                var p = b.V[i];
                if (p.y < 0f) b.V[i] = new Vector3(p.x * 1.05f, p.y * 0.18f, p.z * 1.05f);
                b.C[i] = bell;
            }
            var rnd = new System.Random(seed);
            for (int k = 0; k < tentacles; k++)
            {
                float a = k / (float)tentacles * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.4f;
                var root = new Vector3(Mathf.Sin(a) * 0.32f, -0.05f, Mathf.Cos(a) * 0.32f);
                float len = 0.8f + (float)rnd.NextDouble() * 0.7f;
                var side = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * 0.035f;
                int segs = 6, start = b.V.Count;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    var p = root + new Vector3(Mathf.Sin(u * 5f + k) * 0.08f, -len * u, Mathf.Cos(u * 4f + k) * 0.08f);
                    byte alpha = (byte)Mathf.Lerp(255, 0, u * u);
                    var c = new Color32(bell.r, bell.g, bell.b, alpha);
                    var nn = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    b.Add(p - side * (1f - u * 0.6f), nn, c, new Vector2(0, u));
                    b.Add(p + side * (1f - u * 0.6f), nn, c, new Vector2(0, u));
                }
                for (int s = 0; s < segs; s++)
                {
                    int q = start + s * 2;
                    b.Quad(q, q + 2, q + 3, q + 1);
                    b.Quad(q, q + 1, q + 3, q + 2);
                }
            }
            return b;
        }

        static void Bead(MeshBuilder b, Vector3 p, float r)
        {
            b.Append(SphereB(0.5f, 6, 8), Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * (r * 2f)), new Color32(25, 25, 45, 255));
        }

        /// <summary>Cartoon seahorse, upright, facing +Z, about 1 unit tall.</summary>
        public static Mesh Seahorse()
        {
            var b = new MeshBuilder();
            var body = new[]
            {
                new Vector3(0, 0.40f, 0.10f), new Vector3(0, 0.30f, 0.07f), new Vector3(0, 0.18f, 0.03f), new Vector3(0, 0.05f, 0f),
                new Vector3(0, -0.08f, 0.02f), new Vector3(0, -0.20f, 0.07f), new Vector3(0, -0.30f, 0.05f), new Vector3(0, -0.35f, -0.04f),
                new Vector3(0, -0.29f, -0.12f), new Vector3(0, -0.20f, -0.10f),
            };
            Tube(b, body, 0.115f, 0.02f, 12, White, White);
            b.Append(SphereB(0.5f, 10, 14), Matrix4x4.TRS(new Vector3(0, 0.46f, 0.15f), Quaternion.identity, new Vector3(0.24f, 0.22f, 0.26f)));
            Tube(b, new[] { new Vector3(0, 0.45f, 0.24f), new Vector3(0, 0.44f, 0.36f) }, 0.05f, 0.036f, 8, White, White); // snout
            Bead(b, new Vector3(0.075f, 0.5f, 0.2f), 0.028f); Bead(b, new Vector3(-0.075f, 0.5f, 0.2f), 0.028f);
            b.Append(SphereB(0.5f, 8, 10), Matrix4x4.TRS(new Vector3(0, 0.1f, -0.07f), Quaternion.identity, new Vector3(0.03f, 0.3f, 0.2f)), new Color32(255, 255, 255, 255)); // fin
            return b.ToMesh("Seahorse");
        }

        /// <summary>Round-shelled sea turtle facing +Z, about 1 unit long.</summary>
        public static Mesh Turtle()
        {
            var b = new MeshBuilder();
            var shell = SphereB(0.5f, 12, 18, new Vector3(1f, 0.62f, 1.15f));
            for (int i = 0; i < shell.V.Count; i++) // painted scutes: alternate light and dark patches on the upper shell
            {
                var v = shell.V[i];
                float k = Mathf.Sin(v.x * 14f) * Mathf.Sin(v.z * 14f);
                byte c = (byte)(v.y > 0.02f ? (k > 0f ? 255 : 215) : 200);
                shell.C[i] = new Color32(c, c, c, 255);
            }
            b.Append(shell, Matrix4x4.TRS(new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one));
            var skin = new Color32(235, 255, 235, 255);
            b.Append(SphereB(0.5f, 8, 12), Matrix4x4.TRS(new Vector3(0, 0.05f, 0.58f), Quaternion.identity, new Vector3(0.3f, 0.26f, 0.32f)), skin);
            Bead(b, new Vector3(0.09f, 0.1f, 0.7f), 0.028f); Bead(b, new Vector3(-0.09f, 0.1f, 0.7f), 0.028f);
            for (int s = -1; s <= 1; s += 2)
            {
                b.Append(SphereB(0.5f, 8, 12), Matrix4x4.TRS(new Vector3(s * 0.46f, 0.03f, 0.22f), Quaternion.Euler(0, s * -30f, s * 12f), new Vector3(0.42f, 0.08f, 0.22f)), skin);
                b.Append(SphereB(0.5f, 8, 12), Matrix4x4.TRS(new Vector3(s * 0.34f, 0.03f, -0.33f), Quaternion.Euler(0, s * 25f, s * 8f), new Vector3(0.26f, 0.07f, 0.16f)), skin);
            }
            return b.ToMesh("Turtle");
        }

        /// <summary>Lumpy cartoon rock.</summary>
        public static MeshBuilder RockB(int seed, Color32 col)
        {
            var b = SphereB(0.5f, 9, 13);
            var rnd = new System.Random(seed);
            float ox = (float)rnd.NextDouble() * 50f, oz = (float)rnd.NextDouble() * 50f;
            for (int i = 0; i < b.V.Count; i++)
            {
                var p = b.V[i];
                float n = Mathf.PerlinNoise(p.x * 2.2f + ox, p.z * 2.2f + p.y * 1.3f + oz);
                var q = p * (0.8f + n * 0.45f);
                if (q.y < -0.1f) q.y = -0.1f;
                b.V[i] = q;
                float shade = 0.85f + 0.25f * Mathf.Clamp01(p.y + 0.5f);
                b.C[i] = new Color32((byte)(col.r * shade), (byte)(col.g * shade), (byte)(col.b * shade), 255);
            }
            return b;
        }

        /// <summary>Tapered tube along a polyline (for coral branches and kelp stalks). uv.y = 0 at the root, 1 at the tip.</summary>
        public static void Tube(MeshBuilder b, Vector3[] pts, float r0, float r1, int sides, Color32 c0, Color32 c1)
        {
            int start = b.V.Count;
            for (int i = 0; i < pts.Length; i++)
            {
                float u = i / (float)(pts.Length - 1);
                var fwd = (i < pts.Length - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                var side = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var up = Vector3.Cross(side, fwd);
                float r = Mathf.Lerp(r0, r1, u);
                var col = Color32.Lerp(c0, c1, u);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var n = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    b.Add(pts[i] + n * r, n, col, new Vector2(s / (float)sides, u));
                }
            }
            int row = sides + 1;
            for (int i = 0; i < pts.Length - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * row + s, c = a + row;
                    b.Quad(a, c, c + 1, a + 1); // clockwise seen from outside
                }
        }

        /// <summary>Flat-ish ribbon leaf (kelp blade) going up from base, double sided. uv.y = height weight for sway.</summary>
        public static void Ribbon(MeshBuilder b, Vector3 basePos, float height, float width, float twist, Color32 c0, Color32 c1, int segs = 8)
        {
            int start = b.V.Count;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = twist * u;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float w = width * Mathf.Sin(Mathf.Lerp(0.25f, 1f, u) * Mathf.PI) * 0.5f + width * 0.15f;
                var p = basePos + new Vector3(Mathf.Sin(u * 3f) * 0.12f, height * u, 0f);
                var n = Vector3.Cross(dir, Vector3.up);
                var col = Color32.Lerp(c0, c1, u);
                b.Add(p - dir * w, n, col, new Vector2(0, u));
                b.Add(p + dir * w, n, col, new Vector2(1, u));
            }
            for (int i = 0; i < segs; i++)
            {
                int q = start + i * 2;
                b.Quad(q, q + 2, q + 3, q + 1);
            }
            // back side
            int back = b.V.Count;
            for (int i = start; i < back; i++) b.Add(b.V[i], -b.N[i], b.C[i], b.UV[i]);
            for (int i = 0; i < segs; i++)
            {
                int q = back + i * 2;
                b.Quad(q, q + 1, q + 3, q + 2);
            }
        }

        /// <summary>Gently rolling sand dunes, radius r, vertex-coloured.</summary>
        public static Mesh Dunes(float r, int n, Color32 col, int seed)
        {
            var b = new MeshBuilder();
            float o = seed * 13.1f;
            for (int z = 0; z <= n; z++)
                for (int x = 0; x <= n; x++)
                {
                    float px = Mathf.Lerp(-r, r, x / (float)n), pz = Mathf.Lerp(-r, r, z / (float)n);
                    float d = Mathf.Sqrt(px * px + pz * pz);
                    float h = (Mathf.PerlinNoise(px * 0.12f + o, pz * 0.12f + o) - 0.45f) * 1.4f + (Mathf.PerlinNoise(px * 0.3f, pz * 0.3f) - 0.5f) * 0.06f;
                    h *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.2f, 7f, d)); // keep the play area flat
                    h += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16f, r, d)) * 3.5f; // rise toward the horizon
                    float shade = 0.9f + 0.12f * Mathf.PerlinNoise(px * 0.8f + 5f, pz * 0.8f);
                    b.Add(new Vector3(px, h, pz), Vector3.up, new Color32((byte)(col.r * shade), (byte)(col.g * shade), (byte)(col.b * shade), 255), new Vector2(x / (float)n, z / (float)n));
                }
            int row = n + 1;
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int a = z * row + x, c = a + row;
                    b.Quad(a, c, c + 1, a + 1);
                }
            return b.ToMesh("Dunes", true);
        }

        /// <summary>Unit cube centred on the origin (unlit use only).</summary>
        public static Mesh Cube()
        {
            var v = new[]
            {
                new Vector3(-.5f, -.5f, -.5f), new Vector3(.5f, -.5f, -.5f), new Vector3(.5f, .5f, -.5f), new Vector3(-.5f, .5f, -.5f),
                new Vector3(-.5f, .5f, .5f), new Vector3(.5f, .5f, .5f), new Vector3(.5f, -.5f, .5f), new Vector3(-.5f, -.5f, .5f),
            };
            var t = new[] { 0, 2, 1, 0, 3, 2, 2, 3, 4, 2, 4, 5, 1, 2, 5, 1, 5, 6, 0, 7, 4, 0, 4, 3, 5, 4, 7, 5, 7, 6, 0, 6, 7, 0, 1, 6 };
            var m = new Mesh { name = "Cube", vertices = v, triangles = t };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Unit quad in the XY plane, UV 0..1, for billboards.</summary>
        public static Mesh Quad(float size)
        {
            float h = size * 0.5f;
            var m = new Mesh
            {
                name = "Quad",
                vertices = new[] { new Vector3(-h, -h, 0f), new Vector3(-h, h, 0f), new Vector3(h, h, 0f), new Vector3(h, -h, 0f) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                colors32 = new[] { White, White, White, White },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Flat ring in the XZ plane.</summary>
        public static Mesh Ring(float inner, float outer, int seg)
        {
            var b = new MeshBuilder();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                b.Add(d * inner, Vector3.up, White, new Vector2(i / (float)seg, 0));
                b.Add(d * outer, Vector3.up, White, new Vector2(i / (float)seg, 1));
            }
            for (int i = 0; i < seg; i++) { int q = i * 2; b.Quad(q, q + 1, q + 3, q + 2); }
            return b.ToMesh("Ring");
        }
    }
}
