// Emit aggregate evidence for the article. The static site must not contain
// labels, screenshots, local test logs, paths or prompts from the dataset.
import assert from 'node:assert/strict'
import {readFileSync,writeFileSync,existsSync} from 'node:fs'
import {createHash} from 'node:crypto'
import {groundHit,pairedGrounding,grounding} from './aylbi-report.mjs'

const [manifest,before,first,after,oldDemo,newDemo,out,cautious,...extra]=process.argv.slice(2)
assert.ok(out&&cautious&&!extra.length&&!existsSync(out),'Pass manifest, baseline, first, hint, two galleries, new output file and action run')
const read=file=>readFileSync(file,'utf8').replace(/^\uFEFF/,'').trim()
const lines=file=>read(file).split(/\r?\n/).map(x=>JSON.parse(x))
const hash=file=>createHash('sha256').update(readFileSync(file)).digest('hex')
const labels=JSON.parse(read(manifest)),base=lines(before),raw=lines(first),final=lines(after)
const pair=pairedGrounding(base,final,labels)
const original=grounding(raw,labels)
const action=lines(cautious)
const strict=grounding(action,labels)
for(const sample of [raw[0],action[0],final[0]]) {
  for(const key of ['dataset','version','model']) assert.equal(sample[key],base[0][key])
  assert.equal(sample.projector,final[0].projector)
}
assert.ok(!base[0].protocol)
assert.equal(raw[0].protocol,'aylbi-picture-v1')
assert.equal(action[0].protocol,'aylbi-picture-v2')
assert.equal(final[0].protocol,'aylbi-picture-v8')
const summary=(r,file)=>({
  protocol:r.local.protocol||'labels',
  binary:r.local.binary,
  traceHash:hash(file),
  correct:parseInt(r.correct),visible:parseInt(r.positive),icons:r.local.icons.correct,
  refusals:parseInt(r.refusals),incorrectPoints:r.local.wrongPoints,
  falseTargets:r.local.wrongClicksOnAbsent,
  protected:r.local.kinds.Protected||0,blocked:r.local.kinds.Blocked||0,
  stoppedLocally:r.local.kinds.Stop&&r.local.protocol==null?r.local.kinds.Stop:0,
  calls:r.local.calls,firstMs:Math.round(r.local.firstCallMs),readMs:Math.round(r.local.meanReadMs),
  medianMs:Math.round(r.local.medianAfterFirstMs),p95Ms:Math.round(r.local.p95AfterFirstMs)
})
// The four bins are independent of page layout. Group by outcome only.
// The article uses one light per example, without shipping individual events.
const transitions={both:0,improved:0,lost:0,neither:0}
for(const [i,l] of labels.entries()) {
  const b=groundHit(l,base[i]),a=groundHit(l,final[i])
  transitions[a?b?'both':'improved':b?'lost':'neither']++
}
const a=JSON.parse(read(oldDemo)),b=JSON.parse(read(newDemo))
assert.equal(a.browser,b.browser)
assert.equal(a.art,b.art)
assert.equal(b.art,hash('site/static/vision-window.svg'))
assert.equal(a.binary,base[0].binary)
assert.equal(b.binary,final[0].binary)
assert.equal(b.protocol,final[0].protocol)
assert.ok([28,52].includes(a.rows.length))
assert.equal(b.rows.length,a.rows.length)
assert.ok(a.rows.every((r,i)=>r.frame===b.rows[i].frame&&r.goal===b.rows[i].goal))
const demo={}
for(const [name,index] of [['search',0],['absent',2]]) {
  const x=a.rows[index],y=b.rows[index]
  assert.equal(x.name,'albums')
  assert.equal(y.name,'albums')
  assert.ok(!x.hit&&y.hit)
  assert.ok(index===0?!x.point&&y.point:x.point&&y.refusal&&!y.point)
  demo[name]={before:x.point,after:y.point}
}
const result={
  schema:1,test:'OSWorld-G',dataset:final[0].dataset,model:final[0].model,projector:final[0].projector,
  manifest:hash(manifest),total:labels.length,images:new Set(labels.map(x=>x.image_path)).size,
  visible:labels.filter(s=>s.box_type!=='refusal').length,icons:pair.before.local.icons.total,absent:pair.before.inventory.refusal,
  before:summary(pair.before,before),first:summary(original,first),cautious:summary(strict,cautious),after:summary(pair.after,after),
  transitions,art:b.art,demo
}
assert.equal(result.images,251)
assert.equal(result.icons,230)
writeFileSync(out,JSON.stringify(result,null,2)+'\n',{flag:'wx'})
console.log(result.before.correct,result.after.correct,transitions)
