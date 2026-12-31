'use strict';
const $=id=>document.getElementById(id);
const db=JSON.parse($('data').textContent);
$('data').remove();
const {groups,frames,scenes,spreads,rotation}=db;
const ids=Object.keys(scenes);
const cycles={'chat-home':rotation};
const lastShot=new Map();
const reduced=matchMedia('(prefers-reduced-motion: reduce)');
const drawerMode=matchMedia('(max-width: 1030px)');
const allGroups=Object.fromEntries(groups.map(g=>[g.key,g]));
const signs={
 home:'M3 10 12 3 21 10V20H15V14H9V20H3Z',
 grid:'M3 3H10V10H3Z M14 3H21V10H14Z M3 14H10V21H3Z M14 14H21V21H14Z',
 island:'M7 6H17A6 6 0 0 1 17 18H7A6 6 0 0 1 7 6Z M16 12h.2M12 12h.2M8 12h.2',
 music:'M9 17V5L20 3V15 M9 9L20 7 M9 17A3.5 3 0 1 1 2 17 3.5 3 0 1 1 9 17 M20 15A3.5 3 0 1 1 13 15 3.5 3 0 1 1 20 15',
 bell:'M5 10a7 7 0 1 1 14 0c0 3 0 4 2 7H3c2-3 2-4 2-7 M10 20q2 3 4 0',
 chat:'M21 13a5 5 0 0 1-5 5h-6l-6 3 1-5a5 5 0 0 1-2-4V9a5 5 0 0 1 5-5h8a5 5 0 0 1 5 5z M8 10h8 M8 13h5',
 pointer:'M3 4L20 11 13 14 10 21Z M17 4v2 M20 7h2 M14 2l1 1',
 cursor:'M4 3L21 11 14 14 11 21Z M14 14 21 21',
 spark:'M10 3Q10 12 2 12Q10 12 10 21Q10 12 18 12Q10 12 10 3Z M19 2V8M16 5H22',
 gear:'M10 2h4l1 3 3 1 2-.4 2 3.4-2 2v3l2 2-2 3.4-3-1-2 1L14 22H10L9 19l-2-1-3 1-2-3.5 2-2V11L2 9l2-3.4 3 .6L9 5Z M15.5 12a3.5 3.5 0 1 1-7 0 3.5 3.5 0 1 1 7 0',
 models:'M7 5h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2 M9 9h6v6H9z M9 2v3M15 2v3M9 19v3M15 19v3M2 9h3M2 15h3M19 9h3M19 15h3',
 bolt:'M13 2 4 14h7l-1 8 10-13h-7Z', shield:'M12 2l8 3v6q0 7-8 11-8-4-8-11V5Z M8.5 11.5l2.5 2.5 4.5-5',
 download:'M12 3v12 M7 10l5 5 5-5 M4 15v4a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-4',
 leaf:'M4 13Q4 5 20 3Q22 19 11 19 4 19 4 13Z M3 21l12-12',
 monitor:'M4 4h16a1 1 0 0 1 1 1v11H3V5a1 1 0 0 1 1-1zM8 20h8M12 16v4',
 menu:'M3 6h18 M3 12h18 M3 18h18',search:'M18 10.5A7.5 7.5 0 1 1 3 10.5a7.5 7.5 0 0 1 15 0M16 16l5 5',
 close:'M6 6l12 12 M18 6 6 18',right:'M9 5l7 7-7 7',left:'M15 5l-7 7 7 7',
 play:'M7 4l13 8-13 8Z',pause:'M8 5v14 M16 5v14',expand:'M4 10V4h6M14 4h6v6M20 14v6h-6M10 20H4v-6',
 arrow:'M4 12h16M14 6l6 6-6 6',back:'M20 12H4M10 6l-6 6 6 6',
 stack:'M3 7l9-4 9 4-9 4ZM3 12l9 4 9-4M3 17l9 4 9-4',
 eye:'M2 12Q12 -3 22 12Q12 27 2 12 M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0',
 plus:'M4 12h16M12 4v16',minus:'M4 12h16',restart:'M3 11a9 9 0 1 1 2 7 M3 5v6h6',
};
const icon=(key,s=20)=>'<svg width="'+s+'" height="'+s+'" aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round"><path d="'+signs[key]+'"/></svg>';
const esc=s=>String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const two=n=>String(n).padStart(2,'0');
const unit=n=>n%100>=11&&n%100<=14?'состояний':n%10===1?'состояние':[2,3,4].includes(n%10)?'состояния':'состояний';
const cache=new Map();
function source(key){
 if(cache.has(key))return cache.get(key);
 const film=key==='movie'||key==='hintsMovie';
 const encoded=film?db[key]:frames[key].src;
 let bytes;
 if(Uint8Array.fromBase64)bytes=Uint8Array.fromBase64(encoded);
 else{
  const bin=atob(encoded);bytes=new Uint8Array(bin.length);
  for(let i=0;i<bin.length;i++)bytes[i]=bin.charCodeAt(i);
 }
 const url=URL.createObjectURL(new Blob([bytes],{type:film?'video/mp4':'image/png'}));
 cache.set(key,url);
 return url;
}
function image(key,alt='',loading='lazy'){
 const f=frames[key];
 return '<img decoding="async" loading="'+loading+'" width="'+f.w+'" height="'+f.h+'" alt="'+esc(alt)+'" src="'+source(key)+'" draggable="false">';
}
const screen=$('content'), query=$('query'), modal=$('modal');
let route='',lastPage='overview',activeShot='',activeTimer,paused=false,showSpots=false,searchResults=[],fromSearch=false;
const memory=new Map();
const normalize=s=>s.toLocaleLowerCase('ru').replace(/ё/g,'е').replace(/[^a-zа-я0-9]+/g,' ').trim();
const index=Object.fromEntries(ids.map(k=>{
 const s=scenes[k],g=allGroups[s.group];
 return [k,normalize([s.title,g.title,s.path,s.note,spreads[s.spread].title].join(' '))];
}));
function navItem(hash,i,title,n=''){
 return '<a href="#'+hash+'" data-page="'+hash+'">'+icon(i,19)+'<span>'+esc(title)+'</span>'+(n?'<small>'+n+'</small>':'')+'</a>';
}
function setup(){
 document.querySelectorAll('[data-i]').forEach(el=>el.innerHTML=icon(el.dataset.i));
 $('pdf').hidden=!/^https?:$/.test(location.protocol);
 const labels={0:'Островок',4:'Айлби',8:'Настройки'};
 $('nav').innerHTML=navItem('overview','home','Обзор')+navItem('all','stack','Все экраны',ids.length)+
 groups.map((g,i)=>(labels[i]?'<div class="section-label">'+labels[i]+'</div>':'')+
 navItem('group-'+g.key,g.icon,g.key==='settings'?'Вид и поведение':g.key==='island'?'Свёрнутый вид':g.title,g.ids.length)).join('');
}
function menuOpen(show){
 const visible=drawerMode.matches&&show;
 document.body.classList.toggle('drawer',visible);
 $('sections').inert=drawerMode.matches&&!visible;
 screen.inert=visible;
 if(visible)hold();
 else if(route==='chat-home')schedule();
 $('mask').hidden=!visible;
 $('hamburger').setAttribute('aria-expanded',String(visible));
 if(visible)($('nav').querySelector('[aria-current]')||$('nav').querySelector('a'))?.focus();
}
function menuCurrent(path){
 for(const a of $('nav').querySelectorAll('a')){
  if(a.dataset.page===path){
   a.setAttribute('aria-current','page');
   if(!drawerMode.matches)a.scrollIntoView({block:'nearest'});
  }else a.removeAttribute('aria-current');
 }
}
function tile(key){
 const s=scenes[key], f=frames[key];
 const type=f.h<180?'strip':f.w<450&&f.h>420?'portrait':'land';
 return '<a href="#'+key+'" class="tile '+type+'" style="--scale:'+Math.min(490,f.w*1.6)+'px"><div class="thumb">'+image(key)+'</div><div class="tile-foot"><span>'+esc(s.title)+'</span>'+icon('right',17)+'</div></a>';
}
function overview(){
 const heading=(n,title,ref)=>'<a class="open-title" href="#'+ref+'"><b>'+n+'</b><h2>'+title+'</h2>'+icon('arrow',21)+'</a>';
 const fullCard=(key,num,title,note)=>'<article class="spot">'+heading(num,title,key)+'<p>'+note+'</p><a class="hero-shot" href="#'+key+'" aria-label="Открыть '+title[0].toLowerCase()+title.slice(1)+'">'+image(key,'','eager')+'</a></article>';
 const small=key=>'<a href="#'+key+'" aria-label="'+esc(scenes[key].title)+'">'+image(key,'','eager')+'</a>';
 return '<section class="summary"><div class="topline"><h1>Как устроена Атлейра</h1><a class="more" href="#all">Все экраны '+icon('arrow',18)+'</a></div>'+
 '<div class="hero"><article class="spot">'+heading('01','Островок','group-island')+'<p>Айлби всегда под рукой.</p>'+
 '<div class="miniatures"><div class="mini-pair">'+small('clock-face')+small('weather-sun')+'</div>'+small('track-controls')+small('player-live')+'</div></article>'+
 fullCard('chat-home','02','Чат с Айлби','Посмотри, как меняются подсказки.')+
 fullCard('pref-Home','03','Настройки','Всё меняется в том же окне.')+'</div>'+
 '<div class="summary-note">'+icon('cursor',18)+'<span>Выбери экран и попробуй переходы. Это демонстрация на тестовых данных.</span></div></section>';
}
function listing(group){
 let out='<div class="topline"><div><h1>'+esc(group?group.title:'Все экраны')+'</h1><p class="lead">'+
 (group?esc(group.intro):groups.length+' разделов · '+ids.length+' '+unit(ids.length))+'</p></div></div>';
 for(const spread of spreads){
  if(group&&spread.group!==group.key)continue;
  const g=allGroups[spread.group];
  out+='<section class="shelf"><div class="shelf-head"><h2>'+esc(spread.title)+'</h2>'+
   (group?'':'<a class="more" href="#group-'+g.key+'">'+esc(g.title)+icon('right',15)+'</a>')+
   '</div><div class="tiles c'+spread.ids.length+'">'+spread.ids.map(tile).join('')+'</div></section>';
 }
 return out;
}
function search(){
 const term=query.value.trim(), words=normalize(term).split(' ').filter(Boolean);
 $('clear').hidden=!term;
 if(!term){if(!query.value)show();else exitSearch();return;}
 if(document.body.classList.contains('drawer'))menuOpen(false);
 hold();
 const all=ids.filter(k=>words.length&&words.every(word=>index[k].includes(word)));
 searchResults=all;
 menuCurrent('search');
 const message=all.length?all.length+' '+unit(all.length):'Ничего не найдено';
 $('speak').textContent=message;
 screen.innerHTML='<div class="topline"><h1>'+message+'</h1><button class="tool" id="cancelSearch">Сбросить</button></div>'+
  (all.length?'<div class="tiles results">'+all.map(tile).join('')+'</div>':'<p class="lead">Попробуй «таймер», «погода» или «модели».</p>');
 $('cancelSearch').onclick=exitSearch;
 window.scrollTo(0,0);
}
function exitSearch(){
 query.value='';$('clear').hidden=true;
 searchResults=[];fromSearch=false;show();query.focus();
}
function linksFor(key){
 const f=frames[key];
 return f.links.map(([to,name,x,y,w,h])=>{
  const title=scenes[to].title;
  const label=esc(name==='Другие подсказки'||name.split(' · ').includes(title)?name:name+' · '+title);
  const rotate=(name==='Другие подсказки'||name==='Новый чат')&&Object.hasOwn(cycles,route);
  const attr=(db.suggestions.includes(name)?'data-hint ':'')+'class="hot" aria-label="'+label+'" title="'+label+'" style="left:'+x+'%;top:'+y+'%;width:'+w+'%;height:'+h+'%"';
  return rotate?'<button data-rotate '+attr+'></button>':'<a href="#'+to+'" '+attr+'></a>';
 }).join('');
}
function detail(k){
 const s=scenes[k],g=allGroups[s.group],f=frames[k];
 const i=ids.indexOf(k), prev=i?ids[i-1]:ids.at(-1), next=i+1<ids.length?ids[i+1]:ids[0];
 const cycle=cycles[k];
 if(cycle){
  const first=cycle.indexOf(lastShot.get(k));
  activeShot=first<0?k:cycle[(first+3)%cycle.length];
 }else activeShot=k;
 const scale=f.h<180?2:f.w>500?1.14:1.04;
 const size='--native:'+(f.w*scale)+'px;--ratio:'+(f.w/f.h);
 const play=k==='chat-home'&&!reduced.matches?'<button class="tool" aria-pressed="'+paused+'" id="pauseHint" title="Смена подсказок">'+
     icon(paused?'play':'pause',18)+(paused?'Продолжить':'Пауза')+'</button>':'';
 const tabs=g.ids.map(id=>'<a href="#'+id+'" '+(id===k?'aria-current="page"':'')+'>'+esc(scenes[id].title)+'</a>').join('');
 const back=fromSearch&&searchResults.includes(k)?'<button id="resultsBack" class="more">'+icon('back',17)+'К результатам</button>':
 '<a class="more" href="#group-'+g.key+'">'+icon('back',17)+esc(g.title)+'</a>';
 return '<div class="detail"><div class="crumbs">'+back+'<div class="arrows">'+
  '<a href="#'+prev+'" class="icon" title="Предыдущий экран (←)" aria-label="Предыдущий экран">'+icon('left')+'</a>'+
  '<span>'+two(i+1)+' / '+ids.length+'</span><a href="#'+next+'" class="icon" title="Следующий экран (→)" aria-label="Следующий экран">'+icon('right')+'</a></div></div>'+
  '<div class="viewer"><section class="canvas" aria-label="Демонстрация экрана">'+
  '<div id="frame" class="frame'+(showSpots?' trace':'')+'" style="'+size+'">'+image(activeShot,s.title,'eager')+
  '<div id="spots">'+linksFor(activeShot)+'</div></div>'+
  '<div class="canvas-tools">'+play+(f.links.length?'<button class="tool" id="reveal" aria-pressed="'+showSpots+'" title="Подсветить кнопки, по которым можно перейти">'+icon('cursor',17)+'Переходы</button>':'')+
  '<button class="tool" id="zoom" aria-label="Увеличить экран">'+icon('expand',17)+'Крупнее</button></div></section>'+
  '<section class="info"><div class="eyebrow">'+esc(spreads[s.spread].title)+'</div><h1>'+esc(s.title)+'</h1><p>'+esc(s.note)+'</p>'+
  (cycle?'<a class="more hint-list" href="#group-hints">Все подсказки '+icon('arrow',17)+'</a>':'')+
  '<div class="way"><h2>Как открыть</h2><p>'+esc(s.path)+'</p></div>'+
  '<div class="way"><h2>Управление</h2><p>'+esc(s.back)+'</p></div>'+
  '<a href="#'+next+'" class="next"><span><small>Дальше</small>'+esc(scenes[next].title)+'</span>'+icon('arrow',21)+'</a></section></div>'+
  '<section class="in-group"><h2>В разделе</h2><nav aria-label="Другие экраны раздела">'+tabs+'</nav></section></div>';
}
let changingRow=null, changeRequest=0;
function hold(){
 clearTimeout(activeTimer);
 changeRequest++;
 if(changingRow){
  changingRow.remove();
  changingRow=null;
 }
}
function schedule(){
 clearTimeout(activeTimer);
 if(route!=='chat-home'||document.hidden||paused||reduced.matches||modal.open||query.value||!$('frame')||document.body.classList.contains('drawer'))return;
 activeTimer=setTimeout(()=>moveCards(true),7000);
}
function held(){
 const f=$('frame');
 return !f||f.contains(document.activeElement)||f.querySelector('[data-hint]:hover,[data-rotate]:hover')||
  query.matches(':focus')||modal.open||document.hidden||document.body.classList.contains('drawer');
}
function moveCards(auto,focusIndex=-1){
 hold();
 const frame=$('frame'),cycle=cycles[route];
 if(!frame||!cycle||(auto&&route!=='chat-home'))return;
 if(auto&&held()){schedule();return;}
 const index=(cycle.indexOf(activeShot)+(auto?1:3))%cycle.length;
 const next=cycle[index], request=changeRequest, img=frame.querySelector('img');
 const ready=new Image();
 ready.onload=()=>{
  function valid(){
   if(request!==changeRequest||frame!==$('frame'))return false;
   if(auto&&(held()||reduced.matches||paused)){hold();schedule();return false;}
   return true;
  }
  function swap(){
   if(!valid())return;
   img.src=source(next);activeShot=next;
   $('spots').innerHTML=linksFor(next);
   if(focusIndex>=0)$('spots').querySelectorAll('[data-rotate]')[focusIndex]?.focus({preventScroll:true});
   schedule();
  }
  if(!valid())return;
  if(!auto){swap();return;}
  // Only the changed row fades out. The two readable rows, header and
  // composer remain still, just as in ChatHints.cs.
  const row=Array.from(frame.querySelectorAll('[data-hint]')).find(el=>
    !frames[next].links.some(([target,name])=>db.suggestions.includes(name)&&el.hash==='#'+target));
  if(!row||!row.animate){swap();return;}
  const cover=document.createElement('span');
  changingRow=cover;
  cover.className='changing-row';cover.style.cssText=row.style.cssText;
  frame.insertBefore(cover,$('spots'));
  const fadeOut=cover.animate([{opacity:0},{opacity:1}],{duration:160,fill:'forwards'});
  fadeOut.onfinish=()=>{
   if(!valid())return;
   swap();
   const fadeIn=cover.animate([{opacity:1},{opacity:0}],{duration:210,fill:'forwards'});
   fadeIn.onfinish=()=>{
    cover.remove();
    if(changingRow===cover)changingRow=null;
   };
  };
 };
 ready.src=source(next);
}
function detailEvents(){
 $('zoom').onclick=()=>openModal(false);
 if($('resultsBack'))$('resultsBack').onclick=()=>{query.value=priorQuery;search();query.focus();};
 if($('reveal'))$('reveal').onclick=()=>{
  showSpots=!showSpots;
  $('frame').classList.toggle('trace',showSpots);
  $('reveal').setAttribute('aria-pressed',String(showSpots));
 };
 if(Object.hasOwn(cycles,route)){
  const rotating=e=>e.target.closest('[data-hint],[data-rotate]');
  $('spots').addEventListener('pointerover',e=>{if(rotating(e))hold();});
  $('spots').addEventListener('pointerout',e=>{if(rotating(e))schedule();});
  $('frame').addEventListener('focusin',hold);
  $('frame').addEventListener('focusout',schedule);
  $('spots').addEventListener('click',e=>{
   const b=e.target.closest('[data-rotate]');
   if(b){
    const ix=Array.from($('spots').querySelectorAll('[data-rotate]')).indexOf(b);
    moveCards(false,e.detail===0?ix:-1);
   }
  });
  if($('pauseHint'))$('pauseHint').onclick=()=>{
   paused=!paused;
   $('pauseHint').innerHTML=icon(paused?'play':'pause',18)+(paused?'Продолжить':'Пауза');
   $('pauseHint').setAttribute('aria-pressed',String(paused));
   if(paused)hold();else schedule();
  };
  schedule();
 }
}
let magnify=1;
function playFilm(key){
 const title=key==='hintsMovie'?'Как меняются подсказки':'Тёмная тема, громкость и настройки';
 $('modal-heading').textContent=title;
 $('view').innerHTML='<video controls playsinline preload="metadata" src="'+source(key)+'" aria-label="'+title+'"></video>';
 for(const b of $('modal-foot').querySelectorAll('button')){
  b.setAttribute('aria-pressed',String(b.dataset.movie===key));
 }
 $('view').querySelector('video').play().catch(()=>{});
}
function openModal(movie){
 hold();
 if(movie){
  const choices=[['hintsMovie','Подсказки · 17 с'],['movie','Островок · 16 с']].filter(([key])=>db[key]);
  $('modal-foot').innerHTML=choices.map(([key,title])=>'<button class="tool" data-movie="'+key+'">'+title+'</button>').join('');
  for(const b of $('modal-foot').querySelectorAll('button'))b.onclick=()=>playFilm(b.dataset.movie);
 }else{
  $('modal-heading').textContent=scenes[route].title;
  $('view').innerHTML=image(activeShot,scenes[route].title,'eager');
  $('modal-foot').innerHTML='<button class="icon" id="out" aria-label="Уменьшить">'+icon('minus')+'</button><button class="tool" id="fit" aria-label="Вписать экран">По размеру</button><button class="icon" id="in" aria-label="Увеличить">'+icon('plus')+'</button>';
  $('out').onclick=()=>scale(-.5);$('in').onclick=()=>scale(.5);$('fit').onclick=()=>scale(0);
  $('view').querySelector('img').onclick=()=>scale(magnify>1?0:1);
 }
 modal.classList.toggle('movie',movie);
 modal.showModal();
 if(movie){
  const chat=route.startsWith('group-')?route.slice(6):scenes[route]?.group;
  playFilm(db.hintsMovie&&(!db.movie||['chat','hints','tour'].includes(chat))?'hintsMovie':'movie');
 }
 else scale(0);
}
function scale(delta){
 magnify=delta===0?1:Math.max(1,Math.min(3,magnify+delta));
 const frame=frames[activeShot],view=$('view'),img=view.querySelector('img');
 const base=Math.min((view.clientWidth-24)/frame.w,(view.clientHeight-20)/frame.h,frame.h<180?3:2);
 img.style.width=Math.floor(frame.w*base*magnify)+'px';
 img.style.cursor=magnify>1?'zoom-out':'zoom-in';
 $('out').disabled=magnify<=1;$('in').disabled=magnify>=3;
 $('fit').textContent=magnify===1?'По размеру':Math.round(magnify*100)+'%';
 view.scrollLeft=(view.scrollWidth-view.clientWidth)/2;
 view.scrollTop=0;
}
function closeMedia(){
 $('view').replaceChildren();$('modal-foot').replaceChildren();schedule();
}
let priorQuery='';
function show(){
 hold();
 if(cycles[route]&&cycles[route].includes(activeShot))lastShot.set(route,activeShot);
 if(modal.open)modal.close();
 if(query.value){
  priorQuery=query.value;fromSearch=true;query.value='';$('clear').hidden=true;
 }else if(!scenes[route])fromSearch=false;
 menuOpen(false);
 clearTimeout(activeTimer);
 const path=location.hash.slice(1);
 const group=path.startsWith('group-')&&Object.hasOwn(allGroups,path.slice(6))?allGroups[path.slice(6)]:null;
 const scene=Object.hasOwn(scenes,path)?scenes[path]:null;
 route=scene||group||path==='all'?path:'overview';
 if(!scene)lastPage=route;
 const label=scene?scene.title:group?group.title:route==='all'?'Все экраны':'Карта интерфейса';
 document.title=label+' · Атлейра';
 menuCurrent(scene?'group-'+scene.group:route);
 screen.innerHTML=scene?detail(path):group||path==='all'?listing(group):overview();
 if(scene)detailEvents();
 if(!query.matches(':focus'))screen.focus({preventScroll:true});
 window.scrollTo(0,memory.get(route)||0);
}
function go(key){
 if(location.hash!=='#'+key) location.hash=key;
 else show();
}
function keys(e){
 if(modal.open||e.altKey||e.metaKey||e.ctrlKey)return;
 if(e.key==='Escape'){
  if(document.body.classList.contains('drawer')){menuOpen(false);$('hamburger').focus();return;}
  if(query.value||document.activeElement===query){e.preventDefault();exitSearch();query.blur();return;}
  if(fromSearch&&$('resultsBack')){ $('resultsBack').click();return; }
  if(route!=='overview')go(scenes[route]?lastPage:'overview');
  return;
 }
 if(document.activeElement===query){
  if(e.key==='Enter'&&query.value&&searchResults.length){
   e.preventDefault();query.blur();go(searchResults[0]);
  }
  return;
 }
 if(e.key==='/'){e.preventDefault();query.focus();query.select();return;}
 if(query.value||document.body.classList.contains('drawer'))return;
 const step=e.key==='ArrowRight'?1:e.key==='ArrowLeft'?-1:0;
 if(scenes[route]&&step){e.preventDefault();go(ids[(ids.indexOf(route)+step+ids.length)%ids.length]);}
}
setup();
if(db.movie||db.hintsMovie)$('watch').onclick=()=>openModal(true);
else $('watch').remove();
$('close').onclick=()=>modal.close();
modal.onclose=closeMedia;
$('hamburger').onclick=()=>menuOpen(!document.body.classList.contains('drawer'));
$('mask').onclick=()=>menuOpen(false);
$('clear').onclick=exitSearch;
query.addEventListener('input',search);
query.addEventListener('focus',hold);
query.addEventListener('blur',schedule);
document.addEventListener('keydown',keys);
document.addEventListener('visibilitychange',()=>document.hidden?hold():schedule());
document.addEventListener('click',e=>{
 const a=e.target.closest('a');
 if(!a||!a.hash||e.metaKey||e.ctrlKey)return;
 if(a.classList.contains('skip')){e.preventDefault();screen.focus();return;}
 if(a.hash===location.hash){e.preventDefault();show();}
});
window.addEventListener('hashchange',show);
if('scrollRestoration'in history)history.scrollRestoration='manual';
window.addEventListener('scroll',()=>{if(!query.value&&!scenes[route])memory.set(route,window.scrollY);},{passive:true});
drawerMode.addEventListener('change',()=>menuOpen(false));
reduced.addEventListener('change',()=>{if(route==='chat-home'&&!query.value)show();});
window.addEventListener('resize',()=>{if(modal.open&&$('fit'))scale(0);});
show();
