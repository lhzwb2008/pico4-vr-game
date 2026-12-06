// Orb Blaster: a minimal WebXR arcade shooter for the PICO 4 browser.
// Single file, no build step. three.js is vendored under ./vendor/three and mapped in index.html.
import * as THREE from 'three';

// ---------- tunables ----------
const ROUND_SECONDS = 60;
const MAX_ORBS = 14;
const ORB_TYPES = {
  normal: { color: 0x4d9dff, points: 10, radius: 0.16, speed: 0.25 },
  gold: { color: 0xffc83d, points: 30, radius: 0.11, speed: 0.55 },
  bomb: { color: 0xff3b4a, points: -20, radius: 0.18, speed: 0.2 },
};
const BEST_KEY = 'orb-blaster-best';

// ---------- renderer, scene, camera ----------
const renderer = new THREE.WebGLRenderer({ antialias: true });
renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
renderer.setSize(window.innerWidth, window.innerHeight);
renderer.xr.enabled = true;
renderer.xr.setReferenceSpaceType('local-floor');
document.body.appendChild(renderer.domElement);

const scene = new THREE.Scene();
scene.background = new THREE.Color(0x05060f);
scene.fog = new THREE.Fog(0x05060f, 8, 26);

const camera = new THREE.PerspectiveCamera(70, window.innerWidth / window.innerHeight, 0.05, 100);
camera.position.set(0, 1.6, 0);

scene.add(new THREE.HemisphereLight(0x8899ff, 0x101020, 1.2));
const keyLight = new THREE.DirectionalLight(0xffffff, 1.5);
keyLight.position.set(2, 4, 1);
scene.add(keyLight);

// ---------- environment ----------
const grid = new THREE.GridHelper(30, 30, 0x3355ff, 0x1a2250);
grid.material.transparent = true;
grid.material.opacity = 0.5;
scene.add(grid);

const footRing = new THREE.Mesh(
  new THREE.RingGeometry(0.45, 0.5, 48),
  new THREE.MeshBasicMaterial({ color: 0x4d7cff, side: THREE.DoubleSide }),
);
footRing.rotation.x = -Math.PI / 2;
footRing.position.y = 0.005;
scene.add(footRing);

{
  const n = 600;
  const pos = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) {
    const v = new THREE.Vector3().randomDirection().multiplyScalar(30 + Math.random() * 10);
    v.y = Math.abs(v.y) + 2;
    pos.set([v.x, v.y, v.z], i * 3);
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  scene.add(new THREE.Points(g, new THREE.PointsMaterial({ color: 0xaab4ff, size: 0.15, fog: false })));
}

// ---------- audio (synthesized, no asset files) ----------
let audioCtx = null;
function ensureAudio() {
  if (!audioCtx) {
    const AC = window.AudioContext || window.webkitAudioContext;
    if (AC) audioCtx = new AC();
  }
  if (audioCtx && audioCtx.state === 'suspended') audioCtx.resume();
}
function tone(freq, dur, { type = 'sine', vol = 0.2, to = null, delay = 0 } = {}) {
  if (!audioCtx) return;
  const t = audioCtx.currentTime + delay;
  const osc = audioCtx.createOscillator();
  const gain = audioCtx.createGain();
  osc.type = type;
  osc.frequency.setValueAtTime(freq, t);
  if (to) osc.frequency.exponentialRampToValueAtTime(to, t + dur);
  gain.gain.setValueAtTime(vol, t);
  gain.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  osc.connect(gain).connect(audioCtx.destination);
  osc.start(t);
  osc.stop(t + dur + 0.02);
}
const sfx = {
  shot: () => tone(900, 0.07, { type: 'square', vol: 0.04, to: 300 }),
  hit: (mult) => tone(520 + mult * 110, 0.16, { type: 'triangle', vol: 0.25, to: 1300 }),
  gold: () => { tone(880, 0.12, { type: 'triangle', vol: 0.2 }); tone(1320, 0.18, { type: 'triangle', vol: 0.2, delay: 0.08 }); },
  bomb: () => tone(170, 0.45, { type: 'sawtooth', vol: 0.3, to: 40 }),
  escape: () => tone(300, 0.12, { type: 'sine', vol: 0.08, to: 180 }),
  start: () => [523, 659, 784].forEach((f, i) => tone(f, 0.15, { type: 'triangle', vol: 0.2, delay: i * 0.1 })),
  end: () => [784, 659, 523, 392].forEach((f, i) => tone(f, 0.2, { type: 'triangle', vol: 0.2, delay: i * 0.12 })),
};

// ---------- haptics ----------
function pulse(controller, intensity, ms) {
  const actuator = controller?.userData.inputSource?.gamepad?.hapticActuators?.[0];
  if (!actuator?.pulse) return;
  try {
    const p = actuator.pulse(intensity, ms);
    if (p?.catch) p.catch(() => {});
  } catch { /* some runtimes throw when haptics are unavailable */ }
}

// ---------- orbs (object pool, shared geometry and per-type material) ----------
const orbGeo = new THREE.IcosahedronGeometry(1, 1);
const orbMats = Object.fromEntries(Object.entries(ORB_TYPES).map(([k, t]) => [k, new THREE.MeshStandardMaterial({
  color: t.color, emissive: t.color, emissiveIntensity: 0.55, roughness: 0.35, metalness: 0.1, flatShading: true,
})]));

const orbs = [];
for (let i = 0; i < MAX_ORBS; i++) {
  const mesh = new THREE.Mesh(orbGeo, orbMats.normal);
  mesh.visible = false;
  scene.add(mesh);
  const orb = { mesh, active: false, type: 'normal', age: 0, life: 0, base: new THREE.Vector3(), dir: new THREE.Vector3(), phase: 0, sway: 0 };
  mesh.userData.orb = orb;
  orbs.push(orb);
}
const activeMeshes = () => orbs.filter((o) => o.active).map((o) => o.mesh);

function spawnOrb(progress) {
  const orb = orbs.find((o) => !o.active);
  if (!orb) return;
  const r = Math.random();
  orb.type = r < 0.14 ? 'bomb' : r < 0.26 ? 'gold' : 'normal';
  const spread = renderer.xr.isPresenting ? 65 : 32; // desktop view is narrower
  const az = THREE.MathUtils.degToRad((Math.random() * 2 - 1) * spread);
  const dist = 3.5 + Math.random() * 3;
  orb.base.set(Math.sin(az) * dist, 0.9 + Math.random() * 1.6, -Math.cos(az) * dist);
  orb.dir.set(-orb.base.x, 0, -orb.base.z).normalize();
  orb.phase = Math.random() * Math.PI * 2;
  orb.sway = 0.15 + Math.random() * 0.35;
  orb.age = 0;
  orb.life = 7 - progress * 2.5;
  orb.active = true;
  orb.mesh.material = orbMats[orb.type];
  orb.mesh.scale.setScalar(0.001);
  orb.mesh.visible = true;
}
function killOrb(orb) {
  orb.active = false;
  orb.mesh.visible = false;
}
function clearOrbs() { orbs.forEach(killOrb); }

function updateOrbs(dt, t, progress) {
  for (const o of orbs) {
    if (!o.active) continue;
    const type = ORB_TYPES[o.type];
    o.age += dt;
    o.base.addScaledVector(o.dir, type.speed * (1 + progress) * dt);
    o.mesh.position.set(
      o.base.x + Math.sin(t * 1.3 + o.phase) * o.sway,
      o.base.y + Math.cos(t * 1.7 + o.phase) * o.sway * 0.6,
      o.base.z,
    );
    const grow = Math.min(1, o.age / 0.25);
    o.mesh.scale.setScalar(type.radius * grow);
    o.mesh.rotation.x += dt * 0.9;
    o.mesh.rotation.y += dt * 1.3;
    const horiz = Math.hypot(o.base.x, o.base.z);
    if (horiz < 1.0 || o.age > o.life) {
      killOrb(o);
      if (o.type !== 'bomb' && state === 'playing') { combo = 0; sfx.escape(); hudDirty = true; }
    }
  }
}

// ---------- particles (one Points object, ring buffer) ----------
const P_MAX = 900;
const pPos = new Float32Array(P_MAX * 3).fill(-1000);
const pCol = new Float32Array(P_MAX * 3);
const pVel = new Float32Array(P_MAX * 3);
const pLife = new Float32Array(P_MAX);
let pCursor = 0;
let pAlive = 0;
const pGeo = new THREE.BufferGeometry();
pGeo.setAttribute('position', new THREE.BufferAttribute(pPos, 3));
pGeo.setAttribute('color', new THREE.BufferAttribute(pCol, 3));
const particles = new THREE.Points(pGeo, new THREE.PointsMaterial({
  size: 0.05, vertexColors: true, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true,
}));
particles.frustumCulled = false;
scene.add(particles);

const tmpColor = new THREE.Color();
const tmpDir = new THREE.Vector3();
function burst(point, color, count) {
  tmpColor.set(color);
  for (let k = 0; k < count; k++) {
    const i = pCursor;
    pCursor = (pCursor + 1) % P_MAX;
    if (pLife[i] <= 0) pAlive++;
    tmpDir.randomDirection().multiplyScalar(1.2 + Math.random() * 2.3);
    pPos.set([point.x, point.y, point.z], i * 3);
    pVel.set([tmpDir.x, tmpDir.y, tmpDir.z], i * 3);
    pCol.set([tmpColor.r, tmpColor.g, tmpColor.b], i * 3);
    pLife[i] = 0.5 + Math.random() * 0.5;
  }
  pGeo.attributes.color.needsUpdate = true;
}
function updateParticles(dt) {
  if (pAlive === 0) return;
  for (let i = 0; i < P_MAX; i++) {
    if (pLife[i] <= 0) continue;
    pLife[i] -= dt;
    const j = i * 3;
    if (pLife[i] <= 0) { pPos[j + 1] = -1000; pAlive--; continue; }
    pVel[j + 1] -= 4 * dt;
    pPos[j] += pVel[j] * dt;
    pPos[j + 1] += pVel[j + 1] * dt;
    pPos[j + 2] += pVel[j + 2] * dt;
  }
  pGeo.attributes.position.needsUpdate = true;
}

// ---------- HUD: a canvas texture on a plane floating above the play area ----------
const hudCanvas = document.createElement('canvas');
hudCanvas.width = 1024;
hudCanvas.height = 512;
const hudCtx = hudCanvas.getContext('2d');
const hudTex = new THREE.CanvasTexture(hudCanvas);
hudTex.colorSpace = THREE.SRGBColorSpace;
const hud = new THREE.Mesh(
  new THREE.PlaneGeometry(2.4, 1.2),
  new THREE.MeshBasicMaterial({ map: hudTex, transparent: true, fog: false }),
);
hud.position.set(0, 3.1, -4.5);
hud.lookAt(0, 1.6, 0);
scene.add(hud);

let hudDirty = true;
let lastError = '';
let newBest = false;
function drawHud() {
  const c = hudCtx;
  c.clearRect(0, 0, 1024, 512);
  c.fillStyle = 'rgba(10, 14, 40, 0.78)';
  c.beginPath();
  if (c.roundRect) c.roundRect(8, 8, 1008, 496, 36); else c.rect(8, 8, 1008, 496);
  c.fill();
  c.strokeStyle = 'rgba(120, 160, 255, 0.6)';
  c.lineWidth = 4;
  c.stroke();
  c.textAlign = 'center';
  c.fillStyle = '#e8ecff';
  const font = '"PingFang SC", "Noto Sans CJK SC", sans-serif';
  if (state === 'playing') {
    c.font = `bold 120px ${font}`;
    c.fillText(String(score), 512, 170);
    c.font = `56px ${font}`;
    c.fillText(`时间 ${Math.ceil(timeLeft)}s`, 280, 290);
    c.fillStyle = multiplier() > 1 ? '#ffc83d' : '#e8ecff';
    c.fillText(`连击 ×${multiplier()}`, 744, 290);
    c.fillStyle = '#8f9bd0';
    c.font = `40px ${font}`;
    c.fillText(`最高分 ${best}`, 512, 380);
  } else if (state === 'over') {
    c.font = `bold 72px ${font}`;
    c.fillText('时间到！', 512, 120);
    c.font = `bold 110px ${font}`;
    c.fillStyle = newBest ? '#ffc83d' : '#e8ecff';
    c.fillText(String(score), 512, 250);
    c.font = `44px ${font}`;
    c.fillText(newBest ? '新纪录！' : `最高分 ${best}`, 512, 330);
    c.fillStyle = '#9fb6ff';
    c.fillText('扣扳机再来一局', 512, 410);
  } else {
    c.font = `bold 90px ${font}`;
    c.fillText('Orb Blaster', 512, 150);
    c.font = `48px ${font}`;
    c.fillText(`扣扳机开始 · ${ROUND_SECONDS} 秒`, 512, 260);
    c.fillStyle = '#8f9bd0';
    c.font = `40px ${font}`;
    c.fillText('蓝 +10   金 +30   红色炸弹 -20', 512, 340);
    c.fillText(`最高分 ${best}`, 512, 410);
  }
  if (lastError) {
    c.fillStyle = '#ff6b6b';
    c.font = `28px monospace`;
    c.fillText(lastError.slice(0, 64), 512, 480);
  }
  hudTex.needsUpdate = true;
  hudDirty = false;
}

// The headset has no visible console, so surface runtime errors on the HUD.
function reportError(msg) {
  lastError = `错误: ${msg}`;
  hudDirty = true;
  setStatus(lastError);
}
window.addEventListener('error', (e) => reportError(e.message));
window.addEventListener('unhandledrejection', (e) => reportError(String(e.reason?.message || e.reason)));

// ---------- game state ----------
let state = 'ready'; // 'ready' | 'playing' | 'over'
let score = 0;
let combo = 0;
let best = Number(localStorage.getItem(BEST_KEY) || 0);
let timeLeft = ROUND_SECONDS;
let spawnTimer = 0;
let canStartAt = 0;
const multiplier = () => 1 + Math.min(3, Math.floor(combo / 5));

function startRound() {
  clearOrbs();
  score = 0;
  combo = 0;
  timeLeft = ROUND_SECONDS;
  spawnTimer = 0.3;
  newBest = false;
  state = 'playing';
  sfx.start();
  hudDirty = true;
}
function endRound() {
  state = 'over';
  clearOrbs();
  newBest = score > best;
  if (newBest) {
    best = score;
    localStorage.setItem(BEST_KEY, String(best));
  }
  canStartAt = performance.now() + 1000; // avoid restarting with a stray trigger pull
  sfx.end();
  controllers.forEach((c) => pulse(c, 0.6, 200));
  hudDirty = true;
}

// ---------- shooting ----------
const raycaster = new THREE.Raycaster();
function shoot(source) {
  ensureAudio();
  if (state !== 'playing') {
    if (performance.now() >= canStartAt) startRound();
    return;
  }
  sfx.shot();
  if (source) { source.userData.flash = 1; pulse(source, 0.25, 30); }
  const hit = raycaster.intersectObjects(activeMeshes(), false)[0];
  if (!hit) { combo = 0; hudDirty = true; return; }
  const orb = hit.object.userData.orb;
  const type = ORB_TYPES[orb.type];
  if (orb.type === 'bomb') {
    score = Math.max(0, score + type.points);
    combo = 0;
    sfx.bomb();
    pulse(source, 1.0, 250);
    burst(hit.point, type.color, 70);
  } else {
    combo++;
    score += type.points * multiplier();
    orb.type === 'gold' ? sfx.gold() : sfx.hit(multiplier());
    pulse(source, 0.7, 60);
    burst(hit.point, type.color, orb.type === 'gold' ? 50 : 32);
  }
  killOrb(orb);
  hudDirty = true;
}

// Desktop: click to shoot through the mouse position.
const ndc = new THREE.Vector2();
renderer.domElement.addEventListener('pointerdown', (e) => {
  if (renderer.xr.isPresenting) return;
  ndc.set((e.clientX / window.innerWidth) * 2 - 1, -(e.clientY / window.innerHeight) * 2 + 1);
  raycaster.setFromCamera(ndc, camera);
  shoot(null);
});

// ---------- XR controllers (also driven by hand-tracking pinch) ----------
const beamGeo = new THREE.BoxGeometry(0.004, 0.004, 1).translate(0, 0, -0.5);
const gunGeo = new THREE.BoxGeometry(0.03, 0.035, 0.12).translate(0, 0, 0.04);
const gunMat = new THREE.MeshStandardMaterial({ color: 0x222844, emissive: 0x4d7cff, emissiveIntensity: 0.3 });
const reticleGeo = new THREE.SphereGeometry(0.02, 12, 8);

const controllers = [0, 1].map((i) => {
  const c = renderer.xr.getController(i);
  const beam = new THREE.Mesh(beamGeo, new THREE.MeshBasicMaterial({
    color: 0x7fb2ff, transparent: true, opacity: 0.4, blending: THREE.AdditiveBlending, depthWrite: false,
  }));
  const gun = new THREE.Mesh(gunGeo, gunMat);
  const reticle = new THREE.Mesh(reticleGeo, new THREE.MeshBasicMaterial({ color: 0xffffff }));
  reticle.visible = false;
  scene.add(reticle);
  c.add(beam, gun);
  c.userData = { inputSource: null, beam, gun, reticle, flash: 0 };
  c.addEventListener('connected', (e) => {
    c.userData.inputSource = e.data;
    gun.visible = !e.data.hand; // no gun model when the input is a tracked hand
  });
  c.addEventListener('disconnected', () => {
    c.userData.inputSource = null;
    reticle.visible = false;
  });
  c.addEventListener('selectstart', () => {
    raycaster.setFromXRController(c);
    shoot(c);
  });
  scene.add(c);
  return c;
});

function updateLasers(dt) {
  const targets = activeMeshes();
  for (const c of controllers) {
    const { beam, reticle } = c.userData;
    if (!c.userData.inputSource || !c.visible) { reticle.visible = false; continue; }
    raycaster.setFromXRController(c);
    const hit = targets.length ? raycaster.intersectObjects(targets, false)[0] : null;
    beam.scale.z = hit ? hit.distance : 8;
    reticle.visible = !!hit;
    if (hit) reticle.position.copy(hit.point);
    c.userData.flash = Math.max(0, c.userData.flash - dt * 6);
    beam.material.opacity = 0.35 + c.userData.flash * 0.65;
  }
}

// ---------- entering VR ----------
const overlay = document.getElementById('overlay');
const enterBtn = document.getElementById('enter-vr');
const statusEl = document.getElementById('status');
function setStatus(text) { statusEl.textContent = text; }
// Desktop preview: hide the card so it doesn't block clicks on the scene.
document.getElementById('play-desktop').addEventListener('click', () => {
  ensureAudio();
  overlay.classList.add('hidden');
});

async function onSessionStart(session) {
  overlay.classList.add('hidden');
  // PICO 4 supports 72 and 90 Hz; ask for 90 when offered.
  if (session.supportedFrameRates && session.updateTargetFrameRate) {
    const rates = Array.from(session.supportedFrameRates).filter((r) => r <= 90);
    if (rates.length) session.updateTargetFrameRate(Math.max(...rates)).catch(() => {});
  }
  clearOrbs();
  state = 'ready';
  hudDirty = true;
  session.addEventListener('end', () => {
    overlay.classList.remove('hidden');
    clearOrbs();
    state = 'ready';
    hudDirty = true;
  });
}

async function setupXR() {
  if (!window.isSecureContext) {
    enterBtn.textContent = '需要 HTTPS 才能进入 VR';
    setStatus('当前不是安全上下文（HTTPS 或 localhost），浏览器不会开放 WebXR。桌面上可以直接点击试玩。');
    return;
  }
  if (!('xr' in navigator)) {
    enterBtn.textContent = '此浏览器不支持 WebXR';
    setStatus('可以在桌面直接点击试玩；VR 请用 PICO 浏览器打开。');
    return;
  }
  const supported = await navigator.xr.isSessionSupported('immersive-vr').catch(() => false);
  if (!supported) {
    enterBtn.textContent = '未检测到 VR 设备';
    setStatus('桌面模式：直接点击画面中的光球试玩。');
    return;
  }
  enterBtn.disabled = false;
  enterBtn.textContent = '进入 VR';
  enterBtn.addEventListener('click', async () => {
    ensureAudio();
    try {
      const session = await navigator.xr.requestSession('immersive-vr', {
        optionalFeatures: ['local-floor', 'bounded-floor', 'hand-tracking'],
      });
      await renderer.xr.setSession(session);
      onSessionStart(session);
    } catch (err) {
      setStatus(`进入 VR 失败：${err.message}`);
    }
  });
}
setupXR();

window.addEventListener('resize', () => {
  camera.aspect = window.innerWidth / window.innerHeight;
  camera.updateProjectionMatrix();
  renderer.setSize(window.innerWidth, window.innerHeight);
});

// ---------- test hook: open with ?debug to inspect state from DevTools or automated tests ----------
if (new URLSearchParams(window.location.search).has('debug')) {
  window.__game = {
    THREE, camera, orbs,
    get state() { return state; },
    get score() { return score; },
    get combo() { return combo; },
    get timeLeft() { return timeLeft; },
  };
}

// ---------- main loop ----------
const timer = new THREE.Timer();
timer.connect(document);
let lastShownSecond = -1;
renderer.setAnimationLoop((time) => {
  timer.update(time);
  const dt = Math.min(timer.getDelta(), 0.05);
  const t = timer.getElapsed();

  if (state === 'playing') {
    timeLeft -= dt;
    const progress = 1 - Math.max(0, timeLeft) / ROUND_SECONDS;
    spawnTimer -= dt;
    const maxActive = Math.floor(THREE.MathUtils.lerp(3, 8, progress));
    if (spawnTimer <= 0 && orbs.filter((o) => o.active).length < maxActive) {
      spawnOrb(progress);
      spawnTimer = THREE.MathUtils.lerp(1.1, 0.45, progress);
    }
    updateOrbs(dt, t, progress);
    const sec = Math.ceil(timeLeft);
    if (sec !== lastShownSecond) { lastShownSecond = sec; hudDirty = true; }
    if (timeLeft <= 0) endRound();
  }

  updateLasers(dt);
  updateParticles(dt);
  footRing.material.color.setHSL(0.62, 0.8, 0.45 + Math.sin(t * 2) * 0.1);
  if (hudDirty) drawHud();
  renderer.render(scene, camera);
});
