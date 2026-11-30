// Castle of Dice: icons for BG3-style resting (Vili, 2026-11-30): Camp Rations, Scroll of Revivify and the HUD REST
// button (Menu_Rest), in the faceted style of gen.js. Writes icon_<Name>.html; render each with headless Edge at 256x256:
//   msedge.exe --headless=new --default-background-color=00000000 --window-size=256,256 --screenshot=<file>.png icon_<Name>.html
const fs = require('fs');

// ---------- helpers (same as gen.js) ----------
function hexToRgb(h) { h = h.replace('#', ''); return [0, 2, 4].map(i => parseInt(h.substr(i, 2), 16)); }
function rgbToHex(r) { return '#' + r.map(v => Math.max(0, Math.min(255, Math.round(v))).toString(16).padStart(2, '0')).join(''); }
function shade(h, t) {
  const c = hexToRgb(h);
  return rgbToHex(t >= 0 ? c.map(v => v + (255 - v) * t) : c.map(v => v * (1 + t)));
}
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
const INK = '#17120f';
function poly(pts, fill, extra = '') { return `<polygon points="${P(pts)}" fill="${fill}" ${extra}/>`; }
function outline(pts, w = 8) { return poly(pts, INK, `stroke="${INK}" stroke-width="${w}" stroke-linejoin="round"`); }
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
function gem(pts, base, opts = {}) { return outline(pts, opts.w || 8) + facet(pts, base, opts); }
function sparkle(c, r, color = '#ffffff', op = 1) {
  const [x, y] = c, k = r * 0.22;
  return `<path d="M${x} ${y - r} L${x + k} ${y - k} L${x + r} ${y} L${x + k} ${y + k} L${x} ${y + r} L${x - k} ${y + k} L${x - r} ${y} L${x - k} ${y - k} Z" fill="${color}" opacity="${op}"/>`;
}
function glow(c, r, color, op = 0.6, id) {
  return `<defs><radialGradient id="${id}"><stop offset="0" stop-color="${color}" stop-opacity="${op}"/><stop offset="1" stop-color="${color}" stop-opacity="0"/></radialGradient></defs><circle cx="${c[0]}" cy="${c[1]}" r="${r}" fill="url(#${id})"/>`;
}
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

const GOLD = '#e8b54a', SILVER = '#cfd6e2', BG_ITEM = '#4a4237', BG_NIGHT = '#2a1f3d';
const icons = [];
const BG_MENU = '#3a3127', BG_HOLY = '#3b3a1f';

// 1. Camp Rations: a cloth bundle tied with string, a loaf and a wedge of cheese
icons.push({ name: 'CampRations', svg: iconFrame('CampRations', BG_ITEM, (() => {
  let s = glow([128, 140], 112, '#ffd9a0', 0.32, 'cr_g');
  s += gem([[40, 150], [92, 118], [170, 116], [218, 150], [204, 214], [52, 214]], '#c9a978', { amt: 0.4, w: 9 });
  s += gem([[60, 124], [104, 82], [160, 80], [196, 124], [168, 150], [88, 150]], '#b8652e', { c: [128, 112], amt: 0.45, w: 8 });
  for (const x of [104, 128, 152]) s += `<line x1="${x}" y1="${92}" x2="${x - 8}" y2="${140}" stroke="#7a3d17" stroke-width="5" stroke-linecap="round"/>`;
  s += gem([[150, 168], [206, 150], [206, 196], [150, 204]], '#f2c94c', { amt: 0.4, w: 7 });
  s += `<circle cx="178" cy="182" r="6" fill="#d9a92a"/><circle cx="194" cy="168" r="4" fill="#d9a92a"/>`;
  s += `<path d="M52 186 Q128 168 204 186" fill="none" stroke="#7a5a32" stroke-width="7" stroke-linecap="round"/>`;
  s += sparkle([206, 60], 11, '#fff3c4');
  return s;
})()) });

// 2. Scroll of Revivify: a pale scroll with a golden ankh-like sun and green life glow
icons.push({ name: 'ScrollRevivify', svg: iconFrame('ScrollRevivify', BG_HOLY, (() => {
  let s = glow([128, 128], 118, '#a8ffb0', 0.45, 'sr_g');
  const page = [[64, 52], [192, 52], [192, 204], [64, 204]];
  s += gem(page, '#efe3bd', { amt: 0.22, w: 8 });
  for (const y of [48, 208]) {
    s += gem([[52, y - 12], [204, y - 12], [204, y + 12], [52, y + 12]], '#c49a5a', { amt: 0.4, w: 7 });
  }
  s += gem(ngon([128, 112], 26, 10, 0), GOLD, { amt: 0.45, w: 6 });
  s += gem([[120, 134], [136, 134], [140, 186], [116, 186]], GOLD, { amt: 0.45, w: 6 });
  s += gem([[94, 146], [162, 146], [162, 160], [94, 160]], GOLD, { amt: 0.45, w: 6 });
  s += `<circle cx="128" cy="112" r="10" fill="#6fe07a"/>`;
  s += sparkle([204, 74], 12, '#e8ffe8') + sparkle([56, 182], 8, '#e8ffe8');
  return s;
})()) });

// 3. HUD REST button: a campfire with crossed logs
icons.push({ name: 'Menu_Rest', svg: iconFrame('Menu_Rest', BG_MENU, (() => {
  let s = glow([128, 136], 116, '#ffb04a', 0.45, 'rest_g');
  s += gem([[44, 196], [64, 178], [212, 214], [196, 232]], '#7b4a2a', { amt: 0.4, w: 8 });
  s += gem([[44, 214], [196, 178], [212, 196], [60, 232]], '#8b5a32', { amt: 0.4, w: 8 });
  s += gem([[128, 40], [168, 104], [176, 150], [154, 196], [102, 196], [80, 150], [88, 104]], '#e8622a', { c: [128, 150], amt: 0.4, w: 8 });
  s += gem([[128, 92], [152, 136], [148, 180], [108, 180], [104, 136]], '#ffb43a', { c: [128, 160], amt: 0.35, w: 6 });
  s += gem([[128, 132], [140, 158], [134, 182], [122, 182], [116, 158]], '#fff0a8', { amt: 0.3, w: 5 });
  s += sparkle([186, 66], 9, '#ffe0a0') + sparkle([70, 84], 7, '#ffe0a0');
  return s;
})()) });

for (const ic of icons) {
  const html = `<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>${ic.svg}</body></html>`;
  fs.writeFileSync(`icon_${ic.name}.html`, html);
}
console.log(icons.map(i => i.name).join(', '));
