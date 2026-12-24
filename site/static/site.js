'use strict';
(() => {
  const $ = id => document.getElementById(id);
  const island = $('island');
  if (!island) return;
  const examples = [...document.querySelectorAll('.work-tabs a')];
  if (examples.length) {
    const preview = $('example-picture');
    const big = $('example-link');
    const motion = $('sheet-motion');
    const reduce = window.matchMedia('(prefers-reduced-motion: reduce)');
    let active = examples[0], paused = reduce.matches;
    const setPicture = () => {
      const animated = active === examples[0];
      const src = active.getAttribute('href') + (animated && paused ? '.png' : '');
      big.href = preview.src = src;
      preview.alt = active.textContent + '. ' + active.dataset.description;
      $('example-description').textContent = active.dataset.description;
      motion.hidden = !animated;
      motion.textContent = paused ? 'Включить анимацию' : 'Пауза';
    };
    // Keep the static HTML usable without JS. With JS, follow both the media setting
    // and the explicit choice to replay the animation.
    big.querySelector('source').remove();
    examples.forEach(example => example.addEventListener('click', event => {
      if (event.ctrlKey || event.shiftKey || event.metaKey || event.altKey || event.button) return;
      event.preventDefault();
      active.removeAttribute('aria-current');
      active = example;
      active.setAttribute('aria-current', 'true');
      setPicture();
    }));
    motion.addEventListener('click', () => { paused = !paused; setPicture(); });
    reduce.addEventListener('change', event => { paused = event.matches; setPicture(); });
    setPicture();
  }
  const tabs = [...document.querySelectorAll('[data-tab]')];
  let total = 25 * 60, left = total, end = 0;
  const pad = n => String(n).padStart(2, '0');
  function paint() {
    const now = new Date();
    if (end) {
      left = Math.max(0, Math.ceil((end - now.getTime()) / 1000));
      if (!left) end = 0;
    }
    const display = pad(Math.floor(left / 60)) + ':' + pad(left % 60);
    $('clock').textContent = island.classList.contains('folded') && left !== total
        ? display : pad(now.getHours()) + ':' + pad(now.getMinutes());
    $('today').textContent = now.toLocaleDateString('ru-RU', {weekday:'short', day:'numeric', month:'short'});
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
  tabs.forEach(b => b.addEventListener('click', () => {
    tabs.forEach(other => {
      other.setAttribute('aria-pressed', String(other === b));
      $(other.dataset.tab).hidden = other !== b;
    });
  }));
  function toggle() {
    const folded = island.classList.toggle('folded');
    $('fold').setAttribute('aria-expanded', String(!folded));
    $('panes').inert = folded;
    paint();
  }
  $('fold').addEventListener('click', toggle);
  island.addEventListener('keydown', e => {
    if (e.key === 'Escape' && !island.classList.contains('folded')) {
      $('fold').focus();
      toggle();
    }
  });
  paint();
  setInterval(() => { if (!document.hidden) paint(); }, 500);
  document.addEventListener('visibilitychange', paint);
})();
