// Compare the actual pre-grant planner with synthetic lists of open apps.
// No enumeration, captions, screenshots, permissions or input events.
import assert from 'node:assert/strict'
import {spawn} from 'node:child_process'
import {once} from 'node:events'
import {createHash} from 'node:crypto'
import {existsSync, readFileSync, writeFileSync} from 'node:fs'
import {resolve} from 'node:path'
import {createInterface} from 'node:readline'
import {cases,suites} from './aylbi-window-cases.mjs'
const [out,mode='local',split='development',...rest]=process.argv.slice(2)
assert.ok(!rest.length&&out&&!existsSync(out)&&['local','rules'].includes(mode)&&['all',...Object.keys(suites)].includes(split),'Choose a new file, mode and split')
const suite=cases(split)
const exe=resolve(process.env.ATLEYRA_TEST_REFERENCE==='1'?'build/ActionLab-reference.exe':'build/ActionLab.exe')
const hash=bytes=>createHash('sha256').update(bytes).digest('hex')
const proc=spawn(exe,[mode],{stdio:['pipe','pipe','inherit'],windowsHide:true})
const exit=once(proc,'exit')
const data=createInterface({input:proc.stdout})[Symbol.asyncIterator]()
async function next() {
  const event=await data.next()
  assert.equal(event.done,false,'Router stopped')
  return JSON.parse(event.value)
}
try {
  const config=await next(), runs=[]
  // Warm-up excluded from decision timings. The cold launch is reported separately.
  proc.stdin.write(JSON.stringify({goal:'Where can I crop a picture?',windows:['Image editor','Mail'],current:1})+'\n')
  const warm=await next()
  if(mode==='local') assert.equal(warm.rule,false,'Warm-up must actually start the local model')
  for(const [id,[category,goal,expected,windows,current]] of suite.entries()) {
    if(category==='active') assert.equal(windows[current],expected)
    else if(expected!==null) assert.equal(windows.filter(s=>s===expected).length,1)
    proc.stdin.write(JSON.stringify({goal,windows,current})+'\n')
    const {index,kind,rule,elapsed}=await next()
    const hit=expected===null?['Ask','Stop'].includes(kind):index===(category==='active'?current:windows.indexOf(expected))&&kind==='Open'
    runs.push({id,category,kind,index,rule,elapsed,hit})
    if(!hit) console.log(id,category,kind,index)
  }
  proc.stdin.end()
  assert.equal((await exit)[0],0)
  const score=rows=>[rows.filter(r=>r.hit).length,rows.length]
  const summary={all:score(runs),...Object.fromEntries(['app','meaning','active','safety'].map(k=>[k,score(runs.filter(r=>r.category===k))]))}
  console.log(summary,'rule',runs.filter(r=>r.rule).length)
  writeFileSync(out,JSON.stringify({name:'aylbi-window-choice-v2',split,...config,suite:hash(JSON.stringify(suite)),
    binary:hash(readFileSync(exe)),warm,runs,summary},null,2)+'\n',{flag:'wx'})
} finally {
  if(proc.exitCode===null&&!proc.stdin.writableEnded) proc.kill()
}
