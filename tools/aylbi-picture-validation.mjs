// Held-out visual controls. Do not select prompts on these cases. No sample
// screens, assets or selectors here are part of the application or its input.
import assert from 'node:assert/strict'

const icons={
  audio:'M3 9h4l5-4v14l-5-4H3z M16 9q3 3 0 6 M19 6q6 6 0 12',
  tune:'M3 5h4m4 0h10M3 12h10m4 0h4M3 19h6m4 0h8M7 3v4h4V3z M13 10v4h4v-4z M9 17v4h4v-4z',
  star:'m12 2 3 7 7 .5-5.5 5 1.7 7L12 18l-6.2 3.5 1.7-7L2 9.5 9 9z',
  calendar:'M3 5h18v16H3z M3 10h18M8 3v4m8-4v4M8 14h2m4 0h2m-8 3h2',
  undo:'M9 5 3 11l6 6M4 11h10q7 0 7 9',
  copy:'M9 8h12v13H9z M5 16H3V3h12v2',
  close:'m5 5 14 14m0-14L5 19',
  print:'M6 8V3h12v5M6 17H3V8h18v9h-3M6 13h12v8H6z M17 10h1',
  pin:'M7 3h10l-2 2v5l4 4v1H5v-1l4-4V5zM12 15v7',
  magnify:'M3 10a7 7 0 1 0 14 0 7 7 0 1 0-14 0M15 15l6 6'
}
// Four queries per frame. A null element is an explicit absence test.
const surfaces=[
  ['Встречи','Календарь команды',['calendar','pin','magnify','star'],['Вчера','Сегодня','Завтра'],[
    ['Покажи, где здесь кнопка календаря','calendar'],['Where is the pin icon in this window?','pin'],
    ['Покажи, где здесь «Завтра»','t2'],['Покажи в этом окне значок печати',null]]],
  ['Медиатека','Воспроизведение',['tune','star','audio','close'],['Подборки','Мои записи','В очереди'],[
    ['Покажи, где здесь регулируется громкость','audio'],['Покажи значок звезды в этом окне','star'],
    ['Show me the icon for changing the settings in this window','tune'],['Где здесь значок календаря?',null]]],
  ['Reports','Monthly summary',['print','copy','undo','close'],['Summary','Chart','Details'],[
    ['Покажи, где здесь принтер','print'],['Where is the undo icon in this window?','undo'],
    ['Покажи кнопку «Details» в этом окне','t2'],['Show me the calendar icon in this window',null]]],
  ['Записная книжка','Черновики',['copy','magnify','print','pin'],['Лекции','Задания','Книги'],[
    ['Где здесь значок копирования?','copy'],['Покажи в этом окне лупу','magnify'],
    ['Покажи, где здесь «Лекции»','t0'],['Покажи здесь вкладку «Архив»',null]]],
  ['План поездки','Маршруты',['star','undo','close','calendar'],['Поезд','Самолёт','Паром'],[
    ['Покажи в этом окне крестик','close'],['Покажи, где здесь добавить в избранное','star'],
    ['Где здесь вкладка «Самолёт»?','t1'],['Where is the sound icon in this window?',null]]],
  ['Studio','Project overview',['pin','audio','copy','tune'],['Session','Drafts','Versions'],[
    ['Покажи, где здесь значок громкости','audio'],['Покажи значок булавки на экране','pin'],
    ['Show me the Versions tab in this window','t2'],['Где здесь кнопка «History»?',null]]],
  ['Печать','Просмотр страницы',['magnify','close','calendar','print'],['Макет','Поля','Цвет'],[
    ['Покажи в этом окне, где распечатать страницу','print'],['Покажи кнопку с крестиком на экране','close'],
    ['Где здесь вкладка «Поля»?','t1'],['Где здесь значок звезды?',null]]],
  ['Звуки','Студия',['audio','star','undo','magnify'],['Речь','Музыка','Проекты'],[
    ['Покажи здесь значок отмены действия','undo'],['Покажи, где здесь искать по названию','magnify'],
    ['Где здесь вкладка «Речь»?','t0'],['Покажи здесь вкладку «Настройки»',null]]]
]

export async function independentFrames(page,cases) {
  for(const [index,[name,title,ids,tabs,queries]] of surfaces.entries()) {
    const vertical=index%3===0,light=index%2===0
    const width=index%3===1?1168:938,height=vertical?696:574
    await page.setViewportSize({width,height})
    const bar=ids.map(id=>'<button id="'+id+'"><svg viewBox="0 0 24 24"><path d="'+icons[id]+'"/></svg></button>').join('')
    const buttons=tabs.map((t,i)=>'<button id="t'+i+'">'+t+'</button>').join('')
    await page.setContent('<!doctype html><meta charset="utf-8"><style>'+
      'body{margin:0;font:16px Segoe UI;color:'+(light?'#172134;background:#eef3f8':'#eff3ff;background:#121628')+'}'+
      'header,nav,aside{display:flex;align-items:center}header{font-weight:600;justify-content:space-between;font-size:21px;height:80px;padding:0 40px;border-bottom:1px solid #8794b044}'+
      'aside{gap:12px;'+(vertical?'position:absolute;top:104px;left:25px;flex-direction:column;':index%3===1?'':'position:absolute;bottom:32px;right:32px')+'}'+
      'button{background:#8095be22;font:inherit;color:inherit;border:0;border-radius:10px;height:48px;display:grid;place-items:center;min-width:48px}'+
      'svg{width:24px;height:24px;fill:none;stroke:currentColor;stroke-width:1.75;stroke-linecap:round;stroke-linejoin:round}'+
      'main{margin:44px 60px 0 '+(vertical?'138px':'62px')+'}h1{font-size:33px}nav{gap:24px;margin:26px 0}nav button{padding:0 29px}nav button:first-child{background:#334ba8;color:white}'+
      'section{padding:16px 34px;border-radius:20px;background:#8395b81c}p{padding:12px 0;margin:0}p+p{border-top:1px solid #899ccc33}span{opacity:.68;margin-right:35px;font-variant-numeric:tabular-nums}'+
      '</style><header>'+name+'<aside>'+bar+'</aside></header><main><h1>'+title+'</h1><nav>'+buttons+'</nav><section>'+
      ['Восток','Юг','Запад'].map((t,i)=>'<p><span>0'+(i+2)+' / 06</span>'+t+'</p>').join('')+'</section></main>')
    const png=await page.screenshot()
    for(const [goal,key] of queries) {
      let expected=null
      if(key) {
        const {x,y,width:w,height:h}=await page.locator('#'+key).boundingBox()
        assert.ok(x>=0&&y>=0&&x+w<=width&&y+h<=height)
        expected=[x,y,w,h]
      }
      cases.push({name:'held-'+index,goal,expected,png,frameSize:[width,height]})
    }
  }
  assert.equal(cases.length,32)
}
