// Castle of Dice: ability icons for the six new heroes (Maren, Kestrel, Grisa, Fennick, Wren, Vesper), 2026-11-30.
// Same faceted style and frame as gen.js (helpers copied from there). Writes icon_<Name>.html per icon and sheet.html;
// render each with headless Edge at 256x256: msedge.exe --headless=new --default-background-color=00000000 --window-size=256,256 --screenshot=UI_Icon_<Name>.png icon_<Name>.html
const fs = require('fs');

// ---------- colour helpers ----------
function hexToRgb(h) { h = h.replace('#', ''); return [0, 2, 4].map(i => parseInt(h.substr(i, 2), 16)); }
function rgbToHex(r) { return '#' + r.map(v => Math.max(0, Math.min(255, Math.round(v))).toString(16).padStart(2, '0')).join(''); }
function shade(h, t) {
  const c = hexToRgb(h);
  return rgbToHex(t >= 0 ? c.map(v => v + (255 - v) * t) : c.map(v => v * (1 + t)));
}

// ---------- geometry helpers ----------
const LIGHT = norm([-0.55, -0.83]);
function norm(v) { const l = Math.hypot(v[0], v[1]) || 1; return [v[0] / l, v[1] / l]; }
function add(a, b) { return [a[0] + b[0], a[1] + b[1]]; }
function sub(a, b) { return [a[0] - b[0], a[1] - b[1]]; }
function mul(a, s) { return [a[0] * s, a[1] * s]; }
function lerp(a, b, t) { return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]; }
function centroid(pts) { const s = pts.reduce((a, p) => add(a, p), [0, 0]); return mul(s, 1 / pts.length); }
function dot(a, b) { return a[0] * b[0] + a[1] * b[1]; }
function P(pts) { return pts.map(p => `${p[0].toFixed(1)},${p[1].toFixed(1)}`).join(' '); }
function ngon(c, r, n, rot = 0, ry = null) {
  const out = [];
  for (let i = 0; i < n; i++) {
    const a = rot + i * 2 * Math.PI / n;
    out.push([c[0] + Math.cos(a) * r, c[1] + Math.sin(a) * (ry == null ? r : ry)]);
  }
  return out;
}
function frameAxis(base, tip) { const u = norm(sub(tip, base)); return { u, v: [-u[1], u[0]] }; }
function at(p, ax, a, b) { return add(add(p, mul(ax.u, a)), mul(ax.v, b)); }

const INK = '#17120f';

function poly(pts, fill, extra = '') { return `<polygon points="${P(pts)}" fill="${fill}" ${extra}/>`; }
function outline(pts, w = 8) { return poly(pts, INK, `stroke="${INK}" stroke-width="${w}" stroke-linejoin="round"`); }

// Faceted (low-poly) fill: a fan of triangles from the centre, each lit by its outward direction.
function facet(pts, base, opts = {}) {
  const c = opts.c || centroid(pts);
  const amt = opts.amt == null ? 0.42 : opts.amt;
  let s = '';
  for (let i = 0; i < pts.length; i++) {
    const a = pts[i], b = pts[(i + 1) % pts.length];
    const d = dot(norm(sub(lerp(a, b, 0.5), c)), LIGHT);
    s += poly([c, a, b], shade(base, d * amt), `stroke="${shade(base, d * amt)}" stroke-width="0.6" stroke-linejoin="round"`);
  }
  return s;
}
// Outline + facets in one go
function gem(pts, base, opts = {}) { return outline(pts, opts.w || 8) + facet(pts, base, opts); }

// A two-tone bevelled strip (blade, handle): light on the left of the axis, dark on the right
function bevel(base, tip, wBase, wTip, color, opts = {}) {
  const ax = frameAxis(base, tip);
  const L = [at(base, ax, 0, -wBase), at(tip, ax, 0, -wTip)];
  const R = [at(base, ax, 0, wBase), at(tip, ax, 0, wTip)];
  const all = opts.point ? [L[0], at(tip, ax, 0, 0), R[0]] : [L[0], L[1], R[1], R[0]];
  let s = outline(all, opts.w || 7);
  if (opts.point) {
    s += poly([L[0], at(tip, ax, 0, 0), base], shade(color, 0.35));
    s += poly([R[0], at(tip, ax, 0, 0), base], shade(color, -0.25));
  } else {
    s += poly([L[0], L[1], tip, base], shade(color, 0.3));
    s += poly([R[0], R[1], tip, base], shade(color, -0.25));
  }
  return s;
}

function sparkle(c, r, color = '#ffffff', op = 1) {
  const [x, y] = c, k = r * 0.22;
  return `<path d="M${x} ${y - r} L${x + k} ${y - k} L${x + r} ${y} L${x + k} ${y + k} L${x} ${y + r} L${x - k} ${y + k} L${x - r} ${y} L${x - k} ${y - k} Z" fill="${color}" opacity="${op}"/>`;
}
function glow(c, r, color, op = 0.6, id) {
  return `<defs><radialGradient id="${id}"><stop offset="0" stop-color="${color}" stop-opacity="${op}"/><stop offset="1" stop-color="${color}" stop-opacity="0"/></radialGradient></defs><circle cx="${c[0]}" cy="${c[1]}" r="${r}" fill="url(#${id})"/>`;
}

// ---------- frames ----------
function iconFrame(name, bg, inner) {
  return `<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">
<defs><radialGradient id="bg_${name}" cx="50%" cy="42%" r="70%"><stop offset="0" stop-color="${shade(bg, 0.12)}"/><stop offset="0.65" stop-color="${shade(bg, -0.35)}"/><stop offset="1" stop-color="${shade(bg, -0.7)}"/></radialGradient></defs>
<rect x="0" y="0" width="256" height="256" fill="#2f2b27"/>
<rect x="10" y="10" width="236" height="236" fill="url(#bg_${name})"/>
<rect x="10" y="10" width="236" height="236" fill="none" stroke="#b7b0a5" stroke-width="3"/>
<path d="M1 1 L12 12 M255 1 L244 12 M1 255 L12 244 M255 255 L244 244" stroke="#b7b0a5" stroke-width="3"/>
${inner}
</svg>`;
}
function crestFrame(name, bg, inner) {
  return `<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">
<defs><linearGradient id="cb_${name}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${shade(bg, 0.15)}"/><stop offset="1" stop-color="${shade(bg, -0.55)}"/></linearGradient>
<linearGradient id="cg_${name}" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffe7a0"/><stop offset="0.5" stop-color="#d9a640"/><stop offset="1" stop-color="#8a5f1c"/></linearGradient></defs>
<rect x="6" y="6" width="244" height="244" rx="34" fill="${INK}"/>
<rect x="12" y="12" width="232" height="232" rx="30" fill="url(#cg_${name})"/>
<rect x="26" y="26" width="204" height="204" rx="20" fill="url(#cb_${name})"/>
<rect x="26" y="26" width="204" height="204" rx="20" fill="none" stroke="${INK}" stroke-opacity="0.5" stroke-width="3"/>
${inner}
</svg>`;
}

// ---------- reusable parts ----------
const STEEL = '#b9c4cf', GOLD = '#e8b54a', LEATHER = '#7b4a2a', WOOD = '#8a5a32';

function sword(base, tip, o = {}) {
  const ax = frameAxis(base, tip);
  const len = Math.hypot(tip[0] - base[0], tip[1] - base[1]);
  const guardAt = o.guardAt || 0.30;
  const g = lerp(base, tip, guardAt);
  const bw = o.bladeW || 13;
  let s = '';
  // grip and pommel
  s += bevel(base, g, 7, 7, o.grip || LEATHER);
  const pom = at(base, ax, -6, 0);
  s += gem(ngon(pom, o.pommel || 13, 6, 0.3), GOLD);
  // blade
  const bladeStart = at(g, ax, 6, 0);
  const bl = [at(bladeStart, ax, 0, -bw), at(tip, ax, -bw * 2.2, -bw * 0.8), tip, at(tip, ax, -bw * 2.2, bw * 0.8), at(bladeStart, ax, 0, bw)];
  s += outline(bl, 8);
  s += poly([bl[0], bl[1], tip, bladeStart], shade(o.blade || STEEL, 0.38));
  s += poly([bl[4], bl[3], tip, bladeStart], shade(o.blade || STEEL, -0.22));
  // fuller line
  s += `<line x1="${at(bladeStart, ax, 8, 0)[0]}" y1="${at(bladeStart, ax, 8, 0)[1]}" x2="${at(tip, ax, -bw * 3, 0)[0]}" y2="${at(tip, ax, -bw * 3, 0)[1]}" stroke="${shade(o.blade || STEEL, -0.45)}" stroke-width="3" stroke-linecap="round"/>`;
  // crossguard
  const gw = o.guardW || 34;
  const gq = [at(g, ax, -6, -gw), at(g, ax, 6, -gw), at(g, ax, 6, gw), at(g, ax, -6, gw)];
  s += gem(gq, GOLD, { amt: 0.35 });
  s += gem(ngon(at(g, ax, 0, 0), 7, 4, Math.PI / 4), '#c0392b', { w: 5 });
  return s;
}

function dagger(base, tip, o = {}) {
  return sword(base, tip, Object.assign({ guardAt: 0.36, bladeW: 11, guardW: 22, pommel: 10 }, o));
}

function puff(c, r, color) {
  // faceted cloud puff: lit from the top-left
  return gem(ngon(c, r, 9, 0.2), color, { amt: 0.35, w: 7 });
}

function scroll(seal, sealColor, accent) {
  let s = '';
  // sheet
  const sheet = [[74, 64], [182, 64], [178, 194], [78, 194]];
  s += outline(sheet, 8);
  s += poly(sheet, '#ead9a8');
  s += poly([[74, 64], [128, 64], [128, 194], [78, 194]], '#f3e6bd');
  // text lines
  for (let y = 92; y <= 170; y += 16) s += `<line x1="92" y1="${y}" x2="${y > 150 ? 140 : 164}" y2="${y}" stroke="#b49a63" stroke-width="4" stroke-linecap="round"/>`;
  // rolls
  for (const y of [60, 198]) {
    const roll = [[62, y - 11], [194, y - 11], [194, y + 11], [62, y + 11]];
    s += outline(roll, 8);
    s += poly([[62, y - 11], [194, y - 11], [194, y], [62, y]], '#f6ebc8');
    s += poly([[62, y], [194, y], [194, y + 11], [62, y + 11]], '#c9b07a');
    s += gem(ngon([62, y], 11, 6), '#a8875a', { w: 6 });
    s += gem(ngon([194, y], 11, 6), '#a8875a', { w: 6 });
  }
  // wax seal
  s += glow([150, 168], 46, accent, 0.55, 'sg' + seal);
  s += gem(ngon([150, 168], 26, 10, 0.1), sealColor, { amt: 0.45 });
  s += seal === 'ward'
    ? `<polygon points="${P(ngon([150, 168], 13, 6, Math.PI / 6))}" fill="none" stroke="#f1e2ff" stroke-width="4"/><circle cx="150" cy="168" r="4" fill="#f1e2ff"/>`
    : `<path d="M150 150 C 160 162 162 170 156 180 C 152 186 146 186 143 180 C 139 172 146 168 150 150 Z" fill="#ffd36a" stroke="#fff3c4" stroke-width="2"/>`;
  return s;
}

function flask(neckTop, bodyPts, liquidPts, glass, liquid, cork) {
  let s = '';
  s += outline(bodyPts, 9);
  s += facet(bodyPts, glass, { amt: 0.25 });
  s += facet(liquidPts, liquid, { amt: 0.45 });
  // glass highlight
  s += `<path d="M${bodyPts[1][0] + 10} ${bodyPts[1][1] + 18} Q ${bodyPts[1][0] - 2} ${bodyPts[1][1] + 50} ${bodyPts[1][0] + 8} ${bodyPts[1][1] + 80}" stroke="#ffffff" stroke-opacity="0.7" stroke-width="6" fill="none" stroke-linecap="round"/>`;
  s += gem(cork, '#a8754a', { amt: 0.3, w: 7 });
  return s;
}


// ---------- new parts ----------
const BG_CLERIC = '#7a5c12', BG_RANGER = '#2b5a22', BG_BARB = '#7a3510', BG_BARD = '#5e1838', BG_DRUID = '#45560f', BG_WARLOCK = '#4a1656';
const WOODL = '#9a6a3a', HOLY = '#ffd86a', VIOLET = '#a35cf0', LEAF = '#5fb83a';

function line(a, b, color, w, extra = '') { return `<line x1="${a[0].toFixed(1)}" y1="${a[1].toFixed(1)}" x2="${b[0].toFixed(1)}" y2="${b[1].toFixed(1)}" stroke="${color}" stroke-width="${w}" stroke-linecap="round" ${extra}/>`; }
function inkPath(d, color, w) { return `<path d="${d}" fill="none" stroke="${INK}" stroke-width="${w + 7}" stroke-linecap="round" stroke-linejoin="round"/><path d="${d}" fill="none" stroke="${color}" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round"/>`; }

function arrow(base, tip, o = {}) {
  const ax = frameAxis(base, tip);
  const headLen = o.head || 30, hw = o.headW || 15;
  const neck = at(tip, ax, -headLen, 0);
  let s = bevel(base, neck, 5, 5, o.shaft || WOODL);
  const f0 = at(base, ax, 4, 0), f1 = at(base, ax, 34, 0);
  for (const side of [-1, 1]) s += gem([f0, at(f0, ax, -6, side * 16), at(f1, ax, 0, side * 12), f1], o.fletch || '#e8e1d0', { w: 6, amt: 0.3 });
  s += gem([neck, at(neck, ax, 0, -hw), tip, at(neck, ax, 0, hw)], o.headColor || STEEL, { w: 7, amt: 0.4 });
  return s;
}
function sunDisc(c, r, color = HOLY, rays = 12) {
  let s = '';
  for (let i = 0; i < rays; i++) {
    const a = i * 2 * Math.PI / rays + 0.13, r1 = r * 1.15, r2 = r * (i % 2 ? 1.5 : 1.75);
    s += line([c[0] + Math.cos(a) * r1, c[1] + Math.sin(a) * r1], [c[0] + Math.cos(a) * r2, c[1] + Math.sin(a) * r2], shade(color, 0.3), 6);
  }
  s += gem(ngon(c, r, 12, 0.1), color, { amt: 0.45 });
  return s;
}
function heart(c, r, color) {
  const [x, y] = c;
  const pts = [[x, y + r * 0.95], [x - r * 0.95, y + r * 0.05], [x - r * 1.0, y - r * 0.45], [x - r * 0.62, y - r * 0.85], [x - r * 0.18, y - r * 0.72], [x, y - r * 0.4],
    [x + r * 0.18, y - r * 0.72], [x + r * 0.62, y - r * 0.85], [x + r * 1.0, y - r * 0.45], [x + r * 0.95, y + r * 0.05]];
  return gem(pts, color, { c: [x, y - r * 0.15], amt: 0.45 });
}
function note(c, s = 1, color = '#fff3c4') {
  const [x, y] = c;
  let o = `<g transform="translate(${x} ${y}) scale(${s})">`;
  o += `<ellipse cx="0" cy="0" rx="13" ry="10" transform="rotate(-25)" fill="${INK}" stroke="${INK}" stroke-width="7"/>`;
  o += `<rect x="7" y="-48" width="6" height="48" fill="${INK}" stroke="${INK}" stroke-width="6"/>`;
  o += `<path d="M10 -48 Q 30 -40 26 -20" fill="none" stroke="${INK}" stroke-width="12" stroke-linecap="round"/>`;
  o += `<ellipse cx="0" cy="0" rx="13" ry="10" transform="rotate(-25)" fill="${color}"/>`;
  o += `<rect x="8" y="-48" width="4" height="48" fill="${color}"/>`;
  o += `<path d="M10 -48 Q 30 -40 26 -20" fill="none" stroke="${color}" stroke-width="5" stroke-linecap="round"/>`;
  return o + '</g>';
}
function bolt(pts, color = '#ffe36a') { return gem(pts, color, { w: 7, amt: 0.35 }); }
function axeHead(c, s, color = STEEL, flip = 1) {
  // bearded crescent blade: narrow at the haft, a long curved cutting edge away from it
  const raw = [[-4, -12], [18, -16], [40, -40], [54, -56], [62, -30], [66, 0], [62, 30], [54, 56], [40, 40], [18, 16], [-4, 12]];
  const pts = raw.map(p => [c[0] + p[0] * s * flip, c[1] + p[1] * s]);
  let o = gem(pts, color, { c: [c[0] + 30 * s * flip, c[1]], amt: 0.42 });
  // bright cutting edge
  const edge = [[54, -50], [61, -28], [64, 0], [61, 28], [54, 50]].map(p => `${(c[0] + p[0] * s * flip).toFixed(1)},${(c[1] + p[1] * s).toFixed(1)}`).join(' ');
  o += `<polyline points="${edge}" fill="none" stroke="#f4f8fb" stroke-width="${(5 * s).toFixed(1)}" stroke-linejoin="round" stroke-linecap="round"/>`;
  return o;
}
function leaf(c, len, ang, color = LEAF) {
  const ax = { u: [Math.cos(ang), Math.sin(ang)], v: [-Math.sin(ang), Math.cos(ang)] };
  const pts = [c, at(c, ax, len * 0.35, -len * 0.28), at(c, ax, len, 0), at(c, ax, len * 0.35, len * 0.28)];
  return gem(pts, color, { w: 6, amt: 0.4 }) + line(c, at(c, ax, len * 0.8, 0), shade(color, -0.35), 2.5);
}
function vine(d, color = '#4f8a2a') { return inkPath(d, color, 9); }
function thorns(points, color = '#d9c59a') {
  return points.map(([x, y, a]) => gem([[x, y], [x + Math.cos(a - 0.5) * 9, y + Math.sin(a - 0.5) * 9], [x + Math.cos(a) * 20, y + Math.sin(a) * 20], [x + Math.cos(a + 0.5) * 9, y + Math.sin(a + 0.5) * 9]], color, { w: 4, amt: 0.3 })).join('');
}
function d20(c, r, color) {
  const out = ngon(c, r, 6, -Math.PI / 2);
  let s = gem(out, color, { amt: 0.4 });
  const inner = ngon(c, r * 0.6, 3, -Math.PI / 2);
  s += facet(inner, shade(color, 0.25), { amt: 0.2 });
  s += `<polygon points="${P(inner)}" fill="none" stroke="${INK}" stroke-opacity="0.55" stroke-width="3"/>`;
  for (let i = 0; i < 6; i++) s += line(out[i], inner[Math.floor(((i + 1) % 6) / 2)], INK, 2, 'stroke-opacity="0.45"');
  return s;
}

const NEW = [];
function hicon(name, label, hero, bg, inner) { NEW.push({ name, label, hero, svg: iconFrame(name, bg, inner) }); }

// ================= Sister Maren (Cleric): gold =================
hicon('MaceOfDawn', 'Mace of Dawn', 'Maren', BG_CLERIC, (() => {
  let s = glow([160, 92], 90, HOLY, 0.55, 'md_g');
  s += `<path d="M48 210 Q 70 90 200 52 Q 96 110 48 210 Z" fill="#fff3d0" opacity="0.35"/>`;
  s += bevel([64, 206], [150, 112], 8, 8, LEATHER);
  s += gem(ngon([60, 210], 12, 6, 0.3), GOLD);
  s += gem(ngon([128, 136], 10, 6, 0.3), GOLD, { w: 6 });
  const c = [164, 96];
  for (let i = 0; i < 6; i++) {
    const a = i * Math.PI / 3 + 0.25;
    s += gem([add(c, [Math.cos(a - 0.3) * 18, Math.sin(a - 0.3) * 18]), add(c, [Math.cos(a) * 48, Math.sin(a) * 48]), add(c, [Math.cos(a + 0.3) * 18, Math.sin(a + 0.3) * 18])], STEEL, { w: 6, amt: 0.45 });
  }
  s += gem(ngon(c, 24, 8, 0.2), '#d2dbe4', { amt: 0.45 });
  s += gem(ngon(c, 9, 6, 0), GOLD, { w: 5 });
  s += sparkle([206, 58], 16, '#fff3c4') + sparkle([92, 70], 9, '#fff3c4');
  return s;
})());

hicon('SacredFlame', 'Sacred Flame', 'Maren', BG_CLERIC, (() => {
  let s = glow([128, 120], 110, '#fff0b0', 0.7, 'sf_g');
  s += `<rect x="96" y="20" width="64" height="200" fill="#fff6d0" opacity="0.25"/>`;
  s += gem([[128, 34], [160, 98], [176, 150], [160, 196], [128, 212], [96, 196], [80, 150], [96, 98]], '#ffcf4a', { c: [128, 160], amt: 0.4 });
  s += facet([[128, 84], [150, 132], [152, 170], [128, 194], [104, 170], [106, 132]], '#fff1a8', { c: [128, 170], amt: 0.25 });
  s += facet([[128, 130], [140, 160], [128, 184], [116, 160]], '#ffffff', { amt: 0.1 });
  s += gem([[60, 214], [196, 214], [186, 228], [70, 228]], '#8d8676', { w: 6, amt: 0.3 });
  s += sparkle([186, 64], 13, '#ffffff') + sparkle([70, 96], 10, '#fff3c4') + sparkle([196, 150], 7, '#fff3c4');
  return s;
})());

hicon('HealingWord', 'Healing Word', 'Maren', BG_CLERIC, (() => {
  let s = glow([128, 120], 110, '#9dffb0', 0.5, 'hw_g');
  s += heart([128, 128], 66, '#e8463a');
  s += gem([[120, 92], [136, 92], [136, 112], [156, 112], [156, 128], [136, 128], [136, 160], [120, 160], [120, 128], [100, 128], [100, 112], [120, 112]], HOLY, { w: 5, amt: 0.3, c: [128, 122] });
  for (const [x, y, r] of [[60, 70, 12], [196, 74, 14], [204, 176, 9], [52, 168, 8]]) s += sparkle([x, y], r, '#d8ffd8');
  return s;
})());

hicon('ShieldOfFaith', 'Shield of Faith', 'Maren', BG_CLERIC, (() => {
  let s = glow([128, 120], 116, HOLY, 0.45, 'sof_g');
  s += `<circle cx="128" cy="124" r="98" fill="none" stroke="#fff3c4" stroke-opacity="0.55" stroke-width="5" stroke-dasharray="14 10"/>`;
  const outer = [[66, 52], [190, 52], [196, 118], [128, 216], [60, 118]], c = [128, 112];
  s += gem(outer, '#2c3f7a', { c, amt: 0.35 });
  s += `<polygon points="${P(outer.map(p => lerp(c, p, 0.86)))}" fill="none" stroke="${GOLD}" stroke-width="6"/>`;
  s += sunDisc([128, 116], 22, HOLY, 12);
  s += sparkle([198, 54], 15) + sparkle([58, 190], 9, '#fff3c4');
  return s;
})());

hicon('RadiantBurst', 'Radiant Burst', 'Maren', BG_CLERIC, (() => {
  let s = glow([128, 128], 124, '#fff0b0', 0.75, 'rb_g');
  for (let i = 0; i < 16; i++) {
    const a = i * Math.PI / 8, r1 = 50, r2 = i % 2 ? 96 : 112;
    s += gem([[128 + Math.cos(a - 0.12) * r1, 128 + Math.sin(a - 0.12) * r1], [128 + Math.cos(a) * r2, 128 + Math.sin(a) * r2], [128 + Math.cos(a + 0.12) * r1, 128 + Math.sin(a + 0.12) * r1]], i % 2 ? '#ffe08a' : '#fff1b8', { w: 5, amt: 0.3 });
  }
  s += gem(ngon([128, 128], 46, 12, 0.1), '#ffd24a', { amt: 0.45 });
  s += facet(ngon([122, 120], 22, 8, 0.2), '#fff8dc', { amt: 0.2 });
  s += `<circle cx="128" cy="128" r="70" fill="none" stroke="#ffffff" stroke-opacity="0.6" stroke-width="4"/>`;
  return s;
})());

// ================= Kestrel Thornwood (Ranger): moss green =================
hicon('AimedShot', 'Aimed Shot', 'Kestrel', BG_RANGER, (() => {
  let s = '';
  const c = [176, 84];
  for (const [r, col] of [[56, '#efe2c2'], [40, '#c0392b'], [24, '#efe2c2'], [10, '#c0392b']]) s += `<circle cx="${c[0]}" cy="${c[1]}" r="${r}" fill="${col}" stroke="${INK}" stroke-width="5"/>`;
  s += `<path d="M30 230 L ${c[0] - 6} ${c[1] + 6}" stroke="#fff3d0" stroke-opacity="0.35" stroke-width="18" stroke-linecap="round"/>`;
  s += arrow([44, 212], [c[0] + 2, c[1] - 2], { fletch: '#e8e1d0' });
  s += sparkle([c[0] + 4, c[1] - 4], 14, '#ffffff');
  return s;
})());

hicon('EnsnaringArrow', 'Ensnaring Arrow', 'Kestrel', BG_RANGER, (() => {
  let s = glow([128, 128], 100, '#9be37a', 0.35, 'ea_g');
  s += arrow([48, 208], [206, 50], { fletch: '#d9e8c0', headColor: '#c9d3db' });
  s += vine('M60 120 C 90 200, 130 60, 150 150 S 190 120, 206 160', '#4f8a2a');
  s += vine('M84 196 C 120 150, 150 200, 176 110', '#5ea233');
  s += leaf([150, 150], 30, -0.6) + leaf([206, 160], 26, 0.4) + leaf([84, 196], 24, 2.6) + leaf([176, 110], 26, -1.2);
  s += sparkle([208, 48], 13, '#e9ffd8');
  return s;
})());

hicon('Volley', 'Volley', 'Kestrel', BG_RANGER, (() => {
  let s = `<path d="M30 230 Q 110 60 230 40" fill="none" stroke="#fff3d0" stroke-opacity="0.25" stroke-width="14"/>`;
  s += arrow([40, 136], [122, 214], { head: 26, headW: 13 });
  s += arrow([98, 70], [180, 160], { head: 26, headW: 13 });
  s += arrow([150, 30], [222, 112], { head: 24, headW: 12 });
  s += gem([[60, 224], [200, 224], [190, 236], [70, 236]], '#5a4a32', { w: 6, amt: 0.3 });
  s += sparkle([206, 196], 10, '#ffffff') + sparkle([56, 60], 9, '#e9ffd8');
  return s;
})());

hicon('Camouflage', 'Camouflage', 'Kestrel', BG_RANGER, (() => {
  let s = glow([128, 140], 100, '#7ad36a', 0.3, 'cm_g');
  const hood = [[128, 44], [176, 70], [196, 130], [186, 206], [70, 206], [60, 130], [80, 70]];
  s += gem(hood, '#2f5a2a', { c: [128, 120], amt: 0.35 });
  s += gem([[128, 92], [160, 110], [166, 160], [128, 190], [90, 160], [96, 110]], '#10180e', { c: [128, 140], amt: 0.1, w: 5 });
  s += `<ellipse cx="112" cy="136" rx="9" ry="5" fill="#d8ff9a"/><ellipse cx="144" cy="136" rx="9" ry="5" fill="#d8ff9a"/>`;
  s += leaf([40, 120], 46, -0.4, '#6cbf3a') + leaf([216, 110], 46, 3.5, '#5aa832') + leaf([46, 200], 44, -0.9, '#4f9a2c') + leaf([212, 200], 44, 4.0, '#6cbf3a') + leaf([128, 236], 40, -1.57, '#5aa832') + leaf([150, 36], 34, 2.4, '#7acc44');
  return s;
})());

hicon('PiercingShot', 'Piercing Shot', 'Kestrel', BG_RANGER, (() => {
  let s = glow([150, 110], 100, '#bff0ff', 0.4, 'ps_g');
  for (const [w, op] of [[30, 0.18], [16, 0.35]]) s += `<path d="M30 226 L 228 30" stroke="#e8fbff" stroke-opacity="${op}" stroke-width="${w}" stroke-linecap="round"/>`;
  s += gem([[96, 96], [150, 86], [166, 150], [110, 166]], '#8a5a32', { c: [130, 128], amt: 0.35 });
  s += line([104, 116], [158, 106], '#5e3c20', 4) + line([108, 140], [162, 132], '#5e3c20', 4);
  s += arrow([36, 220], [212, 44], { head: 34, headW: 17, headColor: '#d6f6ff' });
  for (const [x, y, a] of [[176, 80, -0.6], [186, 104, 0.2], [96, 172, 2.4], [82, 150, 3.0]]) s += gem([[x, y], [x + Math.cos(a) * 16, y + Math.sin(a) * 16], [x + Math.cos(a + 0.7) * 10, y + Math.sin(a + 0.7) * 10]], '#a8754a', { w: 4, amt: 0.3 });
  s += sparkle([214, 42], 15, '#ffffff');
  return s;
})());

// ================= Grisa Stonejaw (Barbarian): rust =================
hicon('CleavingAxe', 'Cleaving Axe', 'Grisa', BG_BARB, (() => {
  let s = `<path d="M36 120 Q 120 20 226 80 Q 120 50 36 120 Z" fill="#fff0d0" opacity="0.45"/>`;
  s += bevel([70, 222], [150, 54], 8, 8, '#6a3f22');
  s += line([88, 184], [106, 146], '#c9a46a', 5);
  s += `<g transform="rotate(25 150 70)">${gem([[150, 58], [118, 70], [150, 82]], '#aab4be', { w: 6, amt: 0.4 })}${axeHead([150, 70], 1.05, '#c3ccd5')}</g>`;
  s += gem(ngon([150, 62], 12, 6, 0.3), '#8a5a32', { w: 5 });
  s += sparkle([214, 132], 13, '#ffffff') + sparkle([200, 40], 9, '#fff3c4');
  return s;
})());

hicon('Rage', 'Rage', 'Grisa', BG_BARB, (() => {
  let s = glow([128, 130], 116, '#ff4a2a', 0.6, 'rg_g');
  for (const f of [[[70, 200], [56, 96], [100, 150]], [[186, 200], [204, 96], [156, 150]], [[110, 120], [128, 30], [146, 120]], [[92, 140], [80, 60], [120, 120]], [[164, 140], [176, 60], [136, 120]]]) s += gem(f, '#ff6a1f', { w: 6, amt: 0.35 });
  const fist = [[78, 118], [176, 112], [188, 140], [184, 196], [150, 218], [96, 214], [74, 186]];
  s += gem(fist, '#8fa36a', { c: [130, 160], amt: 0.35 });
  for (let i = 0; i < 4; i++) s += gem([[84 + i * 24, 112], [106 + i * 24, 110], [108 + i * 24, 140], [86 + i * 24, 142]], '#9db478', { w: 5, amt: 0.35 });
  s += gem([[150, 150], [190, 140], [192, 168], [156, 176]], '#88a064', { w: 5, amt: 0.35 });
  s += line([92, 176], [120, 196], '#c0392b', 8) + line([122, 174], [150, 194], '#c0392b', 8);
  s += sparkle([206, 60], 11, '#ffd45a');
  return s;
})());

hicon('GroundSlam', 'Ground Slam', 'Grisa', BG_BARB, (() => {
  let s = glow([128, 190], 100, '#ffb070', 0.5, 'gs_g');
  s += gem([[24, 186], [232, 186], [220, 232], [36, 232]], '#7d6a52', { c: [128, 210], amt: 0.3 });
  for (const d of ['M128 186 L 110 206 L 120 232', 'M128 186 L 150 210 L 144 232', 'M128 186 L 70 204 L 52 232', 'M128 186 L 188 202 L 210 232']) s += `<path d="${d}" fill="none" stroke="${INK}" stroke-width="5" stroke-linejoin="round"/>`;
  for (let k = 0; k < 3; k++) s += `<ellipse cx="128" cy="186" rx="${40 + k * 30}" ry="${10 + k * 6}" fill="none" stroke="#ffe0b0" stroke-opacity="${0.85 - k * 0.25}" stroke-width="${6 - k}"/>`;
  for (const [x, y, r] of [[56, 150, 10], [196, 146, 12], [84, 120, 7], [172, 112, 8]]) s += gem(ngon([x, y], r, 5, 0.4), '#8d7a60', { w: 5, amt: 0.35 });
  s += `<g transform="rotate(-28 128 176)">${bevel([128, 30], [128, 176], 8, 8, '#6a3f22')}${axeHead([128, 140], 0.85, '#c3ccd5')}</g>`;
  return s;
})());

hicon('RecklessAttack', 'Reckless Attack', 'Grisa', BG_BARB, (() => {
  let s = glow([128, 128], 110, '#ff3a2a', 0.45, 'ra_g');
  s += `<g transform="rotate(-35 128 128)">${bevel([128, 226], [128, 52], 7, 7, '#6a3f22')}${axeHead([128, 78], 0.85, '#c3ccd5')}</g>`;
  s += `<g transform="rotate(35 128 128)">${bevel([128, 226], [128, 52], 7, 7, '#6a3f22')}${axeHead([128, 78], 0.85, '#c3ccd5', -1)}</g>`;
  s += gem([[84, 132], [118, 120], [124, 136], [92, 146]], '#ff3a2a', { w: 6, amt: 0.3 });
  s += gem([[172, 132], [138, 120], [132, 136], [164, 146]], '#ff3a2a', { w: 6, amt: 0.3 });
  s += sparkle([104, 132], 8, '#fff0c0') + sparkle([152, 132], 8, '#fff0c0');
  for (const [a, b] of [[[40, 60], [70, 80]], [[216, 60], [186, 80]], [[34, 128], [64, 128]], [[222, 128], [192, 128]]]) s += line(a, b, '#ffd45a', 6);
  return s;
})());

hicon('SkullSplitter', 'Skull Splitter', 'Grisa', BG_BARB, (() => {
  let s = glow([128, 150], 100, '#ff6a3a', 0.35, 'ss_g');
  const skull = [[128, 92], [170, 104], [190, 142], [182, 182], [162, 196], [158, 218], [98, 218], [94, 196], [74, 182], [66, 142], [86, 104]];
  s += gem(skull, '#e8dcc0', { c: [128, 160], amt: 0.35 });
  s += `<ellipse cx="104" cy="158" rx="15" ry="13" fill="${INK}"/><ellipse cx="152" cy="158" rx="15" ry="13" fill="${INK}"/>`;
  s += poly([[128, 172], [138, 192], [118, 192]], INK);
  for (let x = 108; x <= 148; x += 10) s += line([x, 204], [x, 216], INK, 3);
  s += `<path d="M128 92 L 120 116 L 134 130 L 124 150" fill="none" stroke="${INK}" stroke-width="6" stroke-linejoin="round"/>`;
  s += `<g transform="rotate(-20 140 80)">${bevel([140, 10], [140, 70], 7, 7, '#6a3f22')}${axeHead([140, 80], 0.8, '#c3ccd5')}</g>`;
  s += sparkle([200, 70], 13, '#fff3c4') + sparkle([54, 100], 8, '#ffd0a0');
  return s;
})());

// ================= Fennick Larkspur (Bard): burgundy =================
hicon('ViciousMockery', 'Vicious Mockery', 'Fennick', BG_BARD, (() => {
  let s = glow([128, 120], 110, '#ff8ad0', 0.35, 'vm_g');
  const b = [[44, 64], [212, 58], [222, 150], [130, 160], [90, 206], [96, 162], [36, 152]];
  s += gem(b, '#f3ead8', { c: [128, 110], amt: 0.25 });
  s += `<path d="M70 92 L 92 84 L 84 104 L 110 94 L 100 118 L 130 104" fill="none" stroke="#c0392b" stroke-width="8" stroke-linejoin="round" stroke-linecap="round"/>`;
  s += `<path d="M140 92 L 160 82 L 156 104 L 186 96 L 178 122 L 196 116" fill="none" stroke="#6a1840" stroke-width="8" stroke-linejoin="round" stroke-linecap="round"/>`;
  s += `<text x="128" y="146" text-anchor="middle" font-family="Georgia,serif" font-weight="bold" font-size="30" fill="#5e1838">HA!</text>`;
  s += sparkle([212, 186], 12, '#ffd0e8') + sparkle([44, 196], 8, '#ffd0e8');
  return s;
})());

hicon('SongOfHealing', 'Song of Healing', 'Fennick', BG_BARD, (() => {
  let s = glow([128, 128], 110, '#9dffb0', 0.45, 'soh_g');
  s += heart([104, 146], 50, '#e8463a');
  s += `<path d="M150 110 C 170 70, 200 140, 226 92" fill="none" stroke="#fff3c4" stroke-opacity="0.6" stroke-width="5" stroke-dasharray="8 8"/>`;
  s += note([160, 100], 1.25, '#fff3c4') + note([206, 150], 0.95, '#d8ffd8') + note([182, 214], 0.8, '#fff3c4');
  s += sparkle([60, 70], 13, '#d8ffd8') + sparkle([104, 140], 10, '#ffffff');
  return s;
})());

hicon('BardicInspiration', 'Bardic Inspiration', 'Fennick', BG_BARD, (() => {
  let s = glow([128, 128], 116, '#ffd86a', 0.6, 'bi_g');
  s += d20([124, 136], 70, '#e8b54a');
  s += `<text x="124" y="150" text-anchor="middle" font-family="Georgia,serif" font-weight="bold" font-size="38" fill="#5e1838">20</text>`;
  s += note([200, 82], 0.95, '#fff3c4') + note([62, 72], 0.8, '#ffe0f0');
  s += sparkle([206, 186], 14, '#ffffff') + sparkle([46, 190], 9, '#fff3c4');
  return s;
})());

hicon('Thunderwave', 'Thunderwave', 'Fennick', BG_BARD, (() => {
  let s = glow([128, 128], 110, '#9fd0ff', 0.45, 'tw_g');
  for (let k = 0; k < 4; k++) {
    const r = 34 + k * 26;
    s += `<circle cx="128" cy="128" r="${r}" fill="none" stroke="${INK}" stroke-width="${12 - k * 2}" opacity="${0.9 - k * 0.15}"/>`;
    s += `<circle cx="128" cy="128" r="${r}" fill="none" stroke="#cfe6ff" stroke-width="${7 - k * 1.2}" opacity="${0.95 - k * 0.18}"/>`;
  }
  s += bolt([[136, 74], [104, 134], [126, 134], [114, 184], [154, 118], [132, 118]], '#ffe36a');
  s += sparkle([210, 50], 12, '#ffffff');
  return s;
})());

hicon('HypnoticLullaby', 'Hypnotic Lullaby', 'Fennick', BG_BARD, (() => {
  let s = glow([128, 128], 110, '#d0a0ff', 0.5, 'hl_g');
  let d = 'M128 132';
  for (let i = 1; i <= 60; i++) { const a = i * 0.32, r = i * 1.45; d += ` L ${(128 + Math.cos(a) * r).toFixed(1)} ${(132 + Math.sin(a) * r).toFixed(1)}`; }
  s += inkPath(d, '#e6c8ff', 7);
  s += `<text x="186" y="74" font-family="Georgia,serif" font-weight="bold" font-size="34" fill="#fff3c4" stroke="${INK}" stroke-width="2">Z</text>`;
  s += `<text x="208" y="44" font-family="Georgia,serif" font-weight="bold" font-size="24" fill="#fff3c4" stroke="${INK}" stroke-width="2">z</text>`;
  s += note([56, 92], 0.9, '#fff3c4') + note([66, 214], 0.75, '#ffe0f0');
  return s;
})());

// ================= Wren of the Blackfen (Druid): swamp olive =================
hicon('ThornWhip', 'Thorn Whip', 'Wren', BG_DRUID, (() => {
  let s = glow([128, 128], 100, '#b8ff7a', 0.3, 'tw2_g');
  s += vine('M48 214 C 60 120, 140 190, 150 110 S 210 70, 214 40', '#5a8a2a');
  s += thorns([[70, 180, -2.4], [96, 168, 1.0], [132, 160, -0.6], [150, 126, 2.6], [170, 88, -1.2], [196, 70, 1.5], [210, 50, -2.0]]);
  s += leaf([110, 170], 30, 2.2) + leaf([176, 82], 28, -0.3);
  s += sparkle([214, 40], 14, '#e9ffd8') + sparkle([200, 120], 8, '#ffffff');
  return s;
})());

hicon('Entangle', 'Entangle', 'Wren', BG_DRUID, (() => {
  let s = glow([128, 160], 100, '#a8f070', 0.3, 'en_g');
  s += gem([[24, 200], [232, 200], [222, 236], [34, 236]], '#4a3a24', { c: [128, 218], amt: 0.25 });
  for (const [d, col] of [['M70 210 C 50 150, 100 140, 80 70', '#6a8a2a'], ['M128 214 C 150 150, 100 120, 132 52', '#5a7a22'], ['M186 210 C 210 150, 160 140, 182 76', '#6a8a2a'], ['M100 210 C 90 180, 130 170, 112 128', '#7a9a32'], ['M158 212 C 170 182, 136 168, 150 132', '#7a9a32']]) s += vine(d, col);
  s += thorns([[80, 110, -2.6], [132, 90, 0.4], [182, 110, -0.3], [76, 160, 3.0], [170, 150, 0.2]], '#c9b98a');
  s += leaf([80, 70], 26, -2.2) + leaf([132, 52], 26, -1.3) + leaf([182, 76], 26, -0.8);
  return s;
})());

hicon('SwampMend', 'Swamp Mend', 'Wren', BG_DRUID, (() => {
  let s = glow([128, 136], 110, '#9dffb0', 0.55, 'sm_g');
  s += leaf([128, 160], 84, -2.35, '#4f9a2c') + leaf([128, 160], 84, -0.8, '#5fb83a');
  s += vine('M128 210 C 128 190, 126 172, 128 152', '#5a7a22');
  for (const [x, y, r] of [[106, 150, 22], [150, 146, 22], [128, 178, 22]]) {
    s += gem(ngon([x, y], r, 9, 0.2), '#e0453a', { amt: 0.45 });
    s += sparkle([x - 7, y - 8], 6, '#ffffff');
  }
  s += sparkle([60, 72], 12, '#d8ffd8') + sparkle([200, 80], 14, '#d8ffd8') + sparkle([206, 200], 8, '#d8ffd8');
  return s;
})());

hicon('Barkskin', 'Barkskin', 'Wren', BG_DRUID, (() => {
  let s = glow([128, 128], 112, '#c8f080', 0.4, 'bk_g');
  s += gem(ngon([128, 128], 88, 8, Math.PI / 8), '#7a5530', { c: [128, 128], amt: 0.35 });
  for (const d of ['M78 70 C 90 110, 76 150, 92 196', 'M114 50 C 124 100, 108 150, 120 210', 'M150 50 C 160 100, 146 150, 158 208', 'M184 74 C 192 120, 176 160, 186 190']) s += `<path d="${d}" fill="none" stroke="#3e2a16" stroke-width="7" stroke-linecap="round"/>`;
  s += gem(ngon([128, 128], 28, 6, 0), '#5fb83a', { w: 6, amt: 0.45 });
  s += leaf([128, 140], 26, -1.57, '#a8e060');
  s += leaf([196, 52], 30, -0.6, '#6cbf3a') + leaf([62, 210], 28, 2.4, '#5aa832');
  return s;
})());

hicon('CallLightning', 'Call Lightning', 'Wren', BG_DRUID, (() => {
  let s = glow([128, 160], 100, '#fff27a', 0.5, 'cl_g');
  for (const [x, y, r, c] of [[80, 70, 36, '#5b6574'], [128, 56, 44, '#6b7586'], [178, 72, 36, '#5b6574'], [104, 88, 32, '#76808f'], [156, 90, 32, '#76808f']]) s += puff([x, y], r, c);
  s += bolt([[134, 96], [96, 162], [122, 162], [100, 230], [164, 142], [136, 142], [158, 96]], '#ffe94a');
  s += sparkle([100, 228], 14, '#ffffff') + sparkle([200, 150], 9, '#fff6b0') + sparkle([52, 140], 7, '#fff6b0');
  return s;
})());

// ================= Vesper Hale (Warlock): violet =================
hicon('EldritchBlast', 'Eldritch Blast', 'Vesper', BG_WARLOCK, (() => {
  let s = glow([170, 92], 100, VIOLET, 0.6, 'eb_g');
  s += `<path d="M40 214 Q 110 170 170 92" fill="none" stroke="#e6c8ff" stroke-opacity="0.35" stroke-width="30" stroke-linecap="round"/>`;
  s += `<path d="M40 214 Q 110 170 170 92" fill="none" stroke="#f4eaff" stroke-opacity="0.8" stroke-width="10" stroke-linecap="round"/>`;
  for (let i = 0; i < 6; i++) { const a = i * Math.PI / 3 + 0.3; s += gem([[170 + Math.cos(a - 0.2) * 40, 92 + Math.sin(a - 0.2) * 40], [170 + Math.cos(a) * 68, 92 + Math.sin(a) * 68], [170 + Math.cos(a + 0.2) * 40, 92 + Math.sin(a + 0.2) * 40]], '#b37cff', { w: 5, amt: 0.3 }); }
  s += gem(ngon([170, 92], 44, 10, 0.2), '#8a3ae0', { amt: 0.5 });
  s += facet(ngon([162, 84], 22, 8, 0.4), '#d8b0ff', { amt: 0.3 });
  s += sparkle([162, 84], 14, '#ffffff') + sparkle([60, 70], 9, '#e6c8ff');
  return s;
})());

hicon('Hex', 'Hex', 'Vesper', BG_WARLOCK, (() => {
  let s = glow([128, 128], 112, '#b06aff', 0.5, 'hx_g');
  s += `<circle cx="128" cy="128" r="90" fill="none" stroke="${INK}" stroke-width="12"/><circle cx="128" cy="128" r="90" fill="none" stroke="#b37cff" stroke-width="6"/>`;
  const star = []; for (let i = 0; i < 5; i++) star.push([128 + Math.cos(-Math.PI / 2 + i * 4 * Math.PI / 5) * 88, 128 + Math.sin(-Math.PI / 2 + i * 4 * Math.PI / 5) * 88]);
  s += `<polygon points="${P(star)}" fill="none" stroke="#d8b0ff" stroke-width="4" opacity="0.8"/>`;
  s += gem([[64, 128], [100, 100], [156, 100], [192, 128], [156, 156], [100, 156]], '#f0e6d0', { c: [128, 128], amt: 0.2 });
  s += gem(ngon([128, 128], 24, 10, 0), '#7a1ad0', { w: 5, amt: 0.45 });
  s += `<ellipse cx="128" cy="128" rx="6" ry="16" fill="${INK}"/>`;
  s += sparkle([118, 118], 6, '#ffffff');
  for (const [x, y] of [[96, 204], [156, 212], [128, 222]]) s += `<path d="M${x} ${y - 14} Q ${x + 6} ${y} ${x} ${y + 8} Q ${x - 6} ${y} ${x} ${y - 14} Z" fill="#7fe05a" stroke="${INK}" stroke-width="3"/>`;
  return s;
})());

hicon('ArmorOfShadows', 'Armor of Shadows', 'Vesper', BG_WARLOCK, (() => {
  let s = glow([128, 128], 116, VIOLET, 0.5, 'aos_g');
  for (const [x, y, r] of [[60, 90, 30], [196, 90, 30], [52, 160, 26], [204, 160, 26], [128, 40, 26]]) s += `<g opacity="0.8">${puff([x, y], r, '#3a2450')}</g>`;
  const plate = [[80, 64], [176, 64], [196, 100], [184, 182], [128, 212], [72, 182], [60, 100]];
  s += gem(plate, '#2a2238', { c: [128, 130], amt: 0.4 });
  s += `<path d="M128 70 L 128 206" stroke="#b37cff" stroke-width="4"/>`;
  s += `<path d="M86 104 Q 128 128 170 104" fill="none" stroke="#b37cff" stroke-width="4"/>`;
  s += gem(ngon([128, 140], 16, 4, Math.PI / 4), '#b37cff', { w: 5, amt: 0.4 });
  s += sparkle([128, 140], 9, '#ffffff') + sparkle([200, 52], 12, '#e6c8ff');
  return s;
})());

hicon('MistyStep', 'Misty Step', 'Vesper', BG_WARLOCK, (() => {
  let s = '';
  for (const [x, y, r] of [[78, 168, 30], [56, 186, 22], [104, 190, 24]]) s += `<g opacity="0.75">${puff([x, y], r, '#8f7aa8')}</g>`;
  s += `<path d="M82 156 Q 112 66 174 96" fill="none" stroke="#e6d8ff" stroke-opacity="0.8" stroke-width="5" stroke-dasharray="10 9" stroke-linecap="round"/>`;
  s += glow([178, 116], 70, VIOLET, 0.6, 'ms_g');
  for (const [x, y, r] of [[178, 132, 34], [152, 146, 24], [204, 146, 24]]) s += puff([x, y], r, '#b8a0d8');
  for (const [x, y, r] of [[160, 104, -20], [192, 84, -20]]) {
    s += `<g transform="rotate(${r} ${x} ${y})"><ellipse cx="${x}" cy="${y}" rx="11" ry="18" fill="#2a2238" stroke="${INK}" stroke-width="5"/><ellipse cx="${x}" cy="${y + 26}" rx="9" ry="8" fill="#2a2238" stroke="${INK}" stroke-width="5"/></g>`;
  }
  s += sparkle([130, 60], 12, '#f4eeff') + sparkle([214, 54], 9, '#e6c8ff');
  return s;
})());

hicon('HungerOfHadar', 'Hunger of Hadar', 'Vesper', BG_WARLOCK, (() => {
  let s = glow([128, 128], 120, '#7a2ad0', 0.55, 'hh_g');
  for (const d of ['M128 128 C 60 150, 70 210, 30 222', 'M128 128 C 200 150, 186 210, 226 222', 'M128 128 C 60 100, 40 60, 30 34', 'M128 128 C 200 100, 214 60, 226 34']) s += inkPath(d, '#4a2a6a', 12);
  s += gem(ngon([128, 128], 66, 14, 0.1), '#140d1e', { amt: 0.25 });
  s += `<circle cx="128" cy="128" r="66" fill="none" stroke="#b37cff" stroke-width="4" opacity="0.8"/>`;
  for (const [x, y, r] of [[106, 110, 9], [150, 114, 11], [120, 148, 7], [154, 150, 6], [94, 140, 5]]) s += `<ellipse cx="${x}" cy="${y}" rx="${r}" ry="${r * 0.6}" fill="#e6c8ff"/><circle cx="${x}" cy="${y}" r="${r * 0.35}" fill="${INK}"/>`;
  s += sparkle([210, 128], 9, '#e6c8ff') + sparkle([46, 128], 9, '#e6c8ff');
  return s;
})());

// ---------- write ----------
for (const ic of NEW) {
  const html = `<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>${ic.svg}</body></html>`;
  fs.writeFileSync(`icon_${ic.name}.html`, html);
}
const COLS = 5;
let sheet = `<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;background:#222}.c{position:absolute;width:256px;height:256px}</style></head><body>`;
NEW.forEach((ic, i) => { sheet += `<div class="c" style="left:${(i % COLS) * 256}px;top:${Math.floor(i / COLS) * 256}px">${ic.svg}</div>`; });
fs.writeFileSync('sheet_new_heroes.html', sheet + '</body></html>');
fs.writeFileSync('order_new_heroes.json', JSON.stringify(NEW.map(i => ({ name: i.name, label: i.label, hero: i.hero })), null, 1));
console.log(NEW.length + ' icons: ' + NEW.map(i => i.name).join(', '));
