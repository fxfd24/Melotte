(() => {
  'use strict'
  const $ = id=>document.getElementById(id)
  const fragment=location.hash.slice(1)
  try { history.replaceState(null,'','/') } catch { location.hash='' }
  if (!/^[a-zA-Z0-9_-]{59}$/.test(fragment)) return
  const random=n=>crypto.getRandomValues(new Uint8Array(n))
  const base64=a=>btoa(String.fromCharCode(...a)).replace(/\+/g,'-').replace(/\//g,'_').replace(/=/g,'')
  const join=(a,b)=>{const d=new Uint8Array(a.length+b.length);d.set(a);d.set(b,a.length);return d}
  const room=fragment.slice(0,16), uid=base64(random(16))
  const key=Uint8Array.from(atob(fragment.slice(16).replace(/-/g,'+').replace(/_/g,'/')+'='),c=>c.charCodeAt(0))
  const enc=new TextEncoder(), dec=new TextDecoder('utf-8',{fatal:true})
  const pin=Array.from(random(6),n=>n%10).join('')
  let n=0, state={}, ended=false, busy=false, task=Promise.resolve(), failures=0, messageTimer, pollTimer
  let selected=null, batch=[], stopTransfer=false, downloadUrl, slideUrl, visibleSlide, clock, lastCall, lastBell
  const errors={denied:'Действие не разрешено на ПК.',size:'Нужен файл до 32 МБ.',text:'Проверь текст.',type:'Выбери фото, видео, аудио, TXT или PDF.',gone:'Предложение уже отозвано.',busy:'Прими предыдущий файл на ПК.',slow:'Попробуй ещё раз через секунду.',offset:'Передача прервалась.'}
  Object.assign(errors,{draw:'Отметь нужное место пальцем.',duplicate:'Этот снимок уже в подборке.',full:'Подборка заполнена.',image:'Не могу открыть фото. Попробуй JPEG.'})
  function say(text){
    $('message').textContent=text
    $('message').hidden=false
    clearTimeout(messageTimer)
    messageTimer=setTimeout(()=>$('message').hidden=true,3600)
  }
  function clearReceived() {
    markPhoto.clear()
    $('annotator').hidden=true
    if(downloadUrl) URL.revokeObjectURL(downloadUrl)
    $('save').removeAttribute('href')
    $('result').value=''
    $('received').hidden=true
    downloadUrl=null
  }
  function clearSlide() {
    if(slideUrl) URL.revokeObjectURL(slideUrl)
    slideUrl=visibleSlide=clock=null
    $('slide').removeAttribute('src')
    $('slide').hidden=true
    $('speaker').textContent=''
  }
  function close(text='Сеанс завершён') {
    if (ended) return
    ended=true;stopTransfer=true
    clearTimeout(pollTimer);clearInterval(lastCall);clearTimeout(messageTimer)
    key.fill(0)
    clearReceived();clearSlide();resetFile()
    $('home').hidden=$('message').hidden=$('pass').hidden=$('privacy').hidden=$('quit').hidden=true
    $('pairing').hidden=false
    $('heading').textContent=text
    $('sub').textContent='Чтобы подключиться снова, создай новый QR-код на компьютере.'
    $('note').value=$('pass').textContent=$('fileTitle').textContent=''
  }
  function clockTick(){
    if(!clock) return
    const s=Math.max(0,Math.ceil((clock.end-Date.now())/1000))
    $('remaining').textContent=String(Math.floor(s/60)).padStart(2,'0')+':'+String(s%60).padStart(2,'0')
    $('remaining').classList.toggle('soon',s<=60)
    if (s<=60 && s>0 && lastBell!==clock.start) {
      lastBell=clock.start
      if(navigator.vibrate) navigator.vibrate([160,100,160])
    }
  }
  function show(state) {
    if (ended) return
    if (state.stage==='Ended') return close()
    if (state.stage!=='Connected') {
      $('heading').textContent='Сверь код'
      $('sub').textContent='На компьютере должны быть те же шесть цифр.'
      $('pass').textContent=pin.slice(0,3)+' '+pin.slice(3)
      $('pass').hidden=$('privacy').hidden=$('quit').hidden=false
      return
    }
    $('pairing').hidden=true
    $('home').hidden=$('quit').hidden=false
    $('inbox').hidden=!state.share || !!state.guest
    if(state.share) {
      $('fileTitle').textContent=state.share.note?'Текст или ссылка':state.share.name
      $('download').textContent=state.share.note?'Показать текст':'Получить · '+sizeOf(state.share.size)
    }
    $('waiting').hidden=!state.busy
    $('pick').disabled=$('snap').disabled=$('sendNote').disabled=$('sendFile').disabled=busy||state.busy
    $('player').hidden=state.access<1
    $('screen').hidden=state.access<2 || !$('confirm').hidden
    $('lock').hidden=!state.lock || !$('confirm').hidden
    if(state.access<2 || ($('go').dataset.action==='lock' && !state.lock)) cancelPower()
    $('slides').hidden=!state.slides
    $('home').classList.toggle('presenting',!!state.slides)
    if(state.guest) {
      $('duration').textContent='Гостевой доступ на один файл. Пульт, заметки и файлы ПК недоступны.'
      $('noteToggle').hidden=true
      $('waiting').textContent='Файл передан на проверку. Других действий этот QR-код не разрешает.'
    }
    if(state.group) {
      $('duration').textContent='Только отправка фото. Снимки других людей доступны лишь организатору.'
      $('types').textContent=state.full?'Все 20 мест заняты.':'Фото для общей подборки. Уменьшим на телефоне и уберём метаданные.'
      $('file').accept='image/*'
      $('file').multiple=true
      $('pick').lastChild.textContent='Выбрать фото'
      if(state.full) $('pick').disabled=$('snap').disabled=$('sendFile').disabled=true
    }
    if(!state.slides) {clearSlide();return}
    const s=state.slides
    const changed=visibleSlide!==s.id
    if(changed) clearSlide()
    $('slideNumber').textContent='Слайд '+s.number+' из '+s.total
    $('speaker').textContent=s.notes||''
    $('speaker').hidden=!s.notes
    clock={end:Date.now()+s.seconds*1000,start:s.session}
    clockTick()
    if(changed) {
      const id=s.id
      visibleSlide=id
      request('slide',id).then(({bytes})=>{
        if(!bytes.length||ended||visibleSlide!==id) return
        slideUrl=URL.createObjectURL(new Blob([bytes],{type:'image/jpeg'}))
        $('slide').src=slideUrl
        $('slide').hidden=false
      }).catch(()=>{if(visibleSlide===id) visibleSlide=null})
    }
  }
  async function exchange(op,body) {
    if(ended) throw new Error('ended')
    const iv=random(12)
    const plain=join(enc.encode(uid+' '+(++n)+' '+op+'\n'),typeof body==='string'?enc.encode(body):body)
    const sealed=AtleyraGCM(key,iv,enc.encode('Atleyra phone 1 request')).encrypt(plain)
    const controller=new AbortController()
    const timer=setTimeout(()=>controller.abort(),19500)
    let bytes
    try {
      const resp=await fetch('/v1/message',{method:'POST',mode:'same-origin',credentials:'omit',redirect:'error',
        signal:controller.signal,cache:'no-store',keepalive:op==='bye',
        headers:{'Content-Type':'application/octet-stream','X-Atleyra-Room':room},body:join(iv,sealed)})
      if(!resp.ok || Number(resp.headers.get('content-length'))>263168) throw new Error('offline')
      bytes=new Uint8Array(await resp.arrayBuffer())
    } finally { clearTimeout(timer) }
    if(ended || bytes.length<29 || bytes.length>263168) throw new Error('offline')
    const aad=enc.encode('Atleyra phone 1 response '+base64(iv))
    const reply=AtleyraGCM(key,bytes.slice(0,12),aad).decrypt(bytes.slice(12))
    const split=reply.indexOf(10)
    if(split<0 || split>16000) throw new Error('header')
    state=JSON.parse(dec.decode(reply.slice(0,split)))
    failures=0
    show(state)
    if(state.error) throw new Error(state.error)
    return {state,bytes:reply.slice(split+1)}
  }
  function request(op,body=''){
    const job=task.then(()=>exchange(op,body))
    task=job.catch(()=>{})
    return job
  }
  async function heartbeat(){
    if(ended) return
    if(!busy && !document.hidden) {
      try {await request(state.stage?'status':'pair',state.stage?'':pin)}
      catch {
        if(++failures>=3) return close('Связь прервалась')
        $('sub').textContent='Проверяю соединение с компьютером…'
      }
    }
    if(!ended) pollTimer=setTimeout(heartbeat,state.stage!=='Connected'?850:state.slides?1200:3000)
  }
  function sizeOf(n) {return n<1048576?Math.max(1,Math.ceil(n/1024))+' КБ':(n/1048576).toFixed(1).replace('.',',')+' МБ'}
  function resetFile(){
    $('file').value=$('cameraInput').value=$('fileInfo').textContent=''
    $('chosen').hidden=$('scan').hidden=$('crop').hidden=true
    selected=null;batch=[]
    pageScanner.clear()
  }
  function prepare(f) {
    resetFile()
    if(!f) return
    if(!/\.(jpg|jpeg|png|heic|heif|gif|webp|avif|pdf|txt|mp3|m4a|wav|mp4|mov|webm)$/i.test(f.name)) return say(errors.type)
    if(!f.size || f.size>(state.group?32*1024*1024:state.limit)) return say(errors.size)
    if(state.group && !/^image\//.test(f.type)) return say('Для подборки выбери фото.')
    selected=f
    $('chosen').hidden=false
    $('crop').hidden=!/\.(jpg|jpeg|png|webp|heic|heif|avif)$/i.test(f.name)
    $('fileInfo').textContent=f.name+' · '+sizeOf(f.size)
  }
  function choose(files) {
    if(busy || ended) return
    const list=Array.from(files)
    if(!state.group || list.length<=1) return prepare(list[0])
    resetFile()
    if(list.length>20) return say('За раз можно выбрать до 20 фото.')
    if(list.some(f=>!f.size || f.size>32*1024*1024)) return say(errors.size)
    if(list.some(f=>!/^image\//.test(f.type))) return say('Выбери только фотографии.')
    batch=list
    $('fileInfo').textContent='Выбрано фото · '+list.length
    $('chosen').hidden=false
  }
  async function run(action) {
    if(busy || ended) return
    busy=true;stopTransfer=false
    $('progress').max=1;$('progress').value=0
    $('progress').hidden=false
    show(state)
    try {await action()}
    catch(e){if(!ended) say(errors[e.message] || (stopTransfer?'Передача остановлена.':'Связь прервалась. Проверь результат на ПК.'))}
    finally {
      busy=false
      $('progress').hidden=true
      show(state)
    }
  }
  $('pick').onclick=()=>$('file').click()
  $('snap').onclick=()=>$('cameraInput').click()
  $('file').onchange=$('cameraInput').onchange=e=>choose(e.target.files)
  $('cancel').onclick=()=>{if(busy) stopTransfer=true;else resetFile()}
  $('crop').onclick=async()=>{
    const source=selected
    try {
      await pageScanner.open(source)
      if(selected!==source) return pageScanner.clear()
      $('scan').hidden=false;$('crop').hidden=true
    } catch {say('Браузер не смог открыть изображение. Попробуй JPEG.')}
  }
  $('resetCrop').onclick=pageScanner.reset
  $('straighten').onclick=async()=>{
    const source=selected
    try {
      const fixed=await pageScanner.render()
      if(source===selected) {prepare(fixed);say('Лист выровнен. Передай его на компьютер.')}
    } catch {say('Сдвинь точки к углам документа и повтори.')}
  }
  async function upload(f,index=0,count=1){
    if(!f) return
    await request('file',f.size+'\n'+f.name)
    try {
      for(let offset=0;offset<f.size;offset+=state.chunk) {
        if(stopTransfer || ended) throw new Error('stop')
        const data=await f.slice(offset,offset+state.chunk).arrayBuffer()
        const block=new Uint8Array(4+data.byteLength)
        new DataView(block.buffer).setInt32(0,offset,true)
        block.set(new Uint8Array(data),4)
        await request('part',block)
        $('progress').value=(index+(offset+data.byteLength)/f.size)/count
      }
    } catch(e) {if(!ended) await request('cancel').catch(()=>{});throw e}
    if(count===1) say(state.group?'Снимок добавлен. Можно отправить ещё один.':'Передано на ПК. Осталось выбрать, куда сохранить.')
  }
  async function uploadMany(files) {
    // Decode just one photo at a time, even when a whole album was picked.
    let added=0,repeats=0,skipped=0
    for(let i=0;i<files.length;i++) {
      if(stopTransfer || ended || state.full) break
      $('fileInfo').textContent='Фото '+(i+1)+' из '+files.length
      let jpeg
      try {jpeg=await pageScanner.clean(files[i])} catch {skipped++;continue}
      if(stopTransfer || ended) break
      try {await upload(jpeg,i,files.length);added++}
      catch(e) {
        if(stopTransfer || e.message==='full') break
        if(e.message==='duplicate') repeats++
        else if(e.message==='type' || e.message==='size') skipped++
        else throw e
      }
    }
    resetFile()
    if(ended) return
    const remaining=files.length-added-repeats-skipped
    const result=['Добавлено '+added]
    if(repeats) result.push('повторы '+repeats)
    if(skipped) result.push('не удалось прочитать '+skipped)
    if(remaining) result.push('не отправлено '+remaining)
    say((stopTransfer?'Остановлено. ':'')+result.join(' · '))
  }
  $('sendFile').onclick=()=>run(async()=>{
    if(state.group && batch.length) return uploadMany(batch)
    let f=selected
    if(!f) return
    if(state.group) {
      try {f=await pageScanner.clean(f)}catch {throw new Error('image')}
    }
    if(stopTransfer || ended) return
    await upload(f)
    resetFile()
  })
  $('return').onclick=()=>run(async()=>{
    const f=await markPhoto.result()
    await upload(f)
    clearReceived()
  })
  $('noteToggle').onclick=()=>{
    $('editor').hidden=!$('editor').hidden
    $('noteToggle').setAttribute('aria-expanded',String(!$('editor').hidden))
    if(!$('editor').hidden) $('note').focus()
  }
  $('sendNote').onclick=()=>run(async()=>{
    const value=$('note').value
    if(!value.trim()) return say('Введи текст.')
    await request('note',value)
    $('note').value='';$('noteToggle').click()
    say('Текст передан на ПК.')
  })
  $('download').onclick=()=>run(async()=>{
    const s=state.share
    if(!s || s.size>state.limit) throw new Error('gone')
    const data=new Uint8Array(s.size)
    for(let i=0;i<s.size;) {
      const {bytes}=await request('get',s.id+' '+i)
      if(!bytes.length || state.share?.id!==s.id) throw new Error('gone')
      data.set(bytes,i)
      i+=bytes.length
      $('progress').value=i/s.size
    }
    clearReceived()
    $('received').hidden=false
    if(s.annotate) {
      await markPhoto.open(data)
      $('annotator').hidden=false
    }
    $('result').hidden=$('select').hidden=!s.note;$('save').hidden=s.note
    if(s.note) $('result').value=dec.decode(data)
    else {
      downloadUrl=URL.createObjectURL(new Blob([data],{type:'application/octet-stream'}))
      $('save').href=downloadUrl;$('save').download=s.name
      $('save').textContent='Сохранить · '+sizeOf(s.size)
    }
    await request('done',s.id)
  })
  $('select').onclick=async()=>{
    $('result').focus();$('result').select()
    try {await navigator.clipboard.writeText($('result').value);say('Скопировано.')}
    catch {say('Текст выделен. Выбери «Копировать».')}
  }
  $('clear').onclick=clearReceived
  function cancelPower(){
    $('go').dataset.action=''
    $('screen').hidden=state.access<2
    $('lock').hidden=!state.lock
    $('confirm').hidden=true
  }
  for(const op of ['screen','lock']) $(op).onclick=()=>{
    $('screen').hidden=$('lock').hidden=true
    $('confirm').hidden=false
    $('consequence').textContent=op==='screen'?'Компьютер продолжит работать. Чтобы вернуть изображение, подвигай мышью.':'Сеанс связи завершится. Для входа понадобится разблокировать компьютер.'
    $('go').textContent=op==='screen'?'Погасить':'Заблокировать'
    $('go').dataset.action=op
  }
  function control(op){
    if(busy||ended) return
    request(op).then(()=>{ if(op==='lock') close(); else if(op==='screen') say('Команда передана.') }).catch(e=>say(errors[e.message]||'Не удалось передать команду.'))
  }
  $('go').onclick=()=>{const op=$('go').dataset.action;cancelPower();if(op) control(op)}
  $('back').onclick=cancelPower
  for(const button of document.querySelectorAll('[data-op]')) button.onclick=()=>control(button.dataset.op)
  $('stop').onclick=$('quit').onclick=()=>{
    stopTransfer=true
    const finish=exchange('bye','').catch(()=>{})
    Promise.race([finish,new Promise(resolve=>setTimeout(resolve,900))]).then(()=>close())
  }
  window.addEventListener('pagehide',()=>{if(!ended){exchange('bye','').catch(()=>{});close()}})
  document.addEventListener('visibilitychange',()=>{
    if(!document.hidden && !ended){clearTimeout(pollTimer);pollTimer=setTimeout(heartbeat,80)}
  })
  lastCall=setInterval(clockTick,500)
  $('sub').textContent='Соединяюсь с компьютером…'
  heartbeat()
})()
