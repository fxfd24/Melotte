// A silent demonstration. Capture and playback never touch the microphone.
const voiceUI = q('.assistant'),
  tx = q('.voice-track'),
  mic = q('.dictation'),
  speech = q('.speech');
const reply = q('.answer'),
  writing = q('.thinking'),
  voiceActions = q('.after-voice'),
  wave = q('.speech-wave');
const meter = Array.from({ length: 29 }, () => wave.appendChild(document.createElement('i')));
const dots = $$('.thinking i');
let voiceBegin = -1,
  restoring = false,
  voiceEnded = false;
function startVoice(back = false) {
  restoring = back;
  voiceBegin = -1;
  voiceEnded = false;
  drawVoice(paused || fixed ? 8 : 0, true);
}
function wordPass(sentence, seconds) {
  const words = sentence.split(' '),
    spoken = [];
  let span = 0;
  for (let j = 0; j < words.length; j++) {
    const n = sat((seconds - j * 0.57) / 0.243);
    if (n > 0) spoken.push(words[j]);
    span += (words[j].length + (j > 0 ? 1 : 0)) * smooth(0, 1, n);
  }
  return [spoken.join(' '), span / sentence.length];
}
function voiceFrame(force = false) {
  if (voiceBegin < 0) voiceBegin = t;
  if (!voiceEnded || force) drawVoice(fixed || voiceEnded ? 8 : t - voiceBegin, force);
}
function drawVoice(elapsed, force) {
  const d = restoring ? elapsed + 2.42 : elapsed;
  const command = restoring ? tr('Верни часы', 'Show the clock') : tr('Оставь только Айлби', 'Keep just Aylbi');
  const answer = restoring
    ? tr('Готово. Часы снова на месте.', 'Done. The clock is back.')
    : tr('Готово. Часы скрыты.', 'Done. The clock is hidden.');
  const end = d >= 5.48,
    stage = end ? 'done' : d < 2.57 ? 'listening' : d < 3.12 ? 'thinking' : d < 4.07 ? 'acting' : 'reply';
  if (force || stage !== voiceUI.dataset.stage) {
    voiceUI.dataset.stage = stage;
    tx.dataset.size = tr('Оставь только Айлби', 'Keep just Aylbi');
    reply.dataset.size = tr('Готово. Часы снова на месте.', 'Done. The clock is hidden.');
    set(
      '.thinking span',
      restoring ? tr('Возвращаю часы', 'Restoring the clock') : tr('Убираю часы', 'Hiding the clock')
    );
    set('.approve', restoring ? tr('Убрать часы', 'Hide clock') : tr('Вернуть часы', 'Show clock'));
    aria('.repeat-voice', tr('Повторить диктовку', 'Replay voice command'));
    q('.repeat-voice').disabled = paused;
    voiceActions.inert = !end;
    voiceActions.style.visibility = end ? 'visible' : 'hidden';
    set(
      '.voice-description',
      tr('Пример голосовой команды. ', 'Voice command example. ') + command + '. ' + answer
    );
  }
  const [heard, fraction] = wordPass(command, d - 0.76);
  if (speech.textContent !== heard) speech.textContent = heard;
  const rise = smooth(0.04, 0.31, d) * (1 - smooth(2.17, 2.52, d));
  const pulse = 0.47 + 0.33 * abs(sin(d * 8.15)) + 0.18 * sin(22 * d);
  const glint = smooth(2.56, 3.2, d) * (1 - smooth(3.77, 4.27, d));
  const fold = smooth(3.12, 3.9, d);
  const props = {
    '--fold': restoring ? 1 - fold : fold,
    '--attend': 0.36 * rise * sin(d * 4.4) + glint,
    '--glimmer': glint + 0.23 * rise * pulse,
    '--rise': rise * pulse,
  };
  for (const [key, value] of Object.entries(props)) voiceUI.style.setProperty(key, String(value));
  const micIn = smooth(0.06, 0.32, d);
  mic.style.opacity = micIn;
  mic.style.transform = 'translateY(' + 0.52 * (1 - micIn) + 'em) scale(' + (1 - 0.032 * (1 - micIn)) + ')';
  wave.style.opacity = rise * (1 - smooth(0.61, 0.96, fraction));
  wave.style.width = max(0, 100 - 112 * fraction) + '%';
  if (rise > 0.01)
    meter.forEach((v, j) => {
      const energy = abs(sin(j * 0.48 + d * 7.7) * cos(0.64 * j - d * 6.9));
      v.style.transform = 'scaleY(' + (0.115 + 0.88 * (0.32 + 0.68 * pulse) * energy) + ')';
    });
  const think = smooth(2.49, 2.76, d) * (1 - smooth(3.86, 4.1, d));
  writing.style.opacity = think;
  if (think > 0.01)
    dots.forEach(
      (dot, j) => (dot.style.transform = 'translateY(' + -0.3 * max(0, sin(d * 7.4 - j * 0.96)) + 'em)')
    );
  const writingIn = smooth(4.01, 4.32, d);
  reply.style.opacity = writingIn;
  reply.style.transform = 'translateY(' + 0.42 * (1 - writingIn) + 'em)';
  const typed = answer.slice(0, Math.ceil(answer.length * sat((d - 4.09) / 1.07)));
  if (reply.firstElementChild.textContent !== typed) reply.firstElementChild.textContent = typed;
  if (hiddenClock !== (restoring ? fold < 0.5 : fold > 0.5)) {
    hiddenClock = !hiddenClock;
  }
  voiceActions.style.opacity = smooth(5.43, 5.74, d);
  if (d >= 5.74) {
    voiceActions.style.opacity = '1';
    voiceEnded = true;
  }
}
q('.approve').onclick = () => {
  startVoice(hiddenClock);
  request();
};
q('.repeat-voice').onclick = () => {
  startVoice();
  request();
};

// Fictional PCs only. Model sizes are the summed file bytes from models/catalog.json.
// Match Hardware.Need, Fit and Recommend. All three profiles have space on disk.
const choices = [
  { key: 'Qwen3.5-2B', size: 1280835840 },
  { key: 'Qwen3.5-4B', size: 2740937888 },
  { key: 'Qwen3.5-9B', size: 5680522464 },
];
const examples = [
  { ram: 8, free: 4.5, threads: 8, gpu: 0 },
  { ram: 16, free: 9, threads: 12, gpu: 6 },
  { ram: 32, free: 20, threads: 16, gpu: 12 },
];
const modelRows = $$('.fit-list .match'),
  specs = $$('.hardware button');
const mem = (n) => String(n).replace('.', en ? '.' : ',') + tr(' ГБ', ' GB');
const profileFit = (machine) => {
  const { ram, free, threads, gpu } = machine;
  const fits = choices.map(({ size, key }, i) => {
    const need = Math.ceil(((size / 1073741824) * 1.12 + 0.85) * 10) / 10;
    const graphics = gpu * 0.91 >= need,
      processor = ram - max(2.5, ram * 0.16) >= need;
    const label = graphics
      ? tr('На видеокарте', 'On GPU')
      : !processor
        ? tr('Мало памяти', 'Low memory')
        : free < need + 0.5
          ? tr('Освободи ОЗУ', 'Free up RAM')
          : tr('На процессоре', 'On CPU');
    return { i, key, size, need, graphics, processor, label };
  });
  const largest = [...fits].reverse();
  const pick =
    largest.find((m) => m.graphics && m.need <= gpu * 0.8) ||
    largest.find((m) => m.processor && m.need <= min(free * 0.8, threads >= 12 ? 4.7 : 2.2));
  return { fits, pick };
};
function model(index) {
  brain = index;
  const machine = examples[index],
    { fits, pick } = profileFit(machine);
  set('.spec', tr('Память ПК в примере', 'Sample PC memory'));
  aria('.hardware', tr('Оперативная память примера', 'Sample computer memory'));
  specs.forEach((b, j) => {
    b.setAttribute('aria-pressed', String(j === index));
    b.textContent = mem(examples[j].ram);
    b.setAttribute('aria-label', mem(examples[j].ram) + tr(' ОЗУ', ' RAM'));
  });
  q('.orb-core').style.setProperty('--hue', [48, -3, 92][index] + 'deg');
  const halo = q('.fit-selector');
  halo.hidden = !pick;
  halo.style.setProperty('--selection', pick?.i ?? 0);
  modelRows.forEach((row, i) => {
    const fit = fits[i],
      chosen = fit === pick;
    row.classList.toggle('picked', chosen);
    row.querySelector('path').setAttribute('d', chosen ? 'M4 13l5 5L20 6' : 'M9 5l7 7-7 7');
    row.setAttribute(
      'aria-label',
      row.querySelector('b').textContent +
        (chosen ? tr(', рекомендована', ', recommended') : '') +
        tr('. Открыть детали', '. Show details')
    );
    row.setAttribute('aria-haspopup', 'dialog');
  });
  set('.recommendation', pick ? tr('Выбор для этого ПК — ', 'Recommended for this PC — ') + pick.key : '');
}
specs.forEach((b, i) => (b.onclick = () => model(i)));
modelRows.forEach((b, i) => (b.onclick = () => showSheet('model', i, b)));
function modelDetails(i, item) {
  const machine = examples[brain],
    { fits, pick } = profileFit(machine),
    m = fits[i];
  const size = mem(Math.round((m.size / 1073741824) * 10) / 10);
  const disk = tr('Загрузка ', 'Download ') + size + tr(' · Для работы ≈ ', ' · In use ≈ ') + mem(m.need);
  const title = modelRows[i].querySelector('b').textContent;
  const spec =
    mem(machine.ram) +
    tr(' ОЗУ', ' RAM') +
    ' · ' +
    (machine.gpu
      ? mem(machine.gpu) + tr(' видеопамяти', ' VRAM')
      : tr('без отдельной видеокарты', 'no dedicated GPU'));
  const why =
    m === pick
      ? tr(
          'Эта модель оставляет запас памяти и подходит для выбранного компьютера.',
          'This model leaves memory to spare and fits the sample computer.'
        )
      : m.graphics
        ? tr(
            'Поместится на видеокарте. Можно выбрать и более крупную модель.',
            'Fits on this GPU. There is also room for a larger model.'
          )
        : !m.processor
          ? tr(
              'После резерва для системы памяти останется слишком мало. Выбери модель поменьше.',
              'The system needs some RAM, leaving too little for this model. Try a smaller one.'
            )
          : machine.gpu
            ? tr(
                'В видеопамяти места мало. На процессоре модель запустится, но может отвечать медленнее.',
                'This model needs more video memory. It can run on the CPU, but may be slower.'
              )
            : tr(
                'Запустится на процессоре. При такой нагрузке модель поменьше обычно отвечает быстрее.',
                'It can run on the CPU. Under this load a smaller model will usually be faster.'
              );
  return [
    title,
    item('pc', spec, disk) +
      item('mark', m === pick ? tr('Мой выбор · ', 'My pick · ') + m.label : m.label, why) +
      '<small>' +
      tr(
        'Для действий в окнах рекомендуем модель от 4B. В приложении подбор учитывает свободную память и место на диске.',
        'For actions in apps, try a model of 4B or larger. The app checks available memory and free disk space on your PC.'
      ) +
      '</small>',
  ];
}

// The same two products exchange visual priority on the two arrival screens.
const finale = q('.end'),
  island = q('.final-island');
let arrived = false,
  arrivalTime = 0,
  showTime = 0,
  look = 0;
function finalLabels() {
  const name = tr('Атлейра', 'Atleyra'),
    helper = tr('Айлби', 'Aylbi');
  const dynamic = tr('Динамический островок', 'Dynamic island');
  const personal = tr('Личный помощник', 'Personal assistant');
  finale.classList.toggle('helper-first', !!path);
  set('#final-name', path ? helper : name);
  set(
    '.final-caption p',
    path
      ? tr('Личный помощник на твоём ПК', 'Your personal assistant on PC')
      : tr('Динамический островок для ПК', 'A dynamic island for your PC')
  );
  set('.companion h3', path ? name : helper);
  set('.companion p', path ? dynamic : personal);
  aria('.final-island', tr('Сменить вид островка', 'Change island view'));
}
const showIsland = () => {
  island.dataset.face = ['player', 'timer', 'clock'][look];
  if (look === 1) set('.arr-time b', '24:59');
};
island.onclick = () => {
  look = (look + 1) % 3;
  showTime = t;
  showIsland();
  request();
};
function arrive(a) {
  if (a < 0.055) {
    if (arrived) {
      arrived = false;
      finale.classList.remove('arrived');
    }
    return;
  }
  if (!arrived) {
    arrived = true;
    arrivalTime = t;
    showTime = t;
    look = 0;
    showIsland();
    finale.classList.add('arrived');
  }
  if (paused || fixed) return;
  const elapsed = t - showTime;
  if (elapsed > 4.25) {
    look = (look + 1) % 3;
    showTime = t;
    showIsland();
  } else if (look === 1) {
    const next = '24:' + String(59 - Math.floor(elapsed));
    if (q('.arr-time b').textContent !== next) set('.arr-time b', next);
  }
}

// Illustrative throughput, not a benchmark. This silent, self-contained timeline
// needs no browser permissions, network, local model or native application.
const memo = q('.local'),
  rate = q('.rate'),
  replayNote = q('.replay-note');
const rates = [16.2, 17.4, 18.1, 18.6, 18.4, 18.9, 19.1, 19.4, 19.2, 19.5];
const marks = ['receive', 'load', 'generate', 'write', 'saved'];
let memoStart = -1,
  memoTurn = -1,
  memoSecond = 0;
const noteLines = () =>
  en
    ? [
        ['Wed', 'Oleg', 'Send estimate'],
        ['Thu', 'Ira', 'Give demo'],
        ['Fri', 'Lena', 'Deliver design'],
      ]
    : [
        ['Ср', 'Олег', 'Прислать смету'],
        ['Чт', 'Ира', 'Показать демо'],
        ['Пт', 'Лена', 'Сдать макет'],
      ];
function memoPaint(d, force = false) {
  memoSecond = d;
  const turn = d < 1.58 ? 0 : d < 3.96 ? 1 : d < 8.41 ? 2 : d < 9.36 ? 3 : 4;
  if (force || turn !== memoTurn) {
    memoTurn = turn;
    memo.dataset.turn = marks[turn];
    q('.infer').setAttribute('aria-hidden', String(turn === 4));
    q('.saved-offline').inert = turn !== 4;
    q('.saved-offline').setAttribute('aria-hidden', String(turn !== 4));
    q('.completion').setAttribute('aria-hidden', String(turn < 2));
    q('.work-start').setAttribute('aria-hidden', String(turn > 1));
    set(
      '.work-start b',
      turn === 0
        ? tr('Задание получено', 'Task received')
        : tr('Запускаю Qwen 3.5 · 4B', 'Starting Qwen 3.5 · 4B')
    );
    set('.work-start small', turn === 0 ? tr('На этом ПК', 'On this PC') : tr('На видеокарте', 'On the GPU'));
    aria('.replay-note', tr('Повторить офлайн-пример', 'Replay offline example'));
    const line = ([day, name, task]) => {
      const row = document.createElement('div');
      const time = document.createElement('time'),
        who = document.createElement('b'),
        what = document.createElement('span');
      time.textContent = day;
      who.textContent = name;
      what.textContent = task;
      row.append(time, who, what);
      return row;
    };
    if (force || turn === 0) {
      const lines = noteLines();
      q('.day-plan').replaceChildren(...lines.map(line));
      q('.written').replaceChildren(...lines.map(line));
    }
    if (turn !== 2 && turn !== 3) rate.textContent = '';
    if (turn === 3) rate.textContent = tr('Записываю в Блокнот…', 'Writing to Notepad…');
  }
  if (turn === 1) q('.work-start i').style.transform = 'scaleX(' + (0.02 + 0.98 * smooth(1.58, 3.83, d)) + ')';
  if (turn === 2) {
    const s = rates[min(rates.length - 1, Math.floor((d - 3.96) * 2.65))].toFixed(1);
    const label = tr('Пример · ' + s.replace('.', ',') + ' ток/с', 'Example · ' + s + ' tok/s');
    if (rate.textContent !== label) rate.textContent = label;
  }
  if (turn === 2 || turn === 3) {
    const lines = noteLines();
    $$('.day-plan>div').forEach((row, i) => {
      const u = sat((d - 4.1 - 1.17 * i) / 1.07);
      const length = lines[i].join('').length;
      let remaining = Math.ceil(u * length);
      for (let j = 0; j < 3; j++) {
        const txt = lines[i][j],
          part = txt.slice(0, max(0, remaining));
        remaining -= txt.length;
        if (row.children[j].textContent !== part) row.children[j].textContent = part;
      }
      row.classList.toggle('typing', u > 0 && u < 1);
    });
  }
}
function beginMemo() {
  memoStart = -1;
  memoPaint(paused || fixed ? 12 : 0, true);
}
function playMemo() {
  if (memoStart < 0) memoStart = t;
  if (paused || fixed || memoTurn === 4) return;
  memoPaint(t - memoStart);
}
replayNote.onclick = () => {
  if (!paused && !fixed) {
    beginMemo();
    request();
  }
};
