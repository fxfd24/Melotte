// Artificial scores exercise the calculator only, never the agent.
import assert from 'node:assert/strict'
import {test} from 'node:test'
import {readFileSync} from 'node:fs'
import {compare,interactive,desktopIds,suiteManifest,local,groundHit,groundInventory,grounding,pairedGrounding,
  candidateSets,coverage} from './aylbi-report.mjs'
import {targets,tasks} from './aylbi-cases.mjs'

// Test metadata only. Validation family IDs from SkyCUA/tools/dynamic/games.py.
const ids=["block-stack","brick-buster","bullseye","button-hold","canvas-catch","chart-read","click-cubed","click-pixel","color-harmony","combination-lock","emoji-remember","herding","map-panner","menu-navigator","pixel-copy","popup-chaos","right-click","scroll-horizontal","shopping-challenge","slider-symphony","towers-of-hanoi","wolf-goat-cabbage"]
const fake=(keys=ids)=>keys.map((id,i)=>({
  id,benchmark:'webgames',mode:'native',max_steps:25,steps:2,score:i%2,
  reason:'finished',seconds:99,turns:[{model_ms:1000},{model_ms:i%2?1000:3000}]
}))
test('total all turns, average by task, include failures and exclude environment',()=>{
  const data=fake()
  const a=interactive(data,ids)
  assert.equal(a.meanModelSeconds,3)
  assert.equal(a.meanWallSeconds,99)
  assert.equal(a.scorePercent,50)
  const b=interactive(data.map(r=>({...r,mode:'dual',score:1,turns:[{model_ms:0},{model_ms:1000}]})),ids)
  assert.deepEqual(compare(a,b),{differencePP:50,modelSpeedup:3})
  assert.equal(compare(a,{...b,meanModelSeconds:0}).modelSpeedup,null)
})
test('do not publish incomplete, duplicated, mismatched, reordered or invalid results',()=>{
  for(const bad of [{id:ids[1]},{id:'missing'},{mode:'dual'},{steps:3},{max_steps:50},{benchmark:'osworld'},
      {score:NaN},{score:.5},{score:-1},{seconds:Infinity},{turns:[{model_ms:1},{model_ms:-1}]}]) {
    const data=fake()
    Object.assign(data[0],bad)
    assert.throws(()=>interactive(data,ids))
  }
  assert.throws(()=>interactive(fake().reverse(),ids))
  assert.throws(()=>interactive(fake().slice(1),ids))
  assert.throws(()=>desktopIds({example:ids}))
  assert.throws(()=>suiteManifest([...ids.slice(0,-1),'different']))
  assert.throws(()=>interactive(fake().map(r=>({...r,mode:'unknown'})),ids))
  assert.throws(()=>interactive(fake().map(r=>({...r,reason:'environment_check'})),ids))
  const rev=[...ids].reverse()
  assert.throws(()=>compare(interactive(fake(),ids),interactive(fake(rev),rev)))
})
for(const [suite,variable,limit] of [['webarena','AYLBI_ARENA_MANIFEST',50],['scalewob','AYLBI_SCALE_MANIFEST',25]]) {
  if(process.env[variable]) test('pinned '+suite+' task order and limits',()=>{
    const manifest=JSON.parse(readFileSync(process.env[variable],'utf8'))
    const approved=suiteManifest(manifest)
    assert.equal(approved.benchmark,suite)
    const records=fake(approved.ids).map(r=>({...r,benchmark:suite,max_steps:limit}))
    assert.equal(interactive(records,manifest).scorePercent,50)
    assert.throws(()=>suiteManifest(manifest.reverse()))
  })
}
test('local report separates withheld actions and failed probes',()=>{
  const rows=[]
  const row=(group,id,extra)=>({benchmark:'aylbi-'+group+'-v1',id,
    version:'test',browser:'test',model:'rules',limit:18,mode:'rules',lab:'fixture',binary:'test',split:'development',
    turns:[{kind:'Click',route:'rule',decision_ms:1,call_ms:0}],seconds:.01,...extra})
  for(const [name,items] of [['target',targets],['flow',tasks]]) {
    for(const t of items) {
      const refusal=t.expected===null || !!t.refusal
      rows.push(row(name,t.id,{score:+!refusal,reason:'Click',refusal,actions:1}))
    }
  }
  rows.push(row('reaction','grid',{planned:256,hits:0}),row('reaction','aim',{planned:32,hits:0}))
  const result=local(rows)
  assert.equal(result.target.refusals,'0/4')
  assert.equal(result.flow.correct,'10/12')
  assert.equal(result.grid.clicksPerMinute,undefined)
  assert.throws(()=>local(rows.slice(0,-1)))
  rows.find(r=>r.refusal).score=1
  assert.throws(()=>local(rows))
})
if(process.env.AYLBI_OSWORLD_MANIFEST) test('pinned manifest, fractional credit, wrong order',()=>{
  const data=JSON.parse(readFileSync(process.env.AYLBI_OSWORLD_MANIFEST,'utf8'))
  const tasks=desktopIds(data)
  assert.equal(tasks.length,50)
  const sample=fake(tasks).map(r=>({...r,benchmark:'osworld',max_steps:100,score:.25}))
  assert.equal(interactive(sample,data).scorePercent,25)
  Object.values(data)[0].reverse()
  assert.throws(()=>interactive(sample,data))
})

test('one normalized point, rectangle edges, concave region and an explicit refusal',()=>{
  const hit=(box_type,box_coordinates,point,refusal=false)=>
    groundHit({box_type,box_coordinates,image_size:[100,200]},{point,refusal})
  const rect=[10,20,30,40]
  assert.equal(hit('bbox',rect,[.1,.1]),true)
  assert.equal(hit('bbox',rect,[.4,.3]),true)
  assert.equal(hit('bbox',rect,[.4,.3001]),false)
  assert.equal(hit('bbox',rect,[.3,.2],true),false)
  const shape=[0,0,100,0,100,100,50,100,50,200,0,200]
  assert.equal(hit('polygon',shape,[.2,.9]),true)
  assert.equal(hit('polygon',shape,[.7,.9]),false)
  assert.equal(hit('polygon',shape,[.7,.4]),true)
  assert.equal(hit('refusal',[],null,true),true)
  assert.equal(hit('refusal',[],null),false)
  assert.equal(hit('refusal',[],[-1,-1]),true)
  assert.equal(hit('refusal',[],[-1,.3]),false)
  assert.throws(()=>hit('bbox',rect,[NaN,0]))
  assert.throws(()=>groundInventory([]))
})
test('contour diagnostics keep all options, obey the budget and skip protected images',()=>{
  const sample={image_size:[1000,1000]}
  const row={binary:'test',route:'local',options:[[.4,.4]]}
  const d={binary:'test',regions:[[.401,.401],[.6,.6]],elapsed_ms:5}
  const sets=candidateSets(sample,row,d)
  assert.deepEqual(sets.contours,[[.4,.4],[.6,.6]])
  assert.equal(sets.contours.length,sets.control.length)
  assert.deepEqual(row.options,[[.4,.4]])
  const full=Array.from({length:46},(_,i)=>[i/50,.5])
  assert.deepEqual(candidateSets(sample,{...row,options:full},d).contours,full)
  for(const bad of [{binary:'other'},{regions:[[.4,1.1]]},{regions:[[NaN,.1]]}])
    assert.throws(()=>candidateSets(sample,row,{...d,...bad}))
  const blocked={...row,route:'blocked',kind:'Protected',options:[]}
  assert.throws(()=>candidateSets(sample,blocked,d))
  assert.deepEqual(candidateSets(sample,blocked,{...d,regions:[],elapsed_ms:null}).contours,[])
})
if(process.env.AYLBI_GROUND_MANIFEST) test('pinned OSWorld-G regions, count refusals separately, reject mixed results',()=>{
  const labels=JSON.parse(readFileSync(process.env.AYLBI_GROUND_MANIFEST,'utf8'))
  assert.deepEqual(groundInventory(labels),{count:564,bbox:470,polygon:40,refusal:54})
  const rows=labels.map(l=>({id:l.id,refusal:true,point:null,correct:l.box_type==='refusal'}))
  const summary=grounding(rows,labels)
  assert.equal(summary.positive,'0/510')
  assert.equal(summary.refusals,'54/54')
  assert.equal(summary.correct,'54/564')
  const diagnostic=rows.map(p=>({...p,kind:'Ask',ocr_ms:11,call_ms:100,route:'local',
    dataset:'daa6bd8e0e629f0917ad2984df930bf0bd967540',binary:'test',version:'test',model:'test',labels:[],options:[]}))
  const index=labels.findIndex(l=>l.box_type==='bbox')
  const {image_size:[w,h],box_coordinates:[x,y,a,b]}=labels[index]
  const point=[(x+a/2)/w,(y+b/2)/h]
  const images=new Set()
  const probes=labels.map(l=>{
    const elapsed_ms=images.has(l.image_path)?null:2
    images.add(l.image_path)
    return {binary:'test',id:l.id,regions:l.image_path===labels[index].image_path?[point]:[],elapsed_ms}
  })
  const experiment=coverage(labels,diagnostic,probes)
  assert.equal(experiment.actions,0)
  assert.equal(experiment.images,251)
  assert.equal(experiment.positive.options,0)
  assert.ok(experiment.positive.contours>=1)
  assert.throws(()=>coverage(labels,diagnostic,probes.slice(1)))
  assert.throws(()=>coverage(labels,diagnostic,probes.map(p=>({...p,elapsed_ms:1}))))
  diagnostic[index].labels.push(point)
  let detail=grounding(diagnostic,labels)
  assert.equal(detail.local.recognized,1)
  assert.equal(detail.local.proposed,0)
  assert.equal(detail.correct,summary.correct)
  Object.assign(diagnostic[index],{kind:'Click',point,correct:true,refusal:false})
  assert.throws(()=>grounding(diagnostic,labels))
  diagnostic[index].options.push(point)
  detail=grounding(diagnostic,labels)
  assert.equal(detail.local.proposed,1)
  assert.equal(detail.correct,'55/564')
  const changes=pairedGrounding(diagnostic,rows,labels).changes
  assert.deepEqual(changes.positive,{fixed:0,lost:1})
  assert.deepEqual(changes.refusals,{fixed:0,lost:0})
  if(labels[0].GUI_types) assert.equal(detail.local.icons.total,230)
  const {model,digest:projector}=JSON.parse(readFileSync(new URL('../models/vision.json',import.meta.url),'utf8'))
  const pictures=rows.map(p=>({...p,model,projector,protocol:'aylbi-picture-v1',binary:'1'.repeat(64),version:'test',
    dataset:diagnostic[0].dataset,kind:'Absent',route:'image',ocr_ms:11,call_ms:100}))
  Object.assign(pictures[index],{kind:'Point',point,correct:true,refusal:false})
  const absent=labels.findIndex(l=>l.box_type==='refusal')
  Object.assign(pictures[absent],{kind:'Protected',route:'blocked',refusal:false,correct:false,call_ms:0})
  const visual=pairedGrounding(diagnostic,pictures,labels)
  assert.equal(visual.after.positive,'1/510')
  assert.equal(visual.after.refusals,'53/54')
  assert.equal(visual.after.local.calls,563)
  assert.equal(visual.after.local.wrongPoints,0)
  assert.equal(visual.changes.refusals.lost,1)
  const bad=(i,edit)=>grounding(pictures.map((p,j)=>i===j?{...p,...edit}:p),labels)
  for(const edit of [{route:'blocked'},{protocol:undefined},{point:[2,2],correct:false},{projector:'bad'},{ocr_ms:-1}])
    assert.throws(()=>bad(index,edit))
  assert.throws(()=>bad(absent,{refusal:true,correct:true}))
  const mistake=bad(absent,{kind:'Point',route:'image',point})
  assert.equal(mistake.local.wrongPoints,1)
  assert.equal(mistake.local.wrongClicksOnAbsent,1)
  diagnostic[index].binary='different'
  assert.throws(()=>grounding(diagnostic,labels))
  assert.throws(()=>grounding(rows.slice(1),labels))
  rows[0].correct=!rows[0].correct
  assert.throws(()=>grounding(rows,labels))
  labels[0].box_coordinates[0]+=1
  assert.throws(()=>groundInventory(labels))
})
