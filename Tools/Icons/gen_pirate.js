// Castle of Dice: Captain Bram "Powderbeard" Vance's five ability icons (2026-11-30), in the faceted style of gen.js.
// Reuses gen.js's helpers and frame, writes icon_<Name>.html; render each with headless Edge at 256x256:
//   msedge.exe --headless=new --default-background-color=00000000 --window-size=256,256 --screenshot=UI_Icon_<Name>.png icon_<Name>.html
const fs = require('fs');
const path = require('path');

// gen.js's helpers (everything before its icon list), with const -> var so they are visible here
const genSrc = fs.readFileSync(path.join(__dirname, 'gen.js'), 'utf8');
const helpers = genSrc.slice(0, genSrc.indexOf('// ---------- icons ----------')).replace(/^const fs[^\n]*\n/m, '').replace(/^const /gm, 'var ');
eval(helpers);

const BG_PIRATE = '#173a57';   // deep sea blue: the pirate's colour
const BRASS = '#d4a443', POWDER = '#2b2622', RUM = '#7a3d12', BOTTLE = '#3f6b3a';

function blunderbuss(base, muzzle, o = {}) {
  // stock (wood) from base to the lock, then a steel barrel that flares at the muzzle
  const ax = frameAxis(base, muzzle);
  const len = Math.hypot(muzzle[0] - base[0], muzzle[1] - base[1]);
  const lock = lerp(base, muzzle, 0.34);
  let s = '';
  const stock = [at(base, ax, 0, -14), at(lock, ax, 0, -10), at(lock, ax, 0, 12), at(base, ax, -6, 26), at(base, ax, -14, 16)];
  s += gem(stock, WOOD, { amt: 0.4 });
  const b0 = at(lock, ax, -4, 0);
  const bar = [at(b0, ax, 0, -9), at(muzzle, ax, -len * 0.16, -9), at(muzzle, ax, 0, -19), at(muzzle, ax, 0, 19), at(muzzle, ax, -len * 0.16, 9), at(b0, ax, 0, 9)];
  s += outline(bar, 8);
  s += poly([bar[0], bar[1], bar[2], at(muzzle, ax, 0, 0), b0], shade(o.metal || STEEL, 0.35));
  s += poly([bar[5], bar[4], bar[3], at(muzzle, ax, 0, 0), b0], shade(o.metal || STEEL, -0.25));
  // muzzle ring and the dark bore
  s += `<ellipse cx="${muzzle[0]}" cy="${muzzle[1]}" rx="6" ry="18" transform="rotate(${Math.atan2(ax.u[1], ax.u[0]) * 180 / Math.PI} ${muzzle[0]} ${muzzle[1]})" fill="${INK}"/>`;
  // brass lock plate and hammer
  s += gem([at(lock, ax, -12, -14), at(lock, ax, 10, -14), at(lock, ax, 10, 2), at(lock, ax, -12, 2)], BRASS, { amt: 0.35, w: 6 });
  s += gem([at(lock, ax, -6, -14), at(lock, ax, 2, -14), at(lock, ax, -2, -30), at(lock, ax, -10, -28)], STEEL, { w: 5 });
  // trigger guard
  const tg = at(lock, ax, -2, 16);
  s += `<path d="M${tg[0]} ${tg[1]} q ${ax.v[0] * 14 - ax.u[0] * 10} ${ax.v[1] * 14 - ax.u[1] * 10} ${-ax.u[0] * 22} ${-ax.u[1] * 22}" fill="none" stroke="${INK}" stroke-width="7" stroke-linecap="round"/>`;
  s += `<path d="M${tg[0]} ${tg[1]} q ${ax.v[0] * 14 - ax.u[0] * 10} ${ax.v[1] * 14 - ax.u[1] * 10} ${-ax.u[0] * 22} ${-ax.u[1] * 22}" fill="none" stroke="${BRASS}" stroke-width="3" stroke-linecap="round"/>`;
  return s;
}

function flash(c, r, rot = 0) {
  // star-shaped muzzle flash, faceted
  const pts = [];
  for (let i = 0; i < 16; i++) {
    const a = rot + i * Math.PI / 8;
    const rr = i % 2 === 0 ? r : r * 0.45;
    pts.push([c[0] + Math.cos(a) * rr, c[1] + Math.sin(a) * rr]);
  }
  return gem(pts, '#ffb43a', { amt: 0.45, w: 6, c }) + facet(ngon(c, r * 0.32, 8), '#fff3c4', { amt: 0.2 });
}

const icons = [];

// 1. Blunderbuss Blast: the flared gun firing, a muzzle flash at the top right
icons.push({ name: 'BlunderbussBlast', svg: iconFrame('BlunderbussBlast', BG_PIRATE, (() => {
  let s = glow([186, 70], 100, '#ffb43a', 0.55, 'bb_g');
  s += blunderbuss([52, 206], [168, 92]);
  s += flash([196, 64], 46, 0.2);
  s += sparkle([222, 112], 10, '#fff3c4') + sparkle([150, 40], 8, '#ffd45a');
  return s;
})()) });

// 2. Grapeshot: a cone of lead balls spraying out of the muzzle
icons.push({ name: 'Grapeshot', svg: iconFrame('Grapeshot', BG_PIRATE, (() => {
  let s = glow([170, 96], 110, '#ffcf6a', 0.35, 'gs_g');
  s += `<path d="M86 172 L 226 44 L 230 150 Z" fill="#ffd98a" opacity="0.18"/>`;
  for (const [x, y, r] of [[150, 118, 11], [176, 96, 12], [204, 70, 13], [186, 132, 11], [212, 112, 12], [160, 82, 10], [214, 148, 10], [196, 48, 9], [226, 86, 9]]) {
    s += `<line x1="${x - 26}" y1="${y + 22}" x2="${x - 8}" y2="${y + 7}" stroke="#ffe7a8" stroke-width="4" stroke-linecap="round" opacity="0.8"/>`;
    s += gem(ngon([x, y], r, 7, 0.3), '#5c5f66', { amt: 0.5, w: 6 });
  }
  s += blunderbuss([30, 236], [104, 160]);
  s += flash([116, 148], 24, 0.4);
  return s;
})()) });

// 3. Dirty Trick: a pouch of sand flung in a foe's eyes
icons.push({ name: 'DirtyTrick', svg: iconFrame('DirtyTrick', BG_PIRATE, (() => {
  let s = glow([150, 104], 96, '#f2d27a', 0.4, 'dt_g');
  // sand spray: a cone of fine grains thrown from the pouch to the top right
  s += `<path d="M104 140 L 236 40 L 236 128 Z" fill="#f2d27a" opacity="0.22"/>`;
  for (let i = 0; i < 70; i++) {
    const t = ((i * 0.61803) % 1), a = -0.78 + (t - 0.5) * 0.75, d = 26 + ((i * 53) % 112);
    const x = 108 + Math.cos(a) * d, y = 142 + Math.sin(a) * d;
    const r = 2 + (i % 4) * 0.9;
    s += `<circle cx="${x.toFixed(1)}" cy="${y.toFixed(1)}" r="${r.toFixed(1)}" fill="${i % 3 ? '#efcf7f' : '#c9a24e'}" stroke="${INK}" stroke-width="1.2"/>`;
  }
  // dizzy swirls where it lands
  s += `<path d="M196 66 q 14 -12 24 0 q 8 12 -6 18 q -12 2 -10 -8" fill="none" stroke="#fff3c4" stroke-width="4" stroke-linecap="round"/>`;
  // leather pouch, tipped open
  const pouch = [[44, 156], [92, 128], [124, 150], [118, 206], [70, 218], [36, 192]];
  s += gem(pouch, LEATHER, { amt: 0.4 });
  s += gem([[92, 124], [128, 146], [122, 156], [86, 134]], shade(LEATHER, -0.2), { w: 6 });
  s += `<path d="M60 160 Q 80 150 100 164" stroke="${BRASS}" stroke-width="5" fill="none"/>`;
  // dazed stars
  s += sparkle([214, 60], 13, '#fff3c4') + sparkle([226, 140], 9, '#ffe7a8') + sparkle([160, 46], 8, '#fff3c4');
  return s;
})()) });

// 4. Swig of Rum: a green rum bottle with a healing glow
icons.push({ name: 'RumSwig', svg: iconFrame('RumSwig', BG_PIRATE, (() => {
  let s = glow([128, 140], 104, '#ff9a5a', 0.4, 'rs_g');
  const body = [[96, 112], [160, 112], [176, 140], [174, 214], [82, 214], [80, 140]];
  const liquid = [[82, 160], [174, 160], [174, 214], [82, 214]];
  s += gem([[112, 54], [144, 54], [146, 112], [110, 112]], BOTTLE, { amt: 0.35, w: 8 });
  s += flask([128, 54], body, liquid, BOTTLE, RUM, [[110, 34], [146, 34], [144, 58], [112, 58]]);
  // label with skull
  s += gem([[96, 166], [160, 166], [160, 200], [96, 200]], '#e8d6a6', { amt: 0.15, w: 5 });
  s += `<circle cx="128" cy="180" r="9" fill="${INK}"/><rect x="123" y="186" width="10" height="6" fill="${INK}"/>`;
  s += `<path d="M112 196 L 144 170 M112 170 L 144 196" stroke="${INK}" stroke-width="4" stroke-linecap="round"/>`;
  // heart for the healing
  s += `<path d="M196 92 C 196 80 212 76 216 88 C 220 76 236 80 236 92 C 236 106 216 116 216 122 C 216 116 196 106 196 92 Z" fill="#e8495a" stroke="${INK}" stroke-width="5"/>`;
  s += sparkle([62, 80], 11, '#ffe7a8') + sparkle([196, 140], 8, '#fff3c4');
  return s;
})()) });

// 5. Powder Keg: a black-powder barrel with a lit fuse
icons.push({ name: 'PowderKeg', svg: iconFrame('PowderKeg', BG_PIRATE, (() => {
  let s = glow([158, 64], 90, '#ffb43a', 0.55, 'pk_g');
  const keg = [[76, 92], [180, 92], [196, 150], [180, 214], [76, 214], [60, 150]];
  s += gem(keg, WOOD, { amt: 0.35, c: [128, 152] });
  for (const k of [0, 1, 2, 3]) s += `<line x1="${86 + k * 28}" y1="96" x2="${84 + k * 29}" y2="210" stroke="${shade(WOOD, -0.35)}" stroke-width="3"/>`;
  for (const y of [112, 192]) s += gem([[66, y - 8], [190, y - 8], [192, y + 8], [64, y + 8]], '#5a5d63', { amt: 0.4, w: 6 });
  s += `<ellipse cx="128" cy="92" rx="52" ry="12" fill="${shade(WOOD, 0.25)}" stroke="${INK}" stroke-width="7"/>`;
  // XXX powder mark
  s += `<text x="128" y="166" text-anchor="middle" font-family="Georgia, serif" font-weight="bold" font-size="34" fill="${POWDER}">XXX</text>`;
  // fuse and spark
  s += `<path d="M128 88 Q 140 58 164 56" stroke="${INK}" stroke-width="9" fill="none" stroke-linecap="round"/><path d="M128 88 Q 140 58 164 56" stroke="#c9a46a" stroke-width="5" fill="none" stroke-linecap="round"/>`;
  s += flash([170, 54], 26, 0.1) + sparkle([206, 36], 10, '#fff3c4') + sparkle([200, 84], 7, '#ffd45a');
  return s;
})()) });

for (const ic of icons) {
  const html = `<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>${ic.svg}</body></html>`;
  fs.writeFileSync(path.join(__dirname, `icon_${ic.name}.html`), html);
}
console.log(icons.map(i => i.name).join(', '));
