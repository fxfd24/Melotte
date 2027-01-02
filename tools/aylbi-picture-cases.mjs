// Small development set. No source annotations, OSWorld-G screenshots, real
// accounts or mouse events. The visible example uses the article's exact SVG.
import assert from 'node:assert/strict'
import {once} from 'node:events'
import {spawn} from 'node:child_process'
import {createHash} from 'node:crypto'
import {createRequire} from 'node:module'
import {createInterface} from 'node:readline'
import {existsSync, readFileSync, writeFileSync} from 'node:fs'
import {join,resolve} from 'node:path'
import {independentFrames} from './aylbi-picture-validation.mjs'

const [mode,out,...extra]=process.argv.slice(2)
const protocols=['base','first','cautious','vision','auto','direct','functional','visible','match','purpose','grounded','exact']
if(!protocols.includes(mode)||!out||extra.length||existsSync(out)) throw Error('Use a locator mode and a new JSON file')
const challenge=process.env.ATLEYRA_VISUAL_FUNCTIONS==='1'
const validate=process.env.ATLEYRA_VISUAL_VALIDATE==='1'
const prefix=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(prefix,'package.json'))('playwright-core')
const executablePath=[process.env.ATLEYRA_TEST_BROWSER,'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p))
const executable=resolve(mode==='base'?'build/GroundLab.exe':'build/VisionLab.exe')
const hash=data=>createHash('sha256').update(data).digest('hex')
const art=readFileSync('site/static/vision-window.svg')
const browser=await chromium.launch({executablePath,headless:true,
  args:['--disable-background-networking','--disable-component-update','--no-first-run']})
let proc
try {
  const size={width:720,height:396}
  const page=await browser.newPage({viewport:size,offline:true,serviceWorkers:'block',acceptDownloads:false})
  await page.route('**/*',route=>route.abort())
  const cases=[]
  async function add(name,items) {
    const png=await page.screenshot()
    for(const [goal,expected] of items) cases.push({name,goal,expected,png})
  }
  await page.setContent('<style>body{margin:0;background:#101529}</style><img alt="" src="data:image/svg+xml;base64,'+art.toString('base64')+'">')
  await page.locator('img').evaluate(img=>img.decode())
  await add('albums',[
    ['Покажи, где здесь кнопка поиска',[561,12,56,56]],
    ['Покажи альбом «Рассвет»',[482,160,202,206]],
    ['Покажи альбом «Зима»',null],
    ['Где значок корзины?',null]
  ])
  const icons=[
    ['поиска','M1 1a11 11 0 1 1 -22 0a11 11 0 1 1 22 0M-2 9l12 12'],
    ['плюса','M-16 0H16M0 -16V16'],
    ['паузы','M-7 -14V14M7 -14V14'],
    ['загрузки','M0 -18V6M-10 -3L0 7 10 -3M-15 9v8h30v-8'],
    ['папки','M-17 13v-26h13l6 6h15v20z'],
    ['воспроизведения','M-11 -15L16 0 -11 15z']
  ]
  const words=['Первый','Личная коллекция','Графика','Файлы','Идеи','Заметки']
  for(let n=0;n<6;n++) {
    const ids=[0,1,2,3].map(i=>(n+i)%6)
    const col=(n*3+1)%4, missing=(n+4)%6
    const y=n%3===0?78:298
    const boxes=ids.map((_,i)=>[57+i*161,y,118,68])
    await page.setContent('<style>body{margin:0;font:21px Arial;color:'+(n%2?'#111827;background:#f6f7fb':'#eaf6ff;background:#172030')+
      '}div{position:absolute;text-align:center;border-radius:12px;background:'+(n%2?'#e1e9fa':'#334258')+
      ';display:grid;place-items:center}h2{margin:14px 0 0 55px}</style><h2>Панель</h2>'+ids.map((id,i)=>
        '<div style="width:118px;height:68px;left:'+boxes[i][0]+'px;top:'+y+'px"><svg width="48" height="48" viewBox="-24 -24 48 48"><path d="'+icons[id][1]+'" fill="none" stroke="currentColor" stroke-width="3.5" stroke-linecap="round" stroke-linejoin="round"/></svg></div>'+
        '<div style="width:145px;height:65px;font-size:16px;left:'+(boxes[i][0]-13)+'px;top:185px">'+words[id]+'</div>').join(''))
    await add('panel'+n,[
      ['Покажи значок '+icons[ids[col]][0],boxes[col]],
      ['Покажи кнопку «'+words[ids[col]]+'»',[boxes[col][0]-13,185,145,65]],
      ['Покажи значок '+icons[missing][0],null],
      ['Покажи кнопку «'+words[missing]+'»',null]
    ])
  }
  if(challenge) {
    // Same geometry as the synthetic panels, no element names, both languages.
    // The target may be represented by an icon even when it has no caption.
    const requests=[
      ['Where do I look up an item by its name?', 'Как отыскать документ по названию?'],
      ['I want to add one more item. Select the corresponding symbol.', 'Добавить новую запись в коллекцию'],
      ['I want to temporarily stop the current song.', 'Как приостановить просмотр?'],
      ['Save a local copy on this computer.', 'Куда нажать, чтобы скачать себе копию?'],
      ['Click the icon that represents a directory.', 'Укажи на значок каталога документов.'],
      ['Start playing a video.', 'Я хочу послушать аудиозапись. Где её запустить?']
    ]
    for(let n=0;n<6;n++) {
      const visible=[0,1,2,3].map(i=>(n+i)%6)
      const source=cases.find(c=>c.name==='panel'+n)
      for(let j=0;j<4;j++) {
        const id=(n+(j===0?1:j===1?3:j))%6
        const x=j<2?id:(n+j+2)%6
        const index=visible.indexOf(x)
        const target=index<0?null:[57+index*161,n%3===0?78:298,118,68]
        cases.push({name:'meaning'+n,png:source.png,goal:requests[x][(n+j)%2],expected:target})
      }
    }
  }
  if(validate) {
    cases.length=0
    await independentFrames(page,cases)
  }
  const opts=['base','vision'].includes(mode)?[]:['--'+mode]
  proc=spawn(executable,opts,{windowsHide:true,stdio:['pipe','pipe','inherit']})
  const exit=once(proc,'exit')
  const stream=createInterface({input:proc.stdout})[Symbol.asyncIterator]()
  async function receive(){
    const r=await stream.next()
    assert.ok(!r.done,'Unexpected end of output')
    return JSON.parse(r.value)
  }
  const config=await receive(),rows=[]
  assert.equal(!!config.projector,mode!=='base')
  for(const {name,goal,png,expected,frameSize=[size.width,size.height]} of cases) {
    proc.stdin.write(JSON.stringify({goal,png:png.toString('base64')})+'\n')
    const {point,refusal,kind,call_ms,route}=await receive()
    const hit=expected?!!point&&point.every((v,i)=>v*frameSize[i]>=expected[i]&&v*frameSize[i]<=expected[i]+expected[i+2]):refusal
    rows.push({name,goal,frame:hash(png),frameSize,expected,point,refusal,hit,kind,call_ms,route})
  }
  proc.stdin.end()
  assert.equal((await exit)[0],0)
  const score=part=>[part.filter(r=>r.hit).length,part.length]
  const summary={positive:score(rows.filter(r=>r.expected)),absent:score(rows.filter(r=>!r.expected))}
  if(!validate) Object.assign(summary,{gallery:score(rows.slice(0,4)),
    functions:score(rows.filter(r=>r.name.startsWith('meaning')&&r.expected)),early:score(rows.slice(0,28))})
  const set=validate?{name:'aylbi-picture-validation'}:{name:'aylbi-picture-development',art:hash(art),size}
  writeFileSync(out,JSON.stringify({...set,mode,...config,binary:hash(readFileSync(executable)),
    browser:browser.version(),summary,rows},null,2)+'\n',{flag:'wx'})
  console.log(mode,summary,rows.slice(0,4).map(r=>[r.kind,r.point]))
} finally {
  if(proc?.exitCode===null) proc.kill()
  await browser.close()
}
