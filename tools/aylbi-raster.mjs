// Paired guide comparison. Every fifth row is reserved for choosing
// a resolution. A candidate still has to pass a new complete run.
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import {createHash} from 'node:crypto'
import {grounding,groundHit} from './aylbi-report.mjs'

const [manifest,normal,...candidates]=process.argv.slice(2)
assert.ok(normal&&candidates.length,'Pass OSWorld-G.json, the original v8 run and one or more sample or complete runs')
const digest=file=>createHash('sha256').update(readFileSync(file)).digest('hex')
const read=file=>readFileSync(file,'utf8').replace(/^\uFEFF/,'').trim()
const lines=file=>read(file).split(/\r?\n/).map(x=>JSON.parse(x))
const labels=JSON.parse(read(manifest)),base=lines(normal)
grounding(base,labels)
assert.equal(base[0].protocol,'aylbi-picture-v8')
assert.ok(base.every(x=>(x.raster??2048)===2048))
function measure(rows,indices) {
  const calls=rows.filter(p=>p.call_ms>0)
  const ms=calls.slice(1).map(q=>q.ocr_ms+q.call_ms).sort((a,b)=>a-b)
  assert.ok(ms.length&&ms.every(n=>n>0&&Number.isFinite(n)))
  const middle=Math.floor(ms.length/2)
  const result={total:rows.length,hits:0,correctAbsence:0,falseTarget:0,blocked:0,
    medianMs:Math.round((ms[middle]+ms[ms.length-1-middle])/2),p95Ms:Math.round(ms[Math.ceil(.95*ms.length)-1])}
  rows.forEach((p,i)=>{
    const label=labels[indices[i]]
    const hit=groundHit(label,p)
    result.hits+=Number(hit)
    if(label.box_type==='refusal') {
      result.falseTarget+=Number(p.point!==null)
      result.correctAbsence+=Number(hit)
    }
    result.blocked+=Number(p.route==='blocked')
  })
  return result
}
function compare(file) {
  const run=lines(file),limit=run[0].raster
  const indices=labels.map((_,i)=>i).filter(i=>run.length===labels.length||i%5===0)
  assert.equal(run.length,indices.length)
  assert.ok([768,1024,1536,2048].includes(limit))
  if(run.length===labels.length) grounding(run,labels)
  const original=indices.map(i=>base[i])
  let gained=0,lost=0
  run.forEach((p,j)=>{
    const q=original[j],label=labels[indices[j]]
    for(const k of ['id','dataset','model','projector','protocol']) assert.equal(p[k],q[k])
    assert.equal(p.binary,run[0].binary)
    assert.equal(p.raster,limit)
    assert.equal(p.route,q.route)
    assert.equal(p.kind==='Point',p.point!==null)
    assert.equal(p.kind==='Absent',p.refusal)
    assert.ok(p.route==='blocked'?p.call_ms===0:p.call_ms>0)
    if(p.point) assert.ok(p.point.every(n=>n>=0&&n<=1))
    const b=groundHit(label,q),a=groundHit(label,p)
    gained+=Number(a&&!b)
    lost+=Number(!a&&b)
  })
  return {raster:limit,traceHash:digest(file),before:measure(original,indices),after:measure(run,indices),gained,lost}
}
console.log(JSON.stringify({reference:digest(normal),runs:candidates.map(compare)},null,2))
