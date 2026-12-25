/* Shared motion preference for the flight, product previews and controls. */
(() => {
  'use strict';
  const root = document.documentElement;
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  const buttons = document.querySelectorAll('[data-ml-motion]');
  const lowData = navigator.connection?.saveData === true;
  let paused = reduced.matches || lowData;
  function apply() {
    root.toggleAttribute('data-ml-still',paused);
    for (const button of buttons) {
      button.hidden = false;
      button.setAttribute('aria-pressed',String(!paused));
      const label = paused ? 'Включить движение' : 'Остановить движение';
      button.title = label;
      button.setAttribute('aria-label',label);
      button.querySelector('span').textContent = label;
    }
    window.dispatchEvent(new Event('melotte-motion'));
  }
  window.MelotteMotion = {get paused() {return paused;}, lowData};
  buttons.forEach(button => button.addEventListener('click', () => { paused = !paused; apply(); }));
  reduced.addEventListener('change', () => { paused = reduced.matches || lowData; apply(); });
  apply();
})();
