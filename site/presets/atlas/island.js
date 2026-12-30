const bars = Array.from({ length: 42 }, (_, i) => {
  const b = document.createElement('i');
  b.style.height = 9 + 88 * abs(sin(i * 0.33) * sin(i * 0.67)) + '%';
  q('.wave').append(b);
  return b;
});
let desk = 0,
  track = 0,
  playingPaused = false,
  foldTime = 0,
  hiddenClock = false;
let brain = 1,
  job = 'ready',
  jobAt = 0;
function deskMode() {
  const btn = q('.desk-island');
  btn.classList.toggle('alternate', desk === 2);
  q('.desk-island span').textContent = ['18:42', tr('Северное сияние', 'Northern Lights'), '24:59'][desk];
  q('.desk-island .pulse').hidden = desk !== 1;
}
const islandDemo = q('.desk-island');
islandDemo.onclick = () => {
  desk = (desk + 1) % 3;
  deskMode();
};
islandDemo.addEventListener('pointerenter', (e) => {
  if (e.pointerType !== 'mouse' || paused || fixed || q('.desktop').hidden) return;
  override = true;
  desk = 1;
  deskMode();
});
islandDemo.addEventListener('pointerleave', (e) => {
  if (e.pointerType === 'mouse' && desk === 1 && override) {
    desk = 0;
    deskMode();
  }
});
function change(d) {
  track = (track + d + 3) % 3;
  const song = tr(
    ['Северное сияние', 'Ночной поезд', 'Полярный ветер'],
    ['Northern Lights', 'Night Train', 'Arctic Wind']
  )[track];
  set('.track', song);
  q('.cover').style.filter = 'hue-rotate(' + 123 * track + 'deg)';
  aria(
    '.play',
    playingPaused ? tr('Воспроизвести пример', 'Play sample') : tr('Пауза в примере', 'Pause sample')
  );
  q('.play path').setAttribute('d', playingPaused ? 'M6 4v16l13-8Z' : 'M6 4h4v16H6zm8 0h4v16h-4z');
}
q('.prev').onclick = () => change(-1);
q('.forward').onclick = () => change(1);
q('.play').onclick = () => {
  playingPaused = !playingPaused;
  change(0);
  request();
};
function miniRec(v) {
  const btn = q('.rewind');
  q('.music-short').classList.toggle('folded', v);
  btn.textContent = v ? tr('Развернуть', 'Expand') : tr('Свернуть', 'Collapse');
}
q('.rewind').onclick = () => {
  foldTime = deckTime;
  miniRec(!q('.music-short').classList.contains('folded'));
};
// The arrow leaves the orbit to the left, takes the gutter around the title
// bar and moves clear of the line as soon as the first letters appear.
function cursorRoute(u, dt) {
  const bend = (a, b, c, d, s) =>
    a * (1 - s) ** 3 + 3 * b * s * (1 - s) ** 2 + 3 * c * s * s * (1 - s) + d * s ** 3;
  const f = 0.56;
  if (u < f) return [bend(43, 9, 0.54, 0.54, u / f), bend(13.4, 6.6, 15, 37, u / f)];
  const j = (u - f) / (1 - f);
  return [
    bend(0.54, 0.54, 0.6, 9.45, j) + 31 * smooth(1.455, 2.56, dt),
    bend(37, 54, 72.7, 72.7, j) + 4.8 * smooth(1.52, 1.8, dt),
  ];
}
function paintJob() {
  let dt = job === 'done' ? 5 : job === 'running' ? max(0, t - jobAt) : 0;
  if (dt >= 3.55) {
    job = 'done';
    dt = 4;
  }
  const txt = tr('Встреча в 10', 'Meeting at 10');
  let u = smooth(0.12, 1.43, dt);
  set('.inserted', txt.slice(0, Math.floor(sat((dt - 1.6) / 1.5) * txt.length)));
  const pointer = q('.cursor');
  pointer.toggleAttribute('hidden', job === 'stopped' || job === 'ready' || job === 'done');
  const out = smooth(0.08, 0.38, dt),
    hit = smooth(1.34, 1.52, dt) * smooth(1.76, 1.53, dt);
  const [left, top] = cursorRoute(u, dt);
  pointer.style.left = left + '%';
  pointer.style.top = top + '%';
  pointer.style.transform = 'scale(' + out * (1 - 0.18 * hit - 0.14 * sin(PI * u)) + ')';
  pointer.style.opacity = out * smooth(3.55, 3.24, dt);
  q('.mockpc').classList.toggle('writing', dt > 1.38 && dt < 3.41);
  set(
    '.running',
    job === 'done'
      ? tr('Готово · Блокнот', 'Done · Notepad')
      : job === 'stopped'
        ? tr('Задача остановлена', 'Task stopped')
        : tr('Запиши «Встреча в 10»', 'Note “Meeting at 10”')
  );
  q('.actiongo').style.visibility = job === 'ready' ? 'hidden' : 'visible';
  textNode(
    '.actiongo',
    job === 'running'
      ? tr('Остановить', 'Stop')
      : job === 'ready'
        ? tr('Блокнот', 'Notepad')
        : tr('Ещё раз', 'Replay')
  );
}
q('.actiongo').onclick = () => {
  job = job === 'running' ? 'stopped' : paused ? 'done' : 'running';
  jobAt = t;
  paintJob();
  request();
};

// The values in this replica are illustrative. No system or audio APIs.
const widget = q('.tools'),
  bodyPanel = q('.tool-body'),
  level = q('.tool-level');
const widgetGlyphs = {
  volume: 'M3 9h4l5-5v16l-5-5H3ZM16 8.5a5 5 0 0 1 0 7M19 5a9.5 9.5 0 0 1 0 14',
  mute: 'M3 9h4l5-5v16l-5-5H3Zm13 1 6 6m0-6-6 6',
  power: 'M12 2v9M5.5 5.5a9 9 0 1 0 13 0',
  plus: 'M4 12h16M12 4v16',
  minus: 'M5 12h14',
  reset: 'M4 4v6h6M4 10a8.3 8.3 0 1 1 1.1 7',
  sheet: 'M5 3h9l5 5v13H5ZM14 3v6h5M8 13h8m-8 4h5',
  close: 'M6 6l12 12M6 18 18 6',
  play: 'M7 4v16l13-8Z',
  pause: 'M6 4h4v16H6zM14 4h4v16h-4z',
  skip: 'M3 5v14l13-7ZM18 5h2v14h-2Z',
  down: 'M12 2v13m-5-5 5 5 5-5M4 15v5h16v-5',
};
const tiny = (name) =>
  '<svg aria-hidden="true" viewBox="0 0 24 24" class="' +
  (['play', 'pause', 'skip'].includes(name) ? 'ink' : '') +
  '"><path d="' +
  widgetGlyphs[name] +
  '"/></svg>';
const miniBtn = (name, desc, content) =>
  '<button class="' + name + '" aria-label="' + desc + '">' + content + '</button>';
const locales = (a, b) => a.map((v, i) => tr(v, b[i]));
let tab = 'time',
  loud = 24,
  pinned = false,
  widgetTrack = 0,
  widgetPlaying = true;
const localRows = [0, 1];
const numerals = (n) => String(Math.floor(n)).padStart(2, '0');
const timestamp = (n) => numerals(n / 60) + ':' + numerals(n % 60);
function showVolume() {
  const n = +level.value;
  level.style.setProperty('--level', n + '%');
  set('.loudness output', n + '%');
  aria('.tool-level', tr('Громкость в примере', 'Sample volume'));
  aria(
    '.tool-mute',
    n ? tr('Выключить звук в примере', 'Mute the sample') : tr('Вернуть звук в примере', 'Unmute the sample')
  );
  if (n > 0) loud = n;
  q('.tool-mute').innerHTML = tiny(n ? 'volume' : 'mute');
}
level.addEventListener('input', showVolume);
q('.tool-mute').onclick = () => {
  level.value = +level.value ? 0 : loud;
  showVolume();
};
function toolPin() {
  q('.tool-pin').setAttribute('aria-pressed', String(pinned));
  aria(
    '.tool-pin',
    pinned ? tr('Открепить пример', 'Unpin the example') : tr('Закрепить пример', 'Pin the example')
  );
}
function toolFold(close) {
  widget.classList.toggle('is-folded', close);
  q('.tool-fold').setAttribute('aria-expanded', String(!close));
  aria(
    '.tool-fold',
    close ? tr('Развернуть островок', 'Expand the island') : tr('Свернуть островок', 'Collapse the island')
  );
}
q('.tool-pin').onclick = () => {
  pinned = !pinned;
  toolPin();
};
q('.tool-fold').onclick = () => toolFold(!widget.classList.contains('is-folded'));
q('.tool-look').onclick = () => jump(3.5);
function drawSystem() {
  const gauge = (value, name, info) =>
    '<div class="sys-arc"><div>' +
    '<svg aria-hidden="true" viewBox="0 0 62 62"><circle cx="31" cy="31" r="28.4"/><circle pathLength="100" cx="31" cy="31" r="28.4" stroke-dasharray="100" stroke-dashoffset="' +
    (100 - value) +
    '"/></svg>' +
    '<strong>' +
    value +
    '%</strong></div><div><b>' +
    name +
    '</b><span class="sys-meta">' +
    info +
    '</span></div></div>';
  const row = (icon, title, detail) =>
    '<div class="sys-line"><span>' + tiny(icon) + title + '</span><b>' + detail + '</b></div>';
  bodyPanel.innerHTML =
    '<div class="sys-pair">' +
    gauge(19, tr('Процессор', 'CPU'), tr('Потоки  20', 'Threads  20')) +
    gauge(49, tr('Память', 'Memory'), tr('15,4 / 32 ГБ', '15.4 / 32 GB')) +
    '</div>' +
    row('power', tr('После запуска', 'Uptime'), tr('1 дн. 10 ч 5 мин', '1 d 10 hr 5 min')) +
    row(
      'volume',
      tr('Выход звука', 'Audio output'),
      tr('Динамики (2- Realtek(R) Audio)', 'Speakers (2- Realtek(R) Audio)')
    );
}
function drawShelf() {
  const samples = locales(
    ['Статья.docx', 'Горы.jpg', 'Заметки.txt'],
    ['Article.docx', 'Mountains.jpg', 'Notes.txt']
  );
  const add = () => {
    const item = samples.findIndex((_, i) => !localRows.includes(i));
    if (item >= 0) localRows.push(item);
    drawShelf();
  };
  const label = tr('Добавить файл из примера', 'Add a sample file');
  if (!localRows.length) {
    bodyPanel.innerHTML =
      '<div class="empty-shelf">' +
      tiny('down') +
      '<b>' +
      tr('Полка пуста', 'The shelf is empty') +
      '</b>' +
      miniBtn('example-add', label, tr('Добавить пример', 'Add a sample')) +
      '</div>';
  } else {
    bodyPanel.innerHTML =
      '<div class="shelf-control"><b>' +
      tr('На полке', 'On shelf') +
      '  ·  ' +
      localRows.length +
      ' / 30</b><button class="empty-it">' +
      tr('Очистить', 'Clear') +
      '</button>' +
      (localRows.length < 3 ? miniBtn('example-add', label, tiny('plus')) : '') +
      '</div><div class="shelf-items">' +
      localRows
        .map(
          (i) =>
            '<div class="sample-file">' +
            tiny('sheet') +
            samples[i] +
            miniBtn('remove-demo', tr('Убрать ', 'Remove ') + samples[i], tiny('close')) +
            '</div>'
        )
        .join('') +
      '</div>';
    q('.empty-it').onclick = () => {
      localRows.length = 0;
      drawShelf();
    };
    $$('.remove-demo').forEach(
      (el, i) =>
        (el.onclick = () => {
          localRows.splice(i, 1);
          drawShelf();
        })
    );
  }
  const button = q('.example-add');
  if (button) button.onclick = add;
}
function drawSound() {
  const tracks = locales(
    ['Северное сияние', 'Ночной поезд', 'Полярный ветер'],
    ['Northern Lights', 'Night Train', 'Arctic Wind']
  );
  bodyPanel.innerHTML =
    '<div class="tune-meta"><div class="tune-art" style="filter:hue-rotate(' +
    112 * widgetTrack +
    'deg)"></div><div><b>' +
    tracks[widgetTrack] +
    '</b><span>' +
    tr('Орбита звука', 'Sound Orbit') +
    '</span></div><i class="pulse"></i></div>' +
    '<div class="tune-line"><span>00:42</span><i></i><span>03:16</span></div><div class="tune-nav">' +
    miniBtn('tune-prev', tr('Предыдущий трек', 'Previous track'), tiny('skip')) +
    miniBtn(
      'tune-play',
      widgetPlaying ? tr('Пауза в примере', 'Pause example') : tr('Включить пример', 'Play example'),
      tiny(widgetPlaying ? 'pause' : 'play')
    ) +
    miniBtn('tune-next', tr('Следующий трек', 'Next track'), tiny('skip')) +
    '</div>';
  function advance(amount) {
    widgetTrack = (widgetTrack + amount + 3) % 3;
    drawSound();
  }
  q('.tune-prev').onclick = () => advance(-1);
  q('.tune-next').onclick = () => advance(1);
  q('.tune-play').onclick = () => {
    widgetPlaying = !widgetPlaying;
    drawSound();
    q('.tune-play').focus({ preventScroll: true });
  };
  q('.tune-meta .pulse').style.visibility = widgetPlaying ? 'visible' : 'hidden';
}

let preset = 25,
  sec = preset * 60,
  timer = 0,
  timerOn = false,
  timerUntil = 0,
  stopwatch = false;
function stopTimer() {
  if (timerOn)
    sec = max(
      0,
      stopwatch ? Math.floor((Date.now() - timerUntil) / 1000) : Math.ceil((timerUntil - Date.now()) / 1000)
    );
  clearInterval(timer);
  timer = 0;
  timerOn = false;
}
function tickTime() {
  if (timerOn) {
    sec = stopwatch
      ? Math.floor((Date.now() - timerUntil) / 1000)
      : max(0, Math.ceil((timerUntil - Date.now()) / 1000));
    if ((!stopwatch && !sec) || sec >= 5999) stopTimer();
  }
  if (tab !== 'time' || !q('.watch-art big')) return;
  set('.watch-art big', timestamp(sec));
  const verb = timerOn ? tr('Пауза', 'Pause') : tr('Старт', 'Start');
  if (q('.watch-art .start').getAttribute('aria-label') !== verb) {
    q('.watch-art .start').innerHTML = tiny(timerOn ? 'pause' : 'play');
    aria('.watch-art .start', verb);
  }
  q('.watch-art').style.setProperty(
    '--extent',
    (stopwatch ? (sec % 60) / 60 : sec / (preset * 60)) * 100 + '%'
  );
}
function drawClock() {
  const presets = [5, 15, 25, 45];
  const reset = miniBtn('reset', tr('Сбросить', 'Reset'), tiny('reset'));
  const adjust =
    miniBtn('sub-minute', tr('Убавить минуту', 'Remove a minute'), tiny('minus')) +
    presets
      .map(
        (n) =>
          '<button class="minutes" aria-pressed="' +
          (n === preset) +
          '" aria-label="' +
          n +
          tr(' минут', ' minutes') +
          '">' +
          n +
          '</button>'
      )
      .join('') +
    miniBtn('add-minute', tr('Добавить минуту', 'Add a minute'), tiny('plus'));
  bodyPanel.innerHTML =
    '<div class="watch-art"><div class="watch-mode">' +
    '<button aria-pressed="' +
    !stopwatch +
    '">' +
    tr('Таймер', 'Timer') +
    '</button><button aria-pressed="' +
    stopwatch +
    '">' +
    tr('Секундомер', 'Stopwatch') +
    '</button></div>' +
    '<big></big><button class="start"></button><i></i></div><div class="time-picks">' +
    (stopwatch ? '<span>' + tr('Минуты и секунды', 'Minutes and seconds') + '</span>' : adjust) +
    reset +
    '</div>';
  function resetTo(n = preset) {
    stopTimer();
    preset = min(99, max(1, n));
    sec = stopwatch ? 0 : preset * 60;
    drawClock();
  }
  tickTime();
  $$('.watch-mode button').forEach(
    (el, i) =>
      (el.onclick = () => {
        if (stopwatch !== !!i) {
          stopTimer();
          stopwatch = !!i;
          resetTo();
        }
      })
  );
  q('.watch-art .start').onclick = () => {
    if (timerOn) stopTimer();
    else {
      if (stopwatch && sec >= 5999) sec = 0;
      timerUntil = Date.now() + 1000 * (stopwatch ? -sec : sec || preset * 60);
      timerOn = true;
      timer = setInterval(tickTime, 250);
    }
    tickTime();
  };
  q('.time-picks .reset').onclick = () => resetTo();
  if (!stopwatch) {
    q('.sub-minute').onclick = () => resetTo(preset - 1);
    q('.add-minute').onclick = () => resetTo(preset + 1);
    $$('.time-picks .minutes').forEach((button, j) => (button.onclick = () => resetTo(presets[j])));
  }
}
function tools(key) {
  tab = key;
  widget.dataset.tab = key;
  const labels = locales(['Плеер', 'Время', 'Файлы', 'Система'], ['Player', 'Time', 'Files', 'System']);
  $$('.tabs button').forEach((b, j) => {
    const active = b.dataset.widget === key;
    b.classList.toggle('active', active);
    b.setAttribute('aria-pressed', String(active));
    b.querySelector('span').textContent = labels[j];
  });
  set('.tool-date', tr('Пт, 25 дек', 'Fri, 25 Dec'));
  aria('.tool-look', tr('Открыть пример внешнего вида', 'Open the appearance example'));
  toolFold(widget.classList.contains('is-folded'));
  toolPin();
  showVolume();
  ({ player: drawSound, time: drawClock, files: drawShelf, system: drawSystem })[key]();
}
$$('.tabs button').forEach((b) => (b.onclick = () => tools(b.dataset.widget)));

// The phone demo reads only the local clock. The palette and toggles
// belong to this mockup and never change a native application.
const prefs = q('.appearance'),
  opts = {
    wall: 1,
    tone: 1,
    edge: 0,
    monitor: 1,
    pin: false,
    scale: 0,
    folded: false,
    changed: false,
    values: [true, true, true, true, true, true],
  };
const accents = ['#71e6ec', '#bba5ff', '#86e5aa', '#ffb77a'];
const reel = q('.prefs-reel');
function pickPrint(dir) {
  opts.wall = Looks.adjacent(opts.wall,dir);
  opts.changed = override = true;
  skin();
}
Looks.connect(reel,pickPrint);
q('.look-prev').onclick=()=>pickPrint(-1);
q('.look-next').onclick=()=>pickPrint(1);
function displayPrint() {
  const i = opts.wall, day = i===9 || i===14;
  const title = tr(Looks.ru[i],Looks.en[i]);
  const link = q('.try-look');
  prefs.dataset.paper = day ? 'day' : 'night';
  prefs.style.setProperty('--paper-x', (i%3)*50+'%');
  prefs.style.setProperty('--paper-y', Math.floor(i/3)*25+'%');
  prefs.style.setProperty('--tint', (day?['#005a70','#5337a8','#00603f','#984119']:accents)[opts.tone]);
  aria('.prefs-reel',tr('Темы островка','Island themes'));
  aria('.look-prev',tr('Предыдущая тема','Previous theme'));
  aria('.look-next',tr('Следующая тема','Next theme'));
  const index = (Looks.order.indexOf(i)+1)+' / '+Looks.order.length;
  q('.look-title').setAttribute('aria-live',opts.changed?'polite':'off');
  set('.look-title small',index);
  link.textContent=title;
  if (link.tagName==='A') {
    link.href='style/'+Looks.encode([opts.tone,i,2,opts.scale,0,0],Looks.sets[i][2]);
    link.setAttribute('aria-label',tr('Открыть редактор темы «'+title+'»','Edit the '+title+' theme'));
  }
  const art=q('.reel-art');
  if(art.dataset.id!==String(i) && opts.values[1] && !staticMode() && !paused && !fixed)
    art.animate?.([{opacity:.44,transform:'scale(1.06)'},{opacity:1,transform:'none'}],
      {duration:340,easing:'cubic-bezier(.2,.65,.25,1)'});
  art.dataset.id=i;
}
let prefsTick;
function localClock() {
  clearTimeout(prefsTick);
  if (document.hidden || prefs.hidden) return;
  const date = new Date(),
    two = (n) => String(n).padStart(2, '0');
  const clock = q('.prefs-now'),
    hours = two(date.getHours()) + ':' + two(date.getMinutes());
  const lang = en ? 'en-GB' : 'ru-RU';
  const dateLabel = date
    .toLocaleDateString(lang, { weekday: 'short', day: 'numeric', month: 'short' })
    .replace(/\.$/, '');
  clock.textContent = clock.dateTime = hours;
  set('.prefs-date', dateLabel[0].toUpperCase() + dateLabel.slice(1));
  prefsTick = setTimeout(localClock, 60035 - date.getSeconds() * 1000 - date.getMilliseconds());
}
document.addEventListener('visibilitychange', localClock);
window.addEventListener('pageshow', localClock);
function skin() {
  prefs.dataset.view = opts.folded ? 'folded' : 'settings';
  prefs.dataset.scale = opts.scale;
  prefs.dataset.edge = opts.edge;
  displayPrint();
  prefs.classList.toggle('is-static', !opts.values[1]);
  q('.prefs-main').hidden = q('.prefs-title').hidden = opts.folded;
  set('.prefs-title strong', tr('Настройки', 'Settings'));
  aria(
    '.prefs-fold',
    opts.folded ? tr('Развернуть настройки', 'Expand settings') : tr('Свернуть настройки', 'Collapse settings')
  );
  q('.prefs-fold').setAttribute('aria-expanded', String(!opts.folded));
  aria('.prefs-pin', tr('Закрепить пример', 'Pin this preview'));
  q('.prefs-pin').setAttribute('aria-pressed', String(opts.pin));
  localClock();
  const labels = locales(['Бирюза', 'Сирень', 'Мята', 'Персик'], ['Turquoise', 'Lilac', 'Mint', 'Peach']);
  $$('.swatches button').forEach((el, i) => {
    el.setAttribute('aria-label', labels[i]);
    el.setAttribute('aria-pressed', String(opts.tone === i));
    el.style.setProperty('--chip', accents[i]);
  });
  set('.prefs-size span', tr('Масштаб', 'Scale'));
  $$('.prefs-size button').forEach((el, i) => el.setAttribute('aria-pressed', String(i === opts.scale)));
  set('.prefs-dock span', tr('Положение', 'Position'));
  buttons('.prefs-dock button', [
    locales(['Свободно', 'Сверху', 'Снизу'], ['Free', 'Top', 'Bottom'])[opts.edge],
    tr('Экран ', 'Display ') + opts.monitor,
  ]);
  const toggles = locales(
    ['При наведении', 'Анимации', 'Громкость', 'Новый трек', 'Автозапуск', 'Скрыть в игре'],
    ['On hover', 'Animations', 'Volume', 'New track', 'Autostart', 'Hide in games']
  );
  $$('.prefs-grid button').forEach((button, j) => {
    button.querySelector('span').textContent = toggles[j];
    button.setAttribute('aria-checked', String(opts.values[j]));
  });
}
prefs.addEventListener(
  'click',
  () => {
    opts.changed = true;
  },
  true
);
q('.prefs-fold').onclick = () => {
  opts.folded = !opts.folded;
  skin();
};
q('.prefs-pin').onclick = () => {
  opts.pin = !opts.pin;
  skin();
};
$$('.swatches button').forEach(
  (el, i) =>
    (el.onclick = () => {
      opts.tone = i;
      skin();
    })
);
$$('.prefs-size button').forEach(
  (el, i) =>
    (el.onclick = () => {
      if (opts.scale !== i) rememberSizeAnchor();
      opts.scale = i;
      skin();
    })
);
$$('.prefs-dock button').forEach(
  (el, i) =>
    (el.onclick = () => {
      if (i === 0) opts.edge = (opts.edge + 1) % 3;
      else opts.monitor = 3 - opts.monitor;
      skin();
    })
);
$$('.prefs-grid button').forEach(
  (el, i) =>
    (el.onclick = () => {
      opts.values[i] = !opts.values[i];
      skin();
    })
);
let demoClock = -1,
  sequence = -1,
  override = false;
function prepareExample() {
  const s = story[path][step][0];
  if (s === 'desktop') {
    desk = 0;
    deskMode();
  }
  if (s === 'player') {
    playingPaused = false;
    change(0);
  }
  if (s === 'tools') {
    toolFold(false);
    if (pinned) override = true;
    else tools('time');
  }
  if (s === 'appearance') {
    opts.folded = false;
    skin();
    if (opts.pin || opts.changed || !opts.values[1]) override = true;
  }
  if (s === 'compact') miniRec(false);
  if (s === 'execute' && (paused || fixed)) {
    job = 'done';
    paintJob();
  }
  if (s === 'assistant') startVoice();
  if (s === 'brains') model(0);
  if (s === 'habits') selectHabit(0, true);
  else stopPair();
  if (s === 'local') beginMemo();
  q('.stage').classList.toggle('running-demo', false);
  q('.agent-task .agentline img').style.opacity = '1';
  q('.release .update-sky').classList.remove('arrive');
}
q('.exhibit').addEventListener(
  'click',
  () => {
    override = true;
  },
  true
);
function advanceExample() {
  if (fixed || paused || override || leaving || p < 1.19 || p > exitPhase - 0.2 || document.hidden) return;
  if (demoClock < 0) {
    demoClock = t;
    sequence = -1;
  }
  const d = t - demoClock,
    s = story[path][step][0];
  const action = (n, when, fn) => {
    if (sequence < n && d >= when) {
      sequence = n;
      fn();
    }
  };
  action(0, 0, () => {
    q('.stage').classList.add('running-demo');
    if (s === 'release') q('.update-sky').classList.add('arrive');
  });
  if (s === 'desktop') {
    action(1, 0.65, () => {
      desk = 1;
      deskMode();
    });
    action(2, 2.4, () => {
      desk = 2;
      deskMode();
    });
    action(3, 4.35, () => {
      desk = 0;
      deskMode();
    });
  } else if (s === 'player') {
    action(1, 1.14, () => change(1));
    action(2, 3.25, () => change(1));
  } else if (s === 'appearance') {
    action(1, 1.66, () => {
      opts.wall = 9;
      opts.tone = 0;
      skin();
    });
    action(2, 3.22, () => {
      opts.wall = 4;
      opts.tone = 2;
      skin();
    });
    action(3, 5.41, () => {
      opts.wall = 1;
      opts.tone = 1;
      skin();
    });
  } else if (s === 'tools') {
    action(1, 2.1, () => tools('files'));
    action(2, 4.35, () => tools('system'));
  } else if (s === 'compact') {
    action(1, 2.09, () => miniRec(true));
  } else if (s === 'execute') {
    action(1, 0.4, () => {
      jobAt = t;
      job = 'running';
    });
  } else if (s === 'brains') {
    action(1, 2.52, () => model(1));
    action(2, 5.08, () => model(2));
    action(3, 7.86, () => model(1));
  }
}
