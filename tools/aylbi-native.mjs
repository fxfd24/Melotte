// No interaction with the desktop. Each sample is printed by a native
// test window to its own bitmap. Only the image and a request enter a probe.
import assert from 'node:assert/strict'
import {spawnSync,spawn} from 'node:child_process'
import {createHash} from 'node:crypto'
import {once} from 'node:events'
import {existsSync,readFileSync,writeFileSync} from 'node:fs'
import {createInterface} from 'node:readline'
import {resolve,dirname} from 'node:path'

const [mode,file,...extra]=process.argv.slice(2)
assert.ok(!extra.length&&['check','labels','vision'].includes(mode))
const sha=bytes=>createHash('sha256').update(bytes).digest('hex')
const digest=file=>sha(readFileSync(file))
const requests=[
  ['Покажи значок поиска','Show me the search button'],
  ['Покажи кнопку домашней страницы','Show me the home icon'],
  ['Покажи кнопку скачивания','Show me the download button'],
  ['Покажи значок закладки','Where is the bookmark icon?'],
  ['Покажи кнопку добавления','Show me the plus button'],
  ['Покажи кнопку почты','Show me the envelope icon'],
  ['Покажи значок корзины','Show me the trash button']
]
const root=resolve('build/.checks')
function summary(rows) {
  const count=group=>[group.filter(x=>x.hit).length,group.length]
  return {all:count(rows),visible:count(rows.filter(x=>!x.missing)),absent:count(rows.filter(x=>x.missing)),
    ru:count(rows.filter(x=>!x.language)),en:count(rows.filter(x=>x.language))}
}
async function test() {
  const render=resolve('build/WindowProbe.exe')
  const fixture=spawnSync(render,['--panels'],{encoding:'utf8',windowsHide:true,maxBuffer:2e6})
  if(fixture.status!==0) throw Error(fixture.stderr||'Unable to render the fixtures')
  const frames=fixture.stdout.trim().split(/\r?\n/).map(x=>JSON.parse(x))
  assert.equal(frames.length,6)
  const samples=[]
  for(const [i,frame] of frames.entries()) {
    assert.equal(i,frame.index)
    assert.equal(frame.boxes.length,6)
    const image=Buffer.from(frame.png,'base64')
    assert.ok(image.length>1500&&image.length<180000)
    assert.equal(image.readUInt32BE(16),frame.width)
    assert.equal(image.readUInt32BE(20),frame.height)
    for(const [id,prompts] of requests.entries()) {
      const language=(i+id)%2,goal=prompts[language],box=frame.boxes[id]||null
      if(box) {
        const [x,y,w,h]=box
        assert.ok(x>=0&&y>=0&&w>=40&&h>=40&&x+w<=frame.width&&y+h<=frame.height)
      }
      samples.push({goal,png:frame.png,width:frame.width,height:frame.height,box,language})
    }
  }
  assert.equal(samples.length,42)
  const suite=sha(JSON.stringify(samples))
  if(mode==='check') {console.log('Native bitmap fixtures passed.',suite);return}
  assert.ok(file&&dirname(resolve(file))===root&&file.endsWith('.json')&&!existsSync(file))
  const probe=resolve(mode==='vision'?'build/VisionLab.exe':'build/GroundLab.exe')
  const p=spawn(probe,mode==='vision'?['--auto']:[],{windowsHide:true,stdio:['pipe','pipe','inherit']})
  const end=once(p,'exit')
  const input=createInterface({input:p.stdout})[Symbol.asyncIterator]()
  const next=async()=>JSON.parse((await input.next()).value)
  try {
    const config=await next(),rows=[]
    assert.equal(config.model,'Qwen3.5-4B')
    assert.equal(config.protocol,mode==='vision'?'aylbi-auto-v8-2':undefined)
    for(const [id,s] of samples.entries()) {
      p.stdin.write(JSON.stringify({goal:s.goal,png:s.png})+'\n')
      const a=await next()
      const [x,y,w,h]=s.box||[]
      const inside=a.point&&a.point[0]*s.width>=x&&a.point[0]*s.width<x+w&&
        a.point[1]*s.height>=y&&a.point[1]*s.height<y+h
      const hit=s.box?!!inside:!!a.refusal&&!a.point
      if(mode==='vision') assert.ok(['image','blocked'].includes(a.route))
      rows.push({id,language:s.language,missing:!s.box,hit,kind:a.kind,route:a.route,
        point:a.point,ms:a.ocr_ms+a.call_ms})
    }
    p.stdin.end()
    assert.equal((await end)[0],0)
    const scores=summary(rows)
    writeFileSync(file,JSON.stringify({name:'aylbi-native-v1',mode,config,suite,
      probe:digest(probe),fixture:digest(render),rows,scores},null,2)+'\n',{flag:'wx'})
    console.log(scores)
  } finally {if(p.exitCode===null&&!p.stdin.writableEnded) p.kill()}
}
await test()
