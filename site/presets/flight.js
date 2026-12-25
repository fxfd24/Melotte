/* No scroll interception. Only the sky, the planets and the tiny guide move.
   The natural document determines every stop, even after text zoom or reflow. */
(() => {
  'use strict';
  const motion = window.MelotteMotion;
  const sky = document.querySelector('.ml-sky');
  if (!sky || !motion) return;
  const stars = [...sky.querySelectorAll('i')];
  const worlds = [...document.querySelectorAll('[data-ml-world]')].map(node => ({
    node, body:node.querySelector('.ml-body'), surface:node.querySelector('.ml-surface'),
    moon:node.querySelector('.ml-moon'), preset:JSON.parse(node.dataset.material),
    origin:node.hasAttribute('data-ml-origin')
  }));
  const rail = document.querySelector('.ml-route');
  const stops = [...(rail?.querySelectorAll('a') || [])].map(link => ({
    link, node:document.getElementById(link.hash.slice(1))
  })).filter(item => item.node);
  const clamp = (x,lo=0,hi=1) => Math.min(hi,Math.max(lo,x));
  const compact = matchMedia('(max-width: 800px)');
  const canvas = document.createElement('canvas');
  canvas.className = 'ml-planet';
  canvas.setAttribute('aria-hidden','true');
  // One worker, one request in flight. Drop outdated positions rather than
  // queueing a GPU draw for every wheel event. file:// uses the exported frame.
  const workerURL = new URL('surface.worker.js',document.currentScript.src);
  let worker,bitmap,active,lastDraw,requestId=0,pending=null,busy=false;
  let ready = false, idleTimer;
  // A full-resolution poster is already in place. Warm up graphics only
  // after scrolling stops so a cold graphics driver cannot delay the first swipe.
  function warmUp() {
    clearTimeout(idleTimer);
    if (ready || !gpuOK || motion.paused || compact.matches || document.hidden) return;
    idleTimer=setTimeout(() => {
      ready = true;
      request();
    },900);
  }
  let gpuOK = !!(window.Worker && window.OffscreenCanvas) &&
    /^https?:$/.test(location.protocol) && !motion.lowData;
  let height, y, limit, raf, last, visibleStop, needsLayout = true, cold = true;
  function poster() {
    pending = null;
    if (active) {
      active.surface.classList.remove('ml-live');
      canvas.remove();
      active = null;
      requestId++;
    }
  }
  function stopRenderer() {
    poster();
    worker?.terminate();
    worker = null;
    busy = false;
  }
  function fallback() {
    gpuOK = false;
    stopRenderer();
  }
  function submit() {
    if (busy || !pending || document.hidden || !active) return;
    busy = true;
    const message = pending;
    pending = null;
    worker.postMessage(message);
  }
  function onFrame({data}) {
    busy = false;
    if (!data.bitmap) {fallback();return;}
    if (active && !document.hidden && !motion.paused && data.requestId===requestId) {
      if (canvas.width!==data.bitmap.width) canvas.width = data.bitmap.width;
      if (canvas.height!==data.bitmap.height) canvas.height = data.bitmap.height;
      bitmap.transferFromImageBitmap(data.bitmap);
      active.surface.classList.add('ml-live');
    } else data.bitmap.close();
    submit();
  }
  function renderSurface(world,travel) {
    if (!ready || !gpuOK || !world || compact.matches || motion.paused || document.hidden) {
      if (motion.paused || compact.matches) stopRenderer();
      else poster();
      return;
    }
    if (active === world && Math.abs(travel-lastDraw)<.0025) return;
    try {
      if (!worker) {
        bitmap = canvas.getContext('bitmaprenderer');
        if (!bitmap) {fallback();return;}
        worker = new Worker(workerURL);
        worker.onmessage = onFrame;
        worker.onerror = fallback;
      }
      if (active !== world) {
        poster();
        world.surface.append(canvas);
        active = world;
      }
      const w = Math.ceil(clamp(world.width*devicePixelRatio,480,1344)/8)*8;
      pending = {preset:world.preset,travel,w,requestId};
      lastDraw = travel;
      submit();
    } catch {fallback();}
  }

  function measure() {
    const top = scrollY;
    height = Math.max(1,innerHeight);
    limit = Math.max(1,document.documentElement.scrollHeight-height);
    for (const world of worlds) {
      const rect = world.node.getBoundingClientRect();
      world.width = rect.width;
      world.mid = rect.top+top+rect.height*.5;
    }
    for (const stop of stops) stop.y = stop.node.getBoundingClientRect().top+top;
    needsLayout = false;
  }
  function navigate(pos) {
    if (!rail) return;
    const current = stops.reduce((prev,stop) => stop.y <= pos+height*.42 ? stop : prev,stops[0]);
    if (visibleStop !== current) {
      visibleStop?.link.removeAttribute('aria-current');
      current?.link.setAttribute('aria-current','location');
      visibleStop = current;
    }
    rail.style.setProperty('--ml-progress',clamp(pos / limit).toFixed(4));
  }
  function draw(time) {
    raf = 0;
    if (document.hidden) return;
    if (needsLayout) measure();
    const pos = clamp(scrollY,0,limit);
    const dt = clamp(time-(last || time-17),1,64);
    last = time;
    const immediate = cold || motion.paused || Math.abs(pos-y)>height*1.35;
    y = immediate ? pos : y+(pos-y)*(1-Math.exp(-dt/105));
    cold = false;
    if (Math.abs(pos-y)<.18) y=pos;
    navigate(pos);
    if (motion.paused) {
      for (const star of stars) star.style.removeProperty('transform');
      for (const world of worlds) {
        world.body.style.removeProperty('transform');
        world.moon?.style.removeProperty('transform');
      }
      poster();
      return;
    }
    for (let i=0;i<stars.length;i++) {
      const depth = [.046,.127,.258][i];
      const size = [512,720,960][i];
      // Repeating star tiles travel at different speeds, with no huge bitmaps.
      const offset = (y*depth)%size;
      stars[i].style.transform = 'translate3d('+(.032*size*Math.sin(y*.00093+i)).toFixed(2)+'px,'+
        (-offset).toFixed(2)+'px,0)';
    }
    let focus = null, nearest = .8, focusTravel;
    for (const world of worlds) {
      const delta = world.origin ? y : y+height*.5-world.mid;
      const travel = clamp(delta/height,-1,1);
      const distance = Math.abs(delta)/height;
      if (distance>1.8) continue;
      const depth = compact.matches ? .48 : 1;
      const z = travel*128*depth;
      const drift = -travel*world.width*.055*depth;
      world.body.style.transform = 'translate3d('+drift.toFixed(2)+'px,'+
        (travel*height*.18*depth).toFixed(2)+'px,'+z.toFixed(2)+'px)';
      if (world.moon) {
        const a = travel*1.04 + .36;
        world.moon.style.transform = 'translate3d('+((Math.cos(a)-1)*world.width*.25).toFixed(2)+'px,'+
          (Math.sin(a)*world.width*.115).toFixed(2)+'px,'+(Math.sin(a)*70).toFixed(2)+'px)';
      }
      if (distance<nearest && world.node.dataset.quality !== 'poster') {
        nearest = distance;
        focus = world;
        focusTravel = travel;
      }
    }
    renderSurface(focus,focusTravel);
    if (pos !== y) request();
  }
  function request() {
    if (!raf && !document.hidden) raf = requestAnimationFrame(draw);
  }
  function invalidate() {
    cold = true;
    needsLayout = true;
    warmUp();
    lastDraw = NaN;
    request();
  }
  addEventListener('scroll',() => {warmUp();request();},{passive:true});
  addEventListener('resize',invalidate,{passive:true});
  addEventListener('pageshow',invalidate);
  addEventListener('melotte-motion',invalidate);
  if ('ResizeObserver' in window) {
    const observer = new ResizeObserver(invalidate);
    observer.observe(document.body);
    for (const w of worlds) observer.observe(w.node);
  }
  document.addEventListener('visibilitychange',() => {
    if (document.hidden) {
      clearTimeout(idleTimer);
      cancelAnimationFrame(raf);
      raf = 0;
    } else invalidate();
  });
  addEventListener('pagehide',e=>{
    if (!e.persisted) stopRenderer();
  });
  invalidate();
})();
