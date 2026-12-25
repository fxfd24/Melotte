// Advance by glyphs on the same clock that drives the arrow. A transparent
// remainder holds the original line breaks. Assistive tech gets one complete
// message instead of a sequence of live announcements for each character.
const typewriters = new Map();
function lineFor(id) {
  return q(id ? '.game-note' : '.routine-note');
}
function printLine(id, phrase, duration, offer = false) {
  const el = lineFor(id),
    prior = typewriters.get(el);
  if (prior?.phrase === phrase && prior.duration === duration && !fixed && !paused) return;
  if (fixed || paused) {
    el.textContent = phrase;
    el.removeAttribute('aria-busy');
    typewriters.delete(el);
    return;
  }
  const span = document.createElement('span');
  span.className = 'printline';
  const letters = document.createElement('span');
  span.append(letters);
  const waiting = offer && sample === id && sampleAt === null && runningPair;
  const item = { phrase, duration, span, letters, count: 0, at: waiting ? null : t };
  if (offer && sample === id && sampleAt !== null && runningPair) item.at = sampleAt + 0.68;
  typewriters.set(el, item);
  el.setAttribute('aria-busy', 'true');
  span.dataset.rest = phrase;
  el.replaceChildren(span);
}
function typeFrame() {
  const el = lineFor(sample),
    state = typewriters.get(el);
  if (!state || paused || fixed || swapAt !== null) return;
  if (state.at === null) {
    if (runningPair && sampleAt === null) return;
    state.at = runningPair ? sampleAt + 0.68 : t;
  }
  const { phrase, span, letters, duration, at } = state;
  const progress = sat((t - at) / duration);
  const count = min(phrase.length, Math.floor(progress * (phrase.length + 1)));
  if (count === state.count) return;
  state.count = count;
  if (count === phrase.length) {
    el.textContent = phrase;
    el.removeAttribute('aria-busy');
    typewriters.delete(el);
  } else {
    letters.textContent = phrase.slice(0, count);
    span.dataset.rest = phrase.slice(count);
  }
}

// The example only animates drawings. It never opens an editor or starts audio.
const routine = q('.skillcard'),
  actionLeft = q('.leave-example'),
  actionRight = q('.run-example');
let routineMode = 'offer',
  routineBeginning = null;
function portrayRoutine(mode) {
  const next = mode === 'preview' || mode === 'undo';
  $$('.editor-source').forEach((el, i) => (el.hidden = i !== Number(next)));
  const messages = {
    offer: tr(
      'Ты часто пишешь код под спокойную музыку. Включать её, когда открываешь редактор?',
      'You often listen to calm music while coding. Play it whenever you open your editor?'
    ),
    preview: tr('Ты открываешь редактор…', 'You open your editor…'),
    cancel: tr('Хорошо, оставлю всё как есть.', 'Okay, I’ll leave things as they are.'),
    undo: tr(
      'Навык отключён. В следующий раз редактор откроется без музыки.',
      'Skill turned off. Next time, the editor will open without music.'
    ),
  };
  const options = {
    offer: [tr('Не сейчас', 'Not now'), tr('Да, включай', 'Yes, play it')],
    preview: [tr('Отключить', 'Turn off'), tr('Ещё раз', 'Replay')],
    cancel: [tr('Вернуться', 'Go back')],
    undo: [tr('Вернуться', 'Go back')],
  };
  if (mode !== routineMode) {
    routineBeginning = null;
    routineMode = mode;
  }
  routine.dataset.routine = mode;
  actionLeft.textContent = options[mode][0];
  actionRight.hidden = options[mode].length === 1;
  actionRight.textContent = options[mode][1] || '';
  printLine(0, messages[mode], mode === 'offer' ? 2.31 : mode === 'undo' ? 1.46 : 0.88, mode === 'offer');
  routine.dataset.beat = '';
  if (mode === 'cancel' || mode === 'undo') {
    routine.dataset.beat = 'still';
    return;
  }
  if (routineBeginning !== null || paused || fixed) routineFrame();
}
function resetRoutine() {
  routineBeginning = null;
  portrayRoutine('offer');
}
function routineFrame() {
  if (routineMode === 'cancel' || routineMode === 'undo') return;
  if (routineBeginning === null) {
    routine.toggleAttribute('data-static', paused || fixed);
    routineBeginning = paused || fixed ? t - 4 : t;
  }
  const d = t - routineBeginning;
  const beat = d < 0.63 ? 'open' : d < 1.46 ? 'link' : 'play';
  if (routine.dataset.beat === beat) return;
  routine.dataset.beat = beat;
  if (beat === 'play' && routineMode === 'preview')
    printLine(
      0,
      tr(
        'Редактор открыт. Включил плейлист «Тихий вечер».',
        'Your editor is open and “Quiet Evening” is playing.'
      ),
      1.44
    );
}
actionLeft.onclick = () => {
  if (routineMode === 'offer') portrayRoutine('cancel');
  else if (routineMode === 'preview') portrayRoutine('undo');
  else resetRoutine();
};
actionRight.onclick = () => {
  if (routineMode === 'offer') portrayRoutine('preview');
  else resetRoutine();
};

// No processes are changed. This miniature has its own independent timeline.
const gamer = q('.game-card'),
  gameLeft = q('.game-back'),
  gameRight = q('.game-go'),
  tray = $$('.tray-item');
let game = 'offer',
  gameStart = null,
  previousBeat = -1;
function gameMode(state) {
  game = state;
  gameStart = null;
  previousBeat = -1;
  gamer.dataset.game = state;
  gameFrame(true);
  if (!paused && !fixed) gameStart = null;
}
function gameFrame(force = false) {
  // The shared clock freezes on pause. Skip only a newly opened, still example.
  gameStart ??= paused || fixed ? t - 8 : t;
  const d = t - gameStart;
  const offer = game === 'offer',
    preview = game === 'run',
    ended = game === 'off' || game === 'skip';
  const beat = ended || offer ? 0 : Number(d > 1.29) + Number(d > 2.61) + Number(d > 4.06);
  if (!force && previousBeat === beat) return;
  previousBeat = beat;
  gamer.dataset.gpu = beat > 0 ? 'fast' : 'normal';
  set('.game-gpu b', beat > 0 ? tr('Игровой', 'Gaming') : tr('Обычный', 'Standard'));
  tray.forEach((row, i) => {
    const stopped = beat > i + 1;
    row.classList.toggle('on-hold', stopped);
    row.querySelector('span').textContent = i ? tr('Синхронизация', 'Cloud sync') : tr('Загрузки', 'Downloads');
    row.setAttribute(
      'aria-label',
      row.querySelector('span').textContent +
        ' · ' +
        (stopped ? tr('На паузе', 'Paused') : tr('Активно', 'Running'))
    );
  });
  const say = tr;
  const note = offer
    ? say(
        'Перед игрой ты ускоряешь видеокарту и ставишь загрузки на паузу. Делать это по одной команде?',
        'You switch GPU profiles and pause downloads before a game. Want me to do both with one command?'
      )
    : game === 'skip'
      ? say('Хорошо. Не буду сохранять этот навык.', 'Got it. I won’t save this skill.')
      : game === 'off'
        ? say(
            'Вернул обычный профиль. Загрузки и синхронизация снова работают.',
            'Back to the standard profile. Downloads and sync have resumed.'
          )
        : [
            say('Команду понял. Готовлю ПК к игре…', 'Got your command. Getting your PC ready…'),
            say('Включаю игровой профиль видеокарты…', 'Switching to the gaming profile…'),
            say('Ставлю загрузки и синхронизацию на паузу…', 'Pausing downloads and cloud sync…'),
            say(
              'Готово! Игровой профиль включён. Загрузки и синхронизация на паузе.',
              'Ready! The gaming profile is on. Downloads and cloud sync are paused.'
            ),
          ][beat];
  printLine(1, note, offer ? 2.45 : ended || beat === 3 ? 1.56 : beat === 2 ? 0.99 : 0.86, offer);
  gameLeft.textContent = offer
    ? say('Не сейчас', 'Not now')
    : preview
      ? say('Вернуть всё', 'Restore')
      : say('Вернуться', 'Go back');
  gameRight.textContent = offer ? say('Попробовать', 'Try it') : say('Ещё раз', 'Replay');
  gameRight.hidden = ended;
}
gameLeft.onclick = () => gameMode(game === 'offer' ? 'skip' : game === 'run' ? 'off' : 'offer');
gameRight.onclick = () => gameMode('run');

// Two local mockups share a single story stop. Only the two sample buttons
// can receive a scripted press. A real user action always has priority.
const pair = q('.habits'),
  exampleTabs = $$('.routine-picker button');
const guide = q('.demo-pointer'),
  ring = q('.habit-guide i');
const habitPanels = [q('.skills'), q('.gaming')],
  startActions = [actionRight, gameRight];
let sample = 0,
  runningPair = false,
  sampleAt = null,
  pressedOnce = false,
  scripted = false,
  swapAt = null;
function labelHabit() {
  const [, title, caption] = (sample ? gameExample : story[1][4]).slice(en ? 4 : 1);
  const h2 = q('.words h2');
  h2.replaceChildren();
  title.split('|').forEach((part, i) => {
    if (i) h2.append(document.createElement('br'));
    h2.append(part);
  });
  set('.words p', caption);
  aria('.routine-picker', tr('Примеры привычек', 'Routine examples'));
  exampleTabs.forEach((b, i) => {
    b.setAttribute('aria-pressed', String(i === sample));
    b.setAttribute(
      'aria-label',
      i ? tr('Игровой режим', 'Gaming mode') : tr('Музыка во время работы с кодом', 'Music while coding')
    );
  });
}
function clearGuide() {
  guide.setAttribute('hidden', '');
  ring.hidden = true;
  for (const b of startActions) b.classList.remove('guided', 'pressing');
}
function sampleOpacity(a) {
  const layer = habitPanels[sample];
  layer.style.opacity = a;
  layer.style.transform = 'translateX(' + (sample ? -1 : 1) * (a - 1) * 0.84 + 'em)';
  for (const node of $$('.words h2,.words p')) node.style.opacity = a;
}
// Open the same shell in three beats. Keep the whole final layout reserved
// so buttons and captions don't jump while another row arrives.
const layers = habitPanels.map((panel) => ({
  box: panel.querySelector('.panel'),
  top: panel.querySelector('.agentline'),
  body: panel.querySelectorAll('.routine,.game-settings,.game-note'),
  actions: panel.querySelector('.routine-actions'),
}));
function cascade(d) {
  const { box, top, body, actions } = layers[sample];
  const head = smooth(0, 0.35, d),
    middle = smooth(0.3, 0.83, d),
    foot = smooth(3.13, 3.54, d);
  const show = (node, f) => {
    node.style.opacity = f;
    node.style.translate = f === 1 ? 'none' : '0 ' + -0.64 * (1 - f) + 'em';
    node.style.visibility = f === 0 ? 'hidden' : 'visible';
  };
  show(top, head);
  for (const node of body) show(node, middle);
  show(actions, foot);
  actions.inert = foot < 0.62;
  box.style.setProperty('--extent', 19 + 59 * smooth(0.22, 0.74, d) + 22 * smooth(3.02, 3.47, d) + '%');
  box.style.setProperty('--shine', String(head));
}
function stopPair() {
  runningPair = false;
  clearGuide();
  sampleOpacity(1);
  cascade(4);
  swapAt = null;
}
function selectHabit(id, both = false) {
  clearGuide();
  sample = id;
  sampleAt = null;
  pressedOnce = false;
  runningPair = both;
  pair.dataset.example = id ? 'game' : 'music';
  habitPanels.forEach((el, i) => (el.hidden = i !== id));
  typewriters.delete(lineFor(id));
  if (id) gameMode('offer');
  else resetRoutine();
  labelHabit();
  sampleOpacity(1);
  cascade(paused || fixed || !both ? 4 : 0);
  if (!fixed) request();
}
exampleTabs.forEach(
  (button, id) =>
    (button.onclick = () => {
      swapAt = null;
      selectHabit(id, true);
    })
);
for (const event of ['pointerdown', 'focusin', 'click']) {
  pair.addEventListener(
    event,
    () => {
      if (!scripted) stopPair();
    },
    true
  );
}
function tapDemo(d) {
  const button = startActions[sample],
    k = sample ? 5.68 : 5.54;
  const phase = d - k;
  if (phase < -1.79) return;
  if (phase > 0.65) {
    if (!guide.hasAttribute('hidden')) clearGuide();
    return;
  }
  const a = pair.getBoundingClientRect(),
    b = button.getBoundingClientRect(),
    face = habitPanels[sample].querySelector('.agentline img').getBoundingClientRect();
  if (a.width < 1 || a.height < 1 || b.width < 1) return;
  const x = (b.x + 0.88 * b.width - a.x) / a.width,
    y = (b.y + 0.54 * b.height - a.y) / a.height;
  const sx = (face.x + 0.16 * face.width - a.x) / a.width,
    sy = (face.y + 0.6 * face.height - a.y) / a.height;
  const u = smooth(-1.78, -0.31, phase);
  // Leave by the left edge, pass under the card and settle at the far
  // end of the button. The caption and button label remain unobstructed.
  const bez = (a, b, c, d, p) =>
    a * (1 - p) ** 3 + 3 * b * p * (1 - p) ** 2 + 3 * c * p * p * (1 - p) + d * p ** 3;
  let px, py;
  if (u < 0.45) {
    const f = u / 0.45;
    px = bez(sx, -0.047, -0.045, 0.012, f);
    py = bez(sy, 0.12, 0.825, 0.936, f);
  } else {
    const f = (u - 0.45) / 0.55;
    px = bez(0.012, 0.148, x - 0.28, x, f);
    py = bez(0.936, 1.138, y + 0.04, y, f);
  }
  const clicked = smooth(-0.119, 0.005, phase) * (1 - smooth(0.005, 0.174, phase));
  const opacity = smooth(-1.79, -1.47, phase) * (1 - smooth(0.24, 0.54, phase));
  guide.removeAttribute('hidden');
  guide.style.opacity = opacity;
  guide.style.left = 100 * px + '%';
  guide.style.top = 100 * py + '%';
  guide.style.transform =
    'translate(-8.82%,-8.33%) scale(' + (1 - 0.2 * clicked - 0.09 * sin(PI * u) - 0.26 * (1 - opacity)) + ')';
  button.classList.toggle('guided', phase >= -0.43 && phase < 0);
  button.classList.toggle('pressing', phase >= -0.096 && phase < 0.069);
  const wave = sat(phase / 0.52);
  ring.hidden = phase < 0 || phase > 0.52;
  if (!ring.hidden) {
    ring.style.left = 100 * x + '%';
    ring.style.top = 100 * y + '%';
    ring.style.opacity = pow(1 - wave, 1.37);
    ring.style.transform = 'translate(-50%,-50%) scale(' + (0.16 + 1.24 * wave) + ')';
  }
  if (!pressedOnce && phase >= 0) {
    pressedOnce = true;
    if ((sample ? game : routineMode) !== 'offer') {
      stopPair();
      return;
    }
    scripted = true;
    try {
      button.click();
    } finally {
      scripted = false;
    }
  }
}
function habitFrame() {
  if (sample) gameFrame();
  else routineFrame();
  typeFrame();
  if (!runningPair || fixed || paused || leaving || auto || document.hidden || abs(p - 5.5) > 0.205) return;
  if (swapAt !== null) {
    const u = t - swapAt;
    if (u >= 0.235 && sample === 0) selectHabit(1, true);
    sampleOpacity(u < 0.235 ? 1 - smooth(0, 0.235, u) : smooth(0.235, 0.56, u));
    if (u >= 0.56) swapAt = null;
    return;
  }
  sampleAt ??= t;
  const d = t - sampleAt;
  if (d < 3.63) cascade(d);
  tapDemo(d);
  if (!sample && d >= 9.97) swapAt = t;
  if (sample && d >= 12.45) stopPair();
}
