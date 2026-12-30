const doc = document.documentElement;
const gameExample = [
  'habits',
  'Привычки',
  '«Пора играть»',
  'Помощник сможет включить игровой профиль видеокарты и приостановить выбранные задачи в трее.',
  'Routines',
  '“Game time”',
  'One phrase could switch your graphics card to its gaming profile and pause the background tasks you choose.',
];
const story = [
  [
    [
      'desktop',
      'Рабочий стол',
      'Динамический|островок',
      'У края экрана всегда видно самое важное. Играет музыка — появляется плеер. Идёт таймер — виден отсчёт.',
      'Desktop',
      'A dynamic island',
      'What matters stays at the edge of your screen. Play a song and the player appears. Start a timer and see the countdown.',
    ],
    [
      'player',
      'Мини-плеер',
      'Любимый трек|в один клик',
      'На компьютере достаточно навести мышь на островок. Можно сменить трек или поставить музыку на паузу.',
      'Mini player',
      'Your next song|in one click',
      'Hover over the island to skip a track or pause your music. The player stays out of the way.',
    ],
    [
      'appearance',
      'Внешний вид',
      'Настрой под себя',
      'Листай 15 тем для Windows. Меняй цвет кнопок, размер и положение островка.',
      'Appearance',
      'Make it yours',
      'Browse 15 themes for Windows. Adjust the colours, size and position of your island.',
    ],
    [
      'tools',
      'Виджеты',
      'Всё под рукой',
      'Переключай треки, запускай таймер и держи файлы под рукой. Во вкладке «Система» видно нагрузку на процессор и память.',
      'Widgets',
      'Within easy|reach',
      'Control playback, set a timer or keep files close. Open System to check CPU and memory use.',
    ],
    [
      'compact',
      'Короткий режим',
      'В ритме музыки',
      'Через пару секунд название трека сменится маленькой пластинкой. Кольцо вокруг неё показывает ход песни.',
      'Compact mode',
      'In time with|the music',
      'The track title folds into a small record. The ring around it shows how much of the song has played.',
    ],
    [
      'release',
      'Обновления',
      'Новые функции|в самом островке',
      'Когда выйдет новая версия, ты увидишь описание и примеры. Установить сразу или позже — решать тебе.',
      'Updates',
      'New features,|right here',
      'When an update arrives, the island shows you what changed, with examples. Install it now or later.',
    ],
  ],
  [
    [
      'execute',
      'Действия в окнах',
      'Управляй|компьютером',
      'Разреши помощнику работать в одном окне. Он сам найдёт нужную кнопку и введёт текст. Доступ действует на одну задачу.',
      'Actions in apps',
      'Control your|computer',
      'Allow the assistant to work in one window. It can click buttons and enter text there. Access lasts for one task.',
    ],
    [
      'assistant',
      'Голос и текст',
      'Достаточно|пары слов',
      'Настрой островок голосом или напиши в чат. Встроенный помощник понимает короткие команды даже без интернета.',
      'Voice and text',
      'A few words|are enough',
      'Type or say what to change. The built-in assistant understands short commands even offline.',
    ],
    [
      'brains',
      'Локальные модели',
      'Выбери «мозг»|для Айлби',
      'В каталоге @COUNT@ моделей. Островок выделит зелёным ту, которая лучше всего подойдёт твоему ПК.',
      'Local models',
      'Choose a brain|for Aylbi',
      'Choose from @COUNT@ models. The island highlights the best fit for your PC in green.',
    ],
    [
      'local',
      '',
      'Чат без|интернета',
      'Загрузи модель, отключи интернет и задай вопрос. Модель ответит на твоём ПК. Текст чата останется у тебя.',
      '',
      'Chat offline',
      'Download a model, disconnect from the internet and ask a question. Your computer runs the model. Your chat stays local.',
    ],
    [
      'habits',
      'Привычки',
      'Код под музыку',
      'С твоего разрешения помощник сможет замечать привычки и предлагать навыки. Ты решишь, какие включить.',
      'Routines',
      'Music for coding',
      'With your permission, your assistant will notice routines and suggest skills. You’ll decide which ones to turn on.',
    ],
  ],
];
let count, exitPhase, LAST;
let trackLength = 0;
function setPath(n) {
  trackLength = 0;
  path = n;
  count = story[n].length;
  exitPhase = count + 1;
  LAST = exitPhase + 0.8;
  if (!fixed)
    q('main').style.height = 100 + (410 * LAST) / 7.8 + (CSS.supports('height:100svh') ? 'svh' : 'vh');
}
setPath(path);
let en = false,
  current = -1,
  step = 0,
  auto = null,
  anim = 0,
  deckTime = 0,
  hold = false,
  near = true,
  blank = false,
  leaving = false,
  delayEnd = 0,
  press = 0,
  focusAtEnd = null;
const tr = (a, b) => (en ? b : a);
const ico = (id) => '<svg aria-hidden="true"><use href="#' + id + '"/></svg>';
const set = (sel, s) => (q(sel).textContent = s);
const aria = (sel, s) => q(sel).setAttribute('aria-label', s);
const textNode = (sel, s) => {
  let n = [...q(sel).childNodes].find((n) => n.nodeType === 3 && n.textContent.trim());
  if (n) n.textContent = s;
};
const buttons = (sel, words) => $$(sel).forEach((btn, i) => (btn.textContent = words[i]));
const pegs = story[0].map((e, i) => {
  const b = document.createElement('button');
  b.onclick = () => jump(1.5 + i);
  q('.progress').append(b);
  return b;
});
function compose(force = false) {
  const index = max(0, min(count - 1, Math.floor(p - 1)));
  if (!force && current === path * 6 + index) return;
  const restart = current !== path * 6 + index;
  current = path * 6 + index;
  step = index;
  if (restart) {
    deckTime = 0;
    demoClock = -1;
    sequence = -1;
    override = false;
  }
  const chapter = story[path][index],
    [tag, title, caption] = chapter.slice(en ? 4 : 1);
  q('.stage').classList.toggle('has-habits', chapter[0] === 'habits');
  q('.routine-picker').hidden = chapter[0] !== 'habits';
  q('.stage').classList.toggle('has-prefs', chapter[0] === 'appearance');
  set('.tag', tag);
  q('.words h2').replaceChildren();
  title.split('|').forEach((s, i) => {
    if (i) q('.words h2').append(document.createElement('br'));
    q('.words h2').append(s);
  });
  set('.words p', caption);
  for (const el of $$('.exhibit>div:not(.glow)')) el.hidden = !el.classList.contains(chapter[0]);
  scene.classList.toggle('iris', !!path);
  pegs.forEach((b, i) => {
    b.hidden = i >= count;
    if (b.hidden) {
      b.removeAttribute('aria-current');
      b.removeAttribute('aria-label');
      return;
    }
    b.className = i === step ? 'current' : i < step ? 'past' : '';
    b.setAttribute(
      'aria-label',
      i + 1 + '. ' + (story[path][i][en ? 4 : 1] || story[path][i][en ? 5 : 2].replace('|', ' '))
    );
    if (i === step) b.setAttribute('aria-current', 'step');
    else b.removeAttribute('aria-current');
  });
  set('.stepcount', step + 1 + ' / ' + count);
  set('.later span', step === count - 1 ? tr('К загрузке', 'Get Atleyra') : tr('Дальше', 'Next'));
  finalLabels();

  if (step === 4 && !path && restart) {
    foldTime = 0;
    miniRec(false);
  }
  if (step === 0 && path) {
    if (restart) job = 'ready';
    paintJob();
  }
  if (step !== 3 || path) stopTimer();
  if (chapter[0] !== 'appearance') clearTimeout(prefsTick);
  if (restart) prepareExample();
  else if (chapter[0] === 'habits') labelHabit();
}
const wordmark = q('.logo span');
function showName(phase) {
  const reveal = smooth(0.35, 0.61, phase);
  if (wordmark.hidden !== (reveal === 0)) wordmark.hidden = reveal === 0;
  if (reveal > 0) {
    wordmark.style.opacity = reveal;
    wordmark.style.transform = 'translateX(' + (reveal - 1) * 0.34 + 'em)';
  }
}
const cache = document.createElement('canvas'),
  cover = cache.getContext('2d', { alpha: false });
let snapshot = false, restingSky = -1, mapVisible = false;
function travel(phase) {
  const index = max(1, min(exitPhase, Math.floor(phase))),
    u = phase - index;
  // Follow one star across a scene boundary. Slide-local time wraps at
  // each integer, whereas the flight towards that integer is continuous.
  const crossing = max(1, min(exitPhase, Math.round(phase))),
    distance = phase - crossing;
  const first = crossing === 1;
  const arrival = smooth(first ? -0.37 : -0.214, 0.157, distance) * (1 - smooth(0.22, 0.422, distance));
  const passing = smooth(0.697, 0.891, u);
  const intro = smooth(0.077, 0.351, u);
  const flare = exp(-pow((distance - 0.092) / 0.097, 2));
  const star =
    smooth(first ? -0.475 : -0.237, first ? -0.246 : -0.036, distance) * (1 - smooth(0.084, 0.159, distance));
  const settled = smooth(0.06, 0.365, u) * (1 - smooth(0.68, 0.932, u));
  const toEnd = smooth(exitPhase - 0.3, exitPhase - 0.01, phase);
  const destX = widescreen()
    ? mix(w * 0.5 + columnSpace() * 0.232, w * 0.5, toEnd)
    : landscape()
      ? mix(w * 0.244, w * 0.5, toEnd)
      : w * 0.5;
  return {
    index,
    u,
    distance,
    centerX: destX,
    centerY: h * (widescreen() ? 0.51 : landscape() ? 0.488 : mix(0.362, 0.449, toEnd)),
    arrival,
    star,
    flare,
    settled,
    passing,
    intro,
  };
}
function paintSky(phase, shot) {
  const lift = smooth(0.365, 0.607, phase),
    liftOut = 1 - smooth(exitPhase + 0.17, exitPhase + 0.65, phase);
  // The demo and its controls animate independently of the settled sky.
  // A jump can skip intermediate frames. Cache by chapter and never freeze a fading exit.
  const rest = liftOut === 0 ? path
    : phase < exitPhase && shot.settled === 1 && !shot.star ? 2 * shot.index + path : -1;
  if (rest !== -1 && rest === restingSky) return;
  restingSky = rest;
  if (phase <= 0.002) {
    mapVisible = true;
    landing();
    snapshot = false;
    return;
  }
  if (lift < 1 && !snapshot) {
    if (!mapVisible) landing();
    cache.width = canvas.width;
    cache.height = canvas.height;
    cover.drawImage(canvas, 0, 0);
    snapshot = true;
  }
  mapVisible = false;
  if (lift > 0) {
    night();
    if (liftOut > 0) {
      // Ease into the cached pose from either direction.
      const skyPhase = mix(phase, shot.index + 0.5, shot.settled);
      tunnel(0.047 + skyPhase * 0.162, shot.settled, shot);
      if (liftOut < 1) {
        g.globalAlpha = 1 - liftOut;
        g.drawImage(backdrop, 0, 0, w, h);
        g.globalAlpha = 1;
      }
    }
  }
  if (lift < 1) {
    const [x, y] = coords(path),
      u = smooth(0, 0.73, phase),
      z = exp(2.78 * u);
    g.save();
    g.globalAlpha = 1 - lift;
    g.translate(
      mix(x, w * 0.5, smooth(0, 0.4, phase)),
      mix(y, h * (widescreen() ? 0.51 : 0.414), smooth(0, 0.4, phase))
    );
    g.rotate(u * (path ? 0.38 : -0.31));
    g.scale(z, z);
    g.drawImage(cache, -x, -y, w, h);
    g.restore();
  }
}
function fade(el, a) {
  el.style.opacity = a;
  const lock = a < 0.55;
  if (el.inert !== lock) el.inert = lock;
  const visibility = a === 0 ? 'hidden' : '';
  if (el.style.visibility !== visibility) el.style.visibility = visibility;
}
function paint() {
  if (!doc.classList.contains('painted')) doc.classList.add('painted');
  compose();
  let A = 1 - smooth(0.006, 0.265, p),
    B = smooth(1.102, 1.32, p) * (1 - smooth(exitPhase - 0.3, exitPhase - 0.095, p)),
    C = smooth(exitPhase + 0.13, exitPhase + 0.48, p);
  if (leaving) {
    B = 0;
    C *= smooth(exitPhase + 0.48, LAST, p);
  }
  if (paused) {
    A = Number(p < 0.74);
    B = Number(p >= 0.74 && p < exitPhase + 0.2);
    C = Number(p >= exitPhase + 0.2);
  }
  const phase = paused ? (A ? 0 : C ? LAST : 1.5 + step) : p;
  const shot = travel(phase),
    { u, passing, intro } = shot;
  if (auto?.multiple) {
    const visible = max(
      1 - smooth(0.085, 0.35, abs(p - auto.source)),
      1 - smooth(0.25, 0.55, abs(auto.goal - p))
    );
    B *= visible;
    shot.settled *= visible;
    shot.flare = 0;
    shot.star = 0;
    shot.arrival *= visible;
  }
  if (leaving) {
    shot.star = 0;
    shot.flare = 0;
    shot.settled = 0;
    shot.arrival = 0;
  }
  scene.classList.toggle('dark', p > (paused ? 0.74 : 0.33));
  paintSky(phase, shot);
  showName(phase);
  fade(q('.home'), A);
  fade(q('.enroute'), B);
  fade(q('.end'), C);
  q('.big').style.transform = 'translateY(' + -9 * (1 - A) + 'cqh)';
  q('.routes').style.transform = 'translateY(' + 6 * (1 - A) + 'cqh)';
  const iris = smooth(0.096, 0.235, u) * (1 - passing),
    body = smooth(0.195, 0.372, u) * (1 - smooth(0.664, 0.796, u));
  const z = paused ? 1 : iris;
  const curved = 1 - pow(1 - intro, 2.1);
  q('.exhibit').style.opacity = z;
  const base = landscape() ? 0.76 : 1,
    depth = paused ? 1 : (0.075 + 0.925 * curved) * (1 + 0.24 * passing);
  q('.exhibit').style.transform =
    'perspective(840px) scale(' +
    base * depth +
    ') rotateX(' +
    (paused ? 0 : (1 - curved) * -13 + passing * 4) +
    'deg)';
  q('.words').style.opacity = paused ? 1 : body;
  q('.words').style.transform = 'translateY(' + (paused ? 0 : (1 - body) * 3.3) + 'cqh)';
  q('.stage').inert = z < 0.64;
  q('.end').style.transform = 'scale(' + (paused ? 1 : 0.76 + C * 0.24) + ')';
  arrive(C);
  if (B > 0.6 && z > 0.78) {
    advanceExample();
    if (path === 0 && step === 1 && !playingPaused)
      bars.forEach(
        (b, j) => (b.style.transform = 'scaleY(' + (paused ? 1 : 0.73 + 0.27 * sin(j * 3.1 + t * 5)) + ')')
      );
    if (path === 1 && step === 0) paintJob();
    if (path === 1 && step === 1) voiceFrame();
    if (path === 1 && step === 3) playMemo();
    if (path === 1 && step === 4) habitFrame();
  }
}
const scrollRange = () => (trackLength ||= max(1, q('main').offsetHeight - canvas.clientHeight));
const targetScroll = (value) => (value * scrollRange()) / LAST;
const projection = () => LAST * sat(scrollY / scrollRange());
let pastEnd = 0;
let fitting = false;
function refitMap() {
  if (fitting) return;
  fitting = true;
  // WebKit can deliver a rotation event before its small viewport units update.
  requestAnimationFrame(() =>
    requestAnimationFrame(() => {
      fitting = false;
      applySize();
      request();
    })
  );
}
function applySize() {
  const oldHeight = h;
  if (abs(h - canvas.clientHeight) < 0.51 && abs(w - canvas.clientWidth) < 0.51 && dpr === canvasScale())
    return;
  snapshot = mapVisible = false;
  restingSky = -1;
  trackLength = 0;
  resize();
  if (fixed || !oldHeight || abs(h - oldHeight) < 0.5) return;
  // The scroll track is measured in screen heights. When a phone turns,
  // keep the same chapter, animation time and destination.
  clearTimeout(settleTimer);
  if (auto) {
    auto.from *= h / oldHeight;
    auto.y = auto.goal === null ? q('#future').offsetTop : targetScroll(auto.goal);
    return;
  }
  window.scrollTo({ top: targetScroll(p) + pastEnd * h, behavior: 'instant' });
}
let settleTimer = 0,
  touching = false,
  gestureStart = null;
// Let the browser scroll first. A small, deliberate wheel turn or swipe
// should complete the neighbouring step, even on a very tall viewport.
const nearestStop = (phase) =>
  phase < 0.67 ? 0 : phase >= exitPhase - 0.01 ? LAST : max(1.5, Math.floor(phase) + 0.5);
// Chromium can centre a scaling control before pointerdown, or while the
// next button is gaining focus. Recover the position of the visible frame
// before the next wheel event adds its own delta to the page.
let sizeAnchor = null;
function rememberSizeAnchor() {
  if (fixed || auto || hold || touching || gestureStart !== null) return;
  const stop = step + 1.5;
  if (abs(p - stop) > 0.15) return;
  const top = abs(projection() - stop) < 0.15 ? scrollY : targetScroll(p);
  sizeAnchor = { top, until: performance.now() + 1250 };
  keepSizeAnchor();
}
function cancelSizeAnchor() { sizeAnchor = null; }
function keepSizeAnchor() {
  if (!sizeAnchor) return;
  if (performance.now() > sizeAnchor.until || auto || hold || touching || prefs.hidden ||
      !prefs.contains(document.activeElement)) return cancelSizeAnchor();
  if (abs(scrollY - sizeAnchor.top) < h * 0.2) return;
  clearTimeout(settleTimer);
  window.scrollTo({ top: sizeAnchor.top, behavior: 'instant' });
}
window.addEventListener('scroll', keepSizeAnchor, { passive: true });
q('.appearance').addEventListener('focusin', (event) => {
  if (!sizeAnchor && event.target.closest('.prefs-size')) rememberSizeAnchor();
  else keepSizeAnchor();
});
window.addEventListener('wheel', cancelSizeAnchor, { passive: true, capture: true });
window.addEventListener('touchstart', cancelSizeAnchor, { passive: true, capture: true });
window.addEventListener('resize', cancelSizeAnchor);
window.addEventListener('pointerdown', (e) => {
  if (!prefs.contains(e.target)) cancelSizeAnchor();
}, true);
function rememberGesture() {
  if (gestureStart !== null || fixed || hold || paused || scrollY > scrollRange() + 2) return;
  // In Chromium a passive wheel event may already expose the new scrollY.
  // p still describes the frame that the person saw before turning the wheel.
  if (abs(p - nearestStop(p)) < 0.21) gestureStart = p;
}
function settle() {
  clearTimeout(settleTimer);
  if (auto || fixed || hold || touching || document.hidden || paused) return;
  const phase = projection();
  if (phase <= 0.01 || phase >= LAST - 0.04) {
    if (gestureStart !== null)
      settleTimer = setTimeout(() => {
        gestureStart = null;
      }, 185);
    return;
  }
  const fraction = phase % 1;
  let rest = nearestStop(phase);
  if (
    gestureStart !== null &&
    rest === nearestStop(gestureStart) &&
    (abs(phase - gestureStart) * scrollRange()) / LAST >= min(74, max(36, h * 0.075))
  ) {
    rest =
      phase > gestureStart
        ? rest === 0
          ? 1.5
          : rest >= count + 0.5
            ? LAST
            : rest + 1
        : rest === LAST
          ? count + 0.5
          : rest <= 1.5
            ? 0
            : rest - 1;
  } else if (phase > 1 && phase < exitPhase && fraction >= 0.37 && fraction <= 0.69) {
    settleTimer = setTimeout(() => {
      gestureStart = null;
    }, 185);
    return;
  }
  settleTimer = setTimeout(() => {
    gestureStart = null;
    if (!auto && !hold && !touching && abs(projection() - phase) < 0.008)
      flyTo(targetScroll(rest), min(1130, 330 + 814 * abs(phase - rest)), false, null, rest);
  }, 172);
}
function interrupt() {
  if (auto) {
    auto = null;
    leaving = false;
    focusAtEnd = null;
    request();
  }
}
function flyTo(y, duration, future = false, focus = null, goal = null) {
  cancelSizeAnchor();
  clearTimeout(settleTimer);
  gestureStart = null;
  focusAtEnd = null;
  const origin = window.scrollY;
  if (paused || abs(y - origin) < 5) {
    auto = null;
    leaving = false;
    window.scrollTo({ top: y, behavior: 'instant' });
    focusAtEnd = focus;
    request();
    return;
  }
  const multiple = goal !== null && goal > 0 &&
    ((p >= 1 && abs(p - goal) > 1.42) || (p < 1 && goal > 1.5));
  leaving = future;
  auto = { from: origin, y, start: performance.now(), duration, focus, goal, multiple, source: p };
  request();
}
function glide(a) {
  // Ease only the ends so we don't race through the brightest part.
  const k = 0.195;
  if (a < k) return (a * a) / (2 * k * (1 - k));
  if (a > 1 - k) return 1 - ((1 - a) * (1 - a)) / (2 * k * (1 - k));
  return (a - k * 0.5) / (1 - k);
}
function jump(value) {
  const dist = abs(p - value);
  if (scrollY >= scrollRange() + 0.5 * h && value === 0) {
    flyTo(0, 865, true, q('.logo'), 0);
    return;
  }
  const atStart = value === 1.5 && p < 0.1;
  const ms = atStart ? 2590 : value === 0 && p > 2 ? 1260 : min(1970, 648 + 1012 * dist);
  flyTo(
    targetScroll(value),
    ms,
    value === 0 && p > 2,
    value === 0 ? q('.logo') : value === LAST ? q('.windows') : q('.words h2'),
    value
  );
}
function turn(direction) {
  const intended = auto?.goal;
  const from = intended === LAST ? count : intended === 0 ? -1 : intended != null ? intended - 1.5 : step;
  const end = from + direction;
  const goal = end < 0 ? 0 : end >= count ? LAST : end + 1.5;
  if (goal !== intended) jump(goal);
}
function chooseWay(which) {
  setPath(which);
  if (p > 1) {
    window.scrollTo({ top: 0, behavior: 'instant' });
    p = 0;
    near = true;
    snapshot = false;
    compose(true);
  }
  jump(1.5);
}
$$('[data-at]').forEach((el) => (el.onclick = () => jump(+el.dataset.at)));
$$('[data-way]').forEach((el) => (el.onclick = () => chooseWay(+el.dataset.way)));
$$('[data-future]').forEach(
  (el) =>
    (el.onclick = () => flyTo(q('#future').offsetTop, p > exitPhase ? 680 : 1210, true, q('#future-heading')))
);
q('.earlier').onclick = () => turn(-1);
q('.later').onclick = () => turn(1);
function pause() {
  doc.classList.toggle('paused', paused);
  const label = paused ? tr('Продолжить показ', 'Resume animations') : tr('Пауза анимации', 'Pause animations');

  for (const button of $$('.pause')) {
    button.setAttribute('aria-label', label);
    button.querySelector('path').setAttribute('d', paused ? 'M7 5v14l11-7Z' : 'M8.5 6v12m7-12v12');
  }
  if (current === 7 && voiceEnded) q('.repeat-voice').disabled = paused;
  if (paused && auto) {
    const dest = auto.y;
    interrupt();
    window.scrollTo({ top: dest, behavior: 'instant' });
  }
  request();
}
for (const button of $$('.pause'))
  button.onclick = () => {
    paused = !paused;
    pause();
  };
// A tap on Next or empty space must never strand a half-drawn scene.
window.addEventListener(
  'touchstart',
  () => {
    touching = true;
    clearTimeout(settleTimer);
  },
  { passive: true }
);
for (const evt of ['touchend', 'touchcancel'])
  window.addEventListener(
    evt,
    () => {
      touching = false;
      settle();
    },
    { passive: true }
  );
for (const evt of ['touchmove', 'wheel'])
  window.addEventListener(
    evt,
    (e) => {
      if (e.ctrlKey || hold || e.touches?.length > 1 || (evt === 'wheel' && abs(e.deltaY) <= abs(e.deltaX)))
        return;
      rememberGesture();
      interrupt();
      settle();
    },
    { passive: true }
  );
let touch = null;
q('.enroute').addEventListener(
  'touchstart',
  (e) => {
    touch =
      e.touches.length === 1 && !e.target.closest('input[type="range"],.prefs-reel')
        ? [e.touches[0].clientX, e.touches[0].clientY]
        : null;
  },
  { passive: true }
);
q('.enroute').addEventListener(
  'touchend',
  (e) => {
    if (!touch) return;
    let finger = e.changedTouches[0];
    let dx = finger.clientX - touch[0],
      dy = finger.clientY - touch[1];
    touch = null;
    if (abs(dx) > 63 && abs(dx) > abs(dy) * 2 && e.touches.length === 0)
      (dx < 0 ? q('.later') : q('.earlier')).click();
  },
  { passive: true }
);
window.addEventListener('keydown', (e) => {
  if (e.key !== 'Tab') cancelSizeAnchor();
  if (q('dialog').open || (e.target.matches?.('input[type="range"]') && e.key !== 'Escape')) return;
  if (['ArrowDown', 'ArrowUp', 'PageDown', 'PageUp', 'Home', 'End', ' '].includes(e.key)) interrupt();
  if (e.key === 'Escape') jump(0);
  if (
    !q('.enroute').inert &&
    (e.key === 'ArrowRight' || e.key === 'ArrowLeft') &&
    !e.ctrlKey &&
    !e.metaKey &&
    !e.altKey
  ) {
    e.preventDefault();
    (e.key === 'ArrowRight' ? q('.later') : q('.earlier')).click();
  }
});
let hiddenAt = 0;
function visibilityChanged() {
  if (document.hidden) {
    hiddenAt = performance.now();
    cancelAnimationFrame(raf);
    raf = 0;
    clearTimeout(settleTimer);
    return;
  }
  const now = performance.now();
  if (auto && hiddenAt) auto.start += now - max(auto.start, hiddenAt);
  hiddenAt = 0;
  last = now;
  request();
  if (!auto) settle();
}
function request() {
  if (!raf && !document.hidden) raf = requestAnimationFrame(run);
}
function run(now) {
  raf = 0;
  if (fitting || hold || document.hidden || worlds.length < 2 || doc.dataset.entry === 'forming') return;
  const dt = min(60, max(0, now - last));
  // The camera uses the continuous target, not the browser's rounded scrollY.
  let position = scrollY;
  if (auto) {
    const a = sat((now - auto.start) / auto.duration);
    position = mix(auto.from, auto.y, glide(a));
    window.scrollTo({ top: position, behavior: 'instant' });
    if (a >= 1) {
      focusAtEnd = auto.focus;
      auto = null;
      leaving = false;
    }
  }
  const range = scrollRange(), y = fixed ? p : LAST * sat(position / range);
  pastEnd = max(0, (position - range) / max(1, h));
  if (!auto && !fixed && position >= range + h - 2) {
    p = LAST;
    snapshot = false;
    if (focusAtEnd) {
      focusAtEnd.focus({ preventScroll: true });
      focusAtEnd = null;
    }
    return;
  }
  const moving = abs(y - p) > 0.002,
    dtLimit = moving || auto ? 12 : p < 0.05 ? 37 : 30;
  if (!fixed && !paused && !auto && dt < dtLimit) {
    request();
    return;
  }
  if (!fixed && !paused) {
    t += dt / 1000;
    deckTime += dt / 1000;
  }
  last = now;
  p = paused || !moving || auto || leaving ? y : mix(p, y, 1 - exp(-dt / 47));
  paint();
  if ((paused || !moving) && focusAtEnd) {
    focusAtEnd.focus({ preventScroll: true });
    focusAtEnd = null;
  }
  if (!fixed && (auto || abs(y - p) > 0.001 || (!paused && (p < LAST - 0.07 || arrived)))) request();
}
