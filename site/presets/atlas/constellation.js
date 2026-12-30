// Intro stays silent. The history sheet alone carries the origin story.
function clusterTale() {
  return tr(
    [
      'В <em>1915 году</em> астроном Мелотт издал каталог звёздных скоплений.',
      'Под номером <em>22</em> в нём — Плеяды, группа звёзд, которую видно без телескопа.',
      'Так мы нашли имя для нашего «скопления» приложений.',
    ],
    [
      'In <em>1915</em>, astronomer Philibert Melotte published a catalogue of star clusters.',
      'Entry <em>22</em> is the Pleiades, a group of stars you can see without a telescope.',
      'That’s how our cluster of apps got its name.',
    ]
  );
}

// Use every edge and diagonal once before shuffling another set. Keeping
// the order in this tab prevents the same approach on consecutive reloads.
function flightSide() {
  const key = 'melotte.map.directions';
  let bag = [],
    last = -1;
  try {
    const memo = JSON.parse(sessionStorage.getItem(key));
    if (
      Array.isArray(memo?.bag) &&
      memo.bag.length <= 7 &&
      new Set(memo.bag).size === memo.bag.length &&
      memo.bag.every((v) => Number.isInteger(v) && v >= 0 && v < 8)
    ) {
      last = memo.last;
      bag = memo.bag;
    }
  } catch {}
  if (!bag.length) bag = Array.from({ length: 8 }, (_, i) => i);
  const candidates = bag.filter((v) => v !== last);
  const next = candidates[Math.floor(Math.random() * candidates.length)] ?? bag[0];
  try {
    sessionStorage.setItem(key, JSON.stringify({ last: next, bag: bag.filter((v) => v !== next) }));
  } catch {}
  // An octant defines the approach. Its actual angle varies slightly, too.
  const angle = ((next + (Math.random() - 0.5) * 0.24) * PI) / 4;
  return [cos(angle), sin(angle)];
}
// Use the header SVG as a single world-space constellation from the first frame.
// The view can pan and zoom. A node never moves relative to its neighbours.
function constellation() {
  let wide, fromX, fromY;
  const [vx, vy] = flightSide();
  const film = q('.stellar'),
    ctx = film.getContext('2d', { alpha: true });
  const grad = (g, stops) => {
    for (const [n, c] of stops) g.addColorStop(n, c);
    return g;
  };
  const points = $$('#mark circle').map((node) =>
    ['cx', 'cy', 'r'].map((key) => Number(node.getAttribute(key)))
  );
  const palette = ['#9bdfff', '#8eb7ff', '#f2faff', '#c0aaff', '#9bd7ff', '#ffbf80', '#96baff'];
  const spans = [0];
  for (let i = 1; i < 5; i++) {
    const [x, y] = points[i],
      [u, v] = points[i - 1];
    spans.push(spans[i - 1] + hypot(x - u, y - v));
  }
  let W, H, S, cx, cy, ratio, stop;
  let key = 202215;
  const hash = () => {
    key = (Math.imul(1664525, key) + 1013904223) >>> 0;
    return key / 4294967296;
  };
  // Individual sources only. Draw the same field on approach and while tracing.
  const grains = Array.from(
    { length: widescreen() ? Math.min(3950, Math.round((w * h) / 238)) : 2080 },
    (_, i) => {
      const x = hash() - 0.5,
        y = hash() - 0.5,
        z = hash(),
        lum = hash(),
        tint = hash(),
        phase = hash() * TAU;
      const radius = 0.49 + 0.46 * z + 0.77 * lum ** 7;
      const ink = tint < 0.076 ? '#ffe1c1' : tint < 0.32 ? '#94c4ff' : tint < 0.6 ? '#c3d6ff' : '#e6f4ff';
      return {
        x,
        y,
        z,
        lum,
        phase,
        radius,
        ink,
        halo: lum > 0.98 && i % 2 === 0 ? (tint < 0.076 ? 5 : i % 5) : -1,
      };
    }
  );
  function frameSize() {
    W = w;
    H = h;
    wide = landscape();
    S = min(W, wide ? H * 0.947 : H * 0.793);
    cx = W * 0.5;
    cy = H * 0.49;
    ratio = min(dpr, 2);
    const reach = 1 / max(abs(vx) / (W * 0.49 - S * 0.147), abs(vy) / (H * 0.489 - S * 0.156));
    fromX = vx * reach;
    fromY = vy * reach;
    film.width = round(W * ratio);
    film.height = round(H * ratio);
    ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    const base = scene.getBoundingClientRect(),
      to = q('header .logo svg').getBoundingClientRect();
    stop = {
      x: to.x - base.x + to.width / 2,
      y: to.y - base.y + to.height / 2,
      k: min(to.width / 46, to.height / 44),
    };
  }
  const round = Math.round;
  frameSize();
  function dot(x, y, r, c, a = 1) {
    if (r <= 0.01 || a <= 0) return;
    ctx.globalAlpha = sat(a);
    ctx.fillStyle = c;
    ctx.beginPath();
    ctx.arc(x, y, r, 0, TAU);
    ctx.fill();
  }
  const halos = palette.map((tint) => {
    const p = document.createElement('canvas');
    p.width = p.height = 224;
    const ink = p.getContext('2d');
    const g = grad(ink.createRadialGradient(112, 112, 0, 112, 112, 112), [
      [0, '#ffffff'],
      [0.046, '#f8fbfffa'],
      [0.093, tint + 'e8'],
      [0.19, tint + '7f'],
      [0.36, tint + '38'],
      [0.69, tint + '0b'],
      [1, tint + '00'],
    ]);
    ink.fillStyle = g;
    ink.fillRect(0, 0, 224, 224);
    return p;
  });
  function aura(x, y, r, id, a = 1, ry = r) {
    if (a < 0.003 || r < 0.06) return;
    ctx.globalAlpha = sat(a);
    ctx.drawImage(halos[id], x - r, y - ry, r * 2, ry * 2);
  }
  function glow(x, y, r, idx, magnitude = 1) {
    aura(x, y, r * 17, idx, 0.29 * magnitude);
    aura(x, y, r * 7, idx, 0.88 * magnitude);
    dot(x, y, r * 0.89, '#ffffff', magnitude);
  }
  function line(x, y, xx, yy, size, tint, a) {
    if (a < 0.002) return;
    ctx.globalAlpha = sat(a);
    ctx.lineWidth = size;
    ctx.strokeStyle = tint;
    ctx.beginPath();
    ctx.moveTo(x, y);
    ctx.lineTo(xx, yy);
    ctx.stroke();
  }

  // A single continuous star field. No image, vignette or fade when the pen starts.
  // Small clumps of unresolved starlight are integrated once. Every clump
  // then moves in its own plane. There is no background photo or crossfade
  // between the zoom and the writing of the mark.
  const knots = Array.from({ length: 4 }, (_, i) => {
    const tile = document.createElement('canvas');
    tile.width = 384; tile.height = 192;
    const beam = tile.getContext('2d');
    const rgb = ['49,127,239', '97,78,215', '49,105,236', '43,109,193'][i];
    for (let k = 0; k < 24; k++) {
      const x = 46 + hash()*292, r = 8 + hash()*43;
      const y = 91 + 20*sin(.027*x+i) + (hash()-.5)*29;
      const soft = beam.createRadialGradient(x,y,0,x,y,r);
      soft.addColorStop(0, 'rgba(' + rgb + ',.115)');
      soft.addColorStop(1, 'rgba(' + rgb + ',0)');
      beam.fillStyle = soft;
      beam.fillRect(x-r,y-r,2*r,2*r);
    }
    for (let k = 0; k < 2180; k++) {
      const x = 24 + hash()*336;
      const depth = hash();
      const y = 91+20*sin(.027*x+i)+(hash()+hash()+hash()-1.5)*(55-27*depth);
      const r = .24+hash()**6*.59;
      beam.globalAlpha = (.09+hash()*.71)*sin(PI*x/384)**2*smooth(90,30,abs(y-96));
      beam.fillStyle = k%21===0?'#ffdaad':k%3===0?'#aad6ff':'#708ac7';
      beam.fillRect(x,y,r,r);
    }
    return tile;
  });
  function interstellar(u,elapsed,x0,y0,reach) {
    const angle = -.46 + .015 * sin(elapsed*.56);
    for(let i=0; i<11; i++) {
      const plane = .13 + (i*7%11)/17;
      const radius = (.48+plane*.44)*S*(.86+.73*u*plane);
      const along = (i-5)*.241*max(W,H) / 1.5*(.58+.42*u);
      const offset = (.034+.22*cos(i*13.82))*reach;
      const x = mix(cx,x0,plane) + along*cos(angle) - offset*sin(angle);
      const y = mix(cy,y0,plane) + along*sin(angle) + offset*cos(angle);
      if(x+radius<0 || x-radius>W || y+radius<0 || y-radius>H) continue;
      ctx.save();
      ctx.globalAlpha = .52+.32*plane;
      ctx.translate(x,y);
      ctx.rotate(angle+.149*cos(i*2.67+u*.61));
      ctx.drawImage(knots[i%4],-.5*radius,-.25*radius,radius,.5*radius);
      ctx.restore();
    }
  }
  function deepField(elapsed, u, cx0, cy0, reach) {
    ctx.globalCompositeOperation = 'source-over';
    ctx.globalAlpha = 1;
    ctx.fillStyle = '#02040e';
    ctx.fillRect(0, 0, W, H);
    ctx.globalCompositeOperation = 'lighter';
    interstellar(u,elapsed,cx0,cy0,reach);
    const breathing = 0.011 * elapsed;
    for (const star of grains) {
      const { x: ox, y: oy, z, lum, phase, radius, ink, halo } = star;
      const depth = 0.26 + 0.74 * z,
        zoom = 1 + u * (0.32 + 0.91 * z) + breathing * z;
      const x = cx + ox * W * zoom - fromX * u * depth;
      const y = cy + oy * H * zoom - fromY * u * depth;
      if (x < -10 || y < -10 || x > W + 10 || y > H + 10) continue;
      const dx = x - cx0,
        dy = y - cy0;
      const space = 0.48 + 0.52 * smooth(0.018, 0.36, (dx * dx + dy * dy) / (reach * reach));
      const light = (0.2 + 0.65 * lum ** 3) * (0.83 + 0.17 * sin(elapsed * (0.88 + 0.67 * z) + phase)) * space;
      const r = radius * (1 + 0.25 * z * u);
      if (halo >= 0) glow(x, y, r * 0.67, halo, light * 0.74);
      else {
        ctx.globalAlpha = light;
        ctx.fillStyle = ink;
        ctx.fillRect(x - r * 0.5, y - r * 0.5, r, r);
      }
    }
  }
  function diffraction(x, y, r, idx, magnitude, gain) {
    if (gain < 0.003) return;
    const tone = idx === 3 ? 1 : idx === 5 ? 0 : idx % 4;
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(-0.128);
    const a = magnitude * gain;
    if (optics?.naturalWidth) {
      const depth = idx === 3 || idx === 1 ? 1.12 : idx >= 5 ? .79 : .97;
      const radius = r * 21 * depth;
      aura(0,0,radius*1.83,tone,.33*a);
      aura(0,0,radius*.58,tone,.46*a);
      ctx.globalAlpha = sat(a);
      ctx.drawImage(optics,-radius,-radius,2*radius,2*radius);
      dot(0,0,max(.5,r*.65),'#fff',a);
      ctx.restore();
      return;
    }
    aura(0, 0, r * 21, tone, 0.26 * a);
    aura(0, 0, r * 8, tone, 0.73 * a);
    aura(0, 0, r * 4.9, 2, 0.61 * a);
    for (let branch = 0; branch < 2; branch++) {
      ctx.rotate(PI * 0.5);
      const wide = r * (branch ? 8.8 : 12.8);
      aura(0, 0, wide, tone, 0.79 * a, r * 0.62);
      const ray = grad(ctx.createLinearGradient(-wide, 0, wide, 0), [
        [0, '#83bcff00'],
        [0.38, '#bfcfff66'],
        [0.5, 'white'],
        [0.62, '#badfff66'],
        [1, '#80cdff00'],
      ]);
      line(-wide, 0, wide, 0, 0.62, ray, 0.84 * a);
    }
    dot(0, 0, r * 0.91, '#b5e7ff', gain);
    dot(0, 0, r * 0.76, '#ffffff', gain);
    ctx.restore();
  }

  function dissolve(drift) {
    // Let the new sky rise from bottom right. The M stays on darkness until
    // it clears the galaxy and turns into the dark header mark.
    const length = hypot(W * 0.28, H),
      p = smooth(0.04, 0.77, drift);
    const a = 1.35 - 1.72 * p;
    const edge = a * length,
      extent = 0.37 * length,
      ax = (0.28 * W) / length,
      ay = H / length;
    const X = edge * ax,
      Y = edge * ay;
    const mixSky = ctx.createLinearGradient(X - ax * extent, Y - ay * extent, X + ax * extent, Y + ay * extent);
    for (const [x, opacity] of [
      [0, 1],
      [0.12, 0.99],
      [0.26, 0.925],
      [0.44, 0.69],
      [0.58, 0.33],
      [0.77, 0.06],
      [1, 0],
    ])
      mixSky.addColorStop(x, 'rgba(0,0,0,' + opacity + ')');
    ctx.globalCompositeOperation = 'destination-in';
    ctx.globalAlpha = 1;
    ctx.fillStyle = mixSky;
    ctx.fillRect(0, 0, W, H);
  }

  function linkStars(positions, at, night, solid, scale, drift) {
    const pointAlong = (s) => {
      let idx = 0;
      while (idx < 3 && s > spans[idx + 1]) idx++;
      const a = positions[idx],
        b = positions[idx + 1],
        f = sat((s - spans[idx]) / (spans[idx + 1] - spans[idx]));
      return [mix(a.x, b.x, f), mix(a.y, b.y, f)];
    };
    ctx.globalCompositeOperation = 'lighter';
    for (let i = 0; i < 4; i++) {
      const a = positions[i],
        b = positions[i + 1];
      const eta = sat((at - spans[i]) / (spans[i + 1] - spans[i]));
      if (!eta) continue;
      const px = mix(a.x, b.x, eta),
        py = mix(a.y, b.y, eta);
      const ink = grad(ctx.createLinearGradient(a.x, a.y, b.x, b.y), [
        [0, palette[i]],
        [0.44, '#e1f3ff'],
        [1, palette[i + 1]],
      ]);
      line(a.x, a.y, px, py, 4.8, ink, 0.094 * night);
      line(a.x, a.y, px, py, 1.32, ink, 0.85 * night);
    }
    if (at > 0 && at < spans[4]) {
      const [x, y] = pointAlong(at);
      for (let j = 1; j <= 16; j++) {
        const [u, v] = pointAlong(at - j * 0.45),
          [xx, yy] = pointAlong(at - (j - 1) * 0.45);
        line(u, v, xx, yy, 2.41 - j * 0.095, '#fbfeff', (0.92 - j * 0.054) * night);
      }
      glow(x, y, 2.4, 0, night);
    }

    if (solid > 0) {
      const f = smooth(0.386, 0.76, drift),
        ink = '#0c162d';
      ctx.globalCompositeOperation = 'source-over';
      ctx.lineWidth = (0.53 + 3.47 * f) * scale;
      ctx.strokeStyle = ink;
      ctx.globalAlpha = solid;
      ctx.beginPath();
      positions.slice(0, 5).forEach(({ x, y }) => ctx.lineTo(x, y));
      ctx.stroke();
      for (const { x, y, r } of positions) dot(x, y, r * scale * (0.29 + 0.71 * f), ink, solid);
    }
    ctx.globalCompositeOperation = 'source-over';
    ctx.globalAlpha = 1;
  }

  // Preserve the symbol's proportions even at low magnification.
  // Compute centres once per frame, then hand the same coordinates to the pen.
  function projectMark(x, y, reach, sec, age, drift) {
    const dock = smooth(0, 0.866, drift);
    const scale = mix((1.046 * reach) / 46, stop.k, dock);
    const ox = mix(x, stop.x, dock) - sin(PI * dock) * S * 0.037,
      oy = mix(y, stop.y, dock);
    const positions = points.map(([u, v, r]) => ({ x: ox + (u - 23) * scale, y: oy + (v - 22) * scale, r }));
    const night = 1 - smooth(0.393, 0.55, drift),
      solid = smooth(0.375, 0.52, drift);
    const close = smooth(0.6, 2.1, sec);
    const start = 1.94,
      end = 3.63;
    const along = smooth(start, end, sec) * spans[4];
    ctx.globalCompositeOperation = 'lighter';
    for (let i = 0; i < positions.length; i++) {
      const p = positions[i];
      const pulse =
        i < 5
          ? exp(-pow((along - spans[i]) / 5.75, 2)) *
            smooth(start - 0.06, start + 0.04, sec) *
            (1 - smooth(end, end + 0.22, sec))
          : 0;
      const amplitude = [1, 0.94, 1.08, 1.06, 1, 0.75, 0.73][i];
      const size = mix(0.92 + 0.106 * p.r, 0.618 * p.r, close);
      const r =
        size *
        amplitude *
        (0.875 + S / 2765) *
        (1 + 0.245 * pulse + 0.046 * sin(age * 1.95 + i)) *
        (1 - 0.64 * dock);
      diffraction(p.x, p.y, r, i, 0.85 + 0.22 * pulse, night);
    }
    linkStars(positions, along, night, solid, scale, drift);
  }

  function composeSky(age, drift) {
    if (W !== w || H !== h) frameSize();
    const sec = age - 0.59;
    const u = smooth(-0.127, 2.52, age);
    const reach = (0.183 + 0.497 * u) * S;
    const x = cx + fromX * (1 - u),
      y = cy + fromY * (1 - u);
    if (drift > 0) canvas.style.opacity = String(smooth(0.382, 0.904, drift));
    ctx.globalCompositeOperation = 'source-over';
    ctx.clearRect(0, 0, W, H);
    if (drift < 0.77) {
      deepField(age, u, x, y, reach);
      if (drift > 0.04) dissolve(drift);
      ctx.globalAlpha = 1;
    }
    projectMark(x, y, reach, sec, age, drift);
  }
  return composeSky;
}

// Start on first arrival and reloads. An explicit interaction or reduced-motion
// preference goes straight to the usable page. Nothing runs after docking.
async function enterMap() {
  const splash = q('.first-light');
  const reduce = matchMedia('(prefers-reduced-motion: reduce)');
  const playing = doc.dataset.entry === 'forming';
  let finished = false,
    rafKey = 0,
    skip = false;
  function finish() {
    if (finished) return;
    finished = true;
    cancelAnimationFrame(rafKey);
    canvas.style.removeProperty('opacity');
    doc.removeAttribute('data-entry');
    splash.remove();
    for (const name of ['keydown', 'scroll', 'wheel']) window.removeEventListener(name, skipNow, true);
    reduce.removeEventListener?.('change', skipNow);
    if (playing)
      try {
        sessionStorage.setItem('melotte.map.intro', 'seen');
      } catch {}
    last = performance.now();
    request();
  }
  function skipNow(e) {
    if (e?.type === 'scroll' && scrollY < 2) return;
    skip = true;
    if (worlds.length === 2) finish();
  }
  if (!playing) {
    await makeMap();
    finish();
    return;
  }
  splash.addEventListener('click', skipNow);
  for (const name of ['keydown', 'scroll', 'wheel'])
    window.addEventListener(name, skipNow, { capture: true, passive: true });
  reduce.addEventListener?.('change', skipNow);
  let decoded = false;
  const images = [...new Map([...document.images].map((img) => [img.src, img])).values()];
  Promise.allSettled(images.map((img) => img.decode?.())).then(() => {
    decoded = true;
  });
  const draw = constellation();
  const tempo = 2.21;
  let stamp = 0,
    age = 0,
    wall = performance.now(),
    docked = null,
    lastDraw = -100;
  function stepFrame(now) {
    if (finished) return;
    if (
      (skip || !doc.dataset.entry || scrollY > 0 || document.hidden || reduce.matches) &&
      worlds.length === 2
    ) {
      finish();
      return;
    }
    // Keep the first pass coherent even on cold starts with a busy GPU.
    const delta = stamp === 0 ? 0 : min(103, max(0, now - stamp)) * 0.001 * tempo;
    stamp = now;
    const waited = now - wall;
    age += delta;
    if (docked === null && age >= 4.76 && worlds.length === 2 && (decoded || waited > 2120)) {
      canvas.style.opacity = '0';
      paint();
      docked = age;
      doc.dataset.entry = 'dock';
      last = now;
      request();
    }
    const drift = docked === null ? 0 : age - docked;
    if (drift >= 1.377) {
      finish();
      return;
    }
    if (now - lastDraw >= 13.3) {
      draw(age, drift);
      lastDraw = now;
    }
    rafKey = requestAnimationFrame(stepFrame);
  }
  draw(0, 0);
  rafKey = requestAnimationFrame(stepFrame);
  await makeMap();
  if (skip || document.hidden || reduce.matches) finish();
}
