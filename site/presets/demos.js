/* Deterministic storyboards. Seeking sets exactly the same state as playing.
   The pointer is a drawing in an inert example, never a system pointer. */
(() => {
  'use strict';
  const motion = window.MelotteMotion;
  const clips = [...document.querySelectorAll('[data-ml-demo]')];
  if (!motion || !clips.length) return;
  const clamp = x => Math.max(0,Math.min(1,x));
  const between = (t,a,b) => clamp((t-a)/(b-a));
  function ease(t,a,b) {
    const x = between(t,a,b);
    return x*x*x*(x*(6*x-15)+10);
  }
  const mix = (a,b,f) => a+(b-a)*f;
  const em = n => n.toFixed(3)+'em';
  const label = (el,s) => {if (el.textContent !== s) el.textContent = s;};
  const focus = (el,on) => el.classList.toggle('ml-focus',on);
  function path(frames,t) {
    for(let i=1;i<frames.length;i++) {
      const [end,x,y,arc=0] = frames[i];
      if(t>end) continue;
      const [start,u,v] = frames[i-1];
      const f = ease(t,start,end);
      return [mix(u,x,f),mix(v,y,f)-4*arc*f*(1-f)];
    }
    return frames[frames.length-1].slice(1,3);
  }

  function pointer(root) {
    const el = root.querySelector('.ml-pointer');
    const shape = el.querySelector('polygon');
    const face = root.querySelector('.ml-face');
    const arrow = [[0,0],[6.5,2.7],[16.7,7.2],[10.2,9],[13.2,15],[10.3,16.3],
      [7.3,10.6],[4.4,16.4],[2.5,9.3]];
    let lastShape;
    return function draw(x,y,form,opacity,pressed,originX,originY,ring=true) {
      el.style.opacity = opacity;
      el.style.transform = 'translate3d('+em(x)+','+em(y)+',0)';
      el.style.setProperty('--ripple',pressed>0?(1-pressed)*.87:0);
      el.style.setProperty('--ring-size',.18+pressed*1.15);
      face.style.setProperty('--halo',ring?1-opacity*.92:1);
      const len = Math.hypot(x-originX,y-originY,2);
      face.style.setProperty('--look-x',em(.18*(x-originX)/len));
      face.style.setProperty('--look-y',em(.125*(y-originY)/len));
      if (form===lastShape) return;
      lastShape=form;
      const pts = arrow.map(([u,v],i) => {
        const a = i*Math.PI*2/arrow.length - 2.45;
        return mix(17*Math.cos(a),u,form).toFixed(2)+','+mix(6*Math.sin(a)-4*Math.cos(a),v,form).toFixed(2);
      });
      shape.setAttribute('points',pts.join(' '));
      shape.style.fillOpacity = form;
    };
  }
  function draft(root) {
    const q = key => root.querySelector(key);
    const card = q('.ml-agent'), review = q('.ml-check'), phase = q('.ml-agent small');
    const chat = q('.ml-chat'), message = q('.ml-textbox span'), rim=q('.ml-rim');
    const script = message.textContent;
    const draw = pointer(root);
    const coords = [[0,5.08,3.90],[1600,5.08,3.90],[2650,13,9,1.8],
      [3880,13,24.5,-1.7],[4510,13,24.5],[6630,31,24.5,.78],
      [6760,31,24.5],[7310,5.08,3.90,2.1]];
    return t => {
      const finish = ease(t,7000,7730);
      const grant = ease(t,260,1160);
      const ring = ease(t,1150,1590)*(1-ease(t,7170,7450));
      const [x,y] = path(coords,t);
      draw(x,y,ease(t,1490,2100)*(1-ease(t,6620,7270)),ring,between(t,3890,4550),5.08,3.90);
      card.style.height = em(4.7+14.25*finish);
      card.style.transform = 'translate('+em(4.67*finish)+','+em(1.7*finish)+')';
      review.style.opacity = finish;
      review.style.transform = 'translateY('+em(.92*(1-finish))+')';
      rim.style.opacity=grant*(1-finish);
      label(phase,t<1150?'Доступ к окну':t<4080?'Смотрю на окно':t<6800?'Ввожу текст':'Жду подтверждения');
      label(message,script.slice(0,Math.floor(script.length*between(t,4330,6470))));
      chat.style.opacity=1-.28*finish;
      chat.style.transform='translate('+em(-3.05*(1-grant))+','+em(-.57*(1-grant))+')';
      focus(q('.ml-textbox'),t>=3890 && t<7030);
    };
  }
  function layout(root) {
    const box=root.querySelector('.ml-resize'),bar=box.querySelector('.ml-bar'),grip=box.querySelector('.ml-handle');
    const draw=pointer(root);
    const coords=[[0,34.4,20.6],[1550,22.9,8.85,3.8],[1750,22.9,8.85],
      [3750,14.12,4.8,.56],[4200,14.12,4.8],[5420,26.24,23.54,1.3],
      [5620,26.24,23.54],[7170,35.28,26.81],[7700,35.28,26.81],[8250,36.9,27.7]];
    return t=>{
      const moving=ease(t,1750,3750),resize=ease(t,5620,7170);
      const left = 12.2-moving*8.78, top=6.5-moving*4.05-2.24*moving*(1-moving);
      box.style.transform='translate('+em(left-3.42)+','+em(top-2.45)+')';
      box.style.width=em(23.66+resize*9.04);
      box.style.height=em(21.63+resize*3.27);
      focus(bar,t>1350 && t<3930);
      grip.style.color=t>5180 && t<7500?'#99ffff':'';
      const [x,y]=path(coords,t);
      draw(x,y,1,1-ease(t,7870,8460),t<4100?between(t,1600,2240):between(t,5400,6020),
           left+3.1,top+2.35,false);
    };
  }

  function tour(root) {
    const box=root.querySelector('.ml-coach'),heading=box.querySelector('strong');
    const number=box.querySelector('small span'),detail=box.querySelector(':scope > span');
    const escape=root.querySelector('.ml-escape');
    const targets=['.ml-input','.ml-model','.ml-tasks'].map(name=>root.querySelector(name));
    const hints=[
      ['С чего начнём?', 'Задай вопрос или попроси настроить островок.'],
      ['Модель для чата','Нажми на название, чтобы выбрать модель для твоего ПК.'],
      ['Действия в окне','Для работы в приложении включи «Действия».']
    ];
    const coords=[[0,8.26,4.1],[930,8.26,4.1],[1740,6.1,12.85,1.4],[2450,19.28,21.83],
      [3660,19.28,21.83],[4620,14.55,25.25,-.52],[6120,14.55,25.25],
      [7120,22.82,25.25,.63],[8650,22.82,25.25],[9460,33.96,15,2.4],[10210,8.26,4.1,2.5]];
    const draw=pointer(root);
    return t=>{
      const i=t<4080?0:t<6500?1:2;
      label(number,(i+1)+' / 6');
      label(heading,hints[i][0]);
      label(detail,hints[i][1]);
      const show=ease(t,450,1030)*(1-ease(t,9320,9910));
      box.style.opacity=show;
      box.style.transform='translateY('+em(.8*(1-show))+')';
      escape.style.opacity=ease(t,8760,9010)*(1-ease(t,9550,9970));
      targets.forEach((target,n)=>focus(target,n===i && t>[1950,4270,6730][i] && t<9270));
      const [x,y]=path(coords,t);
      draw(x,y,ease(t,910,1450)*(1-ease(t,9710,10200)),ease(t,410,950)*(1-ease(t,10120,10470)),0,8.26,4.1);
    };
  }
  const clock = t => Math.floor(t/60000)+':'+String(Math.floor(t/1000)%60).padStart(2,'0');
  const scenes={draft,layout,tour};
  const items = new Map();
  let active=null, modal=null, raf=0, last;
  function paint(item,time,force=false) {
    item.time=time;
    item.render(time);
    const step = item.data.steps.reduce((p,n)=>time>=n[0]?n:p);
    const stamp = clock(time);
    if(force || item.step!==step || stamp!==item.stamp) {
      item.stamp=stamp;
      item.step=step;
      label(item.caption,step[1]);
      label(item.timer,stamp+' / '+clock(item.data.duration));
      item.range.setAttribute('aria-valuetext',stamp+' · '+step[1]);
    }
    const tick=Math.round(time/50)*50;
    if(force || tick!==item.tick) {
      item.range.value=tick;
      item.range.style.setProperty('--ml-pct',100*tick/item.data.duration+'%');
      item.tick=tick;
    }
  }
  function status(item) {
    const on=active===item;
    const caption = on?'Пауза':item.state==='ended'?'Повторить пример':
      item.state==='fresh'?'Смотреть пример':'Продолжить';
    item.toggle.toggleAttribute('data-playing',on);
    item.toggle.setAttribute('aria-label',caption);
    item.toggle.title=caption;
    item.root.dataset.playback=on?'playing':item.state;
  }
  function pause(user=false) {
    cancelAnimationFrame(raf);
    const item=active;
    active=null;
    last=0;
    if(item) {
      if(user) item.state='paused';
      status(item);
    }
  }
  function tick(now) {
    const item=active;
    if (!item || document.hidden) {pause();return;}
    const next=Math.min(item.data.duration,item.time+(last?Math.min(now-last,95):0));
    last=now;
    paint(item,next);
    if(next>=item.data.duration) {
      item.state='ended';
      pause();
      return;
    }
    raf=requestAnimationFrame(tick);
  }
  function play(item,fromStart=false) {
    if (active && active!==item) pause(true);
    if (fromStart || item.state==='fresh' || item.time>=item.data.duration) paint(item,0,true);
    if (active===item) return;
    item.state='ready';
    active=item;
    last=0;
    status(item);
    raf=requestAnimationFrame(tick);
  }
  function choose() {
    if (document.hidden) {pause();return;}
    if (modal) return;
    if(active && active.ratio>=.26) return;
    if(active) pause();
    if(motion.paused) return;
    let choice=null;
    for (const item of items.values()) {
      if ((item.state==='fresh'||item.state==='ready') && item.ratio>=.48 &&
          (!choice || choice.ratio<item.ratio)) choice=item;
    }
    if(choice) play(choice);
  }
  const observer='IntersectionObserver' in window ? new IntersectionObserver(changes=>{
    for(const entry of changes) {
      const area=entry.boundingClientRect.height;
      const ratio=entry.intersectionRect.height/Math.max(1,Math.min(innerHeight,area));
      items.get(entry.target).ratio=ratio;
    }
    choose();
  },{threshold:Array.from({length:41},(_,i)=>i/40)}) : null;

  function enlarge(item) {
    if(modal) {modal.close();return;}
    if(active && active!==item) pause();
    const dialog=document.createElement('dialog');
    const slot=document.createElement('div');
    slot.style.height=item.root.getBoundingClientRect().height+'px';
    slot.setAttribute('aria-hidden','true');
    dialog.className='ml-dialog';
    dialog.setAttribute('aria-label',item.data.title);
    item.root.replaceWith(slot);
    dialog.append(item.root);
    document.body.append(dialog);
    modal=dialog;
    item.size.toggleAttribute('data-open',true);
    item.size.setAttribute('aria-label','Закрыть увеличенный пример');
    item.size.title='Закрыть';
    dialog.addEventListener('close',()=>{
      slot.replaceWith(item.root);
      dialog.remove();
      modal=null;
      item.size.removeAttribute('data-open');
      item.size.setAttribute('aria-label','Увеличить пример');
      item.size.title='Увеличить';
      item.size.focus({preventScroll:true});
      if(!observer) item.ratio=1;
      choose();
    },{once:true});
    dialog.addEventListener('click',e=>{
      if(e.target!==dialog) return;
      const r=dialog.getBoundingClientRect();
      if(e.clientX<r.left || e.clientY<r.top || e.clientX>r.right || e.clientY>r.bottom) dialog.close();
    });
    dialog.showModal();
    item.size.focus({preventScroll:true});
  }
  for(const root of clips) {
    const data=JSON.parse(root.dataset.clip);
    const q=name=>root.querySelector(name);
    const item={
      root,data,render:scenes[root.dataset.mlDemo](root),caption:q('.ml-stage span'),timer:q('.ml-time'),
      range:q('input'),toggle:q('.ml-toggle'),size:q('.ml-enlarge'),state:'fresh',ratio:0
    };
    items.set(q('.ml-frame'),item);
    item.toggle.addEventListener('click',()=>active===item?pause(true):play(item));
    q('.ml-replay').addEventListener('click',()=>play(item,true));
    item.range.addEventListener('input',()=>{
      pause(true);
      item.state='paused';
      paint(item,Number(item.range.value),true);
      status(item);
    });
    if (typeof HTMLDialogElement==='undefined' || !HTMLDialogElement.prototype.showModal) item.size.hidden=true;
    else item.size.addEventListener('click',()=>enlarge(item));
    paint(item,data.poster,true);
    status(item);
    root.classList.add('ml-ready');
    q('.ml-buttons').hidden=false;
    observer?.observe(q('.ml-frame'));
  }
  addEventListener('melotte-motion',()=>{
    if(motion.paused) pause();
    else choose();
  });
  document.addEventListener('visibilitychange',()=>{
    if(document.hidden) pause();
    else choose();
  });
  addEventListener('pagehide',()=>pause());
  addEventListener('pageshow',choose);
})();
