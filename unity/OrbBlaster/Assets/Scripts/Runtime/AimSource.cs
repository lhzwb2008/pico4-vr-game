// Turns player input into aim rays. Two modes share the same game code:
//  - Pointer (browser/desktop/phone): mouse or touch position through the camera.
//  - XR (PICO headset): the two controllers' aim rays, using the built-in UnityEngine.XR input API.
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

        public bool IsXR { get; private set; }
        public float PointerSpreadDeg { get; private set; } = 32f;

        // XR state per hand: 0 = left, 1 = right.
        readonly XRNode[] nodes = { XRNode.LeftHand, XRNode.RightHand };
        readonly bool[] prevTrigger = new bool[2];
        readonly Transform[] beams = new Transform[2];
        readonly Transform[] reticles = new Transform[2];
        readonly Ray[] rays = new Ray[2];
        readonly bool[] rayValid = new bool[2];
        bool trackingOriginSet;

        public AimSource(OrbBlasterGame game, Camera cam, Transform rig)
        {
            this.game = game;
            this.cam = cam;
            this.rig = rig;
            Application.onBeforeRender += ApplyHeadPose; // low-latency pose update right before rendering

            var beamMat = Resources.Load<Material>("OB_Sprite");
            var cubeMesh = MeshFactory.Cube();
            var sphereMesh = MeshFactory.IcoSphere(0.5f);
            for (int i = 0; i < 2; i++)
            {
                var beam = new GameObject("Beam" + i);
                beam.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
                var bm = new Material(beamMat) { color = new Color(0.5f, 0.7f, 1f, 0.45f) };
                beam.AddComponent<MeshRenderer>().sharedMaterial = bm;
                beam.SetActive(false);
                beams[i] = beam.transform;

                var ret = new GameObject("Reticle" + i);
                ret.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
                ret.transform.localScale = Vector3.one * 0.04f;
                var rm = new Material(beamMat) { color = Color.white };
                ret.AddComponent<MeshRenderer>().sharedMaterial = rm;
                ret.SetActive(false);
                reticles[i] = ret.transform;
            }
        }

        bool floorOrigin;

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
            IsXR = XRSettings.isDeviceActive;
            if (IsXR)
            {
                if (!trackingOriginSet) TrySetFloorOrigin();
                ApplyHeadPose();
                TickXR();
            }
            else
            {
                TickPointer();
            }
        }

        // ---------- pointer ----------
        void TickPointer()
        {
            // Keep the horizontal field of view usable on portrait phones.
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float vfov = 70f;
            if (aspect < 1.2f)
                vfov = Mathf.Clamp(2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(35f * Mathf.Deg2Rad) * 1.2f / aspect), 70f, 95f);
            cam.fieldOfView = vfov;
            float hHalf = Mathf.Atan(Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad) * aspect);
            PointerSpreadDeg = Mathf.Min(32f, Mathf.Atan(Mathf.Tan(hHalf) * 0.8f) * Mathf.Rad2Deg);

            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began)
                        game.Fire(cam.ScreenPointToRay(t.position), 1.5f, -1); // fingers are less precise than a mouse
                }
                return;
            }
            if (Input.GetMouseButtonDown(0))
                game.Fire(cam.ScreenPointToRay(Input.mousePosition), 1f, -1);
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
                rayValid[h] = false;
                if (!dev.isValid) { prevTrigger[h] = false; continue; }
                if (dev.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p) &&
                    dev.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q))
                {
                    var origin = rig.TransformPoint(floorOrigin ? p : p + new Vector3(0f, 1.6f, 0f));
                    var dir = rig.rotation * q * Vector3.forward;
                    rays[h] = new Ray(origin, dir);
                    rayValid[h] = true;
                }
                dev.TryGetFeatureValue(CommonUsages.triggerButton, out bool pressed);
                if (pressed && !prevTrigger[h] && rayValid[h]) game.Fire(rays[h], 1f, h);
                prevTrigger[h] = pressed;
            }
        }

        public void UpdateVisuals(float dt)
        {
            for (int h = 0; h < 2; h++)
            {
                bool show = IsXR && rayValid[h];
                beams[h].gameObject.SetActive(show);
                if (!show) { reticles[h].gameObject.SetActive(false); continue; }

                var ray = rays[h];
                float hitT = game.NearestHit(ray);
                bool hit = hitT < float.MaxValue;
                float len = hit ? hitT : 8f;
                beams[h].position = ray.origin + ray.direction * (len * 0.5f);
                beams[h].rotation = Quaternion.LookRotation(ray.direction);
                beams[h].localScale = new Vector3(0.004f, 0.004f, len);
                reticles[h].gameObject.SetActive(hit);
                if (hit) reticles[h].position = ray.origin + ray.direction * hitT;
            }
        }

        /// <param name="hand">0 left, 1 right, -1 both (or none when not in XR)</param>
        public void Haptic(int hand, float amplitude, float seconds)
        {
            if (!IsXR) return;
            for (int h = 0; h < 2; h++)
            {
                if (hand >= 0 && hand != h) continue;
                var dev = InputDevices.GetDeviceAtXRNode(nodes[h]);
                if (dev.isValid && dev.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
                    dev.SendHapticImpulse(0u, amplitude, seconds);
            }
        }
    }
}
