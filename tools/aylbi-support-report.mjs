// Compare paired, complete traces. Only aggregate values and digests can be
// copied to docs/. This tool never connects to a server or executes a model.
import assert from 'node:assert/strict'
import {readFileSync,writeFileSync} from 'node:fs'
import {createHash} from 'node:crypto'
import {pathToFileURL} from 'node:url'
import {cases,suites} from './aylbi-window-cases.mjs'
import {local} from './aylbi-report.mjs'

const model='Qwen3.5-4B'
const sha=data=>createHash('sha256').update(data).digest('hex')
const file=path=>readFileSync(path)
const digest=path=>sha(file(path))
const read=path=>JSON.parse(file(path))
const lines=path=>file(path).toString('utf8').trim().split(/\r?\n/).map(s=>JSON.parse(s))
const rate=n=>+n.toFixed(2)
const timings=rows=>{
  const ms=rows.map(r=>r.elapsed).sort((a,b)=>a-b)
  assert.ok(ms.length && ms.every(n=>Number.isFinite(n)&&n>=0))
  const middle=Math.floor(ms.length/2)
  return {medianMs:rate((ms[middle]+ms[ms.length-1-middle])/2),p95Ms:rate(ms[Math.ceil(.95*ms.length)-1])}
}
function verifyRun(data,visual=false) {
  assert.equal(data.model,model)
  assert.match(data.binary,/^[0-9a-f]{64}$/)
  if(visual) {
    assert.equal(data.protocol,'aylbi-auto-v8-2')
    assert.equal(data.projector,read(new URL('../models/vision.json',import.meta.url)).digest)
  } else assert.equal(data.protocol,undefined)
}
function pair(old,current) {
  assert.notEqual(old.binary,current.binary)
  assert.equal(old.browser,current.browser)
  assert.equal(old.model,current.model)
}
export function windows(data) {
  verifyRun(data)
  assert.equal(data.name,'aylbi-window-choice-v2')
  assert.equal(data.split,'all')
  const rows=cases('all')
  assert.equal(data.suite,sha(JSON.stringify(rows)))
  assert.equal(data.runs.length,rows.length)
  assert.equal(data.warm.rule,false)
  assert.ok(Number.isFinite(data.warm.elapsed)&&data.warm.elapsed>0)
  const score=list=>[list.filter(r=>r.hit).length,list.length]
  for(const [id,r] of data.runs.entries()) {
    const [category,,target,apps,current]=rows[id]
    assert.equal(r.id,id)
    assert.equal(r.category,category)
    assert.equal(typeof r.rule,'boolean')
    assert.ok(['Ask','Open','Stop'].includes(r.kind))
    assert.ok(r.kind==='Open'?Number.isInteger(r.index)&&r.index>=0&&r.index<apps.length:r.index===-1)
    const expected=category==='active'?current:apps.indexOf(target)
    const hit=target===null?r.kind!=='Open':r.kind==='Open'&&r.index===expected
    assert.equal(r.hit,hit)
  }
  const totals={all:score(data.runs)}
  for(const category of ['app','meaning','active','safety'])
    totals[category]=score(data.runs.filter(r=>r.category===category))
  assert.deepEqual(totals,data.summary)
  let offset=0
  for(const [id,tasks] of Object.entries(suites)) {
    const split=data.runs.slice(offset,offset+tasks.length)
    totals[id]=score(split)
    if(id==='stress') {
      const pairs=split.filter((_,i)=>!(i%2))
      totals.bothOrders=[pairs.filter((r,i)=>r.hit&&split[i*2+1].hit).length,pairs.length]
    }
    offset+=tasks.length
  }
  const rules=data.runs.filter(r=>r.rule)
  const modelCalls=data.runs.filter(r=>!r.rule)
  return {totals,binary:data.binary,suite:data.suite,coldMs:Math.round(data.warm.elapsed),rules:rules.length,
    ...timings(data.runs),semantic:timings(modelCalls),
    wrongApp:data.runs.filter(r=>r.kind==='Open'&&!r.hit).length,
    extraQuestions:data.runs.filter(r=>r.kind!=='Open'&&!r.hit).length}
}
function browser(path) {
  const x=local(lines(path))
  assert.equal(x.mode,'local')
  assert.equal(x.split,'validation')
  verifyRun(x)
  const score=row=>{
    const [hits,n]=row.correct.split('/').map(Number)
    assert.equal(n,12)
    return {hits,n,meanMs:Math.round(row.meanWallMs),p95Ms:Math.round(row.p95WallMs),calls:row.calls}
  }
  return {binary:x.binary,trace:digest(path),model:x.model,lab:x.lab,browser:x.browser,
    target:score(x.target),flow:{...score(x.flow),falseDone:x.flow.falseDone,
    reviews:x.flow.additionalReviews,extraReviewTasks:x.flow.withAdditionalReview}}
}
function icons(path,base=null) {
  const x=read(path)
  verifyRun(x,!!base)
  assert.equal(x.name,'aylbi-picture-validation')
  assert.equal(x.mode,base?'auto':'base')
  assert.equal(x.rows.length,32)
  if(base) pair(base,x)
  const positive=[0,0],absent=[0,0]
  for(const [i,r] of x.rows.entries()) {
    if(base) for(const key of ['name','goal','frame','frameSize','expected'])
      assert.deepEqual(r[key],base.rows[i][key])
    assert.match(r.frame,/^[0-9a-f]{64}$/)
    if(r.point) assert.ok(!r.refusal&&r.point.length===2&&r.point.every(v=>Number.isFinite(v)&&v>=0&&v<=1))
    const [box,size]=[r.expected,r.frameSize]
    const hit=box?!!r.point&&r.point.every((v,k)=>v*size[k]>=box[k]&&v*size[k]<=box[k]+box[k+2]):r.refusal
    assert.equal(hit,r.hit)
    const row=box?positive:absent
    row[1]++
    row[0]+=Number(hit)
  }
  assert.equal(positive[1],24)
  assert.equal(absent[1],8)
  assert.deepEqual(x.summary,{positive,absent})
  return {positive,absent,hits:positive[0]+absent[0],binary:x.binary,trace:digest(path)}
}
function shapes(path,base=null) {
  const x=read(path)
  verifyRun(x,!!base)
  if(base) pair(base,x)
  assert.equal(x.benchmark,'aylbi-pixels-v1')
  assert.deepEqual(x.viewport,{width:640,height:640})
  assert.equal(x.seed,42)
  assert.equal(x.results.length,2)
  const out={binary:x.binary,trace:digest(path)}
  for(const [i,r] of x.results.entries()) {
    assert.equal(r.name,i?'aim':'grid')
    assert.equal(r.planned,i?32:256)
    assert.ok(Number.isInteger(r.hits)&&r.hits>=0&&r.hits<=r.planned)
    const done=r.hits===r.planned
    assert.equal(r.turns.length,done?r.hits:r.hits+1)
    assert.equal(r.reason==='complete',done)
    assert.ok(Number.isFinite(r.seconds)&&r.seconds>0)
    if(base) assert.ok(r.turns.every(t=>t.route==='shape'))
    out[r.name]={hits:r.hits,n:r.planned,ms:done?Math.round(r.seconds*1000):null,
      msPerTarget:done?rate(r.seconds*1000/r.hits):null}
  }
  return out
}
function report([a,b,c,d,e,f,g,h,out,...extra]) {
  assert.ok(out&&!extra.length,'Expected paired window, browser, icon and shape traces, plus a new output file')
  const wa=read(a),wb=read(b)
  pair(wa,wb)
  assert.equal(wa.suite,wb.suite)
  const ba=browser(c),bb=browser(d)
  pair(ba,bb)
  assert.equal(ba.lab,bb.lab)
  for(const p of [e,f,g,h]) assert.equal(read(p).browser,ba.browser)
  const evidence={schema:1,model,browser:ba.browser,
    windows:{before:{...windows(wa),trace:digest(a)},after:{...windows(wb),trace:digest(b)}},
    navigation:{before:ba,after:bb},
    icons:{before:icons(e),after:icons(f,read(e))},
    shapes:{before:shapes(g),after:shapes(h,read(g))}}
  writeFileSync(out,JSON.stringify(evidence,null,2)+'\n',{flag:'wx'})
  console.log(evidence.windows.before.totals,evidence.windows.after.totals)
}
if(process.argv[1]&&pathToFileURL(process.argv[1]).href===import.meta.url) report(process.argv.slice(2))
