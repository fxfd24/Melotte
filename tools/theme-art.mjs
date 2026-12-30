// Originals are optional. Without the studio masters, rebuild the contact
// sheet and verify hashes from the existing files without re-encoding them.
import {createHash} from 'node:crypto'
import {existsSync,mkdirSync,readFileSync,writeFileSync} from 'node:fs'
import {createRequire} from 'node:module'
import {join,resolve} from 'node:path'
const deps=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(deps,'package.json'))('playwright-core')
const out=resolve('themes')
const plates=resolve('build/.checks/masters')
const proof=resolve('build/.checks/art')
mkdirSync(out,{recursive:true})
mkdirSync(proof,{recursive:true})
const browser=await chromium.launch({headless:true,executablePath:[process.env.ATLEYRA_TEST_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p)),
  args:['--disable-background-networking','--disable-component-update','--no-first-run','--disable-webgl']})
try {
  const page=await browser.newPage()
  await page.addScriptTag({path:resolve('themes/mark.js')})
  const masters=[]
  for(let i=0;i<15;i++){
    const key=join(plates,'scene-'+i+'.png')
    const baked=join(out,'sky-'+i+'.jpg')
    if(existsSync(key))masters[i]={url:'data:image/png;base64,'+readFileSync(key).toString('base64')}
    else if(existsSync(baked))masters[i]={url:'data:image/jpeg;base64,'+readFileSync(baked).toString('base64'),baked:true}
    else throw new Error('Missing plate '+i+' and its signed print')
  }
  const pictures=await page.evaluate(async masters=>{
    const w=1296,h=900
    const canvas=(width=w,height=h)=>Object.assign(document.createElement('canvas'),{width,height})
    const sheet=canvas(1152,1335),album=sheet.getContext('2d')
    const c=canvas(),ctx=c.getContext('2d',{willReadFrequently:true})
    album.imageSmoothingQuality=ctx.imageSmoothingQuality='high'
    const result=[]
    for(const [i,master] of masters.entries()){
      const art=new Image()
      art.src=master.url
      await art.decode()
      const scale=Math.max(w/art.width,h/art.height)
      ctx.drawImage(art,(w-art.width*scale)/2,(h-art.height*scale)/2,art.width*scale,art.height*scale)
      if(!master.baked)window.MelottePrint.press(ctx,i,18)
      album.drawImage(c,i%3*384,Math.floor(i/3)*267,384,267)
      result.push(master.baked?master.url:c.toDataURL('image/jpeg',.915))
    }
    return result.concat(sheet.toDataURL('image/jpeg',.92))
  },masters)
  const prints=[]
  pictures.forEach((url,i)=>{
    const file=i===pictures.length-1?join(proof,'collection.jpg'):join(out,'sky-'+i+'.jpg')
    const data=Buffer.from(url.split(',')[1],'base64')
    if(!masters[i]?.baked)writeFileSync(file,data)
    if(i<pictures.length-1) prints.push(createHash('sha256').update(data).digest('hex')+'  sky-'+i+'.jpg')
    console.log(file,data.length)
  })
  writeFileSync(join(out,'SHA256SUMS'),prints.join('\n')+'\n')
} finally {await browser.close()}
