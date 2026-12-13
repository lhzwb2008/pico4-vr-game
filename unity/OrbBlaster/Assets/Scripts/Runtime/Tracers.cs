// Shots are drawn as short-lived glowing streaks from the hand (or just below the eye in browser mode) to the target.
using UnityEngine;

namespace OrbBlaster
{
    public sealed class Tracers
    {
        sealed class T { public LineRenderer L; public float Life; public Color C; }
        readonly T[] pool = new T[6];
        int cursor;
        const float Dur = 0.18f;

        public Tracers(Camera cam)
        {
            var mat = Glow.Halo(Color.white, 1f);
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("Tracer" + i);
                var l = go.AddComponent<LineRenderer>();
                l.sharedMaterial = mat;
                l.positionCount = 2;
                l.useWorldSpace = true;
                l.numCapVertices = 4;
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.receiveShadows = false;
                l.alignment = LineAlignment.View;
                l.textureMode = LineTextureMode.Stretch;
                go.SetActive(false);
                pool[i] = new T { L = l };
            }
        }

        public void Shoot(Vector3 from, Vector3 to, Color c)
        {
            var t = pool[cursor];
            cursor = (cursor + 1) % pool.Length;
            t.L.SetPosition(0, from);
            t.L.SetPosition(1, to);
            t.Life = Dur;
            t.C = c;
            t.L.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            foreach (var t in pool)
            {
                if (t.Life <= 0f) continue;
                t.Life -= dt;
                if (t.Life <= 0f) { t.L.gameObject.SetActive(false); continue; }
                float k = t.Life / Dur;
                var c = t.C * (0.6f + 0.6f * k); c.a = k;
                t.L.startColor = c * 0.6f; t.L.endColor = c;
                t.L.startWidth = 0.02f * k; t.L.endWidth = 0.09f * k;
            }
        }
    }
}
