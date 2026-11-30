// Castle of Dice: A+C combat HUD icons (Vili, 2026-10-17): Dash, Dodge, Disengage, Action Surge, Arcane Recovery, Help (party) and the
// five menu buttons, in the faceted style of gen.js. Writes icon_<Name>.html; render each with headless Edge at 256x256:
//   msedge.exe --headless=new --default-background-color=00000000 --window-size=256,256 --screenshot=<Name>.png icon_<Name>.html
// The PNGs go to Assets/Resources/HudIcons (CombatUIController.HudIcon loads them by name).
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

const GOLD = '#e8b54a', STEEL_BLUE = '#5b7aa6', BG_WAR = '#6a2219', BG_ROGUE = '#174535', BG_ITEM = '#4a4237';
const icons = [];

// ---------- A+C HUD icons (Vili, 2026-10-17) ----------
const BG_ACTION = '#2d4a2a', BG_MENU = '#3a3127', BG_MAGIC = '#2a2347';
const LEATHER = '#7b4a2a', PARCH = '#ead9a8', STEEL = '#b9c4cf';

function chevron(x, y, w, h, color) {
  const pts = [[x, y - h], [x + w, y], [x, y + h], [x - 16, y + h], [x + w - 16, y], [x - 16, y - h]];
  return gem(pts, color, { amt: 0.35, w: 7 });
}
function arrow(from, to, width, color) {
  const d = norm(sub(to, from)), v = [-d[1], d[0]];
  const headBase = sub(to, mul(d, width * 2.2));
  const pts = [add(from, mul(v, width * 0.5)), add(headBase, mul(v, width * 0.5)), add(headBase, mul(v, width * 1.3)), to,
    sub(headBase, mul(v, width * 1.3)), sub(headBase, mul(v, width * 0.5)), sub(from, mul(v, width * 0.5))];
  return gem(pts, color, { amt: 0.35, w: 7 });
}

// Dash: two speed chevrons and speed lines
icons.push({ name: 'Dash', svg: iconFrame('Dash', BG_ACTION, (() => {
  let s = glow([140, 128], 110, '#ffe08a', 0.35, 'da_g');
  for (const [y, len] of [[86, 46], [128, 60], [170, 40]]) {
    s += `<line x1="28" y1="${y}" x2="${28 + len}" y2="${y}" stroke="#fff3c4" stroke-opacity="0.75" stroke-width="7" stroke-linecap="round"/>`;
  }
  s += chevron(108, 128, 52, 66, '#e8b54a');
  s += chevron(162, 128, 52, 66, '#ffd36a');
  s += sparkle([212, 62], 11, '#fff3c4');
  return s;
})()) });

// Dodge: a figure leaning aside as an arrow passes
icons.push({ name: 'Dodge', svg: iconFrame('Dodge', BG_ACTION, (() => {
  let s = glow([120, 130], 110, '#9fe0ff', 0.3, 'do_g');
  // swerve trail
  s += `<path d="M150 214 C 70 196 70 70 146 44" fill="none" stroke="#e6faff" stroke-opacity="0.55" stroke-width="10" stroke-linecap="round" stroke-dasharray="2 18"/>`;
  // leaning shield
  const c = [112, 132];
  s += `<g transform="rotate(-18 ${c[0]} ${c[1]})">${gem([[72, 70], [152, 70], [152, 140], [112, 196], [72, 140]], '#5b7aa6', { amt: 0.45, w: 8 })}${gem([[104, 82], [120, 82], [120, 178], [104, 178]], '#e8b54a', { amt: 0.3, w: 5 })}</g>`;
  // the arrow flying past on the right
  s += arrow([238, 202], [170, 88], 9, '#d8dee6');
  s += gem([[226, 196], [244, 186], [246, 214], [232, 218]], '#c0392b', { amt: 0.3, w: 5 });
  return s;
})()) });

// Disengage: a boot stepping back from a crossed-out sword
icons.push({ name: 'Disengage', svg: iconFrame('Disengage', BG_ACTION, (() => {
  let s = glow([128, 128], 110, '#ffd36a', 0.25, 'di_g');
  s += arrow([200, 128], [56, 128], 22, '#e8b54a');
  // little sword on the right, struck through
  s += `<g transform="rotate(35 196 84)">${gem([[190, 30], [202, 30], [202, 110], [196, 124], [190, 110]], STEEL, { amt: 0.4, w: 6 })}${gem([[176, 110], [216, 110], [216, 120], [176, 120]], '#e8b54a', { amt: 0.3, w: 5 })}</g>`;
  s += `<line x1="160" y1="44" x2="232" y2="116" stroke="#17120f" stroke-width="16" stroke-linecap="round"/><line x1="160" y1="44" x2="232" y2="116" stroke="#e8463a" stroke-width="9" stroke-linecap="round"/>`;
  for (const y of [176, 200]) s += `<line x1="120" y1="${y}" x2="${200}" y2="${y}" stroke="#fff3c4" stroke-opacity="0.6" stroke-width="6" stroke-linecap="round"/>`;
  return s;
})()) });

// Action Surge: a fist of lightning
icons.push({ name: 'ActionSurge', svg: iconFrame('ActionSurge', '#6a2219', (() => {
  let s = glow([128, 128], 118, '#ffd36a', 0.55, 'as_g');
  const bolt = [[150, 22], [80, 138], [124, 138], [98, 234], [182, 104], [136, 104], [168, 22]];
  s += gem(bolt, '#ffd36a', { amt: 0.45, w: 9 });
  s += sparkle([62, 70], 12, '#fff3c4') + sparkle([206, 182], 14, '#fff3c4') + sparkle([200, 56], 8, '#ffe08a');
  return s;
})()) });

// Arcane Recovery: a glowing hourglass inside a circular arrow
icons.push({ name: 'ArcaneRecovery', svg: iconFrame('ArcaneRecovery', BG_MAGIC, (() => {
  let s = glow([128, 128], 116, '#a77bff', 0.55, 'ar_g');
  s += `<path d="M206 128 A 78 78 0 1 1 182 72" fill="none" stroke="#17120f" stroke-width="20" stroke-linecap="round"/>`;
  s += `<path d="M206 128 A 78 78 0 1 1 182 72" fill="none" stroke="#b28cff" stroke-width="11" stroke-linecap="round"/>`;
  s += gem([[166, 52], [208, 58], [190, 94]], '#b28cff', { amt: 0.4, w: 7 });
  s += gem([[96, 80], [160, 80], [134, 128], [160, 176], [96, 176], [122, 128]], '#e6d8ff', { amt: 0.35, w: 7 });
  s += poly([[108, 166], [148, 166], [128, 140]], '#ffd36a');
  s += poly([[110, 90], [146, 90], [128, 116]], '#ffd36a');
  s += sparkle([200, 196], 10, '#f4eeff');
  return s;
})()) });

// ---- menu buttons ----
// Bag: a leather satchel
icons.push({ name: 'Menu_Bag', svg: iconFrame('Menu_Bag', BG_MENU, (() => {
  let s = glow([128, 140], 110, '#ffd36a', 0.25, 'mb_g');
  s += `<path d="M92 92 C 92 40 164 40 164 92" fill="none" stroke="#17120f" stroke-width="20"/><path d="M92 92 C 92 48 164 48 164 92" fill="none" stroke="${shade(LEATHER, 0.2)}" stroke-width="11"/>`;
  s += gem([[56, 96], [200, 96], [214, 214], [42, 214]], LEATHER, { amt: 0.45, w: 9 });
  s += gem([[56, 96], [200, 96], [190, 146], [66, 146]], shade(LEATHER, 0.15), { amt: 0.4, w: 7 });
  s += gem(ngon([128, 146], 14, 6, 0.5), '#e8b54a', { amt: 0.4, w: 6 });
  return s;
})()) });

// Hero: a knight's helm
icons.push({ name: 'Menu_Hero', svg: iconFrame('Menu_Hero', BG_MENU, (() => {
  let s = glow([128, 128], 110, '#9fe0ff', 0.25, 'mh_g');
  const helm = [[128, 36], [184, 64], [198, 130], [184, 206], [72, 206], [58, 130], [72, 64]];
  s += gem(helm, STEEL, { amt: 0.45, w: 9 });
  s += `<rect x="78" y="116" width="100" height="14" rx="5" fill="#17120f"/>`;
  for (let x = 96; x <= 160; x += 16) s += `<rect x="${x - 3}" y="142" width="6" height="34" rx="3" fill="#17120f"/>`;
  s += gem([[120, 22], [136, 22], [140, 64], [116, 64]], '#c0392b', { amt: 0.3, w: 6 });
  return s;
})()) });

// Quests: a scroll with a wax seal and an exclamation mark
icons.push({ name: 'Menu_Quests', svg: iconFrame('Menu_Quests', BG_MENU, (() => {
  let s = glow([128, 128], 110, '#ffd36a', 0.3, 'mq_g');
  const sheet = [[70, 56], [186, 56], [186, 204], [70, 204]];
  s += outline(sheet, 8) + poly(sheet, PARCH) + poly([[70, 56], [128, 56], [128, 204], [70, 204]], shade(PARCH, 0.25));
  for (const y of [52, 208]) {
    const roll = [[56, y - 11], [200, y - 11], [200, y + 11], [56, y + 11]];
    s += outline(roll, 8) + poly(roll, shade(PARCH, -0.15));
  }
  for (let y = 88; y <= 152; y += 20) s += `<line x1="88" y1="${y}" x2="${y < 140 ? 168 : 140}" y2="${y}" stroke="#b49a63" stroke-width="5" stroke-linecap="round"/>`;
  s += gem(ngon([158, 168], 22, 10, 0.2), '#c0392b', { amt: 0.4, w: 6 });
  s += `<rect x="154" y="152" width="8" height="18" rx="3" fill="#ffe7a0"/><circle cx="158" cy="178" r="4" fill="#ffe7a0"/>`;
  return s;
})()) });

// Map: a folded map with a red X
icons.push({ name: 'Menu_Map', svg: iconFrame('Menu_Map', BG_MENU, (() => {
  let s = glow([128, 128], 110, '#ffd36a', 0.25, 'mm_g');
  const panels = [[[40, 64], [100, 48], [100, 196], [40, 212]], [[100, 48], [158, 64], [158, 212], [100, 196]], [[158, 64], [216, 48], [216, 196], [158, 212]]];
  const tones = [shade(PARCH, 0.15), shade(PARCH, -0.12), shade(PARCH, 0.05)];
  for (let i = 0; i < 3; i++) s += outline(panels[i], 7) + poly(panels[i], tones[i]);
  s += `<path d="M58 176 C 90 150 110 170 134 140 S 170 110 194 96" fill="none" stroke="#8a5a32" stroke-width="5" stroke-dasharray="10 8" stroke-linecap="round"/>`;
  s += `<path d="M180 80 L 206 106 M206 80 L 180 106" stroke="#17120f" stroke-width="14" stroke-linecap="round"/><path d="M180 80 L 206 106 M206 80 L 180 106" stroke="#d8352a" stroke-width="8" stroke-linecap="round"/>`;
  s += `<path d="M70 98 l12 -20 l12 20 z" fill="#5f7a4a" stroke="#17120f" stroke-width="3"/><path d="M84 112 l10 -16 l10 16 z" fill="#5f7a4a" stroke="#17120f" stroke-width="3"/>`;
  return s;
})()) });

// Log: an open book with a quill
icons.push({ name: 'Menu_Log', svg: iconFrame('Menu_Log', BG_MENU, (() => {
  let s = glow([128, 136], 110, '#ffd36a', 0.25, 'ml_g');
  const left = [[32, 80], [126, 96], [126, 214], [32, 196]], right = [[130, 96], [224, 80], [224, 196], [130, 214]];
  s += outline([[24, 76], [232, 76], [232, 206], [24, 206]], 8);
  s += outline(left, 6) + poly(left, shade(PARCH, 0.2)) + outline(right, 6) + poly(right, PARCH);
  for (let y = 112; y <= 180; y += 17) {
    s += `<line x1="46" y1="${y}" x2="112" y2="${y + 6}" stroke="#b49a63" stroke-width="4" stroke-linecap="round"/>`;
    s += `<line x1="144" y1="${y + 6}" x2="${y > 160 ? 180 : 210}" y2="${y}" stroke="#b49a63" stroke-width="4" stroke-linecap="round"/>`;
  }
  s += `<g transform="rotate(32 180 72)">${gem([[174, 10], [190, 10], [194, 98], [182, 128], [170, 98]], '#efe2c2', { amt: 0.35, w: 6 })}</g>`;
  return s;
})()) });

// ---- party (Vili, 2026-11-29) ----
// Help: an open hand reaching down to a fallen friend's hand, a green glow of getting back up
icons.push({ name: 'Help', svg: iconFrame('Help', BG_ACTION, (() => {
  let s = glow([128, 128], 112, '#9df0a0', 0.4, 'he_g');
  // the helper's arm and hand reaching down from the upper right
  s += gem([[236, 34], [206, 20], [146, 96], [176, 112]], shade(LEATHER, 0.25), { amt: 0.35, w: 8 });
  s += gem([[150, 92], [178, 110], [168, 140], [140, 150], [118, 136], [126, 104]], '#e7b98f', { amt: 0.35, w: 7 });
  // the fallen hero's hand reaching up from the lower left
  s += gem([[20, 222], [52, 236], [112, 160], [82, 146]], STEEL_BLUE, { amt: 0.35, w: 8 });
  s += gem([[108, 164], [80, 146], [90, 118], [118, 108], [140, 122], [132, 154]], '#d9a77c', { amt: 0.35, w: 7 });
  // the upward arrow of rising back to one's feet
  s += arrow([58, 104], [58, 34], 12, '#7fe08a');
  s += sparkle([200, 186], 12, '#e8ffe8') + sparkle([176, 214], 7, '#e8ffe8');
  return s;
})()) });

for (const ic of icons) {
  const html = `<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>${ic.svg}</body></html>`;
  fs.writeFileSync(`icon_${ic.name}.html`, html);
}
console.log(icons.map(i => i.name).join(', '));
