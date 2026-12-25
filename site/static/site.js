'use strict';
(() => {
  const $ = id => document.getElementById(id);
  const reduce = matchMedia('(prefers-reduced-motion: reduce)');
  // The release keeps a static image beside every animation. Motion can be
  // stopped without leaving the article, even when the OS permits animation.
  function motionControl(image, control, label, still, animation, title, active) {
    const source = image.closest('picture')?.querySelector('source');
    const show = on => {
      active = on;
      if (source) source.srcset = on ? animation : still;
      image.src = on ? animation : still;
      label.textContent = on ? 'Остановить анимацию' : title;
      control.toggleAttribute('data-playing',on);
      control.setAttribute('aria-label', label.textContent + '. ' + image.alt);
    };
    control.addEventListener('click', event => {
      if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      event.preventDefault();
      show(!active);
    });
    if (control.tagName === 'A') {
      control.setAttribute('role','button');
      control.addEventListener('keydown', event => {
        if (event.key === ' ') {event.preventDefault();control.click();}
      });
    }
    reduce.addEventListener('change', () => {if (reduce.matches) show(false);});
    show(active);
  }
  for (const image of document.querySelectorAll('.feature .post-image picture img')) {
    const control = document.createElement('button');
    control.type = 'button';
    control.className = 'motion-switch';
    image.closest('.post-image').appendChild(control);
    motionControl(image, control, control, image.src + '.png', image.src, 'Смотреть анимацию', !reduce.matches);
  }

  // Article credits and the full timeline are available without scripting.
  for (const image of document.querySelectorAll('.portrait img')) {
    const fallback = () => { image.hidden = true; };
    image.addEventListener('error', fallback, {once:true});
    if (image.complete && !image.naturalWidth) fallback();
  }
  const historyView = $('history');
  if (historyView && historyView.classList.contains('journal')) {
    const filters = historyView.querySelector('.journal-switch');
    const choices = [...filters.querySelectorAll('[data-kind-filter]')];
    const milestones = [...historyView.querySelectorAll('[data-release]')];
    const status = historyView.querySelector('[data-result-count]');
    const empty = historyView.querySelector('.nothing');
    const updateJournal = () => {
      let kind = new URL(location.href).searchParams.get('type');
      if (!choices.some(button => button.dataset.kindFilter === kind)) kind = 'all';
      let count = 0;
      for (const button of choices) button.setAttribute('aria-pressed',String(button.dataset.kindFilter === kind));
      for (const group of milestones) {
        const before = count;
        for (const row of group.querySelectorAll('[data-kind]')) {
          row.hidden = kind !== 'all' && row.dataset.kind !== kind;
          if (!row.hidden) count++;
        }
        group.hidden = before === count;
      }
      empty.hidden = count > 0;
      status.textContent = 'Показано изменений ' + count;
    };
    for (const button of choices) button.addEventListener('click', () => {
      if (button.getAttribute('aria-pressed') === 'true') return;
      const link = new URL(location.href);
      const kind = button.dataset.kindFilter;
      if (kind === 'all') link.searchParams.delete('type');
      else link.searchParams.set('type', kind);
      link.hash = 'history';
      history.pushState(null, '', link);
      updateJournal();
    });
    updateJournal();
    filters.hidden = false;
    window.addEventListener('popstate', updateJournal);
  }

  const island = $('island');
  if (!island) return;
  const tabs = [...document.querySelectorAll('[data-tab]')];
  const noMotion = () => window.MelotteMotion?.paused ?? reduce.matches;
  // Keep the universal pause away from preview controls on small screens.
  const motionButton = document.querySelector('.ml-motion');
  const nav = document.querySelector('header nav');
  const small = matchMedia('(max-width:1180px)');
  function placeMotion() {
    if (!motionButton) return;
    if (small.matches) nav.insertBefore(motionButton, nav.querySelector('.small-cta'));
    else document.querySelector('.ml-sky').after(motionButton);
  }
  small.addEventListener('change',placeMotion);
  placeMotion();
  let total = 25 * 60, left = total, end = 0;
  const pad = n => String(n).padStart(2, '0');
  function paint() {
    const now = new Date();
    if (end) {
      left = Math.max(0, Math.ceil((end - now.getTime()) / 1000));
      if (!left) end = 0;
    }
    const display = pad(Math.floor(left / 60)) + ':' + pad(left % 60);
    const caption = island.classList.contains('folded') && left !== total ? display : 'Айлби';
    if ($('clock').textContent !== caption) $('clock').textContent = caption;
    $('readout').textContent = display;
    document.querySelector('.time-track i').style.width = (100 * left / total) + '%';
    $('play').classList.toggle('running', !!end);
    $('play').setAttribute('aria-label', end ? 'Приостановить таймер' : 'Запустить таймер');
  }
  $('play').addEventListener('click', () => {
    if (!left) left = total;
    end = end ? 0 : Date.now() + left * 1000;
    paint();
  });
  const choose = minutes => {
    total = left = Math.min(180, Math.max(1, minutes)) * 60;
    end = 0;
    document.querySelectorAll('[data-min]').forEach(button => button.classList.toggle('chosen', Number(button.dataset.min) * 60 === total));
    paint();
  };
  document.querySelectorAll('[data-min]').forEach(b => b.addEventListener('click', () => choose(Number(b.dataset.min))));
  document.querySelectorAll('[data-add]').forEach(b => b.addEventListener('click', () => choose(total / 60 + Number(b.dataset.add))));
  $('reset').addEventListener('click', () => choose(total / 60));
  $('volume').addEventListener('input', e => {
    const amount = e.target.value + '%';
    $('vol').textContent = amount;
    e.target.style.background = 'linear-gradient(to right,#73e8e9 ' + amount + ',#292d37 ' + amount + ')';
  });
  function showTab(b) {
    tabs.forEach(other => {
      other.setAttribute('aria-pressed', String(other === b));
      $(other.dataset.tab).hidden = other !== b;
    });
    const aylbi = b.dataset.tab === 'chat';
    island.classList.toggle('chatting', aylbi);
    document.querySelector('.volume').hidden = aylbi;
    $('today').textContent = aylbi ? 'Aylbi Mini' : b.textContent.trim();
    $('hero-hint').classList.toggle('viewing', !island.classList.contains('folded'));
  }
  tabs.forEach(b => b.addEventListener('click', () => showTab(b)));
  showTab(tabs[0]);
  const fold = $('fold');
  const hover = window.matchMedia('(any-hover: hover)');
  // Frames come from the same vector face used in the Windows app.
  // Retain a direction only while the pointer is over one of the demos.
  for (const region of document.querySelectorAll('.hero, .mini-stage')) {
    const faces = [...region.querySelectorAll('.aylbi-face')];
    let frame, blink, restore;
    const reset = () => {
      cancelAnimationFrame(frame);
      clearTimeout(blink);
      clearTimeout(restore);
      for (const face of faces) face.style.backgroundPosition = '';
    };
    const closeEyes = () => {
      if (noMotion() || document.hidden) return;
      for (const face of faces) face.style.backgroundPositionY = '100%';
      restore = setTimeout(() => {
        for (const face of faces) face.style.backgroundPositionY = face.dataset.row || '40%';
        blink = setTimeout(closeEyes, 4650);
      },110);
    };
    region.addEventListener('pointerenter', event => {
      if (event.pointerType !== 'touch' && !noMotion()) blink = setTimeout(closeEyes, 2450);
    });
    region.addEventListener('pointermove', ({clientX, clientY, pointerType}) => {
      if (pointerType === 'touch' || noMotion() || document.hidden) return;
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(() => {
        for (const face of faces) {
          const r = face.getBoundingClientRect();
          if (!r.width || !r.height) continue;
          const dx = clientX - r.left - r.width/2, dy = clientY - r.top - r.height/2;
          const len = Math.hypot(dx,dy,r.width);
          face.style.backgroundPositionX = (2 + Math.round(2*dx/len))*25 + '%';
          face.dataset.row = (2 + Math.round(2*dy/len))*20 + '%';
          if (face.style.backgroundPositionY !== '100%') face.style.backgroundPositionY = face.dataset.row;
        }
      });
    }, {passive:true});
    region.addEventListener('pointerleave', reset);
    region.addEventListener('pointercancel', reset);
    document.addEventListener('visibilitychange', reset);
    reduce.addEventListener('change', reset);
    window.addEventListener('melotte-motion',reset);
  }
  let peek = false, closeTimer, openedAt = 0;
  function expand(open) {
    clearTimeout(closeTimer);
    island.classList.toggle('folded', !open);
    fold.setAttribute('aria-expanded', String(open));
    $('panes').inert = !open;
    $('hero-hint').classList.toggle('viewing',open);
    if (!open) peek = false;
    paint();
  }
  island.addEventListener('pointerenter', event => {
    clearTimeout(closeTimer);
    if (event.pointerType === 'touch' || !hover.matches || !island.classList.contains('folded')) return;
    peek = true;
    openedAt = performance.now();
    expand(true);
  });
  island.addEventListener('pointerleave', () => {
    if (peek) closeTimer = setTimeout(() => {
      if (peek && !island.matches(':hover') && !island.querySelector(':focus-visible')) expand(false);
    }, 170);
  });
  $('panes').addEventListener('pointerdown', () => { peek = false; });
  fold.addEventListener('click', event => {
    // When a click generates an immediate hover, the first press opens the island.
    if (peek && event.detail && performance.now() - openedAt < 280) { peek = false; return; }
    expand(island.classList.contains('folded'));
  });
  island.addEventListener('keydown', e => {
    peek = false;
    if (e.key === 'Escape' && !island.classList.contains('folded')) {
      fold.focus({preventScroll:true});
      expand(false);
    }
  });
  const reply = $('chat-reply');
  const tips = [...document.querySelectorAll('[data-tip]')];
  tips.forEach(button => button.addEventListener('click', () => {
    $('chat-ask').textContent = button.textContent;
    $('chat-intro').hidden = true;
    $('answer').hidden = false;
    reply.textContent = button.dataset.tip;
    const link = $('chat-link');
    link.href = button.dataset.url;
    link.textContent = button.dataset.action;
    $('back-tips').focus({preventScroll:true});
  }));
  $('back-tips').addEventListener('click', () => {
    $('answer').hidden = true;
    $('chat-intro').hidden = false;
    tips[0].focus({preventScroll:true});
  });
  // This is a silent interactive preview. It never requests media access.
  const mini = $('mini-player'), cover = $('mini-cover'), keys = $('mini-keys'), full = $('mini-full');
  const state = $('mini-state'), collapse = $('mini-collapse');
  const miniAylbi = $('mini-aylbi');
  miniAylbi.addEventListener('click', () => {
    showKeys(false);
    peek = false;
    showTab(tabs[0]);
    expand(true);
    fold.focus({preventScroll:true});
    island.scrollIntoView({block:'center',behavior:noMotion() ? 'instant' : 'smooth'});
  });
  const examples = [
    {title:'Дорога к перевалу', by:'Полевая запись', length:232},
    {title:'Линия горизонта', by:'Север', length:189},
    {title:'Лунная станция', by:'Полночь', length:264}
  ];
  let song = 0, position = 97, playing = true, holdTimer, leaveTimer, introTimer, hasFull = false;
  const decks = [...document.querySelectorAll('.deck')];
  for (const deck of decks) {
    for (const key of keys.querySelectorAll('button')) {
      const copy = key.cloneNode(true);
      copy.removeAttribute('id');
      deck.querySelector('.transport').appendChild(copy);
    }
    deck.querySelector('input').addEventListener('input', event => {
      position = Number(event.target.value);
      progress();
    });
  }
  const time = seconds => pad(Math.floor(seconds / 60)) + ':' + pad(seconds % 60);
  function progress() {
    const length = examples[song].length;
    for (const deck of decks) {
      const bar = deck.querySelector('input');
      bar.max = length;
      bar.value = position;
      bar.previousElementSibling.textContent = time(position);
      bar.nextElementSibling.textContent = time(length);
      bar.setAttribute('aria-valuetext', time(position) + ' из ' + time(length));
    }
    mini.style.setProperty('--played', (position / length * 360) + 'deg');
  }
  function announce() {
    clearTimeout(introTimer);
    if (noMotion()) return;
    mini.classList.add('starting');
    introTimer = setTimeout(() => mini.classList.remove('starting'),4000);
  }
  window.addEventListener('melotte-motion', () => {
    if (noMotion()) {
      clearTimeout(introTimer);
      mini.classList.remove('starting');
      cancelHold();
    }
  });
  if ('IntersectionObserver' in window) {
    const observer = new IntersectionObserver(entries => {
      if (entries.some(entry => entry.isIntersecting)) {
        observer.disconnect();
        if (!hasFull && !mini.classList.contains('open')) announce();
      }
    }, {threshold:0.65});
    observer.observe(mini.parentElement);
  }
  function cancelHold() {
    clearTimeout(holdTimer);
    cover.classList.remove('armed');
  }
  function showKeys(on) {
    if (hasFull) return;
    clearTimeout(leaveTimer);
    cancelHold();
    mini.classList.toggle('open', on);
    keys.inert = !on;
    miniAylbi.hidden = !on;
    cover.setAttribute('aria-expanded', String(on));
    cover.setAttribute('aria-label', on ? 'Раскрыть полный плеер' : 'Открыть кнопки плеера');
    state.textContent = on ? 'Переключи трек или задержись на обложке' : 'Наведи мышь или нажми на обложку';
  }
  function showFull(on, focus = false) {
    cancelHold();
    clearTimeout(leaveTimer);
    hasFull = on;
    full.hidden = !on;
    mini.hidden = on;
    if (on) {
      state.textContent = 'Нажми на шапку, чтобы свернуть плеер';
      if (focus) collapse.focus({preventScroll:true});
    } else {
      showKeys(false);
      if (focus) cover.focus({preventScroll:true});
    }
  }
  // A stationary pointer can end up over the cover during keyboard scrolling.
  // Only a deliberate pointer movement may resume automatic expansion.
  let byKeyboard = false;
  mini.addEventListener('keydown', () => {byKeyboard = true;cancelHold();});
  collapse.addEventListener('keydown', () => {byKeyboard = true;});
  mini.addEventListener('pointermove', event => {
    if (!byKeyboard || event.pointerType === 'touch' || !hover.matches ||
        (!event.movementX && !event.movementY)) return;
    byKeyboard = false;
    showKeys(true);
    if (cover.matches(':hover')) armCover(event);
  });
  mini.addEventListener('pointerenter', event => {
    if (!byKeyboard && event.pointerType !== 'touch' && hover.matches) showKeys(true);
  });
  mini.addEventListener('pointerleave', () => {
    cancelHold();
    leaveTimer = setTimeout(() => {
      if (!mini.matches(':hover') && !mini.querySelector(':focus-visible')) showKeys(false);
    }, 170);
  });
  function armCover(event) {
    if (byKeyboard || event.pointerType === 'touch' || !hover.matches || !mini.classList.contains('open')) return;
    cancelHold();
    cover.classList.add('armed');
    holdTimer = setTimeout(() => { if (!byKeyboard && cover.matches(':hover')) showFull(true); }, 900);
  }
  cover.addEventListener('pointerenter', armCover);
  cover.addEventListener('pointerleave', cancelHold);
  cover.addEventListener('pointercancel', cancelHold);
  cover.addEventListener('click', event => {
    cancelHold();
    if (!mini.classList.contains('open')) {
      showKeys(true);
      if (event.detail === 0) keys.querySelector('button').focus({preventScroll:true});
    } else showFull(true, event.detail === 0);
  });
  collapse.addEventListener('click', event => showFull(false, event.detail === 0));
  function playback(delta) {
    cancelHold();
    song = (song + delta + examples.length) % examples.length;
    playing = delta ? true : !playing;
    if (delta) {
      position = 0;
      announce();
    }
    const current = examples[song];
    for (const toggle of document.querySelectorAll('[data-transport="0"]')) {
      toggle.setAttribute('aria-label', playing ? 'Пауза' : 'Продолжить');
      toggle.querySelector('path').setAttribute('d', playing ? 'M5 4h5v16H5zm9 0h5v16h-5z' : 'M6 4l14 8-14 8z');
    }
    for (const image of document.querySelectorAll('.playing img,#mini-cover img'))
      image.style.filter = 'hue-rotate(' + (song * 74) + 'deg)';
    for (const label of document.querySelectorAll('.playing b,.intro-title b')) {
      label.textContent = current.title;
      label.nextElementSibling.textContent = current.by;
    }
    if (hasFull || mini.classList.contains('open'))
      state.textContent = (playing ? 'Играет · ' : 'Пауза · ') + current.title;
    mini.classList.toggle('paused', !playing);
    progress();
  }
  for (const button of document.querySelectorAll('[data-transport]'))
    button.addEventListener('click', () => playback(Number(button.dataset.transport)));
  progress();
  setInterval(() => {
    if (document.hidden || noMotion() || !playing || (!hasFull && $('music').hidden && !mini.classList.contains('open'))) return;
    if (++position >= examples[song].length) playback(1);
    else progress();
  }, 1000);
  full.parentElement.addEventListener('keydown', event => {
    if (event.key === 'Escape') {event.preventDefault();showFull(false,true);}
  });
  expand(false);
  paint();
  setInterval(() => { if (end && !document.hidden) paint(); }, 500);
  document.addEventListener('visibilitychange', paint);
})();
