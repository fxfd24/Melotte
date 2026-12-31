// Run after build.ps1 -PhoneLab, with playwright-core in a throwaway prefix.
// Browser and PC fixtures use only loopback, no extensions or personal data.
import {createRequire} from 'node:module'
import {readFileSync,existsSync,writeFileSync} from 'node:fs'
import {createInterface} from 'node:readline'
import {spawn} from 'node:child_process'
import {once} from 'node:events'
import {resolve,join} from 'node:path'
import assert from 'node:assert/strict'
const prefix=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(prefix,'package.json'))('playwright-core')
const out=resolve('build/.checks/phone-lab')
const browser=await chromium.launch({headless:true,executablePath:[process.env.ATLEYRA_TEST_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p)),
  args:['--disable-background-networking','--disable-component-update','--no-first-run']})
const errors=[]
const pause=ms=>new Promise(resolve=>setTimeout(resolve,ms))
async function until(fn,timeout=7000){
  const start=Date.now()
  while(Date.now()-start<timeout) {
    const x=await fn()
    if(x) return x
    await pause(65)
  }
  throw new Error('Timed out waiting for '+fn.toString().slice(0,150))
}
async function lab(mode,test,{plainHttp=false}={}) {
  const p=spawn(resolve('build/PhoneLab.exe'),[mode],{windowsHide:true})
  const contexts=[]
  p.stderr.on('data',d=>console.error(String(d).replace(/#[A-Za-z0-9_-]+/g,'#test')))
  const lines=createInterface({input:p.stdout})[Symbol.asyncIterator]()
  const receive=async()=>JSON.parse((await lines.next()).value)
  const ask=async op=>{p.stdin.write(op+'\n');return receive()}
  const must=async op=>{const r=await ask(op);assert.ok(r.ok,op+' '+r.result);return r}
  async function phone(url,width=390) {
    const context=await browser.newContext({viewport:{width,height:844},isMobile:true,hasTouch:true,deviceScaleFactor:1.4,acceptDownloads:true,locale:'ru-RU'})
    contexts.push(context)
    const page=await context.newPage()
    page.setDefaultTimeout(8500)
    page.on('pageerror',e=>errors.push(e.message))
    page.on('console',msg=>{if(msg.type()==='error') errors.push(msg.text().replace(/#.*/,'#lab'))})
    const source=new URL(url)
    assert.equal(source.hostname,'127.0.0.1')
    // Chromium treats localhost as secure. Give the browser an ordinary HTTP
    // origin as well. All resources and messages still go only to the lab.
    const origin=plainHttp?'http://atleyra.test':source.origin
    await page.route('**/*',async route=>{
      const req=route.request(),target=new URL(req.url())
      if(target.origin!==origin||target.search||target.hash)return route.abort()
      if(!plainHttp)return route.continue()
      const headers={...req.headers()}
      if(headers.origin) {
        assert.equal(headers.origin,origin)
        headers.origin=source.origin
      }
      const response=await route.fetch({url:source.origin+target.pathname,headers,maxRedirects:0})
      await route.fulfill({response})
    })
    await page.goto(origin+'/'+source.hash)
    assert.equal(await page.evaluate(()=>isSecureContext),!plainHttp)
    await page.waitForFunction(()=>location.hash==='')
    return page
  }
  try{
    const {url}=await receive()
    const page=await phone(url)
    const snap=(name)=>page.screenshot({path:join(out,name+'.png'),fullPage:true})
    if(mode!=='Group') {
      await page.locator('#pass').waitFor()
      const pin=(await page.innerText('#pass')).replaceAll(' ','')
      const s=await must('view')
      assert.equal(s.stage,'Compare');assert.equal(s.pin,pin)
      assert.equal((await ask('offer')).ok,false)
      assert.equal(s.controls,0)
      await snap('phone-compare')
      await must('approve')
    }
    await page.locator('#home').waitFor()
    assert.equal(await page.locator('#player').isVisible(),false)
    await test({ask,must,page,snap,url,phone})
    console.log('PASS',plainHttp?'HTTP origin (simulated via loopback)':'Wi-Fi protocol (loopback)',mode)
  } catch(e) {
    if(contexts[0]?.pages().length) {
      const a=contexts[0].pages()[0]
      console.error('Browser state',(await a.innerText('body')).slice(0,180),errors.slice(-4))
      await a.screenshot({path:join(out,'failure.png'),fullPage:true}).catch(()=>{})
    }
    throw e
  } finally {
    for(const context of contexts) await context.close()
    if(p.exitCode===null) {p.stdin.end('quit\n');await Promise.race([once(p,'exit'),pause(2000)]);if(p.exitCode===null) p.kill()}
  }
}
try {
  await lab('Personal',async({page,must,snap})=>{
    await snap('phone-transfer')
    await page.click('#noteToggle')
    const note='Конспект\n<em>Остаться текстом</em> ❤️'
    await page.fill('#note',note);await page.click('#sendNote')
    await until(async()=>(await must('view')).text===note)
    await must('take')
    await must('media');await page.locator('#player').waitFor()
    await page.click('[data-op=toggle]')
    await until(async()=>(await must('view')).action==='toggle')
    await must('full');await page.locator('#lock').waitFor()
    await snap('phone-player')
    await page.click('#screen');await page.click('#back')
    assert.equal((await must('view')).controls,1)
    await page.click('#screen');await page.click('#go')
    await until(async()=>(await must('view')).action==='screen')
    await must('revoke')
    await page.click('[data-op=louder]')
    await page.locator('#player').waitFor({state:'hidden'})
    assert.equal((await must('view')).controls,2)
    await must('offer')
    await page.click('#download')
    await page.locator('#result').waitFor()
    assert.equal(await page.inputValue('#result'),'Открыть в понедельник\nhttps://example.org/')
    await until(async()=>!(await must('view')).offered)
    await must('share');await page.click('#download')
    const [download]=await Promise.all([page.waitForEvent('download'),page.click('#save')])
    const bytes=readFileSync(await download.path())
    assert.ok(bytes.equals(Buffer.from(Array.from({length:644000},(_,i)=>i%256))))
    await must('moment');await page.click('#download')
    await page.locator('#drawing').waitFor()
    const rect=await page.locator('#drawing').boundingBox()
    assert.ok(rect)
    await page.mouse.move(rect.x+30,rect.y+50)
    await page.mouse.down();await page.mouse.move(rect.x+120,rect.y+100,{steps:8});await page.mouse.up()
    await snap('phone-ink')
    await page.click('#return')
    await until(async()=>(await must('view')).name==='Markup.jpg')
    await must('take')
    await must('slides');await page.locator('#slide').waitFor()
    assert.match(await page.innerText('#speaker'),/Открой/)
    await snap('phone-slides')
    await page.click('[data-op=slide-next]')
    await until(async()=>(await must('view')).action==='slide-next')
    await must('slide2')
    await page.waitForFunction(()=>document.querySelector('#slideNumber').textContent.includes('2 из 4'))
    await must('no-slides');await page.locator('#slides').waitFor({state:'hidden'})
    await page.setInputFiles('#file',join(out,'input.jpg'))
    await page.click('#crop')
    await page.locator('#page').waitFor()
    await snap('phone-scan')
    await page.click('#straighten')
    await page.waitForFunction(()=>document.querySelector('#fileInfo').textContent.includes('Scan'))
    await page.click('#sendFile')
    await until(async()=>(await must('view')).name==='Scan.jpg')
    await must('pdf')
    const ocr=await must('ocr')
    assert.ok(ocr.result.length>8)
    console.log('OCR',ocr.result.slice(0,90).replace(/\s+/g,' '))
    await must('take')
    await page.click('#stop')
    await until(async()=>(await must('view')).stage==='Ended')
  })
  await lab('Guest',async({page,must,ask})=>{
    assert.equal((await ask('full')).ok,false)
    assert.equal((await ask('offer')).ok,false)
    assert.ok(!await page.isVisible('#noteToggle'))
    await page.setInputFiles('#file',{name:'File.txt',mimeType:'text/plain',buffer:Buffer.alloc(900000,77)})
    await page.click('#sendFile')
    await until(async()=>(await must('view')).bytes===900000)
    assert.equal((await must('take')).stage,'Ended')
  })
  await lab('Group',async({page,must,url,phone,snap})=>{
    const b=await phone(url,320)
    await b.locator('#home').waitFor()
    for(const a of [page,b]){
      await a.setInputFiles('#file',join(out,'input.jpg'))
      await a.click('#sendFile')
      await a.locator('#message').waitFor()
    }
    assert.match(await b.innerText('#message'),/уже/)
    assert.equal((await must('view')).pages,1)
    assert.equal(await b.locator('#file').getAttribute('multiple')!==null,true)
    await b.setInputFiles('#file',[join(out,'input.jpg'),join(out,'screen.png')])
    await b.locator('#fileInfo').filter({hasText:'Выбрано фото · 2'}).waitFor()
    await b.click('#sendFile')
    await until(async()=>(await must('view')).pages===2)
    await b.locator('#message').filter({hasText:'Добавлено 1 · повторы 1'}).waitFor()
    await must('pdf');await snap('phone-group')
    assert.ok(readFileSync(join(out,'book.pdf')).includes(Buffer.from('/Count 2')))
    await must('stop')
  })
  await lab('Group',async({page,phone,url,must,ask})=>{
    const b=await phone(url,320)
    await b.locator('#home').waitFor()
    assert.equal((await ask('full')).ok,false)
    assert.equal((await ask('offer')).ok,false)
    await Promise.all([page,b].map(async (device,i)=>{
      await device.setInputFiles('#file',join(out,i?'screen.png':'input.jpg'))
      await device.click('#sendFile')
      await device.locator('#message').waitFor()
    }))
    await until(async()=>(await must('view')).pages===2)
    await must('pdf')
    assert.ok(readFileSync(join(out,'book.pdf')).includes(Buffer.from('/Count 2')))
    await must('stop')
  })
  await lab('Personal',async({page,must})=>{
    await page.click('#noteToggle')
    await page.fill('#note','Текст по Wi-Fi')
    await page.click('#sendNote')
    await until(async()=>(await must('view')).text==='Текст по Wi-Fi')
    await must('take')
    await must('offer');await page.click('#download')
    await page.locator('#result').waitFor()
    await page.click('#stop')
    await until(async()=>(await must('view')).stage==='Ended')
  },{plainHttp:true})
  assert.deepEqual(errors,[])
} finally {await browser.close()}
