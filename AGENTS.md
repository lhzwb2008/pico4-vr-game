# Instructions for AI coding agents

This repo is a WebXR game prototype (`web/`) that runs in the PICO 4 browser, plus research notes (`docs/`).
It is a web page, not a native PICO app: no Unity, no Android build, no bundler.

## Working loop
- All game code is in `web/main.js`. `web/index.html` holds the 2D landing card and the import map.
- three.js 0.186.1 is vendored in `web/vendor/three/` and imported as `'three'`. Do not add a CDN or npm
  dependency: the headset may be on a network where public CDNs are slow or blocked. If you need a three.js
  addon, vendor the file under `web/vendor/three/addons/` and add an import-map entry.
- Desktop preview: `python3 -m http.server 8000 -d web`, open http://localhost:8000/?debug, click "桌面试玩".
  `?debug` exposes `window.__game` (state, score, orbs, camera) for inspection.
- Headset: `python3 tools/serve_https.py`, open the printed `https://192.168.x.x:8443/` in the PICO browser.
- Runtime errors are shown on the in-game HUD because the headset has no visible console.

## PICO browser constraints
- WebXR needs a secure context (HTTPS or localhost). Plain LAN http hides the VR entry.
- Only request features as `optionalFeatures`. Camera access, depth sensing, mesh detection, light estimation
  and DOM overlay are not available; requiring any of them makes the session fail.
- Hand-tracking pinch fires `selectstart` on `renderer.xr.getController(i)`, so trigger logic works for both.

## Performance budget (mobile GPU, stereo, 72/90 Hz)
- Under ~100 draw calls and ~300k triangles. Reuse geometry and materials; pool objects instead of
  creating them per frame. Use `InstancedMesh` for many copies.
- No real-time shadows, no post-processing, no `transmission` materials, textures 2048 px max.
- Animate with `dt` from the loop, never per-frame constants.
- Units are metres. Floor is y=0, eye height ~1.6, the player faces -Z. Keep UI at least 1 m away.
- Never move or rotate the camera in VR; the headset owns it.

## Before handing back
- Re-read edits for syntax errors: one typo gives a black screen in the headset.
- Load the desktop preview and confirm there are no console errors.
