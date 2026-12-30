// The historical notes are independent of how we created our product.
function ourNames() {
  const fact = (title, body) =>
    '<details class="chronicle"><summary>' +
    title +
    '<i aria-hidden="true"></i></summary>' +
    body +
    '</details>';
  const name = (key, icon, title, role, copy, more = '') =>
    '<section class="named ' +
    key +
    '"><div class="sigil" aria-hidden="true">' +
    icon +
    '</div><div><h3>' +
    title +
    '</h3><span>' +
    role +
    '</span><p>' +
    copy +
    '</p>' +
    more +
    '</div></section>';
  const bio = fact(
    tr('Об астрономе', 'About the astronomer'),
    tr(
      '<p>Британский астроном Филибер Жак Мелотт (1880–1961) работал в Гринвичской обсерватории. В <em>1908 году</em> он открыл Пасифе, один из спутников Юпитера.</p>',
      '<p>British astronomer Philibert Jacques Melotte (1880–1961) worked at the Greenwich Observatory. In <em>1908</em>, he discovered Pasiphae, one of Jupiter’s moons.</p>'
    )
  );
  const melotte = name(
    'cluster-name',
    ico('mark'),
    tr('Мелотт', 'Melotte'),
    tr('Экосистема', 'Ecosystem'),
    clusterTale().slice(0, 2).join(' ') + '<span class="our-cluster">' + clusterTale()[2] + '</span>',
    bio
  );
  const stars = fact(
    tr('Кто открыл эти звёзды?', 'Who discovered these stars?'),
    tr(
      '<p>Плеяды видели ещё в древности. Кто первым заметил эти три звезды, неизвестно.</p><p>Галилео Галилей первым рассмотрел Плеяды в телескоп. В <em>1610 году</em> он опубликовал рисунок скопления.</p><p>Старинные имена стали официальными в <em>2016 году</em>. Международный астрономический союз утвердил имя «Плейона» 30 июня, а «Атлас» и «Электра» — 21 августа.</p>',
      '<p>People have watched the Pleiades since ancient times. We don’t know who first noticed these three stars.</p><p>Galileo Galilei was the first to observe the Pleiades through a telescope. In <em>1610</em>, he published a sketch of the cluster.</p><p>In <em>2016</em>, the International Astronomical Union formally approved the traditional names. Pleione was approved on 30 June, Atlas and Electra on 21 August.</p>'
    )
  );
  const atleyra = name(
    'island-name',
    '<span class="pulse"></span>',
    tr('<em>Ат</em><em>лей</em><em>ра</em>', '<em>At</em><em>ley</em><em>ra</em>'),
    tr('Динамический островок', 'Dynamic island'),
    tr(
      'Мы соединили части названий трёх звёзд из Плеяд.',
      'We combined parts of three star names from the Pleiades.'
    ) +
      '<span class="syllables">' +
      tr(
        '<span><em>Ат</em>лас</span> + <span>П<em>лей</em>она</span> + <span>Элект<em>ра</em></span>',
        '<span><em>At</em>las</span> + <span>P<em>lei</em>one</span> + <span>Elect<em>ra</em></span>'
      ) +
      '</span>',
    stars
  );
  const aylbi = name(
    'friend-name',
    '',
    tr('Айлби', 'Aylbi'),
    tr('Личный помощник', 'Personal assistant'),
    tr(
      'Произнеси «<em lang="en">I’ll be</em><span lang="en"> there</span>» — «Я буду рядом». В первых двух словах слышится «Айлби».',
      'Say “<em>I’ll be</em> there” out loud. The first two words sound like Aylbi. That’s how your assistant got its name.'
    )
  );
  return [
    tr('История имён', 'Behind the names'),
    '<div class="constellation-tales">' + melotte + atleyra + aylbi + '</div>',
  ];
}

const dictionary = {
  'Обзор возможностей': 'Feature tour',
  'Интерактивный пример': 'Interactive example',
  'Навигация по этапам': 'Chapter navigation',
  Обзор: 'Overview',
  Новое: 'What’s new',
  Карта: 'Map',
  'К библиотеке': 'Library',
  'Быстрые ссылки': 'Quick links',
  'Главное меню': 'Main menu',
  'Все возможности': 'Explore all features',
  Библиотека: 'Library',
  Загрузки: 'Downloads',
  'Для разработчиков': 'For developers',
  Справка: 'Help',
  'Скачать пресеты': 'Download presets',
  Руководства: 'Guides',
  'К загрузке': 'Downloads',
  Сборки: 'Editions',
  'Скачать Атлейру': 'Download Atleyra',
  'Мелотт, к карте': 'Melotte, back to map',
  'История имён': 'The story behind our names',
  Мелотт: 'Melotte',
  'Экосистема приложений': 'An ecosystem of apps',
  'Залететь в галактику Атлейры': 'Explore the Atleyra galaxy',
  Атлейра: 'Atleyra',
  'Залететь в галактику Айлби': 'Explore the Aylbi galaxy',
  Айлби: 'Aylbi',
  'Куда полетим?': 'Where to next?',
  'Островок для Windows и Ubuntu': 'A dynamic island for Windows and Ubuntu',
  'Личный ИИ-помощник в островке': 'Your personal AI inside the island',
  'Орбита звука': 'Orbital Sound',
  'Будущие станции': 'Future stops',
  'macOS и Плеяри для телефона': 'macOS and Pleyari for phones',
  'Этапы полёта': 'Chapters',
  'Сменить вид островка': 'Change island view',
  'Северное сияние': 'Northern Lights',
  'Предыдущий трек': 'Previous track',
  'Следующий трек': 'Next track',
  Таймер: 'Timer',
  Файлы: 'Files',
  Система: 'System',
  Погода: 'Weather',
  Часы: 'Clock',
  'Изменить масштаб': 'Change scale',
  Голубой: 'Blue',
  Сиреневый: 'Lilac',
  Розовый: 'Pink',
  Мятный: 'Mint',
  'Настройки в островке': 'Settings in the island',
  'В Windows меняй вид и размер чата в том же окне.':
    'On Windows, change the look and chat size in the same window.',
  'История версии': 'Release notes',
  Блокнот: 'Notepad',
  'План на завтра': 'Tomorrow’s plans',
  Действия: 'Actions',
  'Предыдущая модель': 'Previous model',
  'Следующая модель': 'Next model',
  'Без интернета': 'Offline',
  'На этом ПК': 'On this PC',
  'Разложи по дням и запиши в Блокнот. В пятницу Лена сдаёт макет, в среду Олег пришлёт смету, в четверг Ира покажет демо.':
    'Sort by day and write it in Notepad. Lena delivers the design on Friday, Oleg sends the estimate on Wednesday, and Ira gives a demo on Thursday.',
  'План на неделю': 'Weekly plan',
  Ср: 'Wed',
  Чт: 'Thu',
  Пт: 'Fri',
  Олег: 'Oleg',
  Ира: 'Ira',
  Лена: 'Lena',
  'Прислать смету': 'Send estimate',
  'Показать демо': 'Give demo',
  'Сдать макет': 'Deliver design',
  'В разработке': 'In development',
  'Предыдущий этап': 'Previous chapter',
  'для твоего ПК': 'for your PC',
  'Перейти к Айлби': 'Go to Aylbi',
  'Windows и Ubuntu · Айлби внутри': 'Windows and Ubuntu · Aylbi included',
  'Выбрать версию': 'Choose your version',
  'Будущие станции ↓': 'Future stops ↓',
  'К карте': 'Back to map',
  'Планы Мелотт': 'Melotte roadmap',
  Будущие: 'Future',
  станции: 'stops',
  'Атлейра для Mac': 'Atleyra for Mac',
  'Версия для macOS в планах': 'A macOS version is planned',
  'Хотим перенести островок на Mac. Начнём с чата и компактного режима «Айлби». Сборки для скачивания пока нет.':
    'We plan to bring the island to Mac, starting with chat and a compact view with just Aylbi. No build is available yet.',
  Плеяри: 'Pleyari',
  'Мобильное приложение в планах': 'A mobile app is planned',
  'Так называется будущее мобильное приложение Мелотт. Сейчас мы собираем идеи для первой версии. О дате выхода расскажем в блоге.':
    'Pleyari is the name of our upcoming mobile app. We’re gathering ideas for the first version. We’ll announce a date on the blog.',
  'Вечерний обзор': 'Evening recap',
  'Идея для личного помощника': 'An idea for the assistant',
  'Например, в конце дня Айлби мог бы предложить объединить привычные действия в один навык. Что запомнить, решаешь ты.':
    'At the end of the day, Aylbi could offer to turn a routine into a skill. You would decide what to save.',
  'Читать про идею ↗': 'Read the idea ↗',
  'Узнать больше': 'Learn more',
  Блог: 'Blog',
  Команда: 'Team',
  'Новости и релизы': 'News and releases',
  Разработчики: 'Developers',
  Закрыть: 'Close',
};
const localised = [];
const walk = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
let nx;
while ((nx = walk.nextNode())) {
  const node = nx;
  if (node.parentNode.nodeName === 'SCRIPT') continue;
  let ru = node.data.trim().replace(/\s+/g, ' '),
    eng = dictionary[ru];
  if (!eng) continue;
  localised.push(() => {
    node.data = node.data.replace(node.data.trim(), tr(ru, eng));
  });
}
$$('[aria-label]').forEach((node) => {
  const ru = node.getAttribute('aria-label'),
    eng = dictionary[ru];
  if (eng) localised.push(() => node.setAttribute('aria-label', tr(ru, eng)));
});
function localise() {
  doc.lang = en ? 'en' : 'ru';
  document.title = tr('Мелотт · Карта экосистемы', 'Melotte · App ecosystem');
  localised.forEach((fn) => fn());
  $$('.lang').forEach((el) => {
    el.textContent = tr('RU', 'EN');
    el.lang = doc.lang;
    el.setAttribute(
      'aria-label',
      tr('RU, русский язык. Переключить на английский', 'EN, English. Switch to Russian')
    );
  });
  pause();
  change(0);
  deskMode();
  skin();
  tools(tab);
  model(brain);
  if (current === 7) voiceFrame(true);
  portrayRoutine(routineMode);
  gameFrame(true);
  paintJob();
  miniRec(q('.music-short').classList.contains('folded'));
  compose(true);
  if (path && step === 3) memoPaint(memoSecond, true);
  request();
}
$$('.lang').forEach(
  (button) =>
    (button.onclick = () => {
      en = !en;
      localise();
    })
);
const modal = q('dialog');
let returnTo = null;
motionPreference.addEventListener?.('change', () => {
  paused = staticMode();
  pause();
});
function showSheet(which, index, opener = q('.logo')) {
  returnTo = opener;
  // A pointer click doesn't automatically focus a button in WebKit.
  opener.focus({ preventScroll: true });
  const t = tr;
  const item = (icon, b, p) =>
    '<div class="sheet-tile"><i>' + ico(icon) + '</i><div><strong>' + b + '</strong>' + p + '</div></div>';
  const detail = (href, txt) =>
    doc.dataset.edition === 'site' ? '<a href="' + href + '">' + txt + ' ' + ico('arrow') + '</a>' : '';
  const [title, raw] =
    which === 'model'
      ? modelDetails(index, item)
      : {
          names: ourNames(),
          download: [t('Скачать Атлейру', 'Download Atleyra'), q('#get-' + doc.lang).innerHTML],
          news: [
            t('Атлейра @VERSION@', 'Atleyra @VERSION@'),
            item(
              'pc',
              t('Настройки и подсказки', 'Settings and suggestions'),
              t(
                'В Windows открой настройки из чата. В новом диалоге три подсказки сменяются по одной, пока ты не начнёшь писать.',
                'Open settings from chat on Windows. Three suggestions rotate one at a time until you start typing.'
              )
            ) +
              item(
                'linux',
                t('Ubuntu и Lite', 'Ubuntu and Lite'),
                t(
                  'На русской раскладке работают Ctrl+C и Ctrl+V. Поиск города можно остановить клавишей Esc.',
                  'Ctrl+C and Ctrl+V work with a Russian keyboard layout. Press Esc to cancel a city search.'
                )
              ) +
              detail('blog/@VERSION@/', t('Почитать в блоге', 'Read on the blog')),
          ],
        }[which];
  hold = true;
  modal.dataset.sheet = which;
  doc.classList.add('hold');
  set('#sheetTitle', title);
  q('.sheetBody').innerHTML = raw;
  modal.showModal();
  modal.scrollTop = 0;
  q('.sheetBody').scrollTop = 0;
}
$$('[data-sheet]').forEach((btn) => (btn.onclick = () => showSheet(btn.dataset.sheet, undefined, btn)));
q('.changelog').onclick = (e) => showSheet('news', undefined, e.currentTarget);
q('.dismiss').onclick = () => modal.close();
modal.addEventListener(
  'toggle',
  (event) => {
    const note = event.target;
    if (!note.open || !note.classList.contains('chronicle')) return;
    const view = q('.sheetBody'),
      a = note.getBoundingClientRect(),
      b = view.getBoundingClientRect();
    const delta = min(a.top - b.top - 8, a.bottom - b.bottom + 12);
    if (delta > 0) view.scrollBy({ top: delta, behavior: paused ? 'instant' : 'smooth' });
  },
  true
);
modal.addEventListener('click', (e) => {
  if (e.target === modal) modal.close();
});
modal.addEventListener('close', () => {
  if (modal.open) return;
  hold = false;
  doc.classList.remove('hold');
  if (returnTo?.isConnected && !returnTo.closest('[inert]')) returnTo.focus({ preventScroll: true });
  returnTo = null;
  last = performance.now();
  request();
});
// WebKit can execute the deferred script before loading the CSS. At that point
// canvas.clientHeight is still 150 and a deep link would land on another step.
const skinLink = q('link[rel="stylesheet"]');
function mount() {
  skinLink?.removeEventListener('load', mount);
  window.removeEventListener('load', mount);
  window.addEventListener(
    'scroll',
    () => {
      request();
      settle();
    },
    { passive: true }
  );
  window.addEventListener('resize', refitMap);
  if ('ResizeObserver' in window)
    new ResizeObserver(() => {
      if (abs(h - canvas.clientHeight) > 0.5 || abs(w - canvas.clientWidth) > 0.5) refitMap();
    }).observe(scene);
  document.addEventListener('visibilitychange', visibilityChanged);
  en = args.get('lang') === 'en';
  resize();
  doc.classList.add('ready');
  doc.classList.remove('starting');
  const chapter = args.get('scene') || (location.hash === '#download' ? 'download' : null);
  const assistantStep = ['actions', 'voice', 'models', 'offline', 'routines'].indexOf(
    chapter === 'gaming' || chapter === 'habits' ? 'routines' : chapter
  );
  const islandStep = story[0].findIndex((s) => s[0] === chapter),
    preview = max(islandStep, assistantStep);
  if (!fixed && (preview >= 0 || chapter === 'aylbi' || chapter === 'atleyra')) {
    history.scrollRestoration = 'manual';
    setPath(+(assistantStep >= 0 || chapter === 'aylbi'));
    p = preview < 0 ? LAST : 1.5 + preview;
    scrollTo({ top: targetScroll(p), behavior: 'instant' });
  }
  localise();
  if (chapter === 'gaming') selectHabit(1, true);
  const subview = args.get('tab');
  if (chapter === 'tools' && ['player', 'time', 'files', 'system'].includes(subview)) {
    tools(subview);
    override = true;
  }
  if (chapter === 'appearance' && args.get('mode') === 'settings') override = true;
  enterMap()
    .then(() => {
      paint();
      if (chapter === 'names' || chapter === 'download') showSheet(chapter);
      if (location.hash === '#future') q('.horizon').scrollIntoView();
    })
    .catch(() => {
      doc.classList.remove('ready', 'starting');
      doc.removeAttribute('data-entry');
    });
}
if (!skinLink || document.readyState === 'complete' || getComputedStyle(scene).position === 'sticky') mount();
else {
  skinLink.addEventListener('load', mount, { once: true });
  window.addEventListener('load', mount, { once: true });
}
