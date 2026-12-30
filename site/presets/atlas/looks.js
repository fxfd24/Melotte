// The byte order is part of the public link format. Presentation order is
// independent of it. tools/test-style.mjs verifies these against the client.
const Looks = (() => {
  const standard = '00000-0123-0123-012-012';
  const order = [0,9,1,2,3,4,8,7,10,11,12,13,5,6,14];
  const ru = ['Тёмная','Сияние','Дождь','Лава','Космос','Горизонт','Оникс','Киберпанк','Майами','Светлая','Танки','Клатч','Кубы','Дрифт','Сакура'];
  const en = ['Dark','Aurora','Rain','Lava','Space','Horizon','Onyx','Cyberpunk','Miami','Light','Tanks','Clutch','Cubes','Drift','Sakura'];
  const sets = [
    [0,0,standard], [2,1,'11001-0123-0173-012-012'], [0,2,'12110-2301-1023-012-017'],
    [6,3,'00102-1023-0128-012-017'], [1,4,'01212-0312-0623-012-102'], [4,5,'01011-0178-0678-012-517'],
    [7,6,'00001-0132-0213-012-021'], [8,7,'11201-3021-2013-012-102'], [9,8,'02112-0213-0173-012-017'],
    [1,9,'00002-0123-0123-012-012'], [4,10,'11001-0312-0123-012-012'], [5,11,'01201-3012-0123-012-102'],
    [2,12,'10101-0123-0123-012-012'], [0,13,'01212-0132-0173-012-012'], [6,14,'01100-0123-0123-012-012']
  ];
  function encode(values,layout,paint='') {
    const [accent,id,...rest]=values;
    const data=String(accent)+id.toString(16).toUpperCase()+rest.join('');
    if (paint || id>=9) return '#v3-'+data+'-'+layout+(paint?'-'+paint:'');
    if (accent<7 && id<4 && layout===standard) return '#v1-'+data;
    return '#v2-'+data+'-'+layout;
  }
  function adjacent(wall,by) {
    return order[(order.indexOf(wall)+by+order.length)%order.length];
  }
  // A single horizontal gesture must never skip a stage or activate the
  // link it lands on. Vertical gestures, zoom and modified keys stay native.
  function connect(track,slide) {
    let drag=null,debounce=0,swiped=false;
    track.addEventListener('pointerdown',e=>{
      swiped=false;
      if(!e.isPrimary || e.button!==0) {drag=null;return;}
      drag={id:e.pointerId, x:e.clientX, y:e.clientY};
    });
    track.addEventListener('pointermove',e=>{
      if(drag?.id!==e.pointerId) return;
      if(Math.abs(e.clientX-drag.x)>10 && !track.hasPointerCapture(e.pointerId))
        track.setPointerCapture(e.pointerId);
    });
    track.addEventListener('pointercancel',()=>{drag=null;});
    track.addEventListener('dragstart',e=>e.preventDefault());
    track.addEventListener('pointerup',e=>{
      if(drag?.id!==e.pointerId)return;
      const dx=e.clientX-drag.x,dy=e.clientY-drag.y;
      drag=null;
      if(Math.abs(dx)>30 && Math.abs(dx)>Math.abs(dy)*1.45) {
        swiped=true;
        slide(dx<0?1:-1);
      }
    });
    track.addEventListener('click',e=>{
      if(e.detail && swiped) {e.preventDefault();e.stopImmediatePropagation();}
      swiped=false;
    },true);
    track.addEventListener('keydown',e=>{
      if(e.altKey||e.ctrlKey||e.metaKey || !['ArrowRight','ArrowLeft'].includes(e.key))return;
      e.preventDefault();e.stopPropagation();
      slide(e.key==='ArrowRight'?1:-1);
    });
    track.addEventListener('wheel',e=>{
      if(e.ctrlKey || e.metaKey || Math.abs(e.deltaX)<=Math.abs(e.deltaY))return;
      e.preventDefault();e.stopPropagation();
      if(performance.now()>=debounce && Math.abs(e.deltaX)>6) {
        slide(e.deltaX>0?1:-1);
        debounce=performance.now()+360;
      }
    },{passive:false});
  }
  return {ru,en,order,sets,standard,encode,adjacent,connect};
})();
