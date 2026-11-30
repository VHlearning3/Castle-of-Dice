// Castle of Dice: icons for the five chalices of the Founder's Vault (Vili, 2026-11-30), in the faceted style of gen.js.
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

const GOLD = '#e8b54a', SILVER = '#cfd6e2', BG_ITEM = '#4a4237', BG_CRYPT = '#2b3140';
const icons = [];

// A goblet shape: bowl (top width, bottom width, top y, bottom y), stem and foot
function goblet(cx, topY, bowlTopW, bowlBotW, bowlBotY, stemW, footY, footW) {
  return {
    bowl: [[cx - bowlTopW / 2, topY], [cx + bowlTopW / 2, topY], [cx + bowlBotW / 2 + 6, (topY + bowlBotY) / 2 + 14], [cx + bowlBotW / 2, bowlBotY], [cx - bowlBotW / 2, bowlBotY], [cx - bowlBotW / 2 - 6, (topY + bowlBotY) / 2 + 14]],
    stem: [[cx - stemW / 2, bowlBotY - 2], [cx + stemW / 2, bowlBotY - 2], [cx + stemW / 2, footY - 10], [cx - stemW / 2, footY - 10]],
    foot: [[cx - footW / 2, footY], [cx - footW / 4, footY - 14], [cx + footW / 4, footY - 14], [cx + footW / 2, footY], [cx + footW / 2 - 6, footY + 10], [cx - footW / 2 + 6, footY + 10]],
  };
}

// 1. Ruby Gold Chalice: gleaming gold, rubies on the rim
icons.push({ name: 'ChaliceRubyGold', svg: iconFrame('ChaliceRubyGold', BG_CRYPT, (() => {
  const g = goblet(128, 48, 144, 64, 132, 22, 214, 104);
  let s = glow([128, 120], 116, '#ffe08a', 0.45, 'rg_g');
  s += gem(g.foot, GOLD, { amt: 0.45 }) + gem(g.stem, GOLD, { amt: 0.45 }) + gem(g.bowl, GOLD, { amt: 0.5, w: 9 });
  for (const x of [80, 112, 144, 176]) s += gem(ngon([x, 66], 11, 6, 0.5), '#c41d2e', { amt: 0.5, w: 4 });
  s += gem(ngon([128, 176], 12, 6, 0.5), '#c41d2e', { amt: 0.5, w: 4 });
  s += sparkle([196, 58], 13, '#ffffff') + sparkle([60, 150], 8, '#fff3c4');
  return s;
})()) });

// 2. Silver Lion Goblet: straight silver cup with a gold lion crest
icons.push({ name: 'ChaliceSilverLion', svg: iconFrame('ChaliceSilverLion', BG_ITEM, (() => {
  const cup = [[70, 44], [186, 44], [178, 140], [78, 140]];
  let s = glow([128, 120], 116, '#e8eef8', 0.3, 'sl_g');
  s += gem([[84, 212], [104, 196], [152, 196], [172, 212], [166, 222], [90, 222]], SILVER, { amt: 0.45 });
  s += gem([[118, 138], [138, 138], [138, 200], [118, 200]], SILVER, { amt: 0.45 });
  s += gem(cup, SILVER, { amt: 0.5, w: 9 });
  s += gem([[104, 70], [152, 70], [152, 104], [128, 124], [104, 104]], GOLD, { amt: 0.45, w: 6 });
  s += gem(ngon([128, 92], 13, 8, 0.2), '#c9862b', { amt: 0.55, w: 4 });
  s += sparkle([200, 60], 12, '#ffffff');
  return s;
})()) });

// 3. Crystal Wine Glass: thin glass of glowing crimson
icons.push({ name: 'ChaliceCrystalWine', svg: iconFrame('ChaliceCrystalWine', BG_CRYPT, (() => {
  let s = glow([128, 100], 110, '#ff3a4a', 0.45, 'cw_g');
  s += gem([[90, 216], [112, 204], [144, 204], [166, 216], [160, 224], [96, 224]], '#dfe9f0', { amt: 0.4 });
  s += gem([[123, 136], [133, 136], [133, 206], [123, 206]], '#dfe9f0', { amt: 0.4, w: 6 });
  s += gem([[82, 40], [174, 40], [184, 86], [160, 128], [128, 140], [96, 128], [72, 86]], '#dfe9f0', { amt: 0.35, w: 9 });
  s += gem([[80, 70], [176, 70], [182, 88], [160, 124], [128, 134], [96, 124], [74, 88]], '#d4142c', { amt: 0.45, w: 0 });
  s += `<line x1="84" y1="70" x2="172" y2="70" stroke="#ff8a96" stroke-width="4"/>`;
  s += sparkle([198, 54], 12, '#ffffff') + sparkle([70, 150], 8, '#ffd6dc');
  return s;
})()) });

// 4. Black Iron Tankard: dented, with glowing rebel runes
icons.push({ name: 'ChaliceBlackIron', svg: iconFrame('ChaliceBlackIron', BG_ITEM, (() => {
  const IRON = '#3b3d42';
  let s = glow([128, 130], 112, '#ff8a2a', 0.3, 'bi_g');
  s += `<path d="M176 86 Q222 92 214 140 Q208 182 172 178" fill="none" stroke="${INK}" stroke-width="26" stroke-linecap="round"/>`;
  s += `<path d="M176 86 Q222 92 214 140 Q208 182 172 178" fill="none" stroke="${IRON}" stroke-width="14" stroke-linecap="round"/>`;
  s += gem([[60, 52], [184, 52], [180, 110], [186, 120], [180, 212], [64, 212], [60, 150], [66, 138]], IRON, { amt: 0.4, w: 9 });
  s += gem([[54, 44], [190, 44], [190, 60], [54, 60]], shade(IRON, 0.15), { amt: 0.45, w: 6 });
  for (const y of [96, 168]) {
    s += `<rect x="62" y="${y - 5}" width="120" height="10" fill="#ff8a2a"/>`;
    for (const x of [78, 104, 130, 156]) s += `<path d="M${x} ${y - 14} L${x + 8} ${y} L${x} ${y + 14} M${x + 4} ${y - 8} L${x + 12} ${y - 8}" stroke="#ffc46a" stroke-width="4" fill="none"/>`;
  }
  s += sparkle([206, 52], 10, '#ffd6a0');
  return s;
})()) });

// 5. Cracked Clay Mug: plain, chipped, clear water
icons.push({ name: 'ChaliceClayMug', svg: iconFrame('ChaliceClayMug', '#3f4a3c', (() => {
  const CLAY = '#a86d45';
  let s = glow([128, 132], 108, '#bfe6ff', 0.3, 'cm_g');
  s += `<path d="M178 96 Q218 100 212 142 Q206 178 174 176" fill="none" stroke="${INK}" stroke-width="24" stroke-linecap="round"/>`;
  s += `<path d="M178 96 Q218 100 212 142 Q206 178 174 176" fill="none" stroke="${CLAY}" stroke-width="12" stroke-linecap="round"/>`;
  s += gem([[66, 70], [150, 66], [162, 80], [186, 72], [182, 206], [70, 210], [62, 140]], CLAY, { amt: 0.35, w: 9 });
  s += gem([[74, 78], [148, 74], [160, 86], [178, 80], [176, 96], [76, 98]], '#8fd0f0', { amt: 0.35, w: 0 });
  s += `<path d="M100 110 L112 140 L104 162 L116 196" fill="none" stroke="${INK}" stroke-width="4"/>`;
  s += sparkle([200, 58], 10, '#e6f6ff');
  return s;
})()) });

for (const ic of icons) {
  const html = `<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>${ic.svg}</body></html>`;
  fs.writeFileSync(`icon_${ic.name}.html`, html);
}
console.log(icons.map(i => i.name).join(', '));
