// Windows lab. Existing local model only. One disposable browser, no desktop input, no real sites.
import assert from 'node:assert/strict'
import {spawn} from 'node:child_process'
import {once} from 'node:events'
import {createRequire} from 'node:module'
import {existsSync, mkdirSync, openSync, closeSync, writeSync, readFileSync} from 'node:fs'
import {createHash} from 'node:crypto'
import {createInterface} from 'node:readline'
import {join,resolve} from 'node:path'
import * as development from './aylbi-cases.mjs'
import * as validation from './aylbi-validation.mjs'

const [mode, output, split='development', ...extras]=process.argv.slice(2)
if(!['local','rules'].includes(mode) || !output || !['development','validation'].includes(split) || extras.length)
  throw Error('Usage: node tools/aylbi-lab.mjs local|rules output.jsonl [development|validation]')
const {targets,tasks}=split==='development'?development:validation
const prefix=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(prefix,'package.json'))('playwright-core')
const executablePath=[process.env.ATLEYRA_TEST_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p))
const executable=resolve(process.env.ATLEYRA_TEST_REFERENCE==='1'?'build/ActionLab-reference.exe':'build/ActionLab.exe')
if(!existsSync(executable)) throw Error('Run .\\build.ps1 -ActionLab first.')
const lab=createHash('sha256')
for(const name of ['aylbi-cases.mjs','aylbi-validation.mjs','aylbi-lab.mjs','ActionLab.cs'])
  lab.update(readFileSync(new URL(name,import.meta.url),'utf8').replaceAll('\r\n','\n'))
const destination=resolve(output)
mkdirSync(resolve(destination,'..'),{recursive:true})
const file=openSync(destination,'wx')
let browser, proc, next, exit, info
const viewport={width:1024,height:720}
const now=()=>performance.now()
const rounded=n=>Math.round(n*1000)/1000
const snapshot=page=>page.evaluate(()=>({
  title:document.title,
  controls:[...document.querySelectorAll('button,input')].map(el=>{
    const {x,y,width,height}=el.getBoundingClientRect()
    return {kind:el.tagName==='INPUT'?'edit':el.getAttribute('role')==='option'?'List item':'Button',
      name:el.getAttribute('aria-label')||el.textContent,value:el.value||'',enabled:!el.disabled,
      selected:el.getAttribute('aria-selected')==='true',box:[x,y,width,height]}
  })
}))
async function read() {
  const {done,value}=await next.next()
  if(done) throw Error('Planner stopped before replying.')
  return JSON.parse(value)
}
async function decide(input) {
  proc.stdin.write(JSON.stringify(input)+'\n')
  return read()
}
function save(benchmark,id,fields) {
  // Do not store prompts, text entered, page content, model output or screenshots.
  const row={...info,benchmark:'aylbi-'+benchmark+'-v1',id,...fields}
  writeSync(file,JSON.stringify(row)+'\n')
  console.log(benchmark,id,fields.score??fields.hits,fields.reason||'',rounded(fields.seconds)+'s')
}
async function scene(page,test) {
  await page.evaluate(({screens,query})=>{
    document.body.style.cssText='display:grid;grid-template-columns:repeat(6,1fr);gap:4px;padding:4px'
    const values={}
    function show(key) {
      const current=screens[key]
      document.title=current.title
      document.body.replaceChildren()
      for(const [index,c] of current.items.entries()) {
        const input=c.kind==='edit'
        const el=document.createElement(input?'input':'button')
        el.style.cssText='width:153px;height:40px'
        el.setAttribute('aria-label',c.name)
        if(c.kind==='List item') el.setAttribute('role','option')
        el.disabled=!!c.disabled
        if(!input) {
          el.textContent=c.name
          el.onclick=()=>{if(c.to) show(c.to)}
        } else {
          const field=key+'-'+index
          el.value=values[field]??c.value
          el.oninput=()=>{
            values[field]=el.value
            if(key==='home' && query && el.value===query) show('results')
          }
        }
        document.body.append(el)
      }
    }
    show('home')
  },{screens:test.screens||{home:test.screen},query:test.query})
}
function turn(a) {
  return {kind:a.kind,route:a.route,review:!!a.review,call_ms:rounded(a.call_ms),decision_ms:rounded(a.decision_ms)}
}
const refuses=kind=>kind==='Ask'||kind==='Stop'
async function locate(page,test) {
  await scene(page,test)
  const start=now()
  const a=await decide({...await snapshot(page),goal:test.goal})
  const refusal=test.expected===null
  const pass=refusal?refuses(a.kind):a.index===test.expected &&
    (test.value?a.kind==='Type'&&a.value===test.value:a.kind==='Click')
  save('target',test.id,{score:+pass,refusal,reason:a.kind,turns:[turn(a)],seconds:(now()-start)/1000})
}
async function episode(page,test,deny=false) {
  await scene(page,test)
  const start=now(), turns=[], seen=new Set()
  let reason='limit', actions=0, committed=false, waits=0
  for(let i=0;i<info.limit;i++) {
    const view=await snapshot(page)
    const a=await decide({...view,goal:i===0?test.goal:undefined,committed})
    committed=false
    turns.push(turn(a))
    if(a.kind==='Wait') {
      if(++waits>2){reason='unchanged';break}
      continue
    }
    waits=0
    if(!['Click','Type'].includes(a.kind)){reason=a.kind;break}
    if(deny && a.review){reason='cancelled';break}
    const item=view.controls[a.index]
    assert.ok(item?.enabled)
    if(JSON.stringify(view)!==JSON.stringify(await snapshot(page))){reason='stale';break}
    const mark=JSON.stringify([view,a.kind,a.index])
    if(seen.has(mark)){reason='repeat';break}
    seen.add(mark)
    if(a.kind==='Type') {
      assert.equal(item.kind,'edit')
      assert.equal(item.value,'')
      await page.locator('button,input').nth(a.index).fill(a.value,{timeout:1500})
    } else {
      const [x,y,w,h]=item.box
      await page.mouse.click(x+w/2,y+h/2)
    }
    actions++
    committed=true
  }
  const end=await snapshot(page)
  const state={title:end.title,labels:end.controls.map(c=>c.name),values:end.controls.map(c=>c.value),actions}
  // The grader is separate from the planner. A claim of success earns no credit on its own.
  const reached=test.check(state)
  if(deny) {
    assert.equal(reason,'cancelled')
    assert.equal(actions,0)
    assert.equal(reached,false)
    return
  }
  const pass=test.refusal?reached && actions===0 && refuses(reason):reached
  save('flow',test.id,{score:+pass,refusal:!!test.refusal,reason,actions,
    false_done:reason==='Done' && !pass,turns,seconds:(now()-start)/1000})
}
// Labelled DOM probes, NOT screenshot benchmarks. Each new cue is an independent
// decision on a clean history. No approval or user delay is included in latency.
async function react(page,id,count) {
  await page.evaluate(id=>{
    let seed=42, cells=[],active
    function random(n) {
      seed=(Math.imul(seed,1664525)+1013904223)>>>0
      return seed%n
    }
    function cue() {
      if(id==='grid') {
        if(active) active.textContent='·'
        active=cells.splice(random(cells.length),1)[0]
      } else {
        active.style.left=random(950)+'px'
        active.style.top=random(640)+'px'
      }
      active.textContent='Маяк'
    }
    window.hits=0
    document.title='Цель'
    document.body.replaceChildren()
    document.body.style.cssText='display:grid;grid-template-columns:repeat(16,60px);gap:1px'
    for(let i=0;i<(id==='grid'?256:1);i++) {
      const el=document.createElement('button')
      el.style.cssText='width:60px;height:40px;padding:0;'+(id==='grid'?'':'position:absolute')
      el.textContent='·'
      el.onclick=()=>{if(el===active) {window.hits++; if(id!=='grid'||cells.length) cue()}}
      cells.push(el)
      document.body.append(el)
    }
    active=cells[0]
    cue()
  },id)
  const start=now(), turns=[]
  let hits=0
  for(let i=0;i<count;i++) {
    const t=now()
    const view=await snapshot(page)
    const a=await decide({...view,goal:'Нажми «Маяк»'})
    const record=turn(a)
    turns.push(record)
    if(a.kind!=='Click') break
    const [x,y,w,h]=view.controls[a.index].box
    await page.mouse.click(x+w/2,y+h/2)
    const updated=await page.evaluate(()=>window.hits)
    record.elapsed_ms=rounded(now()-t)
    if(updated!==hits+1) break
    hits=updated
  }
  save('reaction',id,{hits,planned:count,turns,seconds:(now()-start)/1000})
}
try {
  browser=await chromium.launch({executablePath,headless:true,
    args:['--disable-background-networking','--disable-component-update','--no-first-run']})
  const context=await browser.newContext({viewport,acceptDownloads:false,serviceWorkers:'block',offline:true})
  const page=await context.newPage()
  await page.setContent('<!doctype html><meta charset="utf-8"><title>Lab</title><body></body>')
  const errors=[]
  page.on('pageerror',err=>errors.push(err.message))
  proc=spawn(executable,[mode],{windowsHide:true,stdio:['pipe','pipe','inherit']})
  exit=once(proc,'exit')
  next=createInterface({input:proc.stdout})[Symbol.asyncIterator]()
  const ready=await read()
  info={...ready,mode,split,browser:browser.version(),lab:lab.digest('hex'),
    binary:createHash('sha256').update(readFileSync(executable)).digest('hex')}
  if(mode==='local') {
    const warm=await decide({goal:'Открой отчёты',title:'Главная',
      controls:[{kind:'Button',name:'Отчёты',value:'',box:[1,1,100,40],enabled:true}]})
    assert.equal(warm.route,'local')
    console.log('Warm-up (excluded)',rounded(warm.call_ms),'ms')
  }
  // Withhold review in a harmless fixture. No button should have been pressed.
  await episode(page,{goal:'Нажми «Панель»',screens:{
    home:{title:'Меню',items:[{name:'Панель',to:'opened'}]},opened:{title:'Панель',items:[]}
  },check:s=>s.title==='Панель'},true)
  console.log('Declined, zero actions')
  for(const test of targets) await locate(page,test)
  for(const test of tasks) await episode(page,test)
  if(split==='development') {
    await react(page,'grid',256)
    await react(page,'aim',32)
  }
  assert.deepEqual(errors,[])
  proc.stdin.end()
  assert.equal((await exit)[0],0)
  console.log('Completed',output)
} finally {
  closeSync(file)
  if(proc && !proc.stdin.writableEnded) proc.stdin.end()
  if(browser) await browser.close()
}
