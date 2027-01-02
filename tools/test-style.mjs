// Static site smoke, including the offline atlas, using isolated Chromium contexts.
import {createServer} from 'node:http'
import {createRequire} from 'node:module'
import {existsSync,mkdirSync,readFileSync,statSync} from 'node:fs'
import {execFileSync} from 'node:child_process'
import {once} from 'node:events'
import {resolve,extname,sep,join} from 'node:path'
import {pathToFileURL} from 'node:url'
import assert from 'node:assert/strict'
const deps=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(deps,'package.json'))('playwright-core')
const root=resolve('site/dist'),out=resolve('build/.checks/site-style')
const mime={'.webp':'image/webp','.svg':'image/svg+xml','.png':'image/png','.css':'text/css','.js':'text/javascript','.html':'text/html','.gif':'image/gif','.jpg':'image/jpeg'}
mkdirSync(out,{recursive:true})
const server=createServer((req,res)=>{
  let file=decodeURIComponent(new URL(req.url,'http://localhost').pathname)
  const prefix='/Melotte/'
  if(file.startsWith(prefix)) {
    if(file.endsWith('/'))file+='index.html'
    const path=resolve(root,file.slice(prefix.length))
    if(path.startsWith(root+sep) && existsSync(path) && statSync(path).isFile()) {
      res.writeHead(200,{'Content-Type':mime[extname(path)]||'application/octet-stream'})
      res.end(readFileSync(path));return
    }
  }
  res.writeHead(file==='/favicon.ico'?204:404);res.end()
})
server.listen(0,'127.0.0.1')
await once(server,'listening')
const origin='http://127.0.0.1:'+server.address().port,url=origin+'/Melotte/'
const browser=await chromium.launch({headless:true,executablePath:[process.env.ATLEYRA_TEST_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p)),
  args:['--disable-background-networking','--disable-component-update','--no-first-run','--disable-webgl']})
const errors=[]
async function page(width,height,options={}) {
  const p=await browser.newPage({viewport:{width,height},reducedMotion:'reduce',...options})
  if(options.javaScriptEnabled!==false) {
    await p.addInitScript(()=>Object.defineProperty(navigator,'clipboard',{value:{writeText:async text=>{window.copyValue=text}}}))
  }
  p.on('pageerror',e=>errors.push(String(e)))
  p.on('console',msg=>{if(msg.type()==='error'&&!msg.text().includes('favicon')) errors.push(msg.text().slice(0,180))})
  await p.route('**/*',route=>{
    const u=new URL(route.request().url())
    if(u.origin===origin || u.protocol==='file:')return route.continue()
    // The blog and team pages use the authors’ GitHub avatars. Keep the test
    // offline and exercise layout with the project's own square icon.
    if(u.origin==='https://avatars.githubusercontent.com' && /^\/u\/(92445614|104621810)$/.test(u.pathname) &&
       p.url().startsWith(url+'blog/') && route.request().resourceType()==='image')
      return route.fulfill({contentType:'image/svg+xml',body:readFileSync(join(root,'assets/melotte.svg'))})
    errors.push('Unexpected external request '+u.hostname)
    return route.abort()
  })
  p.setDefaultTimeout(6500)
  return p
}
const snap=(p,name)=>p.screenshot({path:join(out,name+'.png'),fullPage:true,animations:'disabled'})
async function fits(p) {
  const layout=await p.evaluate(()=>[document.documentElement.scrollWidth,innerWidth])
  assert.equal(layout[0],layout[1],'No side scrolling '+layout)
}
const readSrc=file=>readFileSync('src/'+file+'.cs','utf8')
const rawNames=readSrc('IslandLook').match(/Skies=\{(.+?)\}/)[1]
const nativeNames=JSON.parse('['+rawNames+']')
const nativeOrder=JSON.parse('['+readSrc('ThemeCarousel').match(/Order=\{(.+?)\}/)[1]+']')
const nativeStandard=readSrc('IslandLayout').match(/Standard="(.+?)"/)[1]
const nativeSets=Array.from(readSrc('IslandLayout').matchAll(/new IslandTheme\((\d+),(\d+),(".*?"|IslandLayout.Standard)\)/g),
  ([,color,id,layout])=>[+color,+id,layout.startsWith('"')?JSON.parse(layout):nativeStandard])
async function swipe(p,selector) {
  const b=await p.locator(selector).boundingBox()
  await p.mouse.move(b.x+b.width*.78,b.y+b.height*.49)
  await p.mouse.down()
  await p.mouse.move(b.x+b.width*.28,b.y+b.height*.47,{steps:5})
  await p.mouse.up()
}
async function checkLooks(p,width) {
  const sample=await p.evaluate(()=>[Looks.ru,Looks.order,Looks.sets])
  assert.deepEqual(sample,[nativeNames,nativeOrder,nativeSets])
  await p.goto(url+'style/#v1-000000')
  await p.waitForFunction(()=>document.documentElement.dataset.sky==='0')
  const ids=[]
  for(let i=0;i<15;i++){
    ids.push(await p.locator('html').getAttribute('data-sky'))
    assert.equal(await p.locator('#look-index').innerText(),(i+1)+' / 15')
    await p.locator('#next').focus()
    await p.keyboard.press('ArrowRight')
  }
  assert.deepEqual(ids.map(Number),nativeOrder)
  assert.equal(await p.locator('#current-look').innerText(),'Тёмная')
  await swipe(p,'#gallery')
  assert.equal(await p.locator('#current-look').innerText(),'Светлая')
  await snap(p,'day-'+width)
  const codes=['#v3-0A2220-11001-0312-0123-012-012',
    '#v3-102000-'+nativeStandard+'-01413327001937',
    '#v3-812000-'+nativeStandard+'-60312416000004']
  for(const hash of codes) {
    await p.goto(url+'style/'+hash)
    await p.waitForFunction(h=>!document.querySelector('#workbench').hidden &&
      (h.split('-').length===8?!document.querySelector('#painting').hidden &&
        document.querySelector('#painting').dataset.job.startsWith(h.slice(-14)):
        document.documentElement.dataset.sky==='10'),hash)
    await p.click('#copy')
    await p.waitForFunction(h=>window.copyValue?.endsWith(h),hash)
    await fits(p)
    if(hash.endsWith('1937'))await snap(p,'paint-'+width)
  }
  for(const hash of ['#v3-0F2220-'+nativeStandard,'#v3-002220-'+nativeStandard,
    '#v3-002220-'+nativeStandard+'-02312116000004','#v3-002220-'+nativeStandard+'-10313616000004',
    '#v3-022220-'+nativeStandard+'-10312416000004','#v3-002220-'+nativeStandard+'-60312416000004-secret']){
    await p.goto(url+'style/'+hash)
    await p.locator('#broken').waitFor({timeout:2000})
  }
}
async function waitForSettings(p) {
  // The scale controls already have a box while the map is still covering
  // them. An early scrollIntoView on a sticky scene can change the chapter.
  await p.waitForFunction(()=>{
    const button=document.querySelector('.prefs-size button:last-child')
    if(!button||button.closest('[inert]'))return false
    const r=button.getBoundingClientRect()
    return button.contains(document.elementFromPoint(r.left+r.width/2,r.top+r.height/2))
  })
}
async function checkReel(p) {
  await waitForSettings(p)
  await p.locator('.look-next').waitFor()
  const n=()=>p.locator('.reel-art').getAttribute('data-id')
  const prior=await n()
  await swipe(p,'.prefs-reel')
  const after=await n()
  assert.notEqual(after,prior)
  await p.locator('.look-next').focus()
  await p.keyboard.press('ArrowLeft')
  assert.equal(await n(),prior)
  assert.ok((await p.locator('.stepcount').innerText()).includes('3 /'))
  const track=await p.evaluate(()=>scrollY)
  for(const scale of ['85%','100%','115%']) {
    await p.locator('.prefs-size').getByText(scale,{exact:true}).click()
    await fits(p)
    await p.evaluate(()=>new Promise(resolve=>requestAnimationFrame(resolve)))
    assert.ok(Math.abs(await p.evaluate(()=>scrollY)-track)<2,'Scale change moved the scroll track')
  }
  await p.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))))
  assert.ok((await p.locator('.stepcount').innerText()).includes('3 /'),'Still showing settings')
  assert.equal(await p.locator('.appearance').getAttribute('data-scale'),'2')
  if(p.url().startsWith('file:'))assert.equal(await p.locator('a.try-look').count(),0)
  else {
    const current=await p.locator('.try-look').innerText()
    await p.locator('.try-look').click()
    await p.locator('#workbench').waitFor()
    assert.equal(await p.locator('#current-look').innerText(),current)
    assert.equal(await p.locator('html').getAttribute('data-scale'),'2')
  }
}
async function checkDownloads(p,lang,width) {
  await p.goto(url+'?intro=0&lang='+lang+'#download')
  const sheet=p.locator('dialog[open] .sheetBody')
  await sheet.waitFor()
  const packages=await sheet.locator('.downloads a').evaluateAll(links=>links.map(l=>l.href.split('/').pop()))
  assert.deepEqual(packages,['Atleyra-Setup.exe','Atleyra.exe','Atleyra-Linux-x86_64.tar.gz','Atleyra-Linux-Lite-x86_64.tar.gz'])
  assert.equal(await sheet.locator('.main-get').innerText(),lang==='ru'?'Установить для Windows':'Windows installer')
  assert.ok(await sheet.evaluate(el=>el.scrollWidth<=el.clientWidth+1))
  await fits(p)
  await p.screenshot({path:join(out,'download-'+lang+'-'+width+'.png'),animations:'disabled'})
  await sheet.locator('.install-help summary').focus()
  await p.keyboard.press('Enter')
  await sheet.locator('.install-help[open]').waitFor()
  await p.keyboard.press('Escape')
  await sheet.waitFor({state:'detached'})
}
async function route(p,num) {
  await p.locator('.route[data-way="'+num+'"]').click()
  await p.waitForFunction(()=>!document.querySelector('.enroute').inert)
  await p.waitForFunction(()=>document.querySelector('.stepcount').textContent.trim().startsWith('1 /'))
  const pause=p.locator('.chapters .pause')
  if(await pause.isVisible()) {
    const old=await p.locator('html').getAttribute('class')
    await pause.click()
    assert.notEqual(await p.locator('html').getAttribute('class'),old)
    await pause.click()
  }
  await p.locator('.chapters .later').click()
  await p.waitForFunction(()=>document.querySelector('.stepcount').textContent.trim().startsWith('2 /'))
  await p.locator('.chapters .earlier').click()
  await p.waitForFunction(()=>document.querySelector('.stepcount').textContent.trim().startsWith('1 /'))
}
async function checkVisionStory() {
  for(const [width,height] of [[1440,900],[1024,760],[844,390],[390,844],[320,640]]) {
    const p=await page(width,height,{javaScriptEnabled:width!==320,reducedMotion:width>1024?'no-preference':'reduce'})
    await p.goto(url+'blog/')
    await fits(p)
    if(width===1440 || width===390) await p.locator('.vision-teaser').screenshot({path:join(out,'vision-link-'+width+'.png')})
    await p.locator('.vision-teaser').click()
    assert.equal(p.url(),url+'blog/aylbi-vision/')
    assert.equal(await p.locator('.v-sky circle').count(),564)
    await fits(p)
    const clipped=()=>p.evaluate(()=>[...document.querySelectorAll('.vision h1,.vision h2,.vision p,.vision label,.vision .v-screen,.vision dd,.vision li,.vision .v-bars,.vision a')]
      .filter(el=>el.offsetWidth && (el.getBoundingClientRect().left < -1 || el.getBoundingClientRect().right>innerWidth+1 || el.scrollWidth>el.clientWidth+2 && getComputedStyle(el).display!=='inline'))
      .map(e=>[e.tagName,e.className,e.textContent.trim().slice(0,30),e.scrollWidth,e.clientWidth]))
    assert.deepEqual(await clipped(),[])
    assert.equal(await p.locator('.v-find-after').isVisible(),true)
    assert.equal(await p.locator('.v-point:visible').count(),1)
    assert.equal(await p.locator('.v-screen img').evaluate(i=>i.complete&&i.naturalWidth===720),true)
    await p.screenshot({path:join(out,'vision-'+width+'.png'),animations:'disabled'})
    if(width===1440 || width===390) await snap(p,'vision-full-'+width)
    await p.locator('[for=v-before]').click()
    assert.equal(await p.locator('.v-find-before').isVisible(),true)
    assert.equal(await p.locator('.v-point:visible').count(),0)
    await p.locator('[for=v-missing]').click()
    assert.equal(await p.locator('.v-missing-before').isVisible(),true)
    assert.equal(await p.locator('.v-absent-before').isVisible(),true)
    await p.locator('#v-before').focus()
    await p.keyboard.press('ArrowRight')
    assert.equal(await p.locator('.v-missing-after').isVisible(),true)
    assert.equal(await p.locator('.v-point:visible').count(),0)
    await fits(p)
    await p.locator('#v-missing').focus()
    await p.keyboard.press('ArrowLeft')
    assert.equal(await p.locator('.v-search-after').isVisible(),true)
    if(width===1440) {
      await p.evaluate(()=>document.documentElement.style.fontSize='200%')
      await fits(p)
      assert.deepEqual(await clipped(),[])
    }
    await p.locator('header .small-cta').click()
    await p.locator('.crew-teaser').click()
    await p.locator('.return-link').click()
    assert.equal(p.url(),url+'blog/')
    await p.close()
  }
  console.log('vision article, 564 results, both examples, keyboard, team, zoom, no JS OK')
}
async function checkMapAndStyles() {
  for(const [width,height] of [[1360,840],[390,844],[320,640]]) {
    const p=await page(width,height)
    await p.goto(url+'style/#v1-412100')
    await p.locator('#workbench').waitFor()
    assert.equal(await p.locator('#color-name').innerText(),'Золото')
    assert.equal(new Set(await p.locator('.walls button i').evaluateAll(nodes=>nodes.map(e=>getComputedStyle(e).background))).size,15)
    await fits(p);await snap(p,'look-'+width)
    await p.click('#music')
    await p.selectOption('#shape','2')
    await p.selectOption('#size','2')
    await p.click('#language')
    assert.equal(await p.locator('html').getAttribute('lang'),'en')
    await p.locator('#copy').focus();await p.keyboard.press('Enter')
    await p.waitForFunction(()=>!!window.copyValue)
    assert.equal(await p.evaluate(()=>window.copyValue),'https://fxfd24.github.io/Melotte/style/#v1-412220')
    await fits(p);await snap(p,'player-'+width)
    await p.click('#colors button[data-ink="5"]')
    await p.click('#walls button[data-sky="3"]')
    assert.equal(new URL(p.url()).hash,'#v1-532220')
    for(const [id,key] of [[7,'760000'],[8,'870000'],[9,'980000']]) {
      await p.selectOption('#theme',String(id))
      const head='#v2-'+key.slice(0,2)+'2220-'
      assert.ok(new URL(p.url()).hash.startsWith(head))
      await p.reload()
      await p.locator('#workbench').waitFor()
      assert.equal(await p.locator('#theme').inputValue(),String(id))
      await fits(p)
    }
    await p.click('#language')
    await p.selectOption('#theme','5')
    assert.equal(new URL(p.url()).hash,'#v2-142220-01212-0312-0623-012-102')
    await p.click('#customize summary')
    await p.selectOption('#group','2')
    await p.click('#buttons>div:first-child button:last-child')
    await p.click('#buttons>div:last-child button:last-child')
    assert.equal(await p.locator('#play-keys>*').count(),1)
    assert.equal(await p.locator('#buttons>div:nth-child(2) button:last-child').isDisabled(),true)
    await p.selectOption('#option-0','1')
    await p.selectOption('#group','3')
    await p.click('#buttons>div:first-child button:nth-of-type(2)')
    await p.click('#copy')
    const v2='#v2-142220-11212-0312-0623-517-012'
    assert.equal(await p.evaluate(()=>window.copyValue),'https://fxfd24.github.io/Melotte/style/'+v2)
    await p.reload()
    await p.locator('#play-keys b').waitFor()
    assert.equal(await p.locator('#play-keys>*').count(),1)
    assert.equal(await p.locator('#theme').inputValue(),'0')
    await fits(p);await snap(p,'theme-'+width)
    await checkLooks(p,width)
    for(const corrupt of ['0000-0123-012-012','5678-0123-012-012','0123-0123-567-012','0123-0123-012-013']) {
      await p.goto(url+'style/#v2-142220-11212-'+corrupt)
      await p.locator('#broken').waitFor({timeout:2000})
    }
    await p.click('#language')
    await p.goto(url+'style/#v1-012344?token=private')
    await p.locator('#broken').waitFor()
    await p.click('#reset');await p.locator('#workbench').waitFor()
    assert.equal(await p.locator('#color-name').innerText(),'Aqua')
    await p.evaluate(()=>{navigator.clipboard.writeText=async()=>{throw Error('denied')}})
    await p.click('#copy');await p.locator('#manual').waitFor()
    assert.equal(await p.locator('#manual').inputValue(),'https://fxfd24.github.io/Melotte/style/#v1-000000')
    await fits(p)
    for (const lang of ['ru','en']) await checkDownloads(p,lang,width)
    await p.close()
    console.log('style',width,'OK')
  }
  const raw=await page(320,640,{javaScriptEnabled:false})
  await raw.goto(url+'style/#v1-412100');await raw.locator('#plain').waitFor()
  await raw.goto(url);await raw.locator('.still').waitFor()
  assert.deepEqual(await raw.locator('.still a[href$=".exe"]').evaluateAll(links=>links.map(l=>l.href.split('/').pop())),
    ['Atleyra-Setup.exe','Atleyra.exe'])
  await raw.close()
  const narrow=await page(360,790)
  for(const [anchor,expected] of [['themes-26','Сияние'],['paint-26','Перевал']]) {
    await narrow.goto(url+'blog/2.6.0/')
    await narrow.locator('#'+anchor+' a[href*="style/#"]').click()
    await narrow.locator('#workbench').waitFor()
    assert.equal(await narrow.locator('#current-look').innerText(),expected)
    await fits(narrow)
  }
  await narrow.goto(url+'blog/developers/')
  await narrow.locator('.journal-switch').waitFor()
  for(const b of await narrow.locator('[data-kind-filter]').all()) {
    await b.click()
    assert.equal(await b.getAttribute('aria-pressed'),'true');await fits(narrow)
  }
  for(const name of ['fxfd24','JohnSili']){
    await narrow.goto(url+'blog/developers/'+name+'/')
    assert.equal(await narrow.locator('a[href="https://github.com/'+name+'"]').count()>0,true)
  }
  await narrow.close()
  console.log('no JS, team and filters OK')
  for (const n of [0,1]) {
    const p=await page(n?390:1280,840,{reducedMotion:n?'reduce':'no-preference'})
    await p.goto(url);await route(p,n)
    await p.goto(url+'?scene=appearance&mode=settings&intro=0')
    await checkReel(p)
    if(!n) {
      await p.goto(url+'?scene=appearance&mode=settings&intro=0')
      // Recreate Chromium moving the sticky page *before* the first button
      // receives focus, in a single frame. The next real wheel must still work.
      await waitForSettings(p)
      const drift=await p.evaluate(()=>{
        const y=scrollY, control=document.querySelector('.prefs-size button')
        window.scrollBy({top:-Math.round(innerHeight*.47),behavior:'instant'})
        const moved=y-scrollY
        control.focus({preventScroll:true})
        return [moved,Math.abs(scrollY-y)]
      })
      assert.ok(drift[0]>300 && drift[1]<2,'Restore the visible step on first focus '+drift)
      await p.keyboard.press('Tab')
      assert.equal(await p.locator('.prefs-size button:focus').innerText(),'100%')
      await p.keyboard.press('Enter')
      assert.equal(await p.locator('.appearance').getAttribute('data-scale'),'1')
      await p.goto(url+'?scene=appearance&mode=settings&intro=0')
      await waitForSettings(p)
      await p.locator('.prefs-size').getByText('115%',{exact:true}).click()
      assert.equal(await p.locator('.appearance').getAttribute('data-scale'),'2')
      await p.mouse.wheel(0,440)
      await p.waitForFunction(()=>document.querySelector('.stepcount').innerText.includes('4 /'))
    }
    await p.close()
    console.log('atlas',n,'OK')
  }
  const offline=join(out,'offline')
  execFileSync('python',['-B','-m','zipfile','-e',join(root,'presets/melotte-presets.zip'),offline])
  const p=await page(390,844)
  await p.context().setOffline(true)
  await p.goto(pathToFileURL(join(offline,'atlas.html')).href)
  await route(p,1)
  await p.goto(pathToFileURL(join(offline,'atlas.html')).href+'?scene=appearance&mode=settings&intro=0')
  await checkReel(p);await p.close()
  assert.deepEqual(errors,[])
  console.log('offline ZIP and console OK')
}
try {
  await checkVisionStory()
  assert.deepEqual(errors,[])
  if(!process.argv.includes('--vision-only')) await checkMapAndStyles()
} catch(e) {
  console.error(errors.slice(0,6));throw e
} finally {await browser.close();server.close()}
