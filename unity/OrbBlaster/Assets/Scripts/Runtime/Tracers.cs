// A shot is a soft comet of light: a small bloom at the hand, a glowing head that glides to the target,
// then ripples spreading on the water where it lands. Gentle on purpose (healing game).
using UnityEngine;

namespace OrbBlaster
{
    public sealed class Tracers
    {
        sealed class T
        {
            public LineRenderer Core, Gl;
            public Transform Head, Muzzle;
            public Material GlMat, HeadMat, MuzzleMat;
            public float Age = 99f;
            public Vector3 A, B;
            public Color C;
            public bool Rippled;
        }

        sealed class Ripple
        {
            public Transform Tr; public Material Mat;
            public float Age = 99f, Delay, Life, Max;
            public Color C;
        }

        readonly Camera cam;
        readonly T[] pool = new T[6];
        readonly Ripple[] ripples = new Ripple[10];
        int cursor, rcursor;
        const float Travel = 0.10f, Fade = 0.30f;

        public Tracers(Camera cam)
        {
            this.cam = cam;
            var quad = MeshFactory.Quad(1f);
            for (int i = 0; i < pool.Length; i++)
            {
                var t = new T();
                t.GlMat = Glow.Halo(Color.white, 0.9f, Glow.BeamTex);
                t.Gl = Line("TracerGlow" + i, t.GlMat);
                t.Core = Line("TracerCore" + i, Glow.Halo(Color.white, 0.9f, Glow.BeamTex));
                t.HeadMat = Glow.Halo(Color.white, 1f);
                t.Head = Quad("TracerHead" + i, quad, t.HeadMat);
                t.MuzzleMat = Glow.Halo(Color.white, 0.9f);
                t.Muzzle = Quad("TracerMuzzle" + i, quad, t.MuzzleMat);
                pool[i] = t;
            }
            for (int i = 0; i < ripples.Length; i++)
            {
                var r = new Ripple { Mat = Glow.Halo(Color.white, 0.9f, Glow.BubbleTex) };
                r.Tr = Quad("Ripple" + i, quad, r.Mat);
                ripples[i] = r;
            }
        }

        static LineRenderer Line(string name, Material m)
        {
            var go = new GameObject(name);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = m;
            l.positionCount = 2;
            l.useWorldSpace = true;
            l.alignment = LineAlignment.View;
            l.textureMode = LineTextureMode.Stretch;
            l.numCapVertices = 6;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            go.SetActive(false);
            return l;
        }

        static Transform Quad(string name, Mesh mesh, Material m)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            go.SetActive(false);
            return go.transform;
        }

        public void Shoot(Vector3 from, Vector3 to, Color c)
        {
            var t = pool[cursor];
            cursor = (cursor + 1) % pool.Length;
            t.A = from; t.B = to; t.Age = 0f; t.Rippled = false;
            t.C = Color.Lerp(c, Color.white, 0.35f);
            t.Gl.gameObject.SetActive(true); t.Core.gameObject.SetActive(true);
            t.Head.gameObject.SetActive(true); t.Muzzle.gameObject.SetActive(true);
        }

        public void Bloom(Vector3 pos, Color c)
        {
            SpawnRipple(pos, c, 0f, 0.9f, 0.9f);
            SpawnRipple(pos, c, 0.15f, 0.55f, 0.7f);
        }

        void SpawnRipple(Vector3 pos, Color c, float delay, float max, float life)
        {
            var r = ripples[rcursor];
            rcursor = (rcursor + 1) % ripples.Length;
            r.Tr.position = pos; r.Age = 0f; r.Delay = delay; r.Max = max; r.Life = life; r.C = c;
            r.Tr.gameObject.SetActive(false);
        }

        public void Tick(float dt)
        {
            var camRot = cam.transform.rotation;
            foreach (var t in pool)
            {
                if (t.Age > Travel + Fade) continue;
                t.Age += dt;
                if (t.Age > Travel + Fade)
                {
                    t.Gl.gameObject.SetActive(false); t.Core.gameObject.SetActive(false);
                    t.Head.gameObject.SetActive(false); t.Muzzle.gameObject.SetActive(false);
                    continue;
                }
                float headT = Mathf.Clamp01(t.Age / Travel);
                headT = 1f - (1f - headT) * (1f - headT);
                float tailT = Mathf.Clamp01((t.Age - 0.04f) / Travel);
                var head = Vector3.Lerp(t.A, t.B, headT);
                var tail = Vector3.Lerp(t.A, t.B, tailT);
                float a = 1f - Mathf.Clamp01((t.Age - Travel) / Fade);
                a = a * a;

                t.Gl.SetPosition(0, tail); t.Gl.SetPosition(1, head);
                t.Core.SetPosition(0, tail); t.Core.SetPosition(1, head);
                t.Gl.startWidth = 0.01f; t.Gl.endWidth = 0.07f * a;
                t.Core.startWidth = 0.004f; t.Core.endWidth = 0.02f * a;
                var gc = new Color(t.C.r, t.C.g, t.C.b, 1f);
                t.Gl.startColor = gc * 0.1f; t.Gl.endColor = gc * (1.1f * a);
                t.Core.startColor = Color.white * 0.1f; t.Core.endColor = Color.white * a;

                t.Head.position = head; t.Head.rotation = camRot; t.Head.localScale = Vector3.one * (0.2f * a + 0.03f);
                t.HeadMat.SetColor("_TintColor", gc * (1.1f * a));

                float mu = 1f - Mathf.Clamp01(t.Age / 0.22f);
                t.Muzzle.position = t.A; t.Muzzle.rotation = camRot; t.Muzzle.localScale = Vector3.one * (0.06f + 0.2f * (1f - mu * mu));
                t.MuzzleMat.SetColor("_TintColor", gc * (0.9f * mu));

                if (!t.Rippled && t.Age >= Travel)
                {
                    t.Rippled = true;
                    SpawnRipple(t.B, t.C, 0f, 0.75f, 0.7f);
                    SpawnRipple(t.B, t.C, 0.12f, 0.45f, 0.55f);
                }
            }
            foreach (var r in ripples)
            {
                if (r.Age > r.Delay + r.Life) continue;
                r.Age += dt;
                float k = (r.Age - r.Delay) / r.Life;
                if (k < 0f) continue;
                if (k >= 1f) { r.Tr.gameObject.SetActive(false); continue; }
                r.Tr.gameObject.SetActive(true);
                float e = 1f - (1f - k) * (1f - k);
                r.Tr.rotation = camRot;
                r.Tr.localScale = Vector3.one * Mathf.Lerp(0.08f, r.Max, e);
                r.Mat.SetColor("_TintColor", new Color(r.C.r, r.C.g, r.C.b, 1f) * (0.9f * (1f - k) * (1f - k)));
            }
        }
    }
}
