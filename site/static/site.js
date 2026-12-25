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
})();
