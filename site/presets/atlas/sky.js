const q = (s) => document.querySelector(s),
  $$ = (s) => [...document.querySelectorAll(s)],
  scene = q('.frame'),
  canvas = q('canvas.map-canvas'),
  g = canvas.getContext('2d', { alpha: false });
const { sin, cos, min, max, sqrt, pow, abs, exp, PI, atan2, hypot } = Math,
  TAU = 2 * PI;
const mix = (x, y, t) => x + (y - x) * t,
  sat = (x) => min(1, max(0, x)),
  smooth = (a, b, t) => {
    const z = sat((t - a) / (b - a));
    return z * z * (3 - 2 * z);
  };
const args = new URLSearchParams(location.search),
  fixed = args.has('p');
if (fixed) document.documentElement.classList.add('fixed');
const motionPreference = matchMedia('(prefers-reduced-motion: reduce)');
const staticMode = () => motionPreference.matches || navigator.connection?.saveData === true;
const widescreen = () => w >= 780 && h >= 491;
const columnSpace = () => min(w * 0.87, 1440);
const canvasScale = () => min(devicePixelRatio || 1, 1.65, sqrt(1200000 / max(1, w * h)));
let w,
  h,
  S,
  dpr,
  t = 0,
  p = fixed ? +args.get('p') : 0,
  path = +(args.get('path') === '1'),
  paused = staticMode(),
  raf = 0,
  last = 0;
const grad = (o, c) => {
    c.forEach((v, i) => o.addColorStop(i / (c.length - 1), v));
    return o;
  },
  radial = (x, y, r, ...c) => grad(g.createRadialGradient(x, y, 0, x, y, r), c),
  linear = (x, y, u, v, ...c) => grad(g.createLinearGradient(x, y, u, v), c);
function ball(x, y, r, fill) {
  g.fillStyle = fill;
  g.beginPath();
  g.arc(x, y, r, 0, TAU);
  g.fill();
}
function haze(x, y, r, color) {
  ball(x, y, r, radial(x, y, r, color, color.slice(0, 7) + '00'));
}
function shine(x, y, r, c, a = 0) {
  if (optics?.naturalWidth) {
    const dark = c === '#233973' || c === '#3b68b7';
    if (dark) haze(x,y,r*1.77,'#2342a2a8');
    const size = (dark?2.3:3.9) * r;
    g.drawImage(optics, x - size, y - size, size * 2, size * 2);
    return;
  }
  g.save();
  g.translate(x, y);
  g.rotate(a);
  g.scale(r, r);
  g.fillStyle = c;
  g.beginPath();
  g.moveTo(0, -1.34);
  for (let i = 0; i < 4; i++) {
    g.quadraticCurveTo(0.075, -0.075, 1.34, 0);
    g.rotate(PI / 2);
  }
  g.fill();
  g.restore();
}
let seed = 18;
const rand = () => {
  seed = (1664525 * seed + 1013904223) >>> 0;
  return seed / 4294967296;
};
const stars = Array.from({ length: 640 }, () => [rand(), rand(), rand(), rand(), rand()]);
function drawStars(light) {
  for (let i = 0; i < (light ? 125 : 272); i++) {
    const [a, b, c, d] = stars[i],
      x = a * w,
      y = h * (light ? 0.22 + 0.46 * b : b),
      r = 0.35 + c * c * 1.03;
    g.globalAlpha = (0.22 + 0.12 * sin(t + a * 39) + d * 0.5) * (light ? 0.67 : 1);
    if (i % 15 === 0) shine(x, y, 2.4 * r, light ? '#3b68b7' : '#ceebff', 0.1);
    else ball(x, y, r * 0.76, light ? '#324d7f' : '#e5f6ff');
  }
  g.globalAlpha = 1;
}
function pearl(x, y, R, i) {
  if (moons?.naturalWidth) {
    const size = 1.065 * R;
    g.drawImage(moons, i * 128, 0, 128, 128, x - size, y - size, size * 2, size * 2);
    return;
  }
  const colors = [
    ['#ffffff', '#a6f8ff', '#3cacff', '#101c78', '#95caff'],
    ['#ffffff', '#fed5fb', '#bb8cff', '#351b8e', '#d1abf9'],
    ['#fffffa', '#ffde98', '#ff9563', '#ad3845', '#ffe6b4'],
    ['#ffffff', '#e5f2ff', '#98b6cc', '#34436b', '#f2fbff'],
  ][i];
  ball(x, y, R, grad(g.createRadialGradient(x - R * 0.33, y - R * 0.44, 0, x, y, R * 1.035), colors));
  g.save();
  g.translate(x, y);
  g.rotate(-0.63);
  g.beginPath();
  g.ellipse(0, -R * 0.69, R * 0.37, 0.118 * R, 0, 0, TAU);
  g.fillStyle = '#ffffffb8';
  g.fill();
  g.restore();
}
function* galaxy(i) {
  const n = widescreen() && !staticMode() ? 720 : 512,
    el = document.createElement('canvas');
  el.width = el.height = n;
  const ctx = el.getContext('2d'),
    buf = ctx.createImageData(n, n),
    d = buf.data;
  const palette = i
    ? [
        [127, 89, 247],
        [126, 56, 222],
        [51, 30, 169],
        [131, 58, 242],
        [225, 115, 253],
        [255, 188, 198],
        [255, 235, 216],
        [255, 255, 255],
      ]
    : [
        [69, 157, 248],
        [26, 133, 244],
        [6, 55, 168],
        [12, 102, 239],
        [36, 199, 254],
        [112, 250, 255],
        [210, 252, 255],
        [255, 255, 255],
      ];
  const N = 128,
    noise = Array.from({ length: N * N }, rand);
  function tex(x, y) {
    const X = Math.floor(x),
      Y = Math.floor(y),
      a = x - X,
      b = y - Y;
    const p = X & 127,
      q = (X + 1) & 127,
      u = (Y & 127) << 7,
      v = ((Y + 1) & 127) << 7;
    return mix(mix(noise[u + p], noise[u + q], a), mix(noise[v + p], noise[v + q], a), b);
  }
  for (let Y = 0; Y < n; Y++) {
    if (Y % 4 === 0) yield;
    for (let X = 0; X < n; X++) {
      const x = ((X + 0.5) / n) * 2 - 1,
        y = ((Y + 0.5) / n) * 2 - 1,
        r = sqrt(x * x + y * y);
      if (r > 1) continue;
      const phi = atan2(y, x),
        angle = phi + (i ? -1 : 1) * (-3.14 * Math.log(r + 0.079)) + 0.18 * sin(3 * phi + r * 9);
      const x1 = cos(angle) * r,
        y1 = sin(angle) * r;
      const a = tex(x1 * 6, y1 * 6),
        m = tex(x1 * 39, y1 * 39),
        fine = tex(x1 * 91, y1 * 91),
        grain = rand();
      const arm = angle * 3 + a * 2.35 + m * 0.63 + i,
        flux = 0.5 + 0.5 * cos(arm);
      const swirl =
        flux * flux * 0.49 + 0.32 * pow(0.5 + 0.5 * sin(arm * 2 + 3.1), 5) + 0.12 * sin(arm * 4 + m * 3);
      const knots = 0.5 * a + 0.28 * m + 0.17 * fine + 0.14 * grain;
      const intensity = sat(0.59 * swirl + knots * 0.62 + exp(-r * r * 39) * 0.77 - 0.17);
      let u = (intensity + 0.17 * exp(-abs(r - 0.33) * 21) * knots) * 6.99;
      u = min(6.999, u);
      const j = u | 0,
        z = u - j;
      const alpha = sat((0.825 + knots * 0.16 + swirl * 0.32 - r) * 2.46) * smooth(1, 0.83, r);
      const at = (Y * n + X) * 4;
      for (let k = 0; k < 3; k++) d[at + k] = mix(palette[j][k], palette[j + 1][k], z);
      d[at + 3] = Math.round(31 * alpha) * (255 / 31);
    }
  }
  ctx.putImageData(buf, 0, 0);
  for (let j = 0; j < 1750; j++) {
    const t = rand() * TAU,
      r = n * 0.49 * sqrt(rand()),
      s = 0.3 + pow(rand(), 7) * 1.75;
    ctx.fillStyle = rand() > 0.37 ? 'white' : i ? '#ffd4f7' : '#98f8ff';
    ctx.globalAlpha = (0.28 + 0.7 * rand()) * smooth(n * 0.49, n * 0.27, r);
    ctx.beginPath();
    ctx.arc(n * 0.5 + cos(t) * r, n * 0.5 + sin(t) * r, s, 0, TAU);
    ctx.fill();
  }
  return el;
}
const worlds = [];
const textureRoot = new URL('.', document.currentScript.src);
// Optional local prints. A cold or unavailable decoder always has a canvas
// fallback, including in the standalone ZIP and the geometry test harness.
function plate(name) {
  if (typeof Image === 'undefined') return null;
  const image = new Image();
  image.decoding = 'async';
  image.src = new URL(name, textureRoot).href;
  return image;
}
const optics = plate('optics.png'), moons = plate('moons.webp'), driftPlate = plate('drift.webp');
async function makeMap() {
  // The same two local textures ship beside atlas.js on Pages and on disk.
  // A missing file or decoder falls back to the original procedural spiral.
  const images = ['atleyra', 'aylbi'].map(async (name) => {
    const image = new Image();
    image.src = new URL(name + '-galaxy.webp', textureRoot).href;
    try {
      await image.decode();
      return image;
    } catch {
      return null;
    }
  });
  const loaded = await Promise.all(images);
  for (let i = 0; i < 2; i++) {
    if (loaded[i]) {
      worlds.push(loaded[i]);
      continue;
    }
    const layers = galaxy(i);
    let row, start = performance.now();
    while (!(row = layers.next()).done) {
      if (performance.now() - start >= 5) {
        await new Promise((resolve) => requestAnimationFrame(resolve));
        start = performance.now();
      }
    }
    worlds.push(row.value);
  }
}
function landscape() {
  return h <= 490 && w > h;
}
// Match the two HTML hit areas to the centres of their moving galaxies.
function mapLayout() {
  const unit = min(w * 0.305, h * 0.54, 510);
  const mid = w * 0.5 + columnSpace() * 0.235;
  return { mid, unit };
}
function placeGates() {
  if (!widescreen()) return;
  for (let i = 0; i < 2; i++) {
    const el = q(i ? '.right' : '.left'),
      [x, y, r] = coords(i);
    el.style.setProperty('--x', x + 'px');
    el.style.setProperty('--y', y + 'px');
    el.style.setProperty('--dia', 2 * r + 'px');
  }
}
function coords(i) {
  if (widescreen()) {
    const { mid, unit } = mapLayout();
    const x = mid + unit * (i ? 0.356 : -0.345),
      y = h * 0.501 + unit * (i ? 0.263 : -0.218);
    return [
      x,
      y + unit * 0.011 * sin(t * 0.4 + i),
      unit * (i ? 0.567 : 0.621),
      -0.535 + 0.044 * sin(t * 0.4 + i),
      0.628,
    ];
  }
  if (landscape())
    return [
      w * (i ? 0.354 : 0.127),
      h * (i ? 0.675 : 0.618) + S * 0.007 * sin(t * 0.48 + i),
      min(w * 0.153, h * 0.289),
      -0.55 + 0.043 * sin(t * 0.41 + i),
      0.606,
    ];
  return i
    ? [w * 0.732, h * 0.509 + S * 0.006 * cos(t * 0.58), S * 0.376, -0.53 + 0.047 * cos(t * 0.37), 0.608]
    : [w * 0.278, h * 0.406 + S * 0.006 * sin(t * 0.58), S * 0.403, -0.55 + 0.035 * sin(t * 0.41), 0.615];
}
function gate(i) {
  const [x, y, r, a, k] = coords(i),
    tint = i ? '#b188fc' : '#4bc5ff',
    white = i ? '#ffc9a9' : '#baffff';
  haze(x, y, r * 1.25, tint + '70');
  g.save();
  g.translate(x, y);
  g.rotate(a);
  g.save();
  g.scale(1, k);
  g.rotate((i ? -1 : 1) * (t * 0.052 + 0.2));
  g.drawImage(worlds[i], -r, -r, r * 2, r * 2);
  g.restore();
  for (let j = 0; j < 76; j++) {
    const [a, b, c, d] = stars[j],
      A = a * TAU + t * (0.104 + 0.055 * c) * (i ? -1 : 1),
      R = r * b * 0.97;
    const X = R * cos(A),
      Y = R * sin(A) * k + r * 0.09 * (c - 0.5);
    g.globalAlpha = (0.63 + 0.32 * sin(t * 0.9 + d * 59)) * smooth(1, 0.79, b);
    if (j % 17 === 0) shine(X, Y, r * 0.026, '#fff', t * 0.06 + 0.7);
    else ball(X, Y, (0.001 + 0.006 * c) * r, '#efffff');
  }
  g.globalAlpha = 1;
  // Light catches the near edge of each orbit, leaving the far edge fine.
  for (let j = 0; j < 3; j++) {
    g.beginPath();
    g.ellipse(0, 0, r * (0.83 + j * 0.063), r * (0.43 + 0.021 * j), 0.045 * j, 0, TAU);
    g.strokeStyle = linear(0, -0.5 * r, 0, 0.5 * r, tint + '66', '#ffffff42', '#ffffffdd');
    g.lineWidth = j === 2 ? 1.26 : 0.62;
    g.stroke();
  }
  for (let j = 0; j < 2; j++) {
    const p0 = (j === 0 ? 0.04 : 3.37) + sin(t * 0.28 + i) * 0.3;
    const satX = cos(p0) * r * 0.951,
      satY = sin(p0) * r * 0.51;
    pearl(satX, satY, r * (0.061 + 0.033 * j), i === j ? i : 3);
  }
  g.rotate(-a);
  g.save();
  g.rotate(-0.15);
  g.scale(1, 0.067);
  haze(0, 0, r * 0.52, white + 'b8');
  g.restore();
  haze(0, 0, r * 0.31, white + 'c7');
  haze(0, 0, r * 0.16, '#ffffffdd');
  shine(0, 0, r * 0.082, '#ffffff', 0.1);
  shine(0, 0, r * 0.045, 'white', 0.9);
  g.restore();
}
function openSky() {
  const { mid, unit } = mapLayout(),
    L = unit;
  const cy = h * 0.51;
  // Diffuse light belongs to the two portals, leaving the reading area clear.
  haze(mid - 0.4 * L, cy - L * 0.24, L * 1.04, '#70ddffaf');
  haze(mid + 0.38 * L, cy + L * 0.23, L * 1.11, '#b08affb9');
  g.save();
  for (let i = 0; i < 340; i++) {
    const [a, b, c, d, e] = stars[i];
    const x = mid + (a - 0.5) * L * 2.83,
      y = cy + (b - 0.5) * L * 2.2;
    const edge = smooth(-1.3, -0.56, (x - mid) / L);
    g.globalAlpha = edge * (0.08 + 0.36 * c) * (0.75 + 0.25 * sin(t * 1.2 + d * TAU));
    ball(x, y, 0.41 + pow(e, 5) * 1.12, c > 0.45 ? '#263477' : '#5c578f');
  }
  g.restore();
  g.save();
  g.translate(mid, cy);
  g.rotate(0.26);
  for (let j = 0; j < 5; j++) {
    g.beginPath();
    g.ellipse(0, 0, L * (0.84 + j * 0.09), L * (0.31 + j * 0.042), 0.044 * j, 0, TAU);
    g.lineWidth = j === 3 ? 1.1 : 0.7;
    g.strokeStyle = ['#ffffffec', '#657eb551', '#ffffffca', '#6959be45', '#86a3db68'][j];
    g.stroke();
  }
  g.restore();
  gate(0);
  gate(1);
  for (const [a, b, u, c, k] of [
    [-0.67, 0.163, 0.028, 0, 0],
    [0.256, -0.471, 0.036, 2, 1],
    [0.299, -0.552, 0.015, 3, 2],
    [0.076, 0.465, 0.038, 3, 3],
    [-0.056, 0.423, 0.034, 1, 1],
    [-0.117, 0.485, 0.014, 0, 0],
    [0.897, -0.12, 0.025, 3, 1],
    [-0.969, -0.24, 0.032, 3, 3],
    [0.011, -0.583, 0.023, 0, 2],
    [0.75, 0.459, 0.018, 2, 2],
  ]) {
    const x = mid + L * (a + 0.013 * sin(t * 0.41 + k)),
      y = cy + L * (b + 0.011 * cos(t * 0.46 + a)),
      r = L * u;
    haze(x, y, r * 1.5, '#546fc048');
    pearl(x, y, r, c);
  }
  for (const [a, b, c] of [
    [-0.674, -0.584, 6],
    [0.49, -0.53, 7],
    [0.1, -0.28, 10],
    [-0.284, 0.44, 7],
    [0.568, 0.665, 6],
    [0.937, 0.34, 4],
    [-0.77, -0.442, 4],
  ]) {
    shine(mid + L * a, cy + L * b, c * (1 + 0.11 * sin(t + 0.6 + a)), '#233973', -0.09);
  }
}
function landing() {
  g.fillStyle = linear(0, 0, 0, h, '#f9fcff', '#edf6ff', '#dbeaff', '#f8fbff', '#f6f9ff');
  g.fillRect(0, 0, w, h);
  if (widescreen()) {
    openSky();
    return;
  }
  const trim = landscape(),
    cx = (a) => w * a * (trim ? 0.49 : 1),
    cy = (b) => (trim ? h * (0.66 + (b - 0.435) * 1.01) : h * b);
  haze(cx(0.18), cy(0.416), S * 0.54, '#77e8ff84');
  haze(cx(0.8), cy(0.47), S * 0.68, '#b59ff774');
  haze(cx(0.65), cy(0.408), S * 0.47, '#ffffffeb');
  g.save();
  if (trim) {
    g.translate(0, h * 0.22);
    g.scale(0.49, 1);
  }
  drawStars(true);
  g.restore();
  const X = cx(0.5),
    Y = cy(0.475);
  g.save();
  g.translate(X, Y);
  g.rotate(0.26);
  for (let j = 0; j < 4; j++) {
    g.beginPath();
    g.ellipse(0, 0, S * (0.586 + j * 0.048), S * (0.18 + j * 0.021), -0.06 * j, 0, TAU);
    g.strokeStyle = ['#ffffff', '#657eb573', '#ffffffce', '#5872a435'][j];
    g.lineWidth = 0.85;
    g.stroke();
  }
  g.restore();
  gate(1);
  gate(0);
  const spots = [
    [0.105, 0.577, 0.022, 0],
    [0.693, 0.3, 0.036, 2],
    [0.751, 0.277, 0.013, 3],
    [0.543, 0.594, 0.035, 3],
    [0.496, 0.624, 0.015, 0],
  ];
  spots.forEach(([a, b, r, c], i) => {
    const x = cx(a) + S * 0.01 * sin(t * 0.41 + i * 2),
      y = cy(b) + S * 0.007 * cos(t * 0.6 + i);
    haze(x, y, r * S * 1.42, '#4576b955');
    pearl(x, y, r * S, c);
  });
  for (const [a, b, r] of [
    [0.85, 0.291, 5.6],
    [0.103, 0.303, 4.6],
    [0.37, 0.594, 5],
    [0.55, 0.408, 8.2],
    [0.936, 0.624, 5],
    [0.671, 0.612, 3.8],
  ]) {
    shine(cx(a), cy(b), r * (1 + 0.14 * sin(t + 11 * a)), '#203c84', -0.11);
  }
}

function resize() {
  let rect = canvas.getBoundingClientRect();
  w = rect.width;
  h = rect.height;
  S = widescreen() ? min(h * 0.72, w * 0.48) : min(w, h * 0.492);
  dpr = canvasScale();
  canvas.width = Math.round(w * dpr);
  canvas.height = Math.round(h * dpr);
  g.setTransform(dpr, 0, 0, dpr, 0, 0);
  g.lineCap = 'round';
  g.lineJoin = 'round';
  skyRoute = -1;
  placeGates();
  request();
}

// The distant stars and colour wash are stable for the whole crossing.
const backdrop = document.createElement('canvas');
let skyRoute = -1;
function night() {
  if (skyRoute !== path) {
    skyRoute = path;
    g.fillStyle = linear(0, 0, 0, h, '#03061a', path ? '#140d2e' : '#060f27', '#04071b');
    g.fillRect(0, 0, w, h);
    haze(w * 0.54, h * 0.43, h * 0.75, path ? '#612b9c57' : '#2449c54b');
    drawStars(false);
    backdrop.width = canvas.width;
    backdrop.height = canvas.height;
    backdrop.getContext('2d', { alpha: false }).drawImage(canvas, 0, 0);
  } else {
    g.drawImage(backdrop, 0, 0, w, h);
  }
}
const blue = ['#406cff', '#1bbcff', '#779bff', '#42edff', '#607bff', '#80efe4', '#bfecff'],
  pink = ['#915dff', '#bc82ff', '#f775ff', '#ffacca', '#8181ff', '#e585ff', '#ffe2d3'];

// Soft light is a small texture. Only the fine filaments need full resolution.
function veil(colors, violet) {
  const tile = document.createElement('canvas');
  tile.width = tile.height = 640;
  const ctx = tile.getContext('2d');
  ctx.fillStyle = grad(ctx.createRadialGradient(320, 320, 0, 320, 320, 320), colors);
  ctx.fillRect(0, 0, 640, 640);
  // A fan of dust follows the bend. Its light fades to zero at the tile
  // edge, and its grain stays stable even when a flight is reversed.
  ctx.translate(320, 320);
  const tint = violet ? '#ffb2fb' : '#67edff';
  ctx.lineCap = 'round';
  for (let i = 0; i < 7; i++) {
    ctx.rotate(TAU / 7);
    const arm = new Path2D();
    arm.moveTo(6, 3);
    arm.bezierCurveTo(57, -42, 168, -51, 254, 77);
    const plume = grad(ctx.createLinearGradient(0, 0, 252, 0),
      [tint + '00', tint + '6f', tint + '29', tint + '00']);
    ctx.strokeStyle = plume;
    for (let j = 0; j < 9; j++) {
      ctx.globalAlpha = (0.023 + j * 0.008) * (i % 2 ? 0.6 : 1);
      ctx.lineWidth = 94 - j * 11;
      ctx.stroke(arm);
    }
  }
  ctx.fillStyle = '#e9fcff';
  for (const [a, b, c, d] of stars) {
    const radius = 20 + 281 * b;
    ctx.globalAlpha = (0.13 + c * 0.55) * smooth(300, 180, radius);
    ctx.beginPath();
    ctx.arc(radius * cos(a * TAU), radius * sin(a * TAU), 0.22 + 0.72 * d ** 4, 0, TAU);
    ctx.fill();
  }
  return tile;
}
const nebula = [
  veil(['#78ecff', '#1762e7ec', '#193bb9db', '#1728859c', '#13266900'], false),
  veil(['#ffb4e6', '#933df3eb', '#5120c1db', '#3a198e9c', '#361a7500'], true),
];

// A closed spline and a tapered inner edge share the same control points.
// Build them once in local space, then project each shell at its exact depth.
function contour(offset) {
  const line = new Path2D(), ribbon = new Path2D();
  const points = [];
  for (let i = 0; i < 32; i++) {
    const a = i * TAU / 32;
    const r = 1 + 0.082 * sin(3 * a + offset) + 0.038 * cos(5 * a - offset);
    points.push([r * cos(a), r * sin(a)]);
  }
  function trace(out, reverse) {
    const scale = (i) => reverse ? 0.94 + 0.057 * cos(2 * i * TAU / 32 + offset) : 1;
    const sign = reverse ? -1 : 1;
    for (let j = 0; j <= 32; j++) {
      const i = (32 + j * sign) % 32, k = (32 + i + sign) % 32;
      const x = points[i][0] * scale(i), y = points[i][1] * scale(i);
      const mx = (x + points[k][0] * scale(k)) / 2, my = (y + points[k][1] * scale(k)) / 2;
      if (!j) out.moveTo(mx, my);
      else out.quadraticCurveTo(x, y, mx, my);
    }
    out.closePath();
  }
  trace(line, false);
  ribbon.addPath(line);
  trace(ribbon, true);
  return { line, ribbon };
}
const contours = [0, 0.46, 0.92, 0.46].map(contour);
const segments = 48;
const sections = Array.from({ length: segments + 1 }, (_, i) => {
  const z = i / segments;
  return {
    scale: exp(-4.65 * z), blend: 1 - exp(-6 * z), bend: sin(PI * z) ** 2,
    cx: cos(z * 4), sx: sin(z * 4.8), cy: cos(z * 5), sy: sin(z * 3.1),
    x: 0, y: 0, r: 0,
  };
});
const rays = stars.slice(0, 72).map(([angle, depth, length, radius, size], i) => ({
  angle: angle * TAU, depth, length: 0.055 + length * 0.24, radius: 0.83 + radius * 0.4,
  size: 0.45 + size ** 3 * 1.15, light: 0.21 + 0.63 * length, color: i % 7,
}));
// Dust and knots advance along the same camera spline as the line work. A
// transverse cloud has its own depth and only fades at the ends of the tube.
function crossing(drift, side, strength) {
  g.save();
  g.globalCompositeOperation = 'lighter';
  if (driftPlate?.naturalWidth) {
    const n = driftPlate.naturalHeight;
    for (let i = 0; i < 3; i++) {
      const z = (i + 1 - (drift * .34 + .19) % 1) / 3;
      const f = z * segments, j = min(segments - 1, Math.floor(f));
      const a = sections[j], b = sections[j + 1], u = f - j;
      const r = Math.min(max(w,h)*1.29, mix(a.r,b.r,u)*2.47);
      const angle = side * (drift*.18 - z*2.1), c = dpr*cos(angle), s = dpr*sin(angle);
      const alpha = smooth(0,.145,z)*smooth(.94,.57,z);
      g.globalAlpha = alpha * strength * .53;
      g.setTransform(c,s,-s,c,dpr*mix(a.x,b.x,u),dpr*mix(a.y,b.y,u));
      g.drawImage(driftPlate, n*path, 0, n, n, -r,-r,2*r,2*r);
    }
    g.setTransform(dpr,0,0,dpr,0,0);
  }
  // Dense, subpixel field with three speeds and a few resolved sources.
  g.fillStyle = path ? '#ffe4f7' : '#cff9ff';
  for(let i = 0; i < 275; i++) {
    const [angle,start,size,radius,light] = stars[i+97];
    const z = 1 - (start + drift*(.08+.028*(i%3)))%1;
    const f = z*segments, j = Math.floor(f), u = f-j;
    const a = sections[j], b = sections[min(j+1,segments)];
    const r = (.52+radius*.74)*mix(a.r,b.r,u);
    const roll = TAU*angle + side*(drift*.12-z*1.44);
    const x = mix(a.x,b.x,u)+r*cos(roll), y = mix(a.y,b.y,u)+r*sin(roll);
    if(x < -8 || y < -8 || x > w+8 || y > h+8) continue;
    const k = .52+size**6*(2-1.53*z);
    g.globalAlpha = strength*(.2+.72*light)*smooth(.0,.14,z)*smooth(1,.72,z);
    if (i%19 === 3 && optics?.naturalWidth) {
      const reach = k*9;
      g.drawImage(optics,x-reach,y-reach,2*reach,2*reach);
    } else g.fillRect(x,y,k,k);
  }
  g.restore();
}
function tunnel(a, showcase, shot) {
  const hue = path ? pink : blue,
    drift = a * 7.9,
    D = landscape() ? h * 0.91 : S;
  const { distance, centerX, centerY, arrival, star, flare } = shot;
  const amplitude = (1 - arrival) * (1 - showcase);
  const tx = mix(centerX, w * 0.5 + D * 0.235 * sin(drift - 2.7), amplitude);
  const ty = mix(centerY, h * 0.439 + D * 0.19 * cos(drift * 1.14 + 0.68), amplitude);
  const kx = sin(drift * 1.36), ky = cos(drift * 1.26), side = path ? -1 : 1;
  for (const layer of sections) {
    layer.r = max(w, h) * 0.79 * layer.scale + showcase * D * 0.42;
    const curve = amplitude * min(layer.r * 0.64, D * 0.4) * layer.bend;
    layer.x = mix(w * 0.5, tx, layer.blend) + curve * (kx * layer.cx + 0.74 * layer.sx);
    layer.y = mix(h * 0.42, ty, layer.blend) + curve * (ky * layer.cy + 0.57 * layer.sy);
  }
  const vx = tx, vy = ty;
  const reach = D * (1.16 - 0.22 * showcase);
  g.save();
  const cloudy = driftPlate?.naturalWidth;
  g.globalAlpha = (cloudy ? 0.41 : 0.91) * (1 - 0.46 * showcase);
  g.translate(vx, vy);
  g.rotate(side * (0.15 * drift - 0.25));
  g.drawImage(nebula[path], -reach, -reach, 2 * reach, 2 * reach);
  g.setTransform(dpr, 0, 0, dpr, 0, 0);
  crossing(drift,side,1 - .49 * showcase);

  // The fractional advance belongs to the shell, so its colour and shape
  // follow it all the way to the camera, including across integer phases.
  const advance = drift * 2.16, cycle = Math.floor(advance), flow = advance - cycle;
  const strength = 1 - 0.64 * showcase;
  for (let k = 28; k > 0; k--) {
    // On the wrap z can be exactly 1. The last point has no successor.
    const z = (k - flow) / 28;
    const opacity = strength * smooth(0, 0.09, z) * smooth(0.94, 0.62, z);
    if (opacity < 0.01) continue;
    const j = min(segments - 1, Math.floor(z * segments)), u = z * segments - j;
    const near = sections[j], far = sections[j + 1];
    const x = mix(near.x, far.x, u), y = mix(near.y, far.y, u), r = mix(near.r, far.r, u);
    if (r < 5) continue;
    const id = k + cycle;
    const roll = side * (0.25 * drift - 1.53 * z + 0.14 * sin(6 * z + drift));
    const c = dpr * r * cos(roll), s = dpr * r * sin(roll);
    g.setTransform(c, s, -s, c, x * dpr, y * dpr);
    const band = contours[id % 4];
    g.strokeStyle = hue[id % 7];
    if (id % 3 !== 0) {
      g.globalAlpha = opacity * (id % 2 ? 0.036 : 0.018);
      g.fillStyle = hue[id % 7];
      g.fill(band.ribbon);
    }
    g.globalAlpha = opacity * (id % 4 === 1 ? 0.31 : 0.12);
    g.lineWidth = min(1.45, 0.62 + r * 0.0014) / r;
    g.stroke(band.line);
  }
  g.setTransform(dpr, 0, 0, dpr, 0, 0);
  // Interpolate both ends along the same spine as the rings. No snapping
  // to a section, even when the browser drops a frame or scroll reverses.
  for (let i = 0; i < rays.length; i++) {
    const ray = rays[i];
    const head = (ray.depth + drift * 0.235) % 1;
    const opacity = strength * ray.light * smooth(0, 0.14, head) * smooth(1, 0.88, head);
    if (opacity < 0.02) continue;
    const start = 0.92 * (1 - head);
    const angle = ray.angle + side * (0.15 * drift - start * 1.38);
    let x0, y0, lastX, lastY;
    g.beginPath();
    for (let k = 0; k <= 6; k++) {
      const dz = k * ray.length / 6, z = min(1, start + dz);
      const j = min(segments - 1, Math.floor(z * segments)), u = z * segments - j;
      const near = sections[j], far = sections[j + 1], r = ray.radius * mix(near.r, far.r, u);
      const theta = angle - side * dz * 1.38;
      const x = mix(near.x, far.x, u) + cos(theta) * r;
      const y = mix(near.y, far.y, u) + sin(theta) * r;
      if (!k) { x0 = x; y0 = y; g.moveTo(x, y); }
      else if (k === 6) g.quadraticCurveTo(lastX, lastY, x, y);
      else if (k > 1) g.quadraticCurveTo(lastX, lastY, (lastX + x) * 0.5, (lastY + y) * 0.5);
      lastX = x;
      lastY = y;
    }
    g.strokeStyle = hue[ray.color];
    g.lineWidth = 0.34 + ray.size * head * head;
    g.globalAlpha = opacity * .72;
    g.stroke();
    if (i % 3 === 0) ball(x0, y0, 0.48 + ray.size * head, '#effaff');
    if (i % 13 === 1) shine(x0, y0, 1.1 + 2.8 * head, '#ffffff', 0.18);
  }
  g.restore();
  if (showcase < .99) {
    g.save();
    g.globalAlpha = 1-showcase;
    g.fillStyle = linear(0,0,0,h*.3,'#030721cc','#03072379','#05092500');
    g.fillRect(0,0,w,h*.3);
    g.fillStyle = linear(0,h*.73,0,h,'#04072000','#040720b5');
    g.fillRect(0,h*.73,w,h*.27);
    g.restore();
  }
  if (showcase) {
    g.save();
    g.globalAlpha = showcase;
    haze(centerX, centerY, S * 0.79, path ? '#33154ffb' : '#061c49fd');
    if (widescreen()) {
      g.fillStyle = linear(0, 0, 0, h, '#070d22e6', '#070d226d', '#070d225c', '#0509268c', '#070c20ed');
      g.fillRect(0, 0, w, h);
      g.fillStyle = linear(0, 0, w, 0, '#060d20d9', '#080e22db', '#0a1029aa', '#070a1f26', '#080b213b');
    } else
      g.fillStyle = linear(
        0,
        0,
        0,
        h,
        '#070d22dc',
        '#070d2259',
        '#08114619',
        '#050926ee',
        '#070c20fd',
        '#080b21f6'
      );
    g.fillRect(0, 0, w, h);
    g.restore();
  }
  if (star > 0.005) {
    const rr = D * (0.015 + 0.021 * arrival + 0.01 * arrival ** 3 + flare * 0.014);
    // Local, translucent bloom. The light never adds to the entire frame.
    g.save();
    g.translate(vx, vy);
    g.globalAlpha = star;
    haze(0, 0, D * (0.154 + 0.114 * arrival + flare * 0.06), hue[3] + '66');
    haze(0, 0, rr * 2.7, hue[6] + '80');
    g.save();
    g.rotate(-0.128);
    g.scale(1, 0.052 + 0.021 * flare);
    haze(0, 0, rr * (3.25 + 1.6 * flare), '#edffff96');
    g.restore();
    g.rotate(-0.2 + arrival * 0.45 + drift * 0.06);
    g.globalCompositeOperation = 'lighter';
    shine(0, 0, rr * 2.38, '#f4fcff');
    shine(0, 0, rr * 1.23, '#ebf6ffba', PI * 0.25);
    ball(0, 0, rr * .36, 'white');
    if (flare > 0.001) {
      g.globalAlpha = star * flare * 0.52;
      g.lineWidth = max(0.7, D * 0.0024);
      g.strokeStyle = hue[6] + '8e';
      g.beginPath();
      g.arc(0, 0, D * (0.066 + 0.21 * smooth(0.018, 0.226, distance)), 0, TAU);
      g.stroke();
      for (let j = 0; j < 14; j++) {
        const [phi, a, c] = stars[j],
          A = phi * TAU,
          r = D * (0.08 + 0.31 * c) * smooth(-0.035, 0.229, distance);
        g.strokeStyle = hue[6] + 'a4';
        g.beginPath();
        g.moveTo(r * cos(A), r * sin(A));
        g.lineTo((r + D * 0.057 * a) * cos(A), (r + D * 0.057 * a) * sin(A));
        g.stroke();
      }
    }
    g.restore();
  }
}
