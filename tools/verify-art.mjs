// Local provenance check. The detector reads pixels only. No name, EXIF or
// file hash contributes to the signal. A match is not evidence of authorship.
import {existsSync,readFileSync} from 'node:fs'
import {createHash} from 'node:crypto'
import {createRequire} from 'node:module'
import {join,resolve,basename} from 'node:path'
const deps=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(deps,'package.json'))('playwright-core')
const browser=await chromium.launch({headless:true,executablePath:[process.env.ATLEYRA_TEST_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p)),
  args:['--disable-background-networking','--disable-component-update','--no-first-run','--disable-webgl']})
try {
  const page=await browser.newPage()
  await page.route('**/*',route=>route.abort())
  await page.addScriptTag({path:resolve('themes/mark.js')})
  const names=['Тёмная','Сияние','Дождь','Лава','Космос','Горизонт','Оникс','Киберпанк','Майами','Светлая','Танки','Клатч','Кубы','Дрифт','Сакура','Айлби']
  const app=process.argv.includes('--island')
  const args=process.argv.slice(2).filter(x=>x!=='--island')
  const proof=readFileSync('themes/SHA256SUMS','utf8').trim().split(/\r?\n/)
  const files=args.length?args:proof.map(item=>'themes/'+item.slice(66))
  for(const [i,file] of files.entries()) {
    const bytes=readFileSync(file)
    const digest=createHash('sha256').update(bytes).digest('hex')
    const matches=await page.evaluate(async({img,test,app})=>{
      const decode=src=>new Promise((done,fail)=>{
        const im=new Image()
        im.onload=()=>done(im);im.onerror=()=>fail(new Error('Image could not be decoded'));im.src=src
      })
      const source=await decode(img)
      const W=864,H=600
      function canvas(w,h) {
        const frame=document.createElement('canvas')
        frame.width=w;frame.height=h
        return frame.getContext('2d',{willReadFrequently:true})
      }
      function read(im) {
        const g=canvas(W,H)
        let w=W,h=H
        if(app) {
          const s=Math.min(W/im.width,H/im.height)
          w=s*im.width;h=s*im.height
        }
        g.drawImage(im,(W-w)*.5,(H-h)*.5,w,h)
        const d=g.getImageData(0,0,W,H).data
        const energy=[]
        MelottePrint.tiles(0,(x,y)=>{
          let contrast=0
          for(let j=0;j<12;j++)for(let i=0;i<12;i++){
            const k=((y+j)*W+x+i)*4
            contrast+=((i<6)===(j<6)?1:-1)*(d[k]*.299+d[k+1]*.587+d[k+2]*.114)
          }
          // Limit high-contrast edges and text before correlation.
          energy.push(Math.tanh(contrast/(app?110:320)))
        })
        const norm=Math.sqrt(energy.reduce((a,b)=>a+b*b,0))
        const candidates=[]
        for(let id=0;id<=15;id++) {
          let n=0,stat=0
          MelottePrint.tiles(id,(_x,_y,s)=>stat+=s*energy[n++])
          candidates.push({id,z:Math.round(10*stat/(norm||1))/10})
        }
        candidates.sort((a,b)=>b.z-a.z)
        return candidates[0].z>=7 && candidates[0].z-candidates[1].z>2?candidates[0]:{id:-1,z:candidates[0].z}
      }
      const results=[read(source)]
      if(test) {
        const g=canvas(432,300)
        g.drawImage(source,0,0,432,300)
        results.push(read(await decode(g.canvas.toDataURL('image/jpeg',.73))))
        const blank=canvas(W,H)
        blank.fillStyle='#6a83dd';blank.fillRect(0,0,W,H)
        for(let j=0;j<73;j++){blank.fillStyle='#f5f5ec';blank.fillRect(j*14,j*6,53,112)}
        results.push(read(blank.canvas))
      }
      return results
    },{img:'data:image/'+(bytes[0]===137?'png':'jpeg')+';base64,'+bytes.toString('base64'),test:!args.length,app})
    const id=matches[0].id
    const exact=proof.some(item=>item.startsWith(digest+'  '))
    console.log(basename(file),id<0?'no reliable match':'Melotte · '+names[id],
        'score',matches[0].z,exact?'original SHA-256':'',!args.length?'half-JPEG '+matches[1].z+' control '+matches[2].z:'')
    if(!args.length&&(!exact||id!==i||matches[1].id!==i||matches[2].id!==-1))process.exitCode=1
  }
} finally {await browser.close()}
