// Castle of Dice: icons for the quest items of "A Rose for Vargrave" (Vili, 2026-10-27), in the faceted style of gen.js.
// Writes one standalone HTML page per icon (icon_<Name>.html); render each with headless Edge at 256x256:
//   msedge.exe --headless=new --default-background-color=00000000 --window-size=256,256 --screenshot=UI_Icon_<Name>.png icon_<Name>.html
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

// 1. Garlic Charm: a braid of three garlic bulbs on a red string
icons.push({ name: 'GarlicCharm', svg: iconFrame('GarlicCharm', BG_ITEM, (() => {
  let s = glow([128, 136], 112, '#fff3c4', 0.35, 'gc_g');
  s += `<path d="M70 40 Q128 80 186 40" fill="none" stroke="#a3231b" stroke-width="9" stroke-linecap="round"/>`;
  for (const [x, y, r] of [[88, 120, 40], [168, 120, 40], [128, 170, 46]]) {
    const bulb = [[x, y - r * 1.15], [x + r * 0.55, y - r * 0.6], [x + r, y], [x + r * 0.7, y + r * 0.7], [x, y + r * 0.85], [x - r * 0.7, y + r * 0.7], [x - r, y], [x - r * 0.55, y - r * 0.6]];
    s += gem(bulb, '#efe6d2', { amt: 0.4, w: 8 });
    s += `<line x1="${x}" y1="${y - r * 1.05}" x2="${x}" y2="${y + r * 0.8}" stroke="#bdb196" stroke-width="3"/>`;
    s += `<line x1="${x - r * 0.45}" y1="${y - r * 0.4}" x2="${x - r * 0.4}" y2="${y + r * 0.6}" stroke="#bdb196" stroke-width="3"/>`;
    s += `<line x1="${x + r * 0.45}" y1="${y - r * 0.4}" x2="${x + r * 0.4}" y2="${y + r * 0.6}" stroke="#bdb196" stroke-width="3"/>`;
  }
  s += sparkle([206, 62], 11, '#fff3c4');
  return s;
})()) });

// 2. Elowen's Rose Brooch: a silver rose, one red petal
icons.push({ name: 'RoseBrooch', svg: iconFrame('RoseBrooch', BG_NIGHT, (() => {
  const c = [128, 130];
  let s = glow(c, 118, '#ff9ab0', 0.4, 'rb_g');
  s += gem(ngon(c, 92, 12, 0.26), SILVER, { amt: 0.45, w: 9 });
  for (let i = 0; i < 6; i++) {
    const a = i * Math.PI / 3, p = [c[0] + Math.cos(a) * 42, c[1] + Math.sin(a) * 42];
    s += gem(ngon(p, 30, 7, a), i === 1 ? '#c2263a' : shade(SILVER, -0.15), { amt: 0.45, w: 6 });
  }
  s += gem(ngon(c, 24, 8, 0.4), shade(SILVER, 0.1), { amt: 0.5, w: 6 });
  s += sparkle([196, 58], 13, '#ffffff') + sparkle([60, 198], 8, '#ffd6e0');
  return s;
})()) });

// 3. Vargrave Family Key: an old iron key with a wolf-head bow
icons.push({ name: 'VargraveKey', svg: iconFrame('VargraveKey', BG_ITEM, (() => {
  const IRON = '#5d6066';
  let s = glow([128, 128], 116, '#cfd6e2', 0.3, 'vk_g');
  let t = '';
  t += gem([[120, 96], [136, 96], [136, 220], [120, 220]], IRON, { amt: 0.45, w: 8 });
  t += gem([[136, 186], [168, 186], [168, 200], [136, 200]], IRON, { amt: 0.45, w: 7 });
  t += gem([[136, 206], [160, 206], [160, 220], [136, 220]], IRON, { amt: 0.45, w: 7 });
  // wolf head bow: ears, muzzle
  t += gem([[128, 28], [146, 44], [170, 34], [166, 70], [150, 98], [128, 104], [106, 98], [90, 70], [86, 34], [110, 44]], '#7d8189', { c: [128, 66], amt: 0.5, w: 8 });
  t += `<circle cx="114" cy="62" r="5" fill="${GOLD}"/><circle cx="142" cy="62" r="5" fill="${GOLD}"/>`;
  s += `<g transform="rotate(-30 128 128)">${t}</g>`;
  s += sparkle([204, 196], 11, '#ffffff');
  return s;
})()) });

// 4. Dawnlight Formula: a parchment with a rising sun
icons.push({ name: 'DawnlightFormula', svg: iconFrame('DawnlightFormula', '#5a3a1e', (() => {
  let s = glow([128, 128], 118, '#ffd36a', 0.5, 'df_g');
  const page = [[58, 40], [190, 48], [198, 214], [66, 208]];
  s += gem(page, '#e9dcb6', { amt: 0.25, w: 8 });
  s += gem(ngon([128, 128], 36, 12, 0), '#ffb43a', { amt: 0.45, w: 6 });
  for (let i = 0; i < 12; i++) {
    const a = i * Math.PI / 6, r1 = 44, r2 = 60;
    s += `<line x1="${(128 + Math.cos(a) * r1).toFixed(1)}" y1="${(128 + Math.sin(a) * r1).toFixed(1)}" x2="${(128 + Math.cos(a) * r2).toFixed(1)}" y2="${(128 + Math.sin(a) * r2).toFixed(1)}" stroke="#d98a1e" stroke-width="5" stroke-linecap="round"/>`;
  }
  for (const y of [178, 192]) s += `<line x1="84" y1="${y}" x2="176" y2="${y + 2}" stroke="#7a5a32" stroke-width="4" stroke-linecap="round"/>`;
  s += `<path d="M66 208 L198 214 L198 120" fill="none" stroke="${INK}" stroke-opacity="0.25" stroke-width="2"/>`;
  s += sparkle([206, 58], 12, '#fff3c4');
  return s;
})()) });

for (const ic of icons) {
  const html = `<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>${ic.svg}</body></html>`;
  fs.writeFileSync(`icon_${ic.name}.html`, html);
}
console.log(icons.map(i => i.name).join(', '));
