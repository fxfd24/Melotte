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
const canvasScale = () => min(devicePixelRatio || 1, 2.1, sqrt(3300000 / max(1, w * h)));
let camera = 0,
  w,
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
  const n = widescreen() && !staticMode() ? 840 : 590,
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
    if (Y % 6 === 0) yield;
    for (let X = 0; X < n; X++) {
      const x = ((X + 0.5) / n) * 2 - 1,
        y = ((Y + 0.5) / n) * 2 - 1,
        r = hypot(x, y);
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
        pow(flux, 2) * 0.49 + 0.32 * pow(0.5 + 0.5 * sin(arm * 2 + 3.1), 5) + 0.12 * sin(arm * 4 + m * 3);
      const knots = 0.5 * a + 0.28 * m + 0.17 * fine + 0.14 * grain;
      const intensity = sat(0.56 * swirl + knots * 0.64 + exp(-r * r * 39) * 0.77 - 0.17);
      let u = (intensity + 0.17 * exp(-abs(r - 0.33) * 21) * knots) * 6.99;
      u = min(6.999, u);
      const j = u | 0,
        z = u - j;
      const alpha = sat((0.838 + knots * 0.16 + swirl * 0.32 - r) * 2.46) * smooth(1, 0.83, r);
      const at = (Y * n + X) * 4;
      for (let k = 0; k < 3; k++) d[at + k] = mix(palette[j][k], palette[j + 1][k], z);
      d[at + 3] = 255 * alpha;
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
async function makeMap() {
  // Keep the main thread available for the constellation on the first visit.
  let start = performance.now();
  for (let i = 0; i < 2; i++) {
    const layers = galaxy(i);
    let row;
    while (!(row = layers.next()).done) {
      if ((document.documentElement.dataset.entry || widescreen()) && performance.now() - start >= 6) {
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
  g.rotate((i ? -1 : 1) * (t * 0.093 + 0.2) + camera * 0.33);
  g.drawImage(worlds[i], -r, -r, r * 2, r * 2);
  g.restore();
  for (let j = 0; j < 128; j++) {
    const [a, b, c, d] = stars[j],
      A = a * TAU + t * (0.15 + 0.05 * c) * (i ? -1 : 1),
      R = r * b * 0.97;
    const X = R * cos(A),
      Y = R * sin(A) * k + r * 0.09 * (c - 0.5);
    g.globalAlpha = (0.63 + 0.32 * sin(t * 0.9 + d * 59)) * smooth(1, 0.79, b);
    if (j % 17 === 0) shine(X, Y, r * 0.026, '#fff', t * 0.06 + 0.7);
    else ball(X, Y, (0.001 + 0.006 * c) * r, '#efffff');
  }
  g.globalAlpha = 1;
  for (let j = 0; j < 4; j++) {
    g.beginPath();
    g.ellipse(0, 0, r * (0.83 + j * 0.063), r * (0.43 + 0.021 * j), 0.045 * j, 0, TAU);
    g.strokeStyle = ['#ffffff9d', tint + '77', '#ffffffbc', i ? '#7842ab81' : '#3e70af77'][j];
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
  for (const [a, b, c, d, e] of stars) {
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
  placeGates();
  request();
}

function night() {
  g.fillStyle = linear(0, 0, 0, h, '#070d22', path ? '#241339' : '#101b38', '#090927');
  g.fillRect(0, 0, w, h);
  haze(w * 0.54, h * 0.43, h * 0.64, path ? '#51278f9a' : '#2746b38a');
  drawStars(false);
}
const blue = ['#073cf4', '#009aff', '#4c7cff', '#35eaff', '#456aff', '#80efe4', '#bfecff'],
  pink = ['#842dff', '#9753fc', '#d33fff', '#fb98cb', '#6343f9', '#e585ff', '#ffe2d3'];
function tunnel(a, showcase, shot) {
  const hue = path ? pink : blue,
    drift = t * 0.064 + a * 7.9;
  const L = 72,
    lines = [],
    D = landscape() ? h * 0.91 : S;
  const { distance, centerX, centerY, arrival, star, flare } = shot;
  const amplitude = (1 - arrival) * (1 - 0.91 * showcase);
  const tx = mix(w * 0.5 + D * 0.264 * sin(drift - 2.7), centerX, 1 - amplitude);
  const ty = mix(h * 0.439 + D * 0.228 * cos(drift * 1.14 + 0.68), centerY, 1 - amplitude);
  const kx = sin(drift * 1.36),
    ky = cos(drift * 1.26),
    tilt = (path ? -1 : 1) * 0.39 * drift;
  for (let j = 0; j <= L; j++) {
    const z = j / L,
      r0 = exp(-5 * z);
    const r = max(w, h) * 0.79 * r0 + showcase * D * 0.44;
    const blend = 1 - exp(-5.6 * z);
    const curve = amplitude * min(r * 0.6, D * 0.39) * sin(PI * z) * sin(PI * z);
    const x = mix(w * 0.5, tx, blend) + curve * (kx * cos(z * 4) + 0.74 * sin(z * 4.8));
    const y = mix(h * 0.42, ty, blend) + curve * (ky * cos(z * 5) + 0.57 * sin(z * 3.1));
    const roll = tilt - z * 1.14;
    lines.push([x, y, r, cos(roll), sin(roll)]);
  }
  const sample = (j, angle) => {
    const [x, y, r, c, s] = lines[j],
      phi = angle + 0.006 * j + 0.48 * drift;
    const rad = r * (1 + 0.06 * sin(phi * 3 + j * 0.123) + 0.035 * sin(phi * 5 - j * 0.07 + 0.43 * drift));
    const ax = cos(angle) * rad,
      ay = sin(angle) * rad;
    return [x + c * ax - s * ay, y + s * ax + c * ay];
  };
  const [vx, vy] = lines[L];
  haze(vx, vy, S * 1.05, hue[0] + 'dd');
  g.save();
  g.globalCompositeOperation = 'lighter';
  const flow = (drift * 2.7) % 1;
  for (let k = 48; k >= 1; k--) {
    const j = min(L, Math.round(((k - flow) / 48) * L)),
      v = j / L;
    const [x, y, r] = lines[j];
    if (y + r * 1.3 < 0 || y - r * 1.3 > h) continue;
    const stripe = k + Math.floor(drift * 2.7),
      C = hue[stripe % hue.length],
      opacity =
        (0.26 + 0.49 * pow(0.5 + 0.5 * cos(stripe * 2), 3)) *
        (1 - showcase * 0.5) *
        smooth(0.99, 0.74, v) *
        smooth(0, 0.04, v);
    g.beginPath();
    for (let i = 0; i < 68; i++) {
      const [x0, y0] = sample(j, (i * TAU) / 67);
      g.lineTo(x0, y0);
    }
    g.closePath();
    g.lineWidth = (stripe % 5 === 1 ? 0.056 : 0.129) * r;
    g.strokeStyle = C;
    g.globalAlpha = opacity * 0.196;
    g.stroke();
    g.lineWidth = max(0.5, (stripe % 5 === 1 ? 0.007 : 0.0023) * r);
    g.globalAlpha = opacity * 0.7;
    g.stroke();
  }
  for (let i = 0; i < 132; i++) {
    const [u, v, z, f, a1] = stars[i],
      base = u * TAU - drift * 0.08;
    const head = (drift * 0.27 + v) % 1,
      H = 1 + Math.round((1 - head) * L * 0.96),
      tail = min(L, H + 2 + Math.floor(z * 20));
    const [x0, y0, r0] = lines[H];
    const R = 0.85 + 0.43 * f;
    const start = max(0, H - Math.round(13 * z));
    let initial;
    g.beginPath();
    for (let j = start; j <= tail; j++) {
      const [cx, cy] = lines[j],
        [x, y] = sample(j, base + sin(j * 0.077 + 3 * u) * 0.04);
      const p = mix(cx, x, R),
        q0 = mix(cy, y, R);
      if (j === start) initial = [p, q0];
      g.lineTo(p, q0);
    }
    g.lineWidth = max(0.42, r0 * 0.0048 * pow(a1, 3));
    g.strokeStyle = hue[i % 7];
    g.globalAlpha = sat(sin(PI * head)) * (0.2 + 0.63 * z);
    g.stroke();
    if (i % 5 === 0) {
      g.lineWidth = r0 * 0.043;
      g.globalAlpha *= 0.25;
      g.stroke();
    }
    if (i % 3 === 0) ball(...initial, min(1.14, r0 * 0.01), '#fcfeff');
  }
  g.restore();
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
    const rr = D * (0.012 + 0.023 * arrival + 0.016 * pow(arrival, 3) + flare * 0.018);
    // Local, translucent bloom. The light never adds to the entire frame.
    g.save();
    g.translate(vx, vy);
    g.globalAlpha = star;
    haze(0, 0, D * (0.154 + 0.114 * arrival + flare * 0.06), hue[3] + '58');
    haze(0, 0, rr * 2.7, hue[6] + '80');
    g.save();
    g.rotate(-0.128);
    g.scale(1, 0.052 + 0.021 * flare);
    haze(0, 0, rr * (3.25 + 1.6 * flare), '#edffff96');
    g.restore();
    g.rotate(-0.2 + arrival * 0.45 + t * 0.013);
    shine(0, 0, rr, '#f4fcff');
    shine(0, 0, rr * 0.42, '#ebf6ffba', PI * 0.25);
    ball(0, 0, rr * 0.21, 'white');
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
