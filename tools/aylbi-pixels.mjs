// Local pixel-only reaction test. No input is sent to the desktop.
// The two synthetic scenes exercise the observation boundary. They are
// independent of the authors' game implementations and do not load a URL.
import assert from 'node:assert/strict'
import {once} from 'node:events'
import {spawn} from 'node:child_process'
import {createHash} from 'node:crypto'
import {createRequire} from 'node:module'
import {createInterface} from 'node:readline'
import {existsSync, readFileSync, writeFileSync} from 'node:fs'
import {join,resolve} from 'node:path'

const [out,...extra]=process.argv.slice(2)
if(!out || extra.length || existsSync(out)) throw Error('Expected one new result file')
const prefix=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(prefix,'package.json'))('playwright-core')
const executablePath=[process.env.ATLEYRA_TEST_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p))
const picture=process.env.ATLEYRA_TEST_VISION==='1',reference=process.env.ATLEYRA_TEST_REFERENCE==='1'
const quick=process.env.ATLEYRA_TEST_FAST==='1'
assert.ok(!quick||picture,'Use a visual probe for automatic routing')
assert.ok(!(picture&&reference),'Select only one probe')
const executable=resolve(picture?'build/VisionLab.exe':reference?'build/GroundLab-reference.exe':'build/GroundLab.exe')
const binary=createHash('sha256').update(readFileSync(executable)).digest('hex')
const seed=42, side=640
const viewport={width:side,height:side}
const browser=await chromium.launch({executablePath,headless:true,
  args:['--disable-background-networking','--disable-component-update','--no-first-run']})
let proc

async function reset(page,task) {
  await page.evaluate(({task,seed})=>{
    const canvas=document.querySelector('canvas'), ctx=canvas.getContext('2d')
    const random=()=>((seed=(1664525*seed+1013904223)>>>0)/4294967296)
    const active=new Set(Array.from({length:256},(_,i)=>i))
    const target=()=>({x:30+Math.floor(random()*580),y:30+Math.floor(random()*580)})
    let pos=target()
    window.hits=0
    function draw() {
      ctx.fillStyle='#111827'
      ctx.fillRect(0,0,640,640)
      ctx.fillStyle='#71e9fa'
      if(task==='grid') {
        for(const i of active) ctx.fillRect(i%16*40+4,Math.floor(i/16)*40+4,32,32)
      } else if(task==='aim') {
        ctx.beginPath()
        ctx.arc(pos.x,pos.y,20,0,Math.PI*2)
        ctx.fill()
      } else {
        ctx.font='bold 34px Segoe UI'
        ctx.fillText('Reports',120,200)
      }
    }
    canvas.onclick=e=>{
      const x=e.offsetX,y=e.offsetY
      if(task==='grid') {
        if(x%40<4 || y%40<4 || x%40>=36 || y%40>=36) return
        if(!active.delete(Math.floor(y/40)*16+Math.floor(x/40))) return
      } else if(task==='aim') {
        if(Math.hypot(pos.x-x,pos.y-y)>20) return
        pos=target()
      } else return
      window.hits++
      draw()
    }
    draw()
  },{task,seed})
}

try {
  const page=await browser.newPage({viewport,acceptDownloads:false,serviceWorkers:'block',offline:true})
  await page.setContent('<!doctype html><body style="margin:0"><canvas width="640" height="640"></canvas>')
  // Check hit testing and that only a correct click advances a scene.
  for(const name of ['grid','aim']) {
    await reset(page,name)
    await page.mouse.click(0,0)
    assert.equal(await page.evaluate(()=>window.hits),0)
    const xy=name==='grid'?[20,20]:await page.evaluate(()=>{
      const buf=document.querySelector('canvas').getContext('2d').getImageData(0,0,640,640).data
      const pixels=[]
      for(let i=0;i<buf.length;i+=4) if(buf[i+1]>200) pixels.push(i/4)
      const mid=pixels[Math.floor(pixels.length/2)]
      return [mid%640,Math.floor(mid/640)]
    })
    await page.mouse.click(...xy)
    assert.equal(await page.evaluate(()=>window.hits),1)
    await page.mouse.click(...xy)
    assert.equal(await page.evaluate(()=>window.hits),1)
  }

  proc=spawn(executable,quick?['--auto']:[],{windowsHide:true,stdio:['pipe','pipe','inherit']})
  const exit=once(proc,'exit')
  const line=createInterface({input:proc.stdout})[Symbol.asyncIterator]()
  async function read() {
    const row=await line.next()
    if(row.done) throw Error('Missing ground prediction')
    return JSON.parse(row.value)
  }
  const config=await read()
  const predict=async goal=>{
    const png=(await page.screenshot({type:'png'})).toString('base64')
    proc.stdin.write(JSON.stringify({goal,png})+'\n')
    return read()
  }
  // No position, HTML or expected labels are provided to the agent.
  await reset(page,'warmup')
  const warm=await predict('Open reports')
  assert.equal(warm.route,picture?'image':'local')
  assert.equal(config.protocol,quick?'aylbi-auto-v8-2':picture?'aylbi-picture-v8':undefined)
  const results=[]
  for(const [name,planned,goal] of [
    ['grid',256,'Нажимай по одной голубой плитке за раз, пока все они не погаснут.'],
    ['aim',32,'Нажми на голубой круг. Каждый раз после попадания ищи новый круг.']
  ]) {
    await reset(page,name)
    const start=performance.now(), turns=[]
    let hits=0,reason='complete'
    for(let i=0;i<planned;i++) {
      const t=performance.now(), p=await predict(goal)
      const turn={kind:p.kind,route:p.route,options:p.options?.length,labels:p.labels?.length,call_ms:p.call_ms,read_ms:p.ocr_ms}
      turns.push(turn)
      if(!p.point) {reason=p.kind;break}
      const [x,y]=p.point
      if(![x,y].every(n=>Number.isFinite(n)&&n>=0&&n<1)) {reason='outside';break}
      await page.mouse.click(x*side,y*side)
      if(await page.evaluate(()=>window.hits)!==hits+1) {reason='miss';break}
      turn.elapsed_ms=performance.now()-t
      hits++
    }
    const seconds=(performance.now()-start)/1000
    if(!reference && !picture && turns[0].labels===0)
      assert.equal(turns[0].kind,'Stop','Empty OCR must not report success or invent a click')
    const row={name,hits,planned,reason,seconds,turns}
    if(hits===planned) {
      if(name==='grid') row.clicksPerMinute=hits*60/seconds
      else row.msPerTarget=seconds*1000/hits
    }
    console.log(name,hits,planned,reason,'first frame',turns[0].route,seconds.toFixed(2),'s')
    results.push(row)
  }
  proc.stdin.end()
  assert.equal((await exit)[0],0)
  writeFileSync(out,JSON.stringify({benchmark:'aylbi-pixels-v1',binary,seed,viewport,
    browser:browser.version(),...config,results},null,2)+'\n',{flag:'wx'})
} finally {
  if(proc&&!proc.stdin.writableEnded) proc.stdin.end()
  await browser.close()
}
