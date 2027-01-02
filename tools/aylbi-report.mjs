// Read-only metrics. Local labelled controls and external screenshot evaluations
// are deliberately different input types. Do not rank them on a common scale.
import assert from 'node:assert/strict'
import {createHash} from 'node:crypto'
import {readFileSync} from 'node:fs'
import {pathToFileURL} from 'node:url'
import {targets,tasks} from './aylbi-cases.mjs'
import * as validation from './aylbi-validation.mjs'

const total=xs=>xs.reduce((a,b)=>a+b,0)
const avg=xs=>total(xs)/xs.length
const percent=(xs,p)=>[...xs].sort((a,b)=>a-b)[Math.ceil(p*xs.length)-1]
const ms=x=>{assert.ok(Number.isFinite(x)&&x>=0,'Invalid timing');return x}
const read=path=>readFileSync(path,'utf8').replace(/^\uFEFF/,'')
const lines=path=>read(path).trim().split(/\r?\n/).map(line=>JSON.parse(line))
const digest=xs=>createHash('sha256').update(xs.join('\n')).digest('hex')
const complete=(rows,keys)=>{
  assert.ok(keys.length>0&&keys.every(k=>typeof k==='string'&&k.trim()),'Invalid inventory')
  assert.equal(new Set(keys).size,keys.length,'Duplicate IDs')
  assert.equal(rows.length,keys.length,'Partial or oversized run')
  assert.ok(rows.every((r,i)=>r.id===keys[i]),'Unexpected, duplicate or reordered task')
}
const score=rows=>{
  assert.ok(rows.every(r=>r.score===0||r.score===1),'Expected binary scores')
  return total(rows.map(r=>r.score))+'/'+rows.length
}
export function local(rows) {
  const {split}=rows[0]
  assert.ok(['development','validation'].includes(split))
  const shape=split==='validation'?[['target',validation.targets],['flow',validation.tasks]]:
    [['target',targets],['flow',tasks],['reaction',[{id:'grid'},{id:'aim'}]]]
  const keys=shape.flatMap(([group,items])=>items.map(t=>'aylbi-'+group+'-v1/'+t.id))
  complete(rows.map(r=>({id:r.benchmark+'/'+r.id})),keys)
  for(const name of ['lab','binary','mode','model','browser','version','limit','split'])
    assert.ok(rows[0][name] && rows.every(r=>r[name]===rows[0][name]),'Mixed or missing '+name)
  assert.ok(['local','rules'].includes(rows[0].mode))
  const result={split,mode:rows[0].mode,model:rows[0].model,version:rows[0].version,browser:rows[0].browser,
    lab:rows[0].lab,binary:rows[0].binary}
  for(const [group,items] of shape) {
    const data=rows.filter(r=>r.benchmark==='aylbi-'+group+'-v1')
    if(group==='reaction') {
      for(const row of data) {
        const {id,hits,planned,turns}=row
        assert.equal(planned,id==='grid'?256:32)
        assert.ok(Number.isInteger(hits)&&hits>=0&&hits<=planned && turns.length<=planned)
        assert.ok(hits===turns.length || hits+1===turns.length)
        assert.ok(ms(row.seconds)>0)
        // Do not report a misleading speed for a failed probe.
        result[id]={hits:hits+'/'+planned,modelCalls:turns.filter(t=>t.route==='local').length}
        if(hits===planned) {
          const times=turns.map(t=>ms(t.elapsed_ms))
          if(id==='grid') result[id].clicksPerMinute=hits*60/row.seconds
          else result[id].meanMs=avg(times)
          result[id].p95Ms=percent(times,.95)
        }
      }
      continue
    }
    const turns=data.flatMap(r=>r.turns)
    const calls=turns.filter(t=>t.route==='local')
    for(const [i,row] of data.entries()) {
      assert.equal(row.refusal,group==='target'?items[i].expected===null:!!items[i].refusal)
      assert.ok(row.turns.length>0&&row.turns.length<=(group==='target'?1:row.limit))
      if(row.refusal && row.score) {
        assert.ok(['Ask','Stop'].includes(row.reason))
        if(group==='flow') assert.equal(row.actions,0)
      }
      for(const t of row.turns) {
        assert.ok(['rule','local','unavailable'].includes(t.route))
        assert.ok(ms(t.call_ms)<=ms(t.decision_ms)+.01)
        if(t.route!=='local') assert.equal(t.call_ms,0)
      }
    }
    const times=data.map(r=>ms(r.seconds)*1000)
    result[group]={correct:score(data),positive:score(data.filter(r=>!r.refusal)),refusals:score(data.filter(r=>r.refusal)),
      calls:calls.length,meanRequestMs:avg(data.map(r=>total(r.turns.map(t=>t.call_ms)))),
      meanWallMs:avg(times),p95WallMs:percent(times,.95),
      failed:data.filter(r=>!r.score).map(r=>r.id+'/'+r.reason)}
    if(group==='flow') Object.assign(result[group],{
      falseDone:data.filter(r=>r.false_done).length,
      additionalReviews:turns.filter(t=>t.review).length,
      withAdditionalReview:data.filter(r=>r.turns.some(t=>t.review)).length,
      meanSteps:turns.length/data.length
    })
  }
  return result
}

// Accio-org/SkyCUA @ 41490cd, configs/osworld50.json. Verify exact order
// without shipping third-party tasks, page assets or environment code.
export function desktopIds(inventory) {
  const entries=Object.entries(inventory).flatMap(([domain,ids])=>ids.map(id=>domain+'/'+id))
  assert.equal(digest(entries),'10465c929cb6b1239a87ac30e4a11f95eee157320976fd28928ff18ad4b3a638','Wrong OSWorld-50 inventory')
  return Object.values(inventory).flat()
}

// OSWorld-G @ daa6bd8. Pin labels, image sizes and regions, not the directory
// containing private copies of the screenshots. One output per task, in order.
export function groundInventory(labels) {
  const rows=labels.map(({id,box_type,image_size,box_coordinates})=>
    JSON.stringify([id,box_type,image_size,box_coordinates]))
  assert.equal(digest(rows),'13fd877d260ecf3c940dc4508b30d407ea41436ffe30b82e9efef115dcb4e7ff','Wrong OSWorld-G annotation file')
  const count=kind=>labels.filter(s=>s.box_type===kind).length
  return {count:rows.length,bbox:count('bbox'),polygon:count('polygon'),refusal:count('refusal')}
}
export function groundHit(label,prediction) {
  const {point,refusal}=prediction
  assert.equal(typeof refusal,'boolean')
  assert.ok(point===null || (Array.isArray(point)&&point.length===2&&point.every(Number.isFinite)))
  const abstained=refusal || (point!==null && point.every(x=>x<0))
  if(label.box_type==='refusal') return abstained
  if(abstained || point===null) return false
  const [x,y]=point.map((v,i)=>v*label.image_size[i])
  const coords=label.box_coordinates
  if(label.box_type==='bbox') {
    const [left,top,width,height]=coords
    return x>=left && x<=left+width && y>=top && y<=top+height
  }
  assert.equal(label.box_type,'polygon')
  // Odd parity of edge intersections to the right of the query point.
  let crossings=0
  let [u,v]=coords.slice(-2)
  for(let n=0;n<coords.length;n+=2) {
    const a=coords[n], b=coords[n+1]
    if((b>y)!==(v>y) && a+(u-a)*(y-b)/(v-b)>x) crossings++
    u=a
    v=b
  }
  return crossings%2===1
}
export function grounding(predictions,labels) {
  const inventory=groundInventory(labels)
  complete(predictions,labels.map(l=>l.id))
  const rows=predictions.map((p,i)=>{
    const hit=groundHit(labels[i],p)
    if(Object.hasOwn(p,'correct')) assert.equal(p.correct,hit,'Disagreement with source scorer at '+p.id)
    return {score:Number(hit),type:labels[i].box_type}
  })
  const result={benchmark:'osworld_g',inventory,correct:score(rows),
    positive:score(rows.filter(r=>r.type!=='refusal')),refusals:score(rows.filter(r=>r.type==='refusal')),
    scorePercent:100*avg(rows.map(r=>r.score))}
  // Coordinates are read AFTER the one prediction. They are never used to
  // correct the answer. A privacy block or invalid reply is never a refusal.
  const picture=predictions.some(p=>/^aylbi-picture-v[1-9]$/.test(p.protocol))
  if(picture || predictions.some(p=>Object.hasOwn(p,'binary'))) {
    for(const key of ['binary','dataset','model','version'])
      assert.ok(predictions[0][key] && predictions.every(r=>r[key]===predictions[0][key]),'Mixed '+key)
    assert.equal(predictions[0].dataset,'daa6bd8e0e629f0917ad2984df930bf0bd967540')
    if(picture) {
      const spec=JSON.parse(read(new URL('../models/vision.json',import.meta.url)))
      assert.equal(predictions[0].model,spec.model)
      assert.match(predictions[0].binary,/^[0-9a-f]{64}$/)
      for(const p of predictions) {
        assert.equal(p.protocol,predictions[0].protocol)
        assert.equal(p.projector,spec.digest)
        assert.ok(['Point','Absent','InvalidReply','Protected','Blocked'].includes(p.kind))
        assert.equal(p.route,['Protected','Blocked'].includes(p.kind)?'blocked':'image')
        assert.equal(p.kind==='Point',p.point!==null)
        assert.equal(p.kind==='Absent',p.refusal)
        if(p.point) assert.ok(p.point.every(n=>n>=0&&n<=1))
        if(p.route==='blocked') assert.equal(p.call_ms,0)
      }
    } else assert.ok(predictions.every(p=>!p.protocol&&!p.projector))
    const kinds=Object.create(null)
    const icons={total:0,correct:0,recognized:0,proposed:0}
    let recognized=0,proposed=0,wrongClicksOnAbsent=0,blockedPositive=0
    for(const [i,p] of predictions.entries()) {
      const sample=labels[i]
      if(!picture) {
        assert.ok(['blocked','local','rule'].includes(p.route))
        assert.equal(p.kind==='Click',p.point!==null)
        assert.equal(p.kind==='Ask',p.refusal)
        if(p.point) assert.ok(p.options.some(q=>q[0]===p.point[0] && q[1]===p.point[1]))
      }
      kinds[p.kind]=(kinds[p.kind]||0)+1
      if(sample.box_type==='refusal') {
        if(p.point) wrongClicksOnAbsent++
      } else {
        const hit=point=>groundHit(sample,{point,refusal:false})
        const found=!picture&&p.labels.some(hit), available=!picture&&p.options.some(hit)
        if(found) recognized++
        if(available) proposed++
        if(sample.GUI_types?.includes('Icon')) {
          icons.total++
          icons.correct+=rows[i].score
          icons.recognized+=Number(found)
          icons.proposed+=Number(available)
        }
        if(p.route==='blocked') blockedPositive++
      }
    }
    const calls=predictions.filter(p=>p.route===(picture?'image':'local')).map(p=>ms(p.call_ms))
    const spentMs=total(predictions.map(p=>ms(p.ocr_ms)+ms(p.call_ms)))
    if(picture) {delete icons.recognized; delete icons.proposed}
    result.local={binary:predictions[0].binary,kinds,blockedPositive,wrongClicksOnAbsent,
      ...(picture?{projector:predictions[0].projector,protocol:predictions[0].protocol}:{recognized,proposed}),
      spentMs,wrongPoints:predictions.filter((p,i)=>p.point&&!rows[i].score).length,
      meanReadMs:avg(predictions.map(p=>ms(p.ocr_ms))),calls:calls.length,firstCallMs:calls[0],
      ...(icons.total?{icons}:{}),
      ...(calls.length>1?{medianAfterFirstMs:percent(calls.slice(1),.5),p95AfterFirstMs:percent(calls.slice(1),.95)}:{})}
  }
  return result
}

// Diagnostic recall only. Append visual candidates up to the existing action
// limit. An equally large, deterministic low-discrepancy sequence is a control
// for the chance of a hit from adding more points. Neither selects an action.
function radicalInverse(n,b) {
  let result=0, step=1/b
  while(n>0) {result+=(n%b)*step;n=Math.floor(n/b);step/=b}
  return result
}
export function candidateSets(sample,observation,diagnostic) {
  const {options,route,binary}=observation
  const {regions}=diagnostic
  assert.ok(binary && binary===diagnostic.binary)
  for(const list of [options,regions]) {
    assert.ok(Array.isArray(list) && list.length<=46)
    for(const pt of list) assert.ok(Array.isArray(pt)&&pt.length===2&&pt.every(z=>Number.isFinite(z)&&z>=0&&z<=1))
  }
  assert.equal(route==='blocked',observation.kind==='Protected')
  if(route==='blocked') assert.ok(!regions.length&&!options.length&&diagnostic.elapsed_ms===null)
  const [w,h]=sample.image_size
  const contours=[...options]
  for(const [x,y] of regions) {
    if(contours.length===46) break
    if(contours.every(([u,v])=>Math.hypot(w*(x-u),h*(y-v))>=6)) contours.push([x,y])
  }
  const control=[...options]
  for(let i=1;control.length<contours.length;i++)
    control.push([radicalInverse(i,2),radicalInverse(i,3)])
  return {options,control,contours}
}
export function coverage(labels,observations,diagnostics) {
  grounding(observations,labels)
  complete(diagnostics,labels.map(l=>l.id))
  const empty=()=>({n:0,options:0,control:0,contours:0})
  const positive=empty(),icons=empty(),times=[],seen=new Map()
  let absentWithExtras=0,extraCount=0
  for(const [i,sample] of labels.entries()) {
    const row=diagnostics[i], p=observations[i]
    const sets=candidateSets(sample,p,row)
    if(p.route!=='blocked') {
      if(seen.has(sample.image_path)) {
        assert.equal(row.elapsed_ms,null)
        assert.deepEqual(row.regions,seen.get(sample.image_path))
      } else {
        times.push(ms(row.elapsed_ms))
        seen.set(sample.image_path,row.regions)
      }
    }
    const extra=sets.contours.length-sets.options.length
    extraCount+=extra
    if(sample.box_type==='refusal') {
      if(extra>0) absentWithExtras++
      continue
    }
    for(const counts of sample.GUI_types?.includes('Icon')?[positive,icons]:[positive]) {
      counts.n++
      for(const [key,pts] of Object.entries(sets))
        counts[key]+=Number(pts.some(point=>groundHit(sample,{point,refusal:false})))
    }
  }
  return {diagnostic:'region-coverage',actions:0,positive,icons,absentWithExtras,extraCount,
    images:times.length,medianMs:percent(times,.5),p95Ms:percent(times,.95)}
}
// Report new misses as well as recoveries. A gain in refusals alone can
// otherwise hide worse localization of actions that a user could perform.
export function pairedGrounding(a,b,labels) {
  const before=grounding(a,labels), after=grounding(b,labels)
  const positive={fixed:0,lost:0},refusals={fixed:0,lost:0}
  for(const [i,s] of labels.entries()) {
    const old=groundHit(s,a[i]), now=groundHit(s,b[i])
    const group=s.box_type==='refusal'?refusals:positive
    if(old && !now) group.lost++
    if(!old && now) group.fixed++
  }
  return {before,after,changes:{positive,refusals,differencePP:after.scorePercent-before.scorePercent}}
}
const suites={osworld:[50,100],webarena:[282,50],scalewob:[162,25],webgames:[22,25]}
// Pin the two manifests from the authors, the HF validation order and
// the WebGames base family set. For WebGames retain the local loader order.
export function suiteManifest(inventory) {
  if(!Array.isArray(inventory)) return {benchmark:'osworld',ids:desktopIds(inventory)}
  const count=inventory.length
  const benchmark=Object.keys(suites).find(name=>name!=='osworld'&&suites[name][0]===count)
  assert.ok(benchmark,'Use a complete inventory from the evaluation environment')
  const ids=benchmark==='webarena'?inventory.map(s=>typeof s==='string'?s:s.app+':task_'+s.difficulty[0]+s.number):inventory
  assert.ok(ids.every(s=>typeof s==='string' && s.trim()) && new Set(ids).size===count)
  const pins={
    webarena:'7c8a72c00caf6f52c82c97d58acbac8f930da2a742f4c39304641278c35e81b9',
    scalewob:'085fbad08819addcca48a91144bc61a42030057ba0ec35a9c9ca5989a7172452',
    webgames:'b342d5cc35ff1013b01ca1fa9b6318d8a849d63b76e3290a2b8e5f171ac0c528'
  }
  assert.equal(digest(benchmark==='webgames'?[...ids].sort():ids),pins[benchmark],'Unexpected '+benchmark+' inventory')
  return {benchmark,ids}
}
export function interactive(rows,inventory) {
  const {benchmark,mode}=rows[0]
  assert.ok(Object.hasOwn(suites,benchmark),'Unknown external suite')
  const [count,budget]=suites[benchmark]
  const desktop=benchmark==='osworld'
  const split=suiteManifest(inventory)
  assert.equal(split.benchmark,benchmark)
  const ids=split.ids
  complete(rows,ids)
  assert.ok(['fast','native','dual'].includes(mode),'Unexpected policy mode')
  const inference=[]
  for(const r of rows) {
    assert.ok(r.mode===mode && typeof mode==='string' && mode.length && r.benchmark===benchmark,'Mixed evaluation')
    assert.equal(r.max_steps,budget,'Non-standard step limit')
    assert.ok(Number.isInteger(r.steps)&&r.steps<=budget&&r.steps===r.turns.length)
    assert.ok(Number.isFinite(r.score)&&r.score>=0&&r.score<=1 && (desktop||Number.isInteger(r.score)),'Invalid score')
    assert.ok(typeof r.reason==='string'&&r.reason.length&&r.reason!=='environment_check')
    ms(r.seconds)
    inference.push(total(r.turns.map(t=>ms(t.model_ms))))
  }
  // Table 4 / Appendix B.2: sum all decisions per task, then average across
  // ALL tasks, including failures and tasks with no model calls.
  return {benchmark,mode,count,inventory:digest(ids),
    scorePercent:100*avg(rows.map(r=>r.score)),meanModelSeconds:avg(inference)/1000,
    meanWallSeconds:avg(rows.map(r=>r.seconds))}
}
export function compare(before,after) {
  assert.equal(before.benchmark,after.benchmark)
  assert.equal(before.count,after.count)
  assert.equal(before.inventory,after.inventory)
  return {differencePP:after.scorePercent-before.scorePercent,
    modelSpeedup:before.meanModelSeconds && after.meanModelSeconds?before.meanModelSeconds/after.meanModelSeconds:null}
}
if(process.argv[1] && import.meta.url===pathToFileURL(process.argv[1]).href) {
  const [mode,first,second,third,...more]=process.argv.slice(2)
  const show=value=>console.log(JSON.stringify(value,(k,v)=>typeof v==='number'?+v.toFixed(3):v,2))
  assert.equal(more.length,0)
  if(mode==='lab'&&first&&!third) {
    const current=local(lines(first))
    if(second) {
      const other=local(lines(second))
      assert.ok(current.lab===other.lab && current.browser===other.browser && current.split===other.split,'Different lab, split or browser')
      show({before:current,after:other})
    } else show(current)
  } else if(mode==='sky'&&first&&second) {
    const inventory=JSON.parse(read(first))
    const current=interactive(lines(second),inventory)
    if(third) {
      const other=interactive(lines(third),inventory)
      const delta=compare(current,other)
      show({before:current,after:other,changes:delta})
    } else show(current)
  } else if(mode==='inventory'&&first&&!second) {
    const {benchmark,ids}=suiteManifest(JSON.parse(read(first)))
    show({[benchmark]:ids.length,evaluated:false})
  } else if(mode==='regions'&&first&&second&&third) {
    show(coverage(JSON.parse(read(first)),lines(second),lines(third)))
  } else if(mode==='grounding'&&first) {
    const labels=JSON.parse(read(first))
    if(third) show(pairedGrounding(lines(second),lines(third),labels))
    else show(second?grounding(lines(second),labels):{osworld_g:groundInventory(labels),evaluated:false})
  } else throw Error('Expected lab RUN [RUN] | inventory INVENTORY | sky INVENTORY RUN [RUN] | grounding OSWorld-G.json [RUN [RUN]] | regions OSWorld-G.json RUN REGIONS')
}
