"use strict";
/* Plongée VR — page de suivi en direct.
   Reçoit les infos des casques par le serveur (/events) et dessine :
   la scène en coupe, l'ordinateur de plongée, la carte vue de dessus et le profil de plongée.
   Ajoute ?demo à l'adresse pour voir la page avec un plongeur simulé, sans casque. */

const $ = (id) => document.getElementById(id);
const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
const lerp = (a, b, t) => a + (b - a) * t;
const smooth = (t) => t * t * (3 - 2 * t);
const rnd = (i) => { const s = Math.sin(i * 127.1 + 311.7) * 43758.5453; return s - Math.floor(s); };
const pad2 = (n) => String(n).padStart(2, "0");

const COLORS = ["#ffb020", "#3ddc97", "#ff5c8a", "#5cc8ff", "#c58cff", "#ffe14d"];
const OFFLINE_MS = 4000;
const NEAR = 5, FAR = 10; // distances entre binômes (m) : ensemble, ils s'éloignent, séparés
const colorFor = (id, fallback) => (/^[0-9A-F]{4}$/i.test(id) ? COLORS[parseInt(id, 16) % COLORS.length] : COLORS[fallback % COLORS.length]);

// Monde du jeu (mètres). Surface à 0, x vers le large, z le long du tombant.
const X0 = -27, X1 = 45, DMAX = 26;
const ZONE = { x0: -24, x1: 42, z0: -118, z1: 118 };
const WRECK = { x: 17, z: 50 };
const ARCH = { x: -1.6, z0: 17.5, z1: 23 }; // tunnel au pied du tombant (BuildWorld.cs)
const CHIMNEY = { z: -55, xTop: -19, xExit: -6.5 }; // trou du plateau (5 m) qui ressort sur le tombant (17 m)
const wallX = (z) => -8 + 3.4 * Math.sin(z * 0.045) + 1.8 * Math.sin(z * 0.11 + 1);
function defaultFloor(x, z) {
  const w = wallX(z);
  const bottom = 20 + 0.035 * Math.max(0, x - 6) - 1.7 * Math.exp(-Math.max(0, x - w) * 0.32);
  return lerp(5.2, bottom, smooth(clamp((x - (w - 6)) / 2, 0, 1)));
}

const divers = new Map();
let selected = null;
let linkOk = false;

function getDiver(id) {
  let d = divers.get(id);
  if (!d) {
    d = {
      id, color: colorFor(id, divers.size), data: null, history: [], profile: null,
      pos: null, face: 1, pitch: 0, kick: Math.random() * 6, arm: 0, lastBreaths: null, lastMsg: 0,
    };
    divers.set(id, d);
    if (!selected) selected = id;
    chipsDirty = true;
  }
  return d;
}

const nameOf = (d) => (d.data && d.data.name) || `Casque ${d.id}`;
const isOffline = (d, now) => now - d.lastMsg > OFFLINE_MS;

// ---------- réception ----------

function receive(m, age = 0) {
  const d = getDiver(m.id);
  const now = performance.now();
  if (m.history) d.history = m.history.map((h) => ({ t: h[0], depth: h[1], tank: h[2] }));
  if (m.profile && Array.isArray(m.profile.depths)) d.profile = m.profile;
  const t = m.time || 0;
  const last = d.history[d.history.length - 1];
  if (last && t + 1 < last.t) d.history = []; // nouvelle plongée
  if (!m.history && (!last || t - last.t >= 1)) d.history.push({ t, depth: m.depth, tank: m.tank });
  if (d.history.length > 7200) d.history.splice(0, d.history.length - 7200);

  if (d.lastBreaths !== null && m.breaths > d.lastBreaths && m.active && age < 1) {
    emitBreath(d, Math.min(m.breaths - d.lastBreaths, 2));
  }
  d.lastBreaths = m.breaths;
  if (d.data && d.data.name !== m.name) chipsDirty = true;
  d.data = m;
  d.lastMsg = Math.max(d.lastMsg, now - age * 1000);
  if (!d.pos) d.pos = { x: m.x, depth: m.depth };
}

function onMessage(m) {
  if (m.type === "snapshot") {
    for (const p of m.divers) receive(p, p.age || 0);
  } else if (m.type === "presence") {
    const now = performance.now();
    for (const p of m.divers) { const d = divers.get(p.id); if (d) d.lastMsg = Math.max(d.lastMsg, now - p.age * 1000); }
  } else if (m.type === "diver") {
    receive(m.diver);
  } else if (m.type === "rename") {
    const d = divers.get(m.id);
    if (d && d.data) d.data.name = m.name;
    chipsDirty = true;
  }
}

function connect() {
  const es = new EventSource("events");
  es.onopen = () => { linkOk = true; };
  es.onerror = () => { linkOk = false; };
  es.onmessage = (e) => { try { onMessage(JSON.parse(e.data)); } catch (err) { console.error(err); } };
}

// ---------- mode démo (sans casque) ----------

function startDemo() {
  linkOk = true;
  let t = 0, breaths = 0, tank = 200, bcd = 3.2, next = 0, seq = 0, maxD = 2.4;
  setInterval(() => {
    t += 0.2;
    const k = t / 60;
    const depth = k < 3 ? 2.4 + (17.5 - 2.4) * smooth(clamp(k / 3, 0, 1)) : k < 9 ? 17.5 + Math.sin(k * 1.3) * 1.2 : Math.max(4.5, 17.5 - (k - 9) * 4);
    const x = -2.5 + Math.sin(k * 0.8) * 3.5;
    maxD = Math.max(maxD, depth);
    if (t > next) { breaths++; next = t + 4 + Math.random(); }
    tank = Math.max(0, tank - 0.2 * (1 + depth / 10) * 0.075);
    const venting = k > 2.6 && k < 3.1, inflating = k > 3.1 && k < 3.3;
    bcd = clamp(bcd + (inflating ? 0.05 : 0) - (venting ? 0.03 : 0), 0, 16);
    receive({
      id: "DEMO", name: "Démo", device: "Simulation", app: "démo", seq: ++seq, time: t, depth, maxDepth: maxD,
      ascent: k > 9 ? 4 : -1, tank, tankStart: 200, reserve: 50, consumption: 1.6, toReserve: Math.floor((tank - 50) / 1.6),
      noDeco: Math.max(0, Math.round(60 - k * 3)), stop: 0, tooFast: false, inSafety: depth < 6 && maxD > 10, safetyLeft: 180,
      alert: "", alertLevel: 0, bcd, bcdMax: 16, buoyancy: Math.sin(t * 0.3) * 0.2, effort: 0.35 + Math.sin(t * 0.2) * 0.2, lpm: 22, breaths,
      inflating, venting, purge: 0.9, lamp: k > 1, active: true, ended: false, x, y: -depth, z: -2.6 + k * 6,
      fx: Math.cos(k * 0.8), fy: k < 3 ? -0.3 : 0.05, fz: 0.5, speed: 0.4, floor: defaultFloor(x, k * 6), battery: 0.76, ip: "—",
    });
  }, 200);
}

// ---------- particules ----------

const bubbles = [];
const pops = [];
function addBubble(x, depth, r0, vx = 0) {
  if (bubbles.length > 700 || depth < 0.1) return;
  bubbles.push({ x, depth, d0: depth, r0, vx, wob: Math.random() * 6.28, rise: 0.8 + Math.random() * 0.5 });
}
function emitBreath(d, times) {
  if (!d.reg) return;
  for (let n = 0; n < 9 * times + Math.random() * 6; n++) {
    addBubble(d.reg.x + (Math.random() - 0.5) * 0.25, d.reg.depth + Math.random() * 0.3, 1 + Math.random() * 2.2, (Math.random() - 0.5) * 0.2);
  }
}

const snow = Array.from({ length: 80 }, (_, i) => ({ x: lerp(X0, X1, rnd(i)), depth: lerp(0.5, DMAX, rnd(i + 99)), s: 0.6 + rnd(i + 7) }));
const schools = [
  { cx: -5.2, cd: 11.5, n: 20, color: "#ff8a2a", size: 0.32, rx: 2.2, rd: 1.4, sp: 0.22, seed: 1 },
  { cx: -4.5, cd: 16, n: 16, color: "#ff9f4f", size: 0.32, rx: 2, rd: 1.2, sp: 0.25, seed: 2 },
  { cx: 17, cd: 17.6, n: 10, color: "#ffd83a", size: 0.45, rx: 3, rd: 0.9, sp: 0.3, seed: 3 },
  { cx: 27, cd: 8.5, n: 24, color: "#b8c8d4", size: 0.42, rx: 6, rd: 1.8, sp: 0.45, seed: 4 },
];

// ---------- canevas ----------

function fit(canvas) {
  const dpr = window.devicePixelRatio || 1;
  const w = Math.max(1, Math.round(canvas.clientWidth * dpr)), h = Math.max(1, Math.round(canvas.clientHeight * dpr));
  if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; }
  const ctx = canvas.getContext("2d");
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  return { ctx, W: canvas.clientWidth, H: canvas.clientHeight };
}

function rr(ctx, x, y, w, h, r) {
  ctx.beginPath();
  if (ctx.roundRect) ctx.roundRect(x, y, w, h, r);
  else ctx.rect(x, y, w, h);
}

const view = { sx: (x) => x, sy: (d) => d, wx: (px) => px, wd: (py) => py, ppm: 10 };

// ---------- la scène en coupe ----------

function floorProfile(z) {
  const sel = divers.get(selected);
  const p = sel && sel.profile;
  const pts = [];
  for (let x = X0; x <= X1 + 0.01; x += 1) {
    let depth = defaultFloor(x, z);
    if (p) {
      const i = Math.round((x - p.x0) / p.dx);
      const j = clamp(i, 0, p.depths.length - 1);
      if (p.depths[j] > 0) depth = p.depths[j];
    }
    pts.push({ x, depth });
  }
  return pts;
}

let shownFloor = null;

function drawScene(t, dt) {
  const { ctx, W, H } = fit($("scene"));
  const L = 0, R = 0, top = Math.round(H * 0.085);
  const sx = (x) => L + ((x - X0) / (X1 - X0)) * (W - L - R);
  const sy = (d) => top + (d / DMAX) * (H - top);
  Object.assign(view, {
    sx, sy, wx: (px) => X0 + ((px - L) / (W - L - R)) * (X1 - X0), wd: (py) => ((py - top) / (H - top)) * DMAX,
    ppm: (W - L - R) / (X1 - X0), ppmY: (H - top) / DMAX,
  });
  const sel = divers.get(selected);
  const now = performance.now();

  // ciel
  const sky = ctx.createLinearGradient(0, 0, 0, top);
  sky.addColorStop(0, "#8fcbe6"); sky.addColorStop(1, "#d6eef6");
  ctx.fillStyle = sky; ctx.fillRect(0, 0, W, top + 4);
  ctx.fillStyle = "rgba(255,250,220,.9)";
  ctx.beginPath(); ctx.arc(W * 0.88, top * 0.45, top * 0.28, 0, 7); ctx.fill();

  // eau
  const wave = (px) => top + Math.sin(px * 0.035 + t * 1.6) * 1.6 + Math.sin(px * 0.011 - t * 0.7) * 1.4;
  const water = ctx.createLinearGradient(0, top, 0, H);
  water.addColorStop(0, "#2a93b8"); water.addColorStop(0.22, "#0f5b7f"); water.addColorStop(0.6, "#06304d"); water.addColorStop(1, "#021526");
  ctx.fillStyle = water;
  ctx.beginPath(); ctx.moveTo(0, H);
  for (let px = 0; px <= W; px += 8) ctx.lineTo(px, wave(px));
  ctx.lineTo(W, H); ctx.closePath(); ctx.fill();

  // rayons de lumière
  ctx.save(); ctx.globalCompositeOperation = "lighter";
  for (let i = 0; i < 6; i++) {
    const bx = W * (0.05 + 0.17 * i) + Math.sin(t * 0.13 + i * 2) * 40;
    const g = ctx.createLinearGradient(0, top, 0, H * 0.8);
    g.addColorStop(0, `rgba(150,220,255,${0.09 + 0.03 * Math.sin(t * 0.7 + i)})`); g.addColorStop(1, "rgba(150,220,255,0)");
    ctx.fillStyle = g;
    ctx.beginPath(); ctx.moveTo(bx - 14, top); ctx.lineTo(bx + 26, top); ctx.lineTo(bx + 26 + H * 0.35, H * 0.8); ctx.lineTo(bx - 14 + H * 0.2, H * 0.8); ctx.fill();
  }
  ctx.restore();

  // surface
  ctx.strokeStyle = "rgba(255,255,255,.75)"; ctx.lineWidth = 2;
  ctx.beginPath(); for (let px = 0; px <= W; px += 8) px ? ctx.lineTo(px, wave(px)) : ctx.moveTo(px, wave(px)); ctx.stroke();

  // grille des profondeurs
  ctx.font = "600 11px system-ui"; ctx.textBaseline = "middle";
  for (let m = 5; m < DMAX; m += 5) {
    ctx.strokeStyle = "rgba(190,230,255,.10)"; ctx.setLineDash([4, 6]); ctx.lineWidth = 1;
    ctx.beginPath(); ctx.moveTo(0, sy(m)); ctx.lineTo(W, sy(m)); ctx.stroke(); ctx.setLineDash([]);
    ctx.fillStyle = "rgba(210,235,250,.75)"; ctx.fillText(`${m} m`, 8, sy(m) - 8);
  }

  // repères du plongeur suivi : palier de sécurité, palier obligatoire
  const sd = sel && sel.data;
  if (sd && sd.maxDepth > 10 && (sd.inSafety || sd.depth < 9)) {
    ctx.fillStyle = "rgba(77,230,179,.10)"; ctx.fillRect(0, sy(3), W, sy(6) - sy(3));
    ctx.fillStyle = "rgba(140,255,210,.8)"; ctx.fillText("palier de sécurité 3 à 6 m", W - 170, sy(4.5));
  }
  if (sd && sd.stop > 0) {
    ctx.strokeStyle = "rgba(255,60,50,.9)"; ctx.setLineDash([8, 5]); ctx.lineWidth = 2;
    ctx.beginPath(); ctx.moveTo(0, sy(sd.stop)); ctx.lineTo(W, sy(sd.stop)); ctx.stroke(); ctx.setLineDash([]);
    ctx.fillStyle = "#ff6a5f"; ctx.fillText(`palier obligatoire ${sd.stop} m`, W - 170, sy(sd.stop) - 9);
  }

  // neige marine
  ctx.fillStyle = "rgba(220,240,255,.35)";
  for (const s of snow) {
    s.depth += dt * 0.05 * s.s; s.x += Math.sin(t * 0.2 + s.s * 9) * dt * 0.05;
    if (s.depth > DMAX) s.depth = 0.5;
    ctx.fillRect(sx(s.x), sy(s.depth), 1.3 * s.s, 1.3 * s.s);
  }

  // fond marin
  const z = sd ? sd.z : 0;
  const target = floorProfile(z);
  if (!shownFloor || shownFloor.length !== target.length) shownFloor = target.map((p) => ({ ...p }));
  const k = 1 - Math.exp(-dt * 3);
  shownFloor.forEach((p, i) => { p.depth = lerp(p.depth, target[i].depth, k); });
  drawSeabed(ctx, W, H, t, shownFloor, sx, sy);

  // bateau et mouillage
  drawBoat(ctx, sx(0.5), wave(sx(0.5)), view.ppm, t, sx, sy);

  // filets de limite de zone
  ctx.strokeStyle = "rgba(255,140,40,.55)"; ctx.setLineDash([3, 5]); ctx.lineWidth = 2;
  for (const x of [ZONE.x0, ZONE.x1]) { ctx.beginPath(); ctx.moveTo(sx(x), top + 6); ctx.lineTo(sx(x), H); ctx.stroke(); }
  ctx.setLineDash([]);

  drawFish(ctx, t, sx, sy);

  // plongeurs
  const order = [...divers.values()].filter((d) => d.data).sort((a, b) => (a.id === selected) - (b.id === selected));
  for (const d of order) updateAndDrawDiver(ctx, d, t, dt, now);

  // bulles (loi de Boyle : elles grossissent en remontant)
  ctx.lineWidth = 1;
  for (let i = bubbles.length - 1; i >= 0; i--) {
    const b = bubbles[i];
    b.depth -= dt * b.rise * (1 + b.r0 * 0.08);
    b.x += (Math.sin(t * 4 + b.wob) * 0.25 + b.vx) * dt;
    if (b.depth <= 0.05) { pops.push({ x: b.x, t }); bubbles.splice(i, 1); continue; }
    const r = b.r0 * Math.cbrt((1 + b.d0 / 10) / (1 + b.depth / 10)) * clamp(view.ppm / 14, 0.7, 1.6);
    const px = sx(b.x), py = sy(b.depth);
    ctx.fillStyle = "rgba(220,245,255,.18)"; ctx.strokeStyle = "rgba(235,250,255,.85)";
    ctx.beginPath(); ctx.arc(px, py, r, 0, 7); ctx.fill(); ctx.stroke();
    ctx.fillStyle = "rgba(255,255,255,.9)"; ctx.fillRect(px - r * 0.45, py - r * 0.45, Math.max(1, r * 0.35), Math.max(1, r * 0.35));
  }
  for (let i = pops.length - 1; i >= 0; i--) {
    const p = pops[i], a = (t - p.t) / 0.5;
    if (a > 1) { pops.splice(i, 1); continue; }
    ctx.strokeStyle = `rgba(255,255,255,${0.8 * (1 - a)})`;
    ctx.beginPath(); ctx.ellipse(sx(p.x), wave(sx(p.x)), 2 + a * 8, 1 + a * 2, 0, 0, 7); ctx.stroke();
  }

  // étiquettes, puis distance entre binômes, sans qu'elles se recouvrent
  const placed = [];
  const pairs = buddyPairs(now);
  for (const p of pairs) drawPairLine(ctx, p, false);
  for (const d of order) drawTag(ctx, d, now, placed);
  for (const p of pairs) drawPairLine(ctx, p, true, placed);
}

function drawSeabed(ctx, W, H, t, pts, sx, sy) {
  const sand = ctx.createLinearGradient(0, sy(4), 0, sy(DMAX));
  sand.addColorStop(0, "#c0a77a"); sand.addColorStop(0.45, "#8c785a"); sand.addColorStop(1, "#3f382f");
  ctx.fillStyle = sand;
  ctx.beginPath(); ctx.moveTo(sx(pts[0].x), H);
  for (const p of pts) ctx.lineTo(sx(p.x), sy(p.depth));
  ctx.lineTo(sx(pts[pts.length - 1].x), H); ctx.closePath(); ctx.fill();

  // le tombant : la plus grande marche du relief
  let best = -1, jump = 4;
  for (let i = 0; i < pts.length - 1; i++) { const j = pts[i + 1].depth - pts[i].depth; if (j > jump) { jump = j; best = i; } }
  if (best >= 0) {
    const a = pts[best], b = pts[best + 1];
    const rock = ctx.createLinearGradient(0, sy(a.depth), 0, sy(b.depth));
    rock.addColorStop(0, "#857262"); rock.addColorStop(1, "#3a312c");
    ctx.fillStyle = rock;
    ctx.beginPath();
    ctx.moveTo(sx(a.x - 3.5), sy(a.depth + 0.25));
    ctx.lineTo(sx(a.x - 0.8), sy(a.depth - 0.3));
    ctx.lineTo(sx(a.x + 0.5), sy(a.depth + 0.4));
    const steps = 10;
    for (let s = 1; s < steps; s++) {
      const f = s / steps;
      ctx.lineTo(sx(lerp(a.x + 0.4, b.x + 0.2, f * f) + (rnd(s + best * 13) - 0.5) * 1.4), sy(lerp(a.depth, b.depth, f)));
    }
    ctx.lineTo(sx(b.x + 1.2), sy(b.depth + 0.3));
    ctx.lineTo(sx(b.x + 1.2), H); ctx.lineTo(sx(a.x - 3.5), H); ctx.closePath(); ctx.fill();
    // strates et coraux accrochés à la paroi
    ctx.strokeStyle = "rgba(0,0,0,.18)"; ctx.lineWidth = 1;
    for (let s = 1; s < 9; s++) {
      const dd = lerp(a.depth, b.depth, s / 9);
      ctx.beginPath(); ctx.moveTo(sx(a.x - 3), sy(dd)); ctx.lineTo(sx(a.x + 0.2), sy(dd + 0.3)); ctx.stroke();
    }
    const coral = ["#e0675f", "#f29e38", "#b25fd6", "#e8d36b", "#ff7aa8"];
    for (let s = 0; s < 14; s++) {
      const f = rnd(s * 3 + 1);
      const dd = lerp(a.depth + 0.6, b.depth - 0.4, f);
      const xx = lerp(a.x + 0.6, b.x + 0.4, f * f) + 0.2;
      drawFan(ctx, sx(xx), sy(dd), view.ppm * (0.35 + rnd(s) * 0.4), coral[s % coral.length], t + s);
    }
  }

  // décor posé sur le fond
  for (let i = 0; i < pts.length; i++) {
    const p = pts[i], r = rnd(i * 7 + 3), px = sx(p.x + rnd(i) * 0.8), py = sy(p.depth) + 2;
    if (best >= 0 && i >= best - 1 && i <= best + 1) continue;
    if (r < 0.28) drawWeed(ctx, px, py, view.ppm * (0.5 + rnd(i + 5) * 0.9), t + i);
    else if (r < 0.38) { ctx.fillStyle = "#4d443c"; ctx.beginPath(); ctx.ellipse(px, py, view.ppm * (0.5 + rnd(i)), view.ppm * 0.35, 0, Math.PI, 0); ctx.fill(); }
    else if (r < 0.48) drawFan(ctx, px, py, view.ppm * (0.3 + rnd(i + 2) * 0.35), ["#e0675f", "#b25fd6", "#f29e38"][i % 3], t + i);
  }
  // rides du sable
  ctx.strokeStyle = "rgba(255,240,210,.12)"; ctx.lineWidth = 1;
  for (let i = 0; i < pts.length - 1; i++) {
    if (Math.abs(pts[i + 1].depth - pts[i].depth) > 1) continue;
    ctx.beginPath(); ctx.moveTo(sx(pts[i].x), sy(pts[i].depth) + 5); ctx.lineTo(sx(pts[i + 1].x) - 4, sy(pts[i + 1].depth) + 5); ctx.stroke();
  }
}

function drawWeed(ctx, x, y, h, t) {
  ctx.strokeStyle = "rgba(70,150,80,.85)"; ctx.lineWidth = 2; ctx.lineCap = "round";
  for (let b = -1; b <= 1; b++) {
    const sway = Math.sin(t * 1.1 + b) * h * 0.25;
    ctx.beginPath(); ctx.moveTo(x + b * 2, y);
    ctx.quadraticCurveTo(x + b * 3 + sway * 0.5, y - h * 0.6, x + b * 2 + sway, y - h * (1 - Math.abs(b) * 0.25)); ctx.stroke();
  }
}

function drawFan(ctx, x, y, r, color, t) {
  ctx.save(); ctx.translate(x, y); ctx.rotate(Math.sin(t * 0.8) * 0.05);
  ctx.strokeStyle = color; ctx.lineWidth = 1.4; ctx.lineCap = "round";
  for (let i = 0; i < 6; i++) {
    const a = -Math.PI / 2 + (i - 2.5) * 0.28;
    ctx.beginPath(); ctx.moveTo(0, 0); ctx.quadraticCurveTo(Math.cos(a) * r * 0.5, Math.sin(a) * r * 0.6, Math.cos(a) * r, Math.sin(a) * r); ctx.stroke();
  }
  ctx.restore();
}

function drawBoat(ctx, x, y, ppm, t, sx, sy) {
  const s = clamp(ppm * 0.9, 9, 18), bob = Math.sin(t * 1.4) * 1.5;
  // ligne de mouillage
  const floorAt = (shownFloor || []).find((p) => p.x >= 0.5);
  if (floorAt) {
    ctx.strokeStyle = "rgba(235,220,170,.55)"; ctx.lineWidth = 1.2;
    ctx.beginPath(); ctx.moveTo(x + s * 1.6, y + bob); ctx.quadraticCurveTo(x + s * 2.4, (y + sy(floorAt.depth)) / 2, sx(1.5), sy(floorAt.depth)); ctx.stroke();
  }
  ctx.save(); ctx.translate(x, y + bob); ctx.rotate(Math.sin(t * 1.1) * 0.03);
  ctx.fillStyle = "#f4f6f7";
  ctx.beginPath(); ctx.moveTo(-s * 2.2, -s * 0.5); ctx.lineTo(s * 2.3, -s * 0.5); ctx.lineTo(s * 1.7, s * 0.45); ctx.lineTo(-s * 1.8, s * 0.45); ctx.closePath(); ctx.fill();
  ctx.fillStyle = "#e5482f"; ctx.fillRect(-s * 2.1, -s * 0.28, s * 4.3, s * 0.18);
  ctx.fillStyle = "#dfe6ea"; ctx.fillRect(-s * 0.9, -s * 1.25, s * 1.5, s * 0.75);
  ctx.fillStyle = "#5aa7c9"; ctx.fillRect(-s * 0.7, -s * 1.1, s * 0.5, s * 0.35); ctx.fillRect(s * 0.0, -s * 1.1, s * 0.45, s * 0.35);
  ctx.fillStyle = "#c22"; ctx.fillRect(s * 1.6, -s * 1.9, s * 0.08, s * 1.4);
  ctx.fillStyle = "#fff"; ctx.fillRect(s * 1.68, -s * 1.9, s * 0.7, s * 0.45);
  ctx.fillStyle = "#c22"; ctx.beginPath(); ctx.moveTo(s * 1.68, -s * 1.9); ctx.lineTo(s * 2.38, -s * 1.45); ctx.lineTo(s * 1.68, -s * 1.45); ctx.fill();
  ctx.restore();
}

function drawFish(ctx, t, sx, sy) {
  for (const sc of schools) {
    const cx = sc.cx + Math.sin(t * 0.05 + sc.seed) * 1.5, cd = sc.cd + Math.sin(t * 0.07 + sc.seed * 2) * 0.6;
    for (let i = 0; i < sc.n; i++) {
      const p = rnd(sc.seed * 100 + i) * 6.28, q = rnd(sc.seed * 200 + i) * 6.28;
      const w = sc.sp * (0.8 + rnd(i + sc.seed) * 0.4);
      const x = cx + Math.cos(t * w + p) * sc.rx * (0.4 + rnd(i * 3) * 0.6);
      const d = cd + Math.sin(t * w * 1.3 + q) * sc.rd * (0.4 + rnd(i * 5) * 0.6);
      const dir = -Math.sin(t * w + p) >= 0 ? 1 : -1;
      fish(ctx, sx(x), sy(d), Math.max(4, sc.size * view.ppm), dir, sc.color, t * 8 + i);
    }
  }
  // un mérou qui patrouille au fond
  const u = (t / 70) % 2, f = u < 1 ? u : 2 - u;
  fish(ctx, sx(lerp(0, 36, smooth(f))), sy(18.3 + Math.sin(t * 0.3)), Math.max(14, view.ppm * 1.3), u < 1 ? 1 : -1, "#6b5a4d", t * 3);
}

function fish(ctx, x, y, len, dir, color, wag) {
  ctx.save(); ctx.translate(x, y); ctx.scale(dir, 1);
  ctx.fillStyle = color;
  ctx.beginPath(); ctx.ellipse(0, 0, len * 0.5, len * 0.22, 0, 0, 7); ctx.fill();
  const tw = Math.sin(wag) * len * 0.08;
  ctx.beginPath(); ctx.moveTo(-len * 0.42, 0); ctx.lineTo(-len * 0.78, -len * 0.22 + tw); ctx.lineTo(-len * 0.78, len * 0.22 + tw); ctx.closePath(); ctx.fill();
  if (len > 6) { ctx.fillStyle = "#111"; ctx.beginPath(); ctx.arc(len * 0.28, -len * 0.04, Math.max(0.8, len * 0.05), 0, 7); ctx.fill(); }
  ctx.restore();
}

// ---------- le petit plongeur ----------

function updateAndDrawDiver(ctx, d, t, dt, now) {
  const m = d.data;
  const k = 1 - Math.exp(-dt * 5);
  d.pos.x = lerp(d.pos.x, m.x, k);
  d.pos.depth = lerp(d.pos.depth, m.depth, k);
  if (Math.abs(m.fx) > 0.18) d.face = Math.sign(m.fx);
  const horiz = Math.hypot(m.fx, m.fz);
  d.pitch = lerp(d.pitch, clamp(Math.atan2(m.fy, Math.max(horiz, 0.05)), -1.0, 1.0), k);
  const effort = m.active ? m.effort : 0;
  d.kick += dt * (2.2 + effort * 7);
  d.arm = lerp(d.arm, m.venting ? 1 : 0, 1 - Math.exp(-dt * 6));
  const off = isOffline(d, now);

  const px = view.sx(d.pos.x), py = view.sy(d.pos.depth);
  const u = clamp(view.ppm * 3.2, 58, 120) / 10;
  const toScreen = (lx, ly) => {
    const c = Math.cos(-d.pitch), s = Math.sin(-d.pitch);
    return { x: px + d.face * (lx * c - ly * s), y: py + (lx * s + ly * c) };
  };
  const reg = toScreen(4.6 * u, 0.4 * u);
  d.reg = { x: view.wx(reg.x), depth: view.wd(reg.y) };
  d.screen = { x: px, y: py, u };

  ctx.save();
  if (off) ctx.globalAlpha = 0.45;
  if (d.id === selected) {
    const g = ctx.createRadialGradient(px, py, 0, px, py, 7 * u);
    g.addColorStop(0, d.color + "55"); g.addColorStop(1, d.color + "00");
    ctx.fillStyle = g; ctx.beginPath(); ctx.arc(px, py, 7 * u, 0, 7); ctx.fill();
  }
  ctx.translate(px, py); ctx.scale(d.face, 1); ctx.rotate(-d.pitch);

  // lampe
  if (m.lamp) {
    ctx.save(); ctx.globalCompositeOperation = "lighter";
    const g = ctx.createRadialGradient(4.8 * u, 1.1 * u, 0, 4.8 * u, 1.1 * u, 16 * u);
    g.addColorStop(0, "rgba(255,240,180,.45)"); g.addColorStop(1, "rgba(255,240,180,0)");
    ctx.fillStyle = g;
    ctx.beginPath(); ctx.moveTo(4.8 * u, 1.1 * u); ctx.lineTo(20 * u, -2.5 * u); ctx.lineTo(20 * u, 6.5 * u); ctx.closePath(); ctx.fill();
    ctx.restore();
  }

  const suit = "#15181d", suitFar = "#0c0e11";
  const leg = (sign, color) => {
    const a = Math.sin(d.kick) * (0.12 + effort * 0.42) * sign;
    ctx.save(); ctx.translate(-1.1 * u, 0.25 * u); ctx.rotate(a);
    ctx.strokeStyle = color; ctx.lineWidth = 0.75 * u; ctx.lineCap = "round";
    ctx.beginPath(); ctx.moveTo(0, 0); ctx.lineTo(-2.6 * u, 0.15 * u); ctx.stroke();
    ctx.fillStyle = sign > 0 ? d.color : shade(d.color);
    ctx.beginPath(); ctx.moveTo(-2.5 * u, -0.25 * u); ctx.lineTo(-4.6 * u, -0.45 * u + a * u); ctx.lineTo(-4.6 * u, 0.75 * u + a * u); ctx.lineTo(-2.5 * u, 0.45 * u); ctx.closePath(); ctx.fill();
    ctx.restore();
  };
  const arm = (hand, color, width) => {
    ctx.strokeStyle = color; ctx.lineWidth = width; ctx.lineCap = "round"; ctx.lineJoin = "round";
    ctx.beginPath(); ctx.moveTo(2.5 * u, 0.0); ctx.quadraticCurveTo(hand.ex * u, hand.ey * u, hand.x * u, hand.y * u); ctx.stroke();
  };

  leg(-1, suitFar);
  // bras gauche (côté caché) : tient l'inflateur, levé pour purger
  const left = { x: lerp(3.7, 3.1, d.arm), y: lerp(1.2, -2.9, d.arm), ex: lerp(3.4, 3.4, d.arm), ey: lerp(1.3, -1.2, d.arm) };
  ctx.strokeStyle = "#2b2b2b"; ctx.lineWidth = 0.18 * u;
  ctx.beginPath(); ctx.moveTo(2.2 * u, -0.8 * u); ctx.quadraticCurveTo(2.8 * u, -1.4 * u, left.x * u, left.y * u); ctx.stroke();
  arm(left, suitFar, 0.55 * u);
  ctx.fillStyle = "#333"; ctx.fillRect(left.x * u - 0.2 * u, left.y * u - 0.35 * u, 0.45 * u, 0.5 * u);

  // bouteille
  const tankG = ctx.createLinearGradient(0, -1.8 * u, 0, -0.8 * u);
  tankG.addColorStop(0, "#ffd75a"); tankG.addColorStop(1, "#c2900f");
  ctx.fillStyle = tankG; rr(ctx, -1.0 * u, -1.8 * u, 3.6 * u, 1.0 * u, 0.5 * u); ctx.fill();
  ctx.fillStyle = "#9aa3a8"; ctx.fillRect(2.5 * u, -1.6 * u, 0.45 * u, 0.55 * u);
  // corps
  ctx.fillStyle = suit; rr(ctx, -1.3 * u, -0.85 * u, 4.3 * u, 1.7 * u, 0.8 * u); ctx.fill();
  // gilet : il gonfle avec l'air qu'il contient
  const b = 0.12 + clamp(m.bcd / (m.bcdMax || 16), 0, 1) * 0.9;
  ctx.fillStyle = m.inflating ? mix(d.color, "#ffffff", 0.35 + 0.15 * Math.sin(t * 20)) : d.color;
  rr(ctx, 0.0, (-0.95 - b * 0.55) * u, 2.7 * u, (1.8 + b) * u, 0.7 * u); ctx.fill();
  ctx.strokeStyle = "rgba(0,0,0,.35)"; ctx.lineWidth = 0.1 * u; ctx.stroke();
  leg(1, suit);
  // tête : cagoule, visage, masque, détendeur
  ctx.fillStyle = suit; ctx.beginPath(); ctx.arc(3.75 * u, -0.15 * u, 0.9 * u, 0, 7); ctx.fill();
  ctx.fillStyle = "#f1c6a0"; ctx.beginPath(); ctx.ellipse(4.2 * u, 0.05 * u, 0.45 * u, 0.58 * u, 0, 0, 7); ctx.fill();
  ctx.fillStyle = "rgba(140,215,255,.95)"; rr(ctx, 4.0 * u, -0.62 * u, 0.78 * u, 0.55 * u, 0.15 * u); ctx.fill();
  ctx.strokeStyle = "#0b0b0b"; ctx.lineWidth = 0.13 * u; ctx.stroke();
  ctx.beginPath(); ctx.moveTo(4.0 * u, -0.4 * u); ctx.lineTo(3.0 * u, -0.5 * u); ctx.stroke();
  ctx.strokeStyle = "#222"; ctx.lineWidth = 0.14 * u;
  ctx.beginPath(); ctx.moveTo(4.45 * u, 0.45 * u); ctx.quadraticCurveTo(3.6 * u, 0.9 * u, 2.8 * u, -1.2 * u); ctx.stroke();
  ctx.fillStyle = "#333"; ctx.beginPath(); ctx.arc(4.6 * u, 0.42 * u, 0.24 * u, 0, 7); ctx.fill();
  // bras droit (côté visible) avec l'ordinateur au poignet
  arm({ x: 4.7, y: 1.15, ex: 3.6, ey: 1.4 }, suit, 0.6 * u);
  ctx.fillStyle = "#222"; rr(ctx, 3.9 * u, 0.95 * u, 0.6 * u, 0.42 * u, 0.1 * u); ctx.fill();
  ctx.fillStyle = m.alertLevel >= 2 ? "#ff3b30" : "#4de6b3"; ctx.fillRect(3.98 * u, 1.02 * u, 0.44 * u, 0.26 * u);
  if (m.lamp) { ctx.fillStyle = "#ffe9a8"; ctx.beginPath(); ctx.arc(4.85 * u, 1.15 * u, 0.22 * u, 0, 7); ctx.fill(); }
  ctx.restore();

  // purge : l'air du gilet s'échappe par l'inflateur levé
  if (m.venting && m.active) {
    const v = toScreen(left.x * u, left.y * u - 0.4 * u);
    const rate = 6 + 34 * clamp(m.purge, 0, 1);
    for (let n = 0; n < rate * dt + Math.random(); n++) addBubble(view.wx(v.x), view.wd(v.y), 2 + Math.random() * 2.5 * m.purge, (Math.random() - 0.5) * 0.4);
  }
}

function drawTag(ctx, d, now, placed = []) {
  if (!d.screen) return;
  const m = d.data, off = isOffline(d, now);
  const { x, y, u } = d.screen;
  const label = `${nameOf(d)}  ${m.depth.toFixed(1)} m`;
  ctx.font = "700 12px system-ui";
  const w = ctx.measureText(label).width + 26, h = 20, tx = clamp(x - w / 2, 4, ctx.canvas.clientWidth - w - 4);
  let ty = Math.max(24, y - 3.4 * u - 26);
  // deux plongeurs proches : l'étiquette passe sous le plongeur plutôt que sur l'autre étiquette
  if (overlaps({ x: tx, y: ty - 20, w, h: h + 20 }, placed)) ty = y + 2.6 * u + 22;
  placed.push({ x: tx, y: ty - 20, w, h: h + 20 });
  ctx.fillStyle = off ? "rgba(60,70,80,.85)" : "rgba(4,16,28,.82)"; rr(ctx, tx, ty, w, h, 10); ctx.fill();
  ctx.strokeStyle = d.id === selected ? d.color : "rgba(255,255,255,.2)"; ctx.lineWidth = 1.5; ctx.stroke();
  ctx.fillStyle = d.color; ctx.beginPath(); ctx.arc(tx + 11, ty + h / 2, 4.5, 0, 7); ctx.fill();
  ctx.fillStyle = "#eef6fb"; ctx.textBaseline = "middle"; ctx.fillText(label, tx + 20, ty + h / 2 + 0.5);
  let extra = off ? "hors ligne" : m.alertLevel >= 2 ? m.alert : m.ended ? m.endTitle : "";
  if (extra) {
    ctx.font = "700 11px system-ui";
    const w2 = ctx.measureText(extra).width + 16, blink = m.alertLevel >= 3 && Math.floor(now / 350) % 2;
    ctx.fillStyle = off ? "#59636c" : m.alertLevel >= 2 ? (blink ? "#7a0d08" : "#ff2a1f") : "#0d7333";
    rr(ctx, clamp(x - w2 / 2, 4, ctx.canvas.clientWidth - w2 - 4), ty - 19, w2, 17, 8); ctx.fill();
    ctx.fillStyle = "#fff"; ctx.fillText(extra, clamp(x - w2 / 2, 4, ctx.canvas.clientWidth - w2 - 4) + 8, ty - 10);
  }
}

// ---------- binômes ----------

function buddyPairs(now) {
  const list = [...divers.values()].filter((d) => d.data && !isOffline(d, now));
  const pairs = [];
  for (let i = 0; i < list.length; i++) {
    for (let j = i + 1; j < list.length; j++) {
      const a = list[i], b = list[j], A = a.data, B = b.data;
      const dist = Math.hypot(A.x - B.x, A.y - B.y, A.z - B.z);
      pairs.push({ a, b, dist, dy: Math.abs(A.depth - B.depth), level: dist <= NEAR ? "near" : dist <= FAR ? "mid" : "far" });
    }
  }
  return pairs;
}

const PAIR_COLORS = { near: "#4de6b3", mid: "#ffcc1a", far: "#ff2a1f" };
const PAIR_TEXT = { near: "Ensemble", mid: "Ils s'éloignent", far: "Séparés : trop loin l'un de l'autre !" };

function overlaps(r, placed) { return placed.some((q) => r.x < q.x + q.w && q.x < r.x + r.w && r.y < q.y + q.h && q.y < r.y + r.h); }

function drawPairLine(ctx, p, withLabel, placed = []) {
  if (!p.a.screen || !p.b.screen) return;
  const A = p.a.screen, B = p.b.screen, color = PAIR_COLORS[p.level];
  ctx.save();
  if (!withLabel) {
    ctx.strokeStyle = color; ctx.lineWidth = 2; ctx.setLineDash([7, 6]); ctx.globalAlpha = 0.85;
    ctx.beginPath(); ctx.moveTo(A.x, A.y); ctx.lineTo(B.x, B.y); ctx.stroke();
    ctx.restore();
    return;
  }
  const label = `${p.dist.toFixed(1)} m`;
  ctx.font = "700 13px system-ui";
  const w = ctx.measureText(label).width + 16;
  // à côté du milieu de la ligne, pour ne cacher ni la ligne ni les plongeurs
  let mx = (A.x + B.x) / 2 + w / 2 + 14, my = (A.y + B.y) / 2;
  if (mx + w / 2 > ctx.canvas.clientWidth - 4) mx = (A.x + B.x) / 2 - w / 2 - 14;
  for (let k = 0; k < 6 && overlaps({ x: mx - w / 2, y: my - 11, w, h: 22 }, placed); k++) my -= 24;
  placed.push({ x: mx - w / 2, y: my - 11, w, h: 22 });
  ctx.globalAlpha = 1; ctx.fillStyle = "rgba(4,16,28,.88)"; rr(ctx, mx - w / 2, my - 11, w, 22, 11); ctx.fill();
  ctx.strokeStyle = color; ctx.lineWidth = 1.5; ctx.stroke();
  ctx.fillStyle = color; ctx.textBaseline = "middle"; ctx.textAlign = "center"; ctx.fillText(label, mx, my + 0.5); ctx.textAlign = "start";
  ctx.restore();
}

let pairsKey = "";
function updatePairs(now) {
  const pairs = buddyPairs(now);
  const html = !pairs.length ? `<p class="none">La distance s'affiche quand deux plongeurs sont en ligne.</p>` : pairs.map((p) => `<div class="pair ${p.level}">
      <div class="who"><i style="background:${p.a.color}"></i>${escapeHtml(nameOf(p.a))} ↔ <i style="background:${p.b.color}"></i>${escapeHtml(nameOf(p.b))}</div>
      <div class="dist">${p.dist.toFixed(1)} m</div>
      <div class="state">${PAIR_TEXT[p.level]} · écart de profondeur ${p.dy.toFixed(1)} m</div>
    </div>`).join("");
  if (html !== pairsKey) { pairsKey = html; $("pairs").innerHTML = html; }
}

function shade(hex) { return mix(hex, "#000000", 0.35); }
function mix(a, b, f) {
  const p = (h) => [1, 3, 5].map((i) => parseInt(h.slice(i, i + 2), 16));
  const A = p(a), B = p(b);
  return "#" + A.map((v, i) => Math.round(lerp(v, B[i], f)).toString(16).padStart(2, "0")).join("");
}

// ---------- carte vue de dessus ----------

function drawMap() {
  const { ctx, W, H } = fit($("map"));
  const P = 6;
  const mx = (z) => P + ((z + 122) / 244) * (W - 2 * P);
  const my = (x) => P + ((x + 27) / 72) * (H - 2 * P);
  ctx.fillStyle = "#082a44"; rr(ctx, 0, 0, W, H, 8); ctx.fill();
  // plateau (5 m) côté terre, tombant, large (20 m)
  ctx.fillStyle = "#1f6b86";
  ctx.beginPath(); ctx.moveTo(mx(-122), 0);
  for (let z = -122; z <= 122; z += 3) ctx.lineTo(mx(z), my(wallX(z)));
  ctx.lineTo(mx(122), 0); ctx.closePath(); ctx.fill();
  ctx.strokeStyle = "#b39a7c"; ctx.lineWidth = 2;
  ctx.beginPath(); for (let z = -122; z <= 122; z += 3) z === -122 ? ctx.moveTo(mx(z), my(wallX(z))) : ctx.lineTo(mx(z), my(wallX(z))); ctx.stroke();
  // zone autorisée
  ctx.strokeStyle = "rgba(255,140,40,.7)"; ctx.setLineDash([4, 4]); ctx.lineWidth = 1.2;
  ctx.strokeRect(mx(ZONE.z0), my(ZONE.x0), mx(ZONE.z1) - mx(ZONE.z0), my(ZONE.x1) - my(ZONE.x0)); ctx.setLineDash([]);
  // fil d'Ariane jaune du bateau vers l'épave
  ctx.strokeStyle = "rgba(255,210,20,.8)"; ctx.lineWidth = 1.5;
  ctx.beginPath(); ctx.moveTo(mx(0.4), my(0)); ctx.lineTo(mx(WRECK.z - 8), my(WRECK.x - 6)); ctx.stroke();
  // épave et bateau
  ctx.save(); ctx.translate(mx(WRECK.z), my(WRECK.x)); ctx.rotate(-0.4);
  ctx.fillStyle = "#8a6f55"; rr(ctx, -9, -3, 18, 6, 3); ctx.fill(); ctx.restore();
  // arche : un petit pont de roche
  ctx.strokeStyle = "#c9b08f"; ctx.lineWidth = 3; ctx.lineCap = "round";
  ctx.beginPath(); ctx.moveTo(mx(ARCH.z0), my(ARCH.x) - 3); ctx.lineTo(mx(ARCH.z1), my(ARCH.x) - 3); ctx.moveTo(mx(ARCH.z0), my(ARCH.x) + 3); ctx.lineTo(mx(ARCH.z1), my(ARCH.x) + 3); ctx.stroke(); ctx.lineCap = "butt";
  // cheminée : entrée sur le plateau, conduit sous la roche, sortie sur le tombant
  ctx.strokeStyle = "rgba(201,176,143,.8)"; ctx.setLineDash([2, 3]); ctx.lineWidth = 2;
  ctx.beginPath(); ctx.moveTo(mx(CHIMNEY.z), my(CHIMNEY.xTop)); ctx.lineTo(mx(CHIMNEY.z), my(CHIMNEY.xExit)); ctx.stroke(); ctx.setLineDash([]);
  ctx.fillStyle = "#0a1a26"; ctx.strokeStyle = "#c9b08f"; ctx.lineWidth = 2;
  ctx.beginPath(); ctx.arc(mx(CHIMNEY.z), my(CHIMNEY.xTop), 4, 0, 7); ctx.fill(); ctx.stroke();
  ctx.beginPath(); ctx.arc(mx(CHIMNEY.z), my(CHIMNEY.xExit), 3, 0, 7); ctx.fill(); ctx.stroke();
  ctx.fillStyle = "#fff"; ctx.beginPath(); ctx.moveTo(mx(0) - 5, my(0) - 3); ctx.lineTo(mx(0) + 6, my(0)); ctx.lineTo(mx(0) - 5, my(0) + 3); ctx.fill();
  ctx.font = "600 10px system-ui"; ctx.fillStyle = "rgba(230,245,255,.75)"; ctx.textBaseline = "alphabetic";
  ctx.fillText("plateau 5 m", mx(-110), my(-20)); ctx.fillText("tombant", mx(-60), my(wallX(-60)) + 13); ctx.fillText("large 20 m", mx(-110), my(30));
  ctx.fillText("épave", mx(WRECK.z) + 11, my(WRECK.x) + 4); ctx.fillText("arche", mx(ARCH.z1) + 4, my(ARCH.x) + 14); ctx.fillText("cheminée", mx(CHIMNEY.z) + 7, my(CHIMNEY.xTop) + 3); ctx.fillText("bateau", mx(0) + 8, my(0) - 5);
  // plongeurs et distance entre binômes
  const now = performance.now();
  for (const p of buddyPairs(now)) {
    ctx.strokeStyle = PAIR_COLORS[p.level]; ctx.lineWidth = 1.5; ctx.setLineDash([3, 3]);
    ctx.beginPath(); ctx.moveTo(mx(p.a.data.z), my(p.a.data.x)); ctx.lineTo(mx(p.b.data.z), my(p.b.data.x)); ctx.stroke(); ctx.setLineDash([]);
  }
  for (const d of divers.values()) {
    if (!d.data) continue;
    const m = d.data, x = mx(m.z), y = my(m.x), sel = d.id === selected;
    const len = Math.hypot(m.fz, m.fx) || 1;
    ctx.globalAlpha = isOffline(d, now) ? 0.4 : 1;
    ctx.strokeStyle = d.color; ctx.lineWidth = 2;
    ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + (m.fz / len) * 12, y + (m.fx / len) * 12); ctx.stroke();
    ctx.fillStyle = d.color; ctx.beginPath(); ctx.arc(x, y, sel ? 5.5 : 4, 0, 7); ctx.fill();
    if (sel) { ctx.strokeStyle = "#fff"; ctx.lineWidth = 1.5; ctx.stroke(); }
    ctx.globalAlpha = 1;
  }
}

// ---------- profils de plongée (les deux plongeurs suivis) ----------

function drawChart() {
  const { ctx, W, H } = fit($("chart"));
  ctx.clearRect(0, 0, W, H);
  const shown = slots.map((id) => divers.get(id)).filter((d) => d && d.history.length >= 2);
  const Lp = 40, Rp = 46, Tp = 8, Bp = 22;
  if (!shown.length) {
    ctx.fillStyle = "#8eaabd"; ctx.font = "13px system-ui"; ctx.textAlign = "center"; ctx.textBaseline = "middle";
    ctx.fillText("Les profils se tracent dès que la plongée commence.", W / 2, H / 2); ctx.textAlign = "start";
    return;
  }
  const lastT = Math.max(...shown.map((d) => d.history[d.history.length - 1].t));
  const tMax = Math.max(600, Math.ceil((lastT + 60) / 300) * 300);
  const maxDepth = Math.max(...shown.flatMap((d) => d.history.map((h) => h.depth)));
  const dMax = Math.max(25, Math.ceil((maxDepth + 2) / 5) * 5);
  const x = (t) => Lp + (t / tMax) * (W - Lp - Rp);
  const y = (v) => Tp + (v / dMax) * (H - Tp - Bp);
  const yt = (bar) => Tp + (1 - bar / 200) * (H - Tp - Bp);

  ctx.font = "11px system-ui"; ctx.textBaseline = "middle"; ctx.lineWidth = 1;
  ctx.fillStyle = "rgba(77,230,179,.08)"; ctx.fillRect(Lp, y(3), W - Lp - Rp, y(6) - y(3));
  for (let v = 0; v <= dMax; v += 5) {
    ctx.strokeStyle = "rgba(140,190,220,.13)"; ctx.beginPath(); ctx.moveTo(Lp, y(v)); ctx.lineTo(W - Rp, y(v)); ctx.stroke();
    ctx.fillStyle = "#8eaabd"; ctx.textAlign = "right"; ctx.fillText(`${v} m`, Lp - 6, y(v));
  }
  ctx.textAlign = "left";
  for (const bar of [0, 50, 100, 150, 200]) { ctx.fillStyle = bar === 50 ? "#ff8a7a" : "#8eaabd"; ctx.fillText(`${bar} b`, W - Rp + 6, yt(bar)); }
  const step = tMax > 1800 ? 600 : 300;
  ctx.textAlign = "center"; ctx.textBaseline = "top";
  for (let s = 0; s <= tMax; s += step) {
    ctx.strokeStyle = "rgba(140,190,220,.10)"; ctx.beginPath(); ctx.moveTo(x(s), Tp); ctx.lineTo(x(s), H - Bp); ctx.stroke();
    ctx.fillStyle = "#8eaabd"; ctx.fillText(`${s / 60} min`, x(s), H - Bp + 5);
  }
  ctx.textAlign = "start";
  ctx.strokeStyle = "rgba(255,80,60,.45)"; ctx.beginPath(); ctx.moveTo(Lp, yt(50)); ctx.lineTo(W - Rp, yt(50)); ctx.stroke();

  for (const d of shown) {
    const hist = d.history;
    ctx.globalAlpha = 0.18; ctx.fillStyle = d.color;
    ctx.beginPath(); ctx.moveTo(x(hist[0].t), y(0));
    for (const h of hist) ctx.lineTo(x(h.t), y(h.depth));
    ctx.lineTo(x(hist[hist.length - 1].t), y(0)); ctx.closePath(); ctx.fill();
    ctx.globalAlpha = 1;
    ctx.strokeStyle = d.color; ctx.lineWidth = 2; ctx.lineJoin = "round";
    ctx.beginPath(); hist.forEach((h, i) => (i ? ctx.lineTo(x(h.t), y(h.depth)) : ctx.moveTo(x(h.t), y(h.depth)))); ctx.stroke();
    ctx.setLineDash([5, 4]); ctx.lineWidth = 1.4; ctx.globalAlpha = 0.8;
    ctx.beginPath(); hist.forEach((h, i) => (i ? ctx.lineTo(x(h.t), yt(h.tank)) : ctx.moveTo(x(h.t), yt(h.tank)))); ctx.stroke();
    ctx.setLineDash([]); ctx.globalAlpha = 1;
    const cur = hist[hist.length - 1];
    ctx.fillStyle = d.color; ctx.beginPath(); ctx.arc(x(cur.t), y(cur.depth), 4, 0, 7); ctx.fill();
  }
}

// ---------- colonnes des plongeurs : ordinateur et tuiles ----------

const C = { green: "#59d940", yellow: "#ffcc1a", red: "#ff2a1f", violet: "#8c33cc", blue: "#5cc8ff" };
const slots = [null, null];
const panels = [$("slotA"), $("slotB")];
panels.forEach((el, i) => {
  el.appendChild($("panelTemplate").content.cloneNode(true));
  el.querySelector(".ren").addEventListener("click", () => renameDiver(slots[i]));
});

const q = (el, cls) => el.querySelector("." + cls);
function setT(el, cls, v) { const e = q(el, cls); if (e.textContent !== v) e.textContent = v; return e; }
function setH(el, cls, v) { const e = q(el, cls); if (e.innerHTML !== v) e.innerHTML = v; return e; }
function setBar(el, cls, f, color) { const e = q(el, cls); e.style.width = `${clamp(f, 0, 1) * 100}%`; e.style.background = color; }

// Les deux premiers plongeurs prennent chacun un côté ; un casque hors ligne cède sa place à un casque en ligne.
function fillSlots(now) {
  for (let i = 0; i < 2; i++) if (slots[i] && !divers.has(slots[i])) slots[i] = null;
  const free = [...divers.values()].filter((d) => d.data && !slots.includes(d.id)).sort((a, b) => isOffline(a, now) - isOffline(b, now));
  for (let i = 0; i < 2; i++) if (!slots[i] && free.length) slots[i] = free.shift().id;
  for (let i = 0; i < 2; i++) {
    const d = divers.get(slots[i]);
    if (d && isOffline(d, now) && free.length && !isOffline(free[0], now)) slots[i] = free.shift().id;
  }
  if (!divers.has(selected)) selected = slots[0];
}

function updateSlot(el, d, now) {
  el.classList.toggle("empty-slot", !d || !d.data);
  if (!d || !d.data) { el.style.removeProperty("--slot"); el.classList.remove("off", "alarm"); return; }
  const m = d.data, off = isOffline(d, now);
  el.style.setProperty("--slot", d.color);
  el.classList.toggle("off", off);
  el.classList.toggle("alarm", !off && m.alertLevel >= 2);

  setT(el, "nm", nameOf(d));
  setT(el, "st", off ? `hors ligne depuis ${Math.round((now - d.lastMsg) / 1000)} s` : "en direct").classList.toggle("live", !off);
  setT(el, "info", `Casque ${d.id} · ${m.ip || "?"} · appli ${m.app || "?"}`);

  setT(el, "c-depth", m.depth.toFixed(1));
  setT(el, "c-max", m.maxDepth.toFixed(1));
  const s = Math.floor(m.time);
  setT(el, "c-time", `${Math.floor(s / 60)}:`);
  setT(el, "c-sec", pad2(s % 60));
  setT(el, "c-tank", String(Math.round(m.tank))).classList.toggle("danger", m.tank <= m.reserve);
  setT(el, "c-ttr", `${m.toReserve}:`);
  if (m.stop > 0) { setH(el, "c-ndlab", "DECO<br>STOP"); setT(el, "c-nd", `${m.stop}m`).className = "mid c-nd danger"; }
  else { setH(el, "c-ndlab", "NO<br>DECO"); setT(el, "c-nd", String(m.noDeco)).className = "mid c-nd" + (m.noDeco <= 5 ? " warn" : ""); }
  setBar(el, "b-ascent", m.ascent / 12, m.tooFast ? C.red : C.violet);
  setBar(el, "b-n2", m.stop > 0 ? 1 : Math.max(0.04, 1 - m.noDeco / 99), m.stop > 0 ? C.red : m.noDeco <= 5 ? C.yellow : C.green);
  setBar(el, "b-tank", m.tank / m.tankStart, m.tank <= m.reserve ? C.red : m.tank <= 100 ? C.yellow : C.green);
  setT(el, "c-status", m.alertLevel ? m.alert : `AIR 21%   GILET ${m.bcd.toFixed(1)} L`).className = "status c-status" + (m.alertLevel ? ` l${m.alertLevel}` : "");

  const end = q(el, "endbox");
  end.hidden = !m.ended;
  if (m.ended) {
    setT(el, "e-title", m.endTitle);
    setT(el, "e-advice", m.endAdvice);
    setT(el, "e-stats", `Durée ${pad2(Math.floor(s / 60))}:${pad2(s % 60)} · Max ${m.maxDepth.toFixed(1)} m · Reste ${Math.round(m.tank)} bar`);
  }

  setT(el, "t-bcd", `${m.bcd.toFixed(1)} L`);
  setBar(el, "m-bcd", m.bcd / m.bcdMax, C.blue);
  const bs = m.inflating ? "Gonfle…" : m.venting && m.purge < 0.5 ? "Purge faible : inflateur trop bas" : m.venting ? "Purge" : " ";
  setT(el, "t-bcdstate", bs).className = "t-bcdstate" + (m.venting && m.purge < 0.5 ? " warn" : "");
  setT(el, "t-buoy", `${m.buoyancy >= 0 ? "+" : ""}${m.buoyancy.toFixed(1)} kg`);
  setT(el, "t-buoystate", m.buoyancy > 0.3 ? "Tend à monter" : m.buoyancy < -0.3 ? "Tend à descendre" : "Équilibré ✓");
  setT(el, "t-lpm", `${Math.round(m.lpm)} L/min`);
  setBar(el, "m-effort", m.effort, m.effort > 0.6 ? C.yellow : C.blue);
  setT(el, "t-effort", m.effort < 0.25 ? "Calme" : m.effort < 0.6 ? "Effort modéré" : "Gros effort");
  setT(el, "t-ascent", m.ascent > 0.5 ? `↑ ${m.ascent.toFixed(1)} m/min` : m.ascent < -0.5 ? `↓ ${(-m.ascent).toFixed(1)} m/min` : "Stable");
  setBar(el, "m-ascent", m.ascent / 12, m.tooFast ? C.red : C.violet);
  setT(el, "t-cons", `${m.consumption.toFixed(1)} bar/min`);
  setT(el, "t-floor", m.floor > 0 ? `Fond ${m.floor.toFixed(1)} m, ${Math.max(0, m.floor - m.depth).toFixed(1)} m sous lui` : " ");
  setT(el, "t-batt", m.battery >= 0 ? `Batterie ${Math.round(m.battery * 100)} %` : "Batterie –");
  setT(el, "t-lamp", m.lamp ? "Lampe allumée" : "Lampe éteinte");
}

function updatePanels() {
  const now = performance.now();
  $("empty").hidden = divers.size > 0;
  const online = [...divers.values()].filter((x) => x.data && !isOffline(x, now)).length;
  $("link").className = "link " + (linkOk ? (online ? "on" : "") : "off");
  const lt = $("linkText"), text = !linkOk ? "Serveur injoignable" : online ? `${online} casque${online > 1 ? "s" : ""} en ligne` : "Serveur prêt · aucun casque";
  if (lt.textContent !== text) lt.textContent = text;
  fillSlots(now);
  panels.forEach((el, i) => updateSlot(el, divers.get(slots[i]), now));
  renderChips(now);
  updatePairs(now);
}

let chipsDirty = true, chipsKey = "";
function renderChips(now) {
  const list = [...divers.values()].filter((d) => d.data);
  const key = list.map((d) => `${d.id}|${nameOf(d)}|${slots.indexOf(d.id)}|${isOffline(d, now)}|${d.data.alertLevel >= 2}`).join(";");
  if (!chipsDirty && key === chipsKey) {
    for (const d of list) { const e = document.querySelector(`.chip[data-id="${d.id}"] .dp`); if (e) e.textContent = `${d.data.depth.toFixed(1)} m`; }
    return;
  }
  chipsDirty = false; chipsKey = key;
  $("chips").innerHTML = list.map((d) => {
    const side = slots.indexOf(d.id);
    const cls = ["chip", side >= 0 ? "sel" : "", isOffline(d, now) ? "off" : "", d.data.alertLevel >= 2 ? "alarm" : ""].join(" ");
    const where = side === 0 ? "◀ " : side === 1 ? "" : "";
    const after = side === 1 ? " ▶" : "";
    return `<button class="${cls}" data-id="${d.id}" type="button" title="${side >= 0 ? "Affiché sur le côté" : "Cliquer pour l'afficher sur le côté"}">${where}<span class="sw" style="background:${d.color}"></span>${escapeHtml(nameOf(d))}<span class="dp">${d.data.depth.toFixed(1)} m</span>${after}</button>`;
  }).join("");
}
const escapeHtml = (s) => s.replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);

// Avec plus de deux casques : cliquer sur un plongeur l'affiche dans la colonne de droite.
$("chips").addEventListener("click", (e) => {
  const b = e.target.closest(".chip");
  if (!b) return;
  const id = b.dataset.id;
  if (!slots.includes(id)) slots[slots[0] ? 1 : 0] = id;
  selected = id; chipsDirty = true;
});
$("scene").addEventListener("click", (e) => {
  const r = e.currentTarget.getBoundingClientRect();
  const x = e.clientX - r.left, y = e.clientY - r.top;
  let best = null, dist = 60;
  for (const d of divers.values()) {
    if (!d.screen) continue;
    const dd = Math.hypot(d.screen.x - x, d.screen.y - y);
    if (dd < dist) { dist = dd; best = d; }
  }
  if (best) { selected = best.id; chipsDirty = true; }
});
async function renameDiver(id) {
  const d = divers.get(id);
  if (!d) return;
  const name = prompt("Nom du plongeur (vide = nom par défaut)", d.data && d.data.name ? d.data.name : "");
  if (name === null) return;
  if (!/^[0-9A-F]{4}$/i.test(d.id) || d.id === "DEMO") { d.data.name = name; chipsDirty = true; return; }
  try {
    await fetch("rename", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ id: d.id, name }) });
  } catch (err) { alert("Impossible de joindre le serveur."); }
}

// ---------- boucle d'animation ----------

let last = performance.now(), panelTimer = 0, slowTimer = 0;
function frame(now) {
  const dt = Math.min(0.1, (now - last) / 1000);
  last = now;
  const t = now / 1000;
  drawScene(t, dt);
  panelTimer -= dt; slowTimer -= dt;
  if (panelTimer <= 0) { panelTimer = 0.1; updatePanels(); }
  if (slowTimer <= 0) { slowTimer = 0.25; drawMap(); drawChart(); }
  requestAnimationFrame(frame);
}

if (new URLSearchParams(location.search).has("demo")) startDemo();
else connect();
requestAnimationFrame(frame);
