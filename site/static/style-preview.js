(() => {
  'use strict'
  const $ = id => document.getElementById(id)
  const root = document.documentElement
  const base = 'https://fxfd24.github.io/Melotte/style/'
  const valid = /^#v1-([0-6][0-3][0-2][0-2][0-3][0-2])$/
  const detailed = /^#v2-([0-9][0-8][0-2][0-2][0-3][0-2])-([01][0-2][0-2][01][0-2]-[0-35-8]{4}-[0-35-8]{4}-[0-25-7]{3}-[0-25-7]{3})$/
  const customArt = /^#v3-([0-9][0-9A-E][0-2][0-2][0-3][0-2])-([01][0-2][0-2][01][0-2]-[0-35-8]{4}-[0-35-8]{4}-[0-25-7]{3}-[0-25-7]{3})(?:-([0-6][01][0-7][0-3](?:[0-2][0-9]|3[0-5]){2}[0-9]{6}))?$/
  const {standard,sets:themes} = Looks
  let placement = standard.split('-'), editing = 0, recipe = '', lastArtwork = ''
  function unique(layout) {
    return layout.split('-').slice(1).every((keys,i) =>
      new Set(Array.from(keys, k => Number(k)%5)).size === keys.length && (i%2===1 || /[0-3]/.test(keys)))
  }
  function hash() {
    return Looks.encode(values,placement.join('-'),recipe)
  }
  const words = {
    ru: {
      theme: 'Тема', presets: ['Свой стиль', ...Looks.ru], prev:'Предыдущая тема', next:'Следующая тема',
      recipe:['Перевал','Огни города','Затмение','Волны','Дюны','Лес','Ремикс'], by:'Создано с Айлби',
      controls: 'Кнопки и раскладка', edit: 'Панель', resetLayout: 'Вернуть обычную раскладку',
      labels: ['Вкладки','Подписи','Плеер','Слева при наведении','Вид вкладок'],
      settings: [['Снизу','Сверху'],['Всё','Значки','Текст'],['По центру','Слева','Справа'],['Кнопки','Трек'],['Пилюли','Плитки','Без фона']],
      sets: ['Вкладки','Шапка','Плеер','Чат'], adjust: ['Поднять','Опустить','Скрыть','Показать','Оставить'],
      keys: [['Плеер','Время','Файлы','Система'],['Часы','Дата','Заряд','Закрепить'],['Назад','Пуск и пауза','Вперёд'],['История','Новый чат','Закрепить']],
      page: 'Оформление Атлейры · Мелотт', brand: 'Мелотт', language: 'Переключить на английский',
      kicker: 'Атлейра для Windows', title: 'Твой островок', sunny: 'Ясно', song: 'Северное сияние',
      rest: 'Островок', music: 'Плеер', color: 'Цвет кнопок', wall: 'Фон', view: 'В покое', size: 'Масштаб', disc: 'Внутри круга',
      invalid: 'Проверь ссылку', problem: 'Для этого оформления нужна полная ссылка из Атлейры. Ничего не изменилось.', start: 'Собрать свой вариант',
      copy: 'Скопировать ссылку', copied: 'Ссылка скопирована', manual: 'Выдели и скопируй ссылку ниже.',
      apply: 'В Атлейре для Windows открой «Внешний вид» → «Оформление» и вставь ссылку. В ней только настройки вида.',
      preview: 'Предпросмотр', panel: 'Настройки оформления', address: 'Ссылка на оформление',
      options: [
        ['Бирюза','Сирень','Мята','Персик','Золото','Неон','Закат','Шампань','Фуксия','Мандарин'], Looks.ru,
        ['Айлби','Погода','Часы'],['85%','100%','115%'],['Круг','Волна','Строка','Обычный вид'],['Обложка','Винил','Айлби']
      ]
    },
    en: {
      theme: 'Theme', presets: ['Custom', ...Looks.en], prev:'Previous theme', next:'Next theme',
      recipe:['Ridge','City lights','Eclipse','Waves','Dunes','Forest','Remix'], by:'Created with Aylbi',
      controls: 'Buttons and layout', edit: 'Panel', resetLayout: 'Reset layout',
      labels: ['Tabs','Labels','Player','On hover, left','Tab style'],
      settings: [['Bottom','Top'],['Both','Icons','Text'],['Center','Left','Right'],['Buttons','Track'],['Pills','Tiles','Bare']],
      sets: ['Tabs','Header','Player','Chat'], adjust: ['Move up','Move down','Hide','Show','Keep'],
      keys: [['Player','Time','Files','System'],['Clock','Date','Battery','Pin'],['Previous','Play or pause','Next'],['History','New chat','Pin']],
      page: 'Style Atleyra · Melotte', brand: 'Melotte', language: 'Switch to Russian',
      kicker: 'Atleyra for Windows', title: 'Your island', sunny: 'Clear', song: 'Northern lights',
      rest: 'Island', music: 'Player', color: 'Accent', wall: 'Background', view: 'At rest', size: 'Scale', disc: 'Inside the circle',
      invalid: 'Check the link', problem: 'Use the complete style link from Atleyra. Nothing has changed.', start: 'Create your own',
      copy: 'Copy style link', copied: 'Link copied', manual: 'Select and copy the link below.',
      apply: 'In Atleyra for Windows, open Appearance → Style and paste this link. It contains only visual settings.',
      preview: 'Preview', panel: 'Style settings', address: 'Style link',
      options: [
        ['Aqua','Lilac','Mint','Peach','Gold','Neon','Sunset','Champagne','Fuchsia','Tangerine'], Looks.en,
        ['Aylbi','Weather','Clock'],['85%','100%','115%'],['Circle','Wave','Line','Standard'],['Artwork','Vinyl','Aylbi']
      ]
    }
  }
  let lang = 'ru', values = [0,0,0,0,0,0], music = false, revision = 0
  const groups = ['colors','walls','face','size','shape','disc']
  function clear() {
    revision++
    $('manual').hidden = true
    $('manual').value = ''
    $('outcome').textContent = ''
  }
  function configure() {
    const labels = words[lang]
    root.lang = lang
    document.title = labels.page
    document.querySelectorAll('[data-t]').forEach(e => { e.textContent = labels[e.dataset.t] })
    $('language').textContent = lang.toUpperCase()
    $('back').setAttribute('aria-label',labels.prev)
    $('next').setAttribute('aria-label',labels.next)
    $('theme').replaceChildren(...labels.presets.map((name,i) => new Option(name,String(i))))
    $('theme').options[0].disabled=true
    $('group').replaceChildren(...labels.sets.map((name,i) => new Option(name,String(i))))
    $('geometry').replaceChildren()
    labels.settings.forEach((choices, field) => {
      const node = document.createElement('label'), select = document.createElement('select')
      const label = document.createElement('span')
      label.textContent=labels.labels[field]
      select.id='option-'+field
      choices.forEach((title,i)=>select.add(new Option(title,String(i))))
      select.onchange=()=>{
        const flags=Array.from(placement[0])
        flags[field]=select.value
        placement[0]=flags.join('')
        changeLayout()
      }
      node.append(label,select)
      $('geometry').append(node)
    })
    for (const [id,key] of [['language','language'],['mode','preview'],['settings','panel'],['manual','address']])
      $(id).setAttribute('aria-label', labels[key])
    groups.forEach((id,index) => {
      const group = $(id)
      group.replaceChildren()
      labels.options[index].forEach((title,i) => {
        if(index < 2) {
          const btn = document.createElement('button')
          btn.setAttribute('aria-label',title)
          btn.title = title
          btn.dataset[index ? 'sky' : 'ink'] = String(i)
          btn.append(document.createElement('i'))
          if(index) btn.append(document.createTextNode(title))
          btn.onclick = () => change(index,i)
          group.append(btn)
        } else group.add(new Option(title,String(i)))
      })
      if(index >= 2) group.onchange = () => change(index,group.selectedIndex)
    })
    clear()
    render()
  }
  const keysShown = group => Array.from(placement[group+1],Number).filter(i=>i<5)
  function renderKeys() {
    const labels=words[lang]
    $('group').selectedIndex=editing
    const keys=Array.from(placement[editing+1],Number)
    const visible=keysShown(editing).length
    $('buttons').replaceChildren()
    keys.forEach((id,index)=>{
      const row=document.createElement('div'), text=document.createElement('span')
      const hidden=id>=5, required=!hidden && visible===1 && editing%2===0
      text.textContent=labels.keys[editing][id%5]
      row.dataset.hidden=String(hidden)
      row.append(text)
      for(let j=0;j<3;j++) {
        const button=document.createElement('button')
        const action=labels.adjust[j<2?j:required?4:hidden?3:2]
        button.textContent=j===0?'↑':j===1?'↓':action
        button.setAttribute('aria-label',action+' · '+text.textContent)
        button.disabled=j===0?index===0:j===1?index===keys.length-1:required
        button.onclick=()=>{
          const to=j===2?index:index+(j===0?-1:1)
          if(j===2) keys[index]=hidden?id-5:id+5
          else [keys[index],keys[to]]=[keys[to],keys[index]]
          placement[editing+1]=keys.join('')
          changeLayout()
          const target=$('buttons').children[to].querySelectorAll('button')
          ;(target[j].disabled?Array.from(target).find(b=>!b.disabled):target[j])?.focus({preventScroll:true})
        }
        row.append(button)
      }
      $('buttons').append(row)
    })
  }
  function previewLayout(time) {
    const labels=words[lang], flags=placement[0]
    $('theme').selectedIndex=recipe?0:themes.findIndex(t=>t[0]===values[0] && t[1]===values[1] && t[2]===placement.join('-'))+1
    Array.from(flags).forEach((choice,i)=>$('option-'+i).selectedIndex=Number(choice))
    root.dataset.top=flags[0]
    root.dataset.align=flags[2]
    root.dataset.surface=flags[4]
    const date=new Date().toLocaleDateString(lang==='ru'?'ru-RU':'en-GB',{day:'numeric',month:'short'})
    $('player-head').textContent=keysShown(1).map(i=>[time,date,'80%','⚐'][i]).join('    ')
    $('play-keys').replaceChildren(...keysShown(2).map(i=>{
      const key=document.createElement(i===1?'b':'i')
      key.dataset.id=String(i)
      return key
    }))
    $('tabs-preview').replaceChildren(...keysShown(0).map(i=>{
      const tab=document.createElement('span')
      const icons=['♫','◷','▱','∿']
      tab.textContent=(flags[1]!=='2'?icons[i]+' ':'')+(flags[1]!=='1'?labels.keys[0][i]:'')
      return tab
    }))
    renderKeys()
  }
  function render() {
    const id=values[1]
    root.dataset.day=String(recipe?recipe[1]==='1':id===9||id===14)
    $('current-look').textContent=recipe?words[lang].recipe[Number(recipe[0])]:Looks[lang][id]
    $('look-index').textContent=recipe?words[lang].by:(Looks.order.indexOf(id)+1)+' / '+themes.length
    const key=id+'/'+recipe
    if(lastArtwork!==key){
      if(lastArtwork && !matchMedia('(prefers-reduced-motion: reduce)').matches)
        $('demo').animate?.([{opacity:.51,transform:'translateY(3px)'},{opacity:1,transform:'none'}],{duration:240})
      lastArtwork=key
      const plate=$('painting'), small=$('imprint')
      plate.dataset.job=''
      plate.hidden=small.hidden=true
      if(recipe) paintLook(plate,recipe,id).then(ok=>{
        if(ok && lastArtwork===key) {
          small.getContext('2d').drawImage(plate,0,0)
          plate.hidden=small.hidden=false
        }
      })
    }
    root.dataset.ink = String(values[0])
    root.dataset.sky = String(values[1])
    root.dataset.face = String(values[2])
    root.dataset.scale = String(values[3])
    root.dataset.shape = String(values[4])
    root.dataset.disc = String(values[5])
    root.dataset.player = music ? 'on' : 'off'
    $('idle').setAttribute('aria-pressed', String(!music))
    $('music').setAttribute('aria-pressed', String(music))
    $('color-name').textContent = words[lang].options[0][values[0]]
    groups.forEach((id,index) => {
      if(index<2) Array.from($(id).children).forEach((b,i) => b.setAttribute('aria-pressed',String(i===values[index]&&!(index===1&&recipe))))
      else $(id).selectedIndex = values[index]
    })
    $('disc').disabled = values[4]!==0
    const time = new Date().toLocaleTimeString('ru-RU',{hour:'2-digit',minute:'2-digit'})
    document.querySelectorAll('[data-clock]').forEach(e => {e.textContent=time})
    previewLayout(time)
  }
  function changeLayout() {music=true;update()}
  function update() {
    clear()
    try { history.replaceState(null,'',hash()) } catch { /* file preview */ }
    render()
  }
  function change(index,value) {
    if(!words[lang].options[index][value]) return
    if(index===1)recipe=''
    values[index] = value
    if(index>3) music = true
    if(index===2) music = false
    update()
  }
  function read() {
    const art=customArt.exec(location.hash)
    const custom=art||detailed.exec(location.hash)
    const allowed=!art || (art[3]?art[3][0]==='6'||art[1][1]==='0':parseInt(art[1][1],16)>=9)
    const matched = custom && allowed && unique(custom[2]) ? custom : valid.exec(location.hash || '#v1-000000')
    $('broken').hidden = Boolean(matched)
    $('workbench').hidden = !matched
    if(matched) {
      values = Array.from(matched[1],value=>parseInt(value,16))
      recipe = matched[3]||''
      placement = (matched[2] || standard).split('-')
      music = Boolean(matched[2])
    }
    clear()
    render()
  }
  $('language').onclick = () => {lang = lang==='ru'?'en':'ru';configure()}
  $('idle').onclick = () => {music=false;render()}
  $('music').onclick = () => {music=true;render()}
  $('reset').onclick = () => {location.hash='v1-000000'}
  function selectTheme(id){
    const theme=themes[id]
    if(!theme) return
    recipe=''
    values[0]=theme[0]
    values[1]=theme[1]
    placement=theme[2].split('-')
    changeLayout()
  }
  function turn(by){selectTheme(Looks.adjacent(values[1],by))}
  $('theme').onchange=()=>selectTheme($('theme').selectedIndex-1)
  $('back').onclick=()=>turn(-1)
  $('next').onclick=()=>turn(1)
  Looks.connect($('gallery'),turn)
  $('group').onchange=()=>{editing=$('group').selectedIndex;renderKeys()}
  $('restore-keys').onclick=()=>{placement=standard.split('-');changeLayout()}
  $('copy').onclick = async () => {
    const link = base+hash()
    const snapshot = ++revision
    try {
      await navigator.clipboard.writeText(link)
      if(snapshot!==revision) return
      $('manual').hidden=true
      $('outcome').textContent=words[lang].copied
    } catch {
      if(snapshot!==revision) return
      $('outcome').textContent=words[lang].manual
      $('manual').value=link
      $('manual').hidden=false
      $('manual').select()
    }
  }
  addEventListener('hashchange',read)
  configure()
  read()
  $('language').hidden=false
  $('plain').hidden=true
})()
