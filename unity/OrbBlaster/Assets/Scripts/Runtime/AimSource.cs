// Turns player input into one or two "lights" (a ray plus a held flag). Both modes share the same game code:
//  - Pointer (browser/desktop/phone): hold the left mouse button or one finger to shine; right-drag, two fingers or arrow keys to look around.
//  - XR (PICO headset): each controller is a soft lantern; hold the trigger to shine.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace OrbBlaster
{
    public sealed class AimSource
    {
        readonly OrbBlasterGame game;
        readonly Camera cam;
        readonly Transform rig;

        public bool IsXR => XRSettings.isDeviceActive;
        public float PointerSpreadDeg { get; private set; } = 32f;

        readonly XRNode[] nodes = { XRNode.LeftHand, XRNode.RightHand };
        readonly bool[] prevHeld = new bool[2];
        readonly bool[] held = new bool[2];
        readonly Ray[] rays = new Ray[2];
        readonly bool[] rayValid = new bool[2];
        readonly HandVis[] vis = new HandVis[2];
        bool trackingOriginSet, floorOrigin;

        public bool Held(int h) => held[h];
        public bool Valid(int h) => rayValid[h];
        public Ray RayOf(int h) => rays[h];
        /// <summary>Where the light comes from: the controller tip, or a virtual lantern at the lower right in browser mode.</summary>
        public Vector3 Tip(int h) => IsXR ? rays[h].origin + rays[h].direction * 0.06f : cam.transform.TransformPoint(0.2f, -0.3f, 0.5f);

        public AimSource(OrbBlasterGame game, Camera cam, Transform rig)
        {
            this.game = game;
            this.cam = cam;
            this.rig = rig;
            Application.onBeforeRender += ApplyHeadPose; // low-latency pose update right before rendering
            for (int i = 0; i < 2; i++) vis[i] = new HandVis(cam);
        }

        /// <summary>Apply the headset pose to the camera (the headset owns the camera; we only mirror its tracking).</summary>
        public void ApplyHeadPose()
        {
            if (!XRSettings.isDeviceActive) return;
            var head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!head.isValid) head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid) return;
            if (head.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 p) || head.TryGetFeatureValue(CommonUsages.devicePosition, out p))
                cam.transform.localPosition = floorOrigin ? p : p + new Vector3(0f, 1.6f, 0f);
            if (head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion q) || head.TryGetFeatureValue(CommonUsages.deviceRotation, out q))
                cam.transform.localRotation = q;
        }

        public void Tick(float dt)
        {
            if (IsXR)
            {
                if (!trackingOriginSet) TrySetFloorOrigin();
                ApplyHeadPose();
                TickXR();
            }
            else TickPointer();
        }

        // ---------- pointer ----------
        float yaw, pitch;
        Vector2 lastLook, lastMouse = new Vector2(-1f, -1f);
        bool looking;

        void TickPointer()
        {
            // Keep the horizontal field of view usable on portrait phones.
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float vfov = 70f;
            if (aspect < 1.2f)
                vfov = Mathf.Clamp(2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(35f * Mathf.Deg2Rad) * 1.2f / aspect), 70f, 95f);
            cam.fieldOfView = vfov;
            float hHalf = Mathf.Atan(Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad) * aspect);
            PointerSpreadDeg = Mathf.Min(55f, Mathf.Atan(Mathf.Tan(hHalf) * 0.9f) * Mathf.Rad2Deg);

            float key = (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? 1f : 0f);
            float keyV = (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S) ? 1f : 0f);
            yaw += key * 70f * Time.deltaTime;
            pitch += keyV * 50f * Time.deltaTime;

            bool shine; Vector2 pos;
            if (Input.touchCount >= 2)
            {
                // two fingers: look around
                Vector2 mid = (Input.GetTouch(0).position + Input.GetTouch(1).position) * 0.5f;
                if (looking) { yaw -= (mid.x - lastLook.x) * 0.12f; pitch -= (mid.y - lastLook.y) * 0.12f; }
                lastLook = mid; looking = true; shine = false; pos = lastMouse;
            }
            else
            {
                looking = false;
                if (Input.touchCount == 1) { pos = Input.GetTouch(0).position; shine = true; }
                else
                {
                    pos = Input.mousePosition;
                    shine = Input.GetMouseButton(0);
                    if (Input.GetMouseButton(1)) // right-drag: look around
                    {
                        if (lastMouse.x >= 0f) { yaw -= (pos.x - lastMouse.x) * 0.12f; pitch -= (pos.y - lastMouse.y) * 0.12f; }
                        shine = false;
                    }
                }
            }
            lastMouse = pos;
            yaw = Mathf.Clamp(yaw, -55f, 55f);
            pitch = Mathf.Clamp(pitch, -30f, 30f);
            cam.transform.localRotation = Quaternion.Euler(-pitch, yaw, 0f);

            rayValid[0] = pos.x >= 0f && pos.x <= Screen.width && pos.y >= 0f && pos.y <= Screen.height;
            rayValid[1] = false; held[1] = false;
            if (rayValid[0])
            {
                rays[0] = cam.ScreenPointToRay(pos);
                held[0] = shine;
                if (shine && !prevHeld[0]) game.Press(rays[0], 1.2f, 0);
            }
            else held[0] = false;
            prevHeld[0] = held[0];
        }

        // ---------- XR ----------
        void TrySetFloorOrigin()
        {
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var s in subsystems)
                if (s.running)
                {
                    floorOrigin = s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor) || s.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor;
                    s.TryRecenter();
                    trackingOriginSet = true;
                }
        }

        void TickXR()
        {
            for (int h = 0; h < 2; h++)
            {
                var dev = InputDevices.GetDeviceAtXRNode(nodes[h]);
                rayValid[h] = false; held[h] = false;
                if (!dev.isValid) { prevHeld[h] = false; continue; }
                if (dev.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p) &&
                    dev.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q))
                {
                    var origin = rig.TransformPoint(floorOrigin ? p : p + new Vector3(0f, 1.6f, 0f));
                    rays[h] = new Ray(origin, rig.rotation * q * Vector3.forward);
                    rayValid[h] = true;
                }
                dev.TryGetFeatureValue(CommonUsages.triggerButton, out bool pressed);
                held[h] = pressed && rayValid[h];
                if (held[h] && !prevHeld[h]) game.Press(rays[h], 1.2f, h);
                prevHeld[h] = held[h];
            }
        }

        // ---------- visuals ----------
        static readonly Color Idle = new Color(0.62f, 0.95f, 1f), Hostile = new Color(1f, 0.88f, 0.55f),
                              Friendly = new Color(1f, 0.66f, 0.84f), Target = new Color(0.8f, 1f, 0.9f);

        public void UpdateVisuals(float dt)
        {
            float t = Time.time;
            for (int h = 0; h < 2; h++)
            {
                var v = vis[h];
                if (!rayValid[h]) { v.Hide(); continue; }
                v.Flash = Mathf.MoveTowards(v.Flash, held[h] ? 1f : 0f, dt * (held[h] ? 5f : 2.5f));
                var ray = rays[h];
                float hitT = game.NearestHit(ray, out int tag);
                bool hit = hitT < float.MaxValue;
                var c = tag == 1 ? Hostile : tag == 2 ? Friendly : tag == 3 ? Target : Idle;
                v.Color = Color.Lerp(v.Color, c, dt * 10f);
                float len = hit ? hitT : (IsXR ? 7f : 9f);
                bool beamOn = IsXR || held[h];
                v.Draw(Tip(h), ray.origin + ray.direction * len, beamOn, hit, t, h);
            }
        }

        // ---------- haptics ----------
        static System.Reflection.MethodInfo pxrHaptic;
        static System.Type pxrVibType;
        static bool pxrLooked, pxrLogged;

        static void LookUpPxr()
        {
            pxrLooked = true;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("Unity.XR.PXR.PXR_Input", false);
                if (t == null) continue;
                pxrHaptic = t.GetMethod("SendHapticImpulse");
                if (pxrHaptic != null) pxrVibType = pxrHaptic.GetParameters()[0].ParameterType;
                break;
            }
        }

        /// <param name="hand">0 left, 1 right, -1 both (or none when not in XR)</param>
        public void Haptic(int hand, float amplitude, float seconds)
        {
            if (!IsXR) return;
            if (!pxrLooked) LookUpPxr();
            for (int h = 0; h < 2; h++)
            {
                if (hand >= 0 && hand != h) continue;
                bool done = false;
                if (pxrHaptic != null)
                {
                    try
                    {
                        // PICO native haptics: a soft low-frequency hum (VibrateType: 1 = left, 2 = right).
                        pxrHaptic.Invoke(null, new object[] { System.Enum.ToObject(pxrVibType, h == 0 ? 1 : 2), Mathf.Clamp01(amplitude), Mathf.RoundToInt(seconds * 1000f), 120 });
                        done = true;
                    }
                    catch (System.Exception e) { if (!pxrLogged) { pxrLogged = true; Debug.LogWarning("[OB] PXR haptics failed: " + e.Message); } pxrHaptic = null; }
                }
                if (!done)
                {
                    var dev = InputDevices.GetDeviceAtXRNode(nodes[h]);
                    if (dev.isValid && dev.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
                        dev.SendHapticImpulse(0u, amplitude, seconds);
                }
            }
        }

        // ---------- soft light wand per hand ----------
        sealed class HandVis
        {
            readonly Camera cam;
            readonly LineRenderer core, glow;
            readonly Material wandMat, ringMat, dotMat;
            readonly Transform wand, wandCore, ring, dot;
            public float Flash;
            public Color Color = new Color(0.62f, 0.95f, 1f);
            bool beamActive, reticleActive;

            LineRenderer Line(string name, Material m)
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

            Transform Quad(string name, Material m)
            {
                var go = new GameObject(name);
                go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad(1f);
                go.AddComponent<MeshRenderer>().sharedMaterial = m;
                go.SetActive(false);
                return go.transform;
            }

            public HandVis(Camera cam)
            {
                this.cam = cam;
                glow = Line("BeamGlow", Glow.Halo(Idle, 0.9f, Glow.BeamTex));
                core = Line("BeamCore", Glow.Halo(Color.white, 0.9f, Glow.BeamTex));
                wandMat = Glow.Halo(Idle, 0.8f);
                wand = Quad("WandGlow", wandMat);
                wandCore = Quad("WandCore", Glow.Halo(Color.white, 1f));
                ringMat = Glow.Halo(Idle, 0.9f, Glow.BubbleTex);
                ring = Quad("Reticle", ringMat);
                dotMat = Glow.Halo(Color.white, 0.9f);
                dot = Quad("ReticleDot", dotMat);
            }

            public void Hide() { SetBeam(false); SetReticle(false); }

            void SetBeam(bool on)
            {
                if (on == beamActive) return;
                beamActive = on;
                glow.gameObject.SetActive(on); core.gameObject.SetActive(on);
                wand.gameObject.SetActive(on); wandCore.gameObject.SetActive(on);
            }

            void SetReticle(bool on)
            {
                if (on == reticleActive) return;
                reticleActive = on;
                ring.gameObject.SetActive(on); dot.gameObject.SetActive(on);
            }

            public void Draw(Vector3 start, Vector3 end, bool beamOn, bool hit, float t, int hand)
            {
                var camRot = cam.transform.rotation;
                float f = Flash;
                float shimmer = 1f + 0.1f * Mathf.Sin(t * 3.2f + hand * 1.7f);
                SetBeam(beamOn); SetReticle(hit);
                var c3 = new Color(Color.r, Color.g, Color.b, 1f);

                if (beamOn)
                {
                    glow.SetPosition(0, start); glow.SetPosition(1, end);
                    core.SetPosition(0, start); core.SetPosition(1, end);
                    glow.startWidth = (0.04f + f * 0.07f) * shimmer; glow.endWidth = (0.03f + f * 0.06f);
                    core.startWidth = 0.01f + f * 0.016f; core.endWidth = 0.005f + f * 0.01f;
                    float strength = 0.55f + f * 1.0f;
                    glow.startColor = c3 * strength; glow.endColor = c3 * (0.3f * strength);
                    core.startColor = Color.white * (0.7f + f * 0.5f); core.endColor = Color.Lerp(Color.white, Color, 0.5f) * (0.35f + f * 0.3f);

                    float ws = 0.2f * shimmer * (1f + f * 0.9f);
                    wand.position = start; wand.rotation = camRot; wand.localScale = Vector3.one * ws;
                    wandMat.SetColor("_TintColor", c3 * (0.6f + f * 0.9f));
                    wandCore.position = start; wandCore.rotation = camRot; wandCore.localScale = Vector3.one * (0.06f + f * 0.06f);
                }
                if (hit)
                {
                    float rs = 0.22f * (1f + 0.12f * Mathf.Sin(t * 5f)) * (1f + f * 0.5f);
                    ring.position = end; ring.rotation = camRot; ring.localScale = Vector3.one * rs;
                    dot.position = end; dot.rotation = camRot; dot.localScale = Vector3.one * (0.09f + f * 0.05f);
                    ringMat.SetColor("_TintColor", c3 * 0.95f);
                    dotMat.SetColor("_TintColor", Color.white * 0.8f);
                }
            }
        }
    }
}
