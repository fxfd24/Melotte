import {createRequire} from 'node:module'
import {existsSync,mkdirSync} from 'node:fs'
import {resolve,join} from 'node:path'
import {pathToFileURL} from 'node:url'
import assert from 'node:assert/strict'
const {chromium}=createRequire(resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps','package.json'))('playwright-core')
const browser=await chromium.launch({headless:true,executablePath:[process.env.ATLEYRA_TEST_BROWSER,'C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p)),args:['--disable-webgl','--disable-background-networking','--disable-component-update','--no-first-run']})
const base=pathToFileURL(resolve('site/dist/index.html')).href
const out=resolve('build/.checks',process.argv.includes('--before')?'art-start':'art-finish')
mkdirSync(out,{recursive:true})
const errors=[]
try {
 const shots=process.argv.includes('--quick')
 const widths=shots?[[390,844]]:[[390,844],[1360,824]]
 for(const [width,height] of widths){
   const p=await browser.newPage({viewport:{width,height},deviceScaleFactor:1})
   const grab=async name=>p.screenshot({type:'jpeg',quality:91,path:join(out,name+'-'+width+'.jpg')})
   p.on('pageerror',e=>errors.push(e.message))
   await p.route(/^https?:/,route=>{errors.push('external URL');return route.abort()})
   await p.goto(base+'?intro=1')
   await p.waitForTimeout(1470)
   await grab('intro')
   await p.waitForFunction(()=>document.documentElement.classList.contains('ready')&&!document.documentElement.dataset.entry,null,{timeout:7000})
   await grab('map')
   for(const [name,phase,path] of [['blue',.78,0],['pink',2,1],['appear',3.5,0],['assistant',3.5,1],['launch',8.5,0]]){
      await p.goto(base+'?intro=0&path='+path+'&p='+phase)
      await p.waitForFunction(()=>document.documentElement.classList.contains('ready')&&!document.documentElement.dataset.entry,null,{timeout:6600})
      await p.waitForTimeout(160)
      await grab(name)
   }
   await p.close()
 }
 assert.deepEqual(errors,[])
 console.log(out)
} finally {await browser.close()}
