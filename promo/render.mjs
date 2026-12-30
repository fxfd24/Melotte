// Regenerate local review material from synthetic WPF and mobile test runs.
// No recording of the user's desktop. The QR is a demo text without a URL.
import {createRequire} from 'node:module'
import {join,resolve} from 'node:path'
import {readFileSync,writeFileSync,existsSync,mkdirSync} from 'node:fs'
import {spawn} from 'node:child_process'
import {once} from 'node:events'
const dependencies=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(dependencies,'package.json'))('playwright-core')
const out=resolve('build/promo'),proof=resolve('build/.checks/promo')
for(const dir of [out,proof,join(out,'screens')])mkdirSync(dir,{recursive:true})
const images={}
function load(name,path,type='png'){
  images[name]='data:image/'+type+';base64,'+readFileSync(path).toString('base64')
}
for(const s of ['phone-group-start','phone-group-qr','phone-paper','phone-paper-next','phone-moment','desk-reminder','themes','style','style-keys','style-share','dark-chat','theme-14','theme-7','theme-8','theme-9','style-orbit','phone-connected'])
  load(s,'build/preview/'+s+'.png')
for(const s of ['phone-group','phone-ink']) load(s,'build/.checks/phone-lab/'+s+'.png')
load('logo','site/dist/assets/melotte.svg','svg+xml')
load('aylbi','site/dist/presets/aylbi.png')
for(let i=0;i<15;i++)load('art'+i,'themes/sky-'+i+'.jpg','jpeg')
const browser=await chromium.launch({headless:true,executablePath:[process.env.ATLEYRA_TEST_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p)),
  args:['--disable-background-networking','--disable-component-update','--no-first-run','--disable-webgl']})
function save(url,name){writeFileSync(name,Buffer.from(url.split(',')[1],'base64'))}
const shots=['Коллекция тем','Внешний вид','Управление музыкой','Подборка фото','Продолжить позже']
try {
  const page=await browser.newPage({colorScheme:'dark'})
  await page.evaluate(async(raw)=>{
    const bitmaps={}
    await Promise.all(Object.entries(raw).map(async([key,url])=>{
      const image=new Image()
      image.src=url
      await image.decode()
      bitmaps[key]=image
    }))
    const canvas=document.createElement('canvas')
    const g=canvas.getContext('2d',{alpha:false})
    let W,H
    function size(w,h){
      W=w;H=h
      if(canvas.width!==W)canvas.width=W
      if(canvas.height!==H)canvas.height=H
      g.imageSmoothingEnabled=true;g.imageSmoothingQuality='high'
    }
    const {PI,sin,cos,max,min,round}=Math
    const clamp=n=>min(1,max(0,n))
    const ease=x=>1-(1-clamp(x))**4
    const both=x=>.5-.5*cos(PI*clamp(x))
    function text(str,x,y,maxWidth,scale=80,ink='#fff',weight=700,align='left'){
      g.save()
      const font='"Segoe UI Variable Display","Segoe UI",sans-serif'
      const set=px=>{g.font=weight+' '+px+'px '+font;g.letterSpacing=(px>=70?-.044*px:-.015*px)+'px'}
      set(scale)
      const d=g.measureText(str).width
      if(d>maxWidth)set(Math.floor(scale*maxWidth/d))
      g.textAlign=align;g.textBaseline='alphabetic';g.fillStyle=ink;g.fillText(str,x,y)
      g.restore()
    }
    const gradient=(x1,y1,x2,y2,...colors)=>{
      const stops=g.createLinearGradient(x1,y1,x2,y2)
      colors.forEach((s,i)=>stops.addColorStop(i/(colors.length-1),s))
      return stops
    }
    function roundPath(x,y,w,h,r){
      g.beginPath();g.roundRect(x,y,w,h,r)
    }
    function block(x,y,w,h,r,fill){
      g.fillStyle=fill;roundPath(x,y,w,h,r);g.fill()
    }
    function light(x,y,r,ink){
      const a=g.createRadialGradient(x,y,0,x,y,r)
      a.addColorStop(0,ink+'84');a.addColorStop(1,ink+'00')
      g.fillStyle=a;g.fillRect(x-r,y-r,2*r,2*r)
    }
    function dots(t,count=100){
      for(let i=1;i<=count;i++){
        const x=W*((.628212*i)%1),y=H*((.85402*i)%1)
        const r=.5+1.55*(.54+.46*sin(i+t*.47))
        block(x,y,2*r,2*r,r,'#e0ecff70')
      }
    }
    function background(number,t=0){
      g.fillStyle='#080a18';g.fillRect(0,0,W,H)
      if(number==null){
        light(.86*W,.36*H,.68*W,'#3c47a0')
        light(.08*W,.71*H,.55*W,'#126f94')
        dots(t,178)
      } else {
        const still=bitmaps['art'+number]
        let dw=W*(W>H?1.04:1.64),dh=dw*still.height/still.width
        g.drawImage(still,W>H?-.02*W:W*.5-dw*.578,W>H?H*.50-dh*.49:H*.46-dh*.5,dw,dh)
        g.fillStyle=W>H?gradient(0,0,W,H*.37,'#040816f9','#090e1bde','#090c1d5e'):
          gradient(0,H*.125,0,H*.806,'#07091bff','#07091a9c','#07071963','#060715b5','#060714ff')
        g.fillRect(0,0,W,H)
        dots(t,69)
      }
    }
    function image(key,x,y,width,spin=0,alpha=1,shadow=true,radius=0){
      const obj=bitmaps[key],height=width*obj.naturalHeight/obj.naturalWidth
      if(width<=0 || alpha<=0)return
      g.save();g.globalAlpha*=clamp(alpha);g.translate(x,y);g.rotate(spin)
      if(shadow){
        g.shadowColor='#00051b97';g.shadowBlur=40;g.shadowOffsetY=24
        block(-width*.48,-height*.47,width*.96,height*.95,Math.min(80,width*.13),'#070d15')
        g.shadowColor='transparent'
      }
      if(radius){roundPath(-width/2,-height/2,width,height,radius);g.clip()}
      g.drawImage(obj,-width/2,-height/2,width,height);g.restore()
    }
    function brand(){
      image('logo',118,161,72,0,1,false)
      text('Мелотт',173,183,375,54,'#f4f7ff')
      text('Атлейра',980,181,330,45,'#dfe9ff',600,'right')
    }
    const center=(s,y,scale,ink,weight)=>text(s,540,y,922,scale,ink,weight,'center')
    const tones=['#a7fbff','#ffc8e9','#FFA0EA','#ffbb7a','#8aecff']
    function heading(a,b,t,tone,scale=113) {
      const rise=(1-ease(t/.49))*64
      g.save();g.globalAlpha*=ease(t/.32)
      center(a,370+rise,scale,'#fff')
      center(b,490+rise,scale,tone);g.restore()
    }
    function caption(label,y=1592,ink='#dfe4fa'){
      center(label,y,43,ink,500)
    }
    function focus(x,y,t){
      if(t<0||t>1)return
      const k=both(t)
      g.save()
      g.strokeStyle='#fff';g.globalAlpha*=1-k
      g.lineWidth=6;g.beginPath();g.arc(x,y,12+86*k,0,PI*2);g.stroke()
      block(x-14,y-14,28,28,14,'white')
      g.restore()
    }
    function photo(id,x,y,w,angle,t){
      if(t<=0)return
      g.save();g.translate(x,y+220*(1-ease(t)));g.rotate(angle*ease(t));g.globalAlpha*=ease(t)
      g.shadowColor='#02031e90';g.shadowOffsetY=11;g.shadowBlur=24
      block(-w*.5,-w*.39,w,w*.78,18,'#fff')
      g.shadowColor='transparent';image('art'+id,0,0,w*.95,0,1,false,9)
      g.restore()
    }
    function cut(t,d,fn){
      const leave=both((t-(d-.31))/.31)
      g.save()
      g.globalAlpha*=1-leave
      g.translate(0,-58*leave)
      fn()
      g.restore()
    }
    function design(num,t,d){
      const art=[0,14,7,8][num],accent=tones[num]
      background(art,t)
      cut(t,d,()=>{
        g.save();g.globalAlpha*=ease(t/.32)
        center(['','Сакура','Киберпанк','Майами'][num],445+55*(1-ease(t/.45)),num===2?143:178,accent,700)
        g.restore()
        const p=ease(t/.62)
        image('theme-'+art,540,982+124*(1-p),818+57*p+26*both(t/d),-.029*(1-p),p)
        const names=['','Лепестки на ветру','Неоновый город в движении','Последний луч над водой']
        caption(names[num],1532)
      })
    }
    const sets={themes:[0,2.4,5.2,8,10.8,15.2],photos:[0,2.9,6.6,10.3,14.7,18.8]}
    function story(which,seconds){
      size(1080,1920)
      const timeline=sets[which]
      let index=timeline.findIndex(v=>v>seconds)-1
      if(index<0)index=4
      const t=seconds-timeline[index],d=timeline[index+1]-timeline[index]
      const subtle='#a8f6ff'
      if(which==='themes'){
        if(index>0 && index<4)design(index,t,d)
        else {
          background(null,seconds)
          cut(t,d,()=>{
            if(!index){
              heading('Один островок.', '15 тем.',t,subtle,121)
              for(let j=0;j<3;j++){
                const v=ease((t-.12*j)/.58)
                image('theme-'+[9,8,7][j],540+[-119,121,0][j]*v,858+197*j+(1-v)*224,637+36*v,[-.136,.113,-.032][j]*v,v)
              }
            } else {
              heading('Собери свой.', 'Спрячь лишнее.',t,subtle,105)
              const p=ease(t/.6)
              const right=both((t-1.42)/.6)
              image('style',540-850*right,1050+130*(1-p),634,p*.012-.012,p*(1-right))
              image('style-keys',540+850*(1-right),1050,634,0,right)
            }
          })
        }
      } else {
        background(null,seconds)
        cut(t,d,()=>{
          const p=ease(t/.58)
          switch(index) {
            case 0:
              heading('Фото у всех.', 'Как собрать?',t,subtle,129)
              photo(2,417,885,636,-.22,t/.55)
              photo(3,673,1045,616,.24,(t-.14)/.55)
              photo(1,472,1242,640,-.08,(t-.29)/.55)
              caption('Один QR для всей группы',1628)
              break
            case 1:
              heading('Открой сбор', 'на компьютере',t,subtle)
              image('phone-group-start',540,1050+98*(1-p),633,0,p)
              caption('Демо · код не подключает к ПК',1624)
              break
            case 2:
              heading('Каждый выбирает', 'свои фото',t,subtle)
              block(269,539+(1-p)*117,542,1142,68,'#a1b5ce')
              image('phone-group',540,1110+(1-p)*117,521,0,1,false,62)
              focus(486,906,(t-.8)/.58)
              if(t>1.35) {
                const d=ease((t-1.35)/.49)
                photo(3,451,1330,279,-.12,d)
                photo(1,604,1361,263,.15,d)
              }
              break
            case 3:
              heading('Расставь фото', 'по порядку',t,subtle)
              image(t>1.23?'phone-paper-next':'phone-paper',540,1042+103*(1-p),648,0,p)
              focus(695,1137,(t-1)/.62)
              focus(697,1303,(t-2.6)/.67)
              caption('Повторы пропустит Атлейра',1636)
              break
            case 4:
              heading('Готово.', 'Один PDF на ПК',t,subtle)
              for(let j=0;j<3;j++) {
                const a=ease((t-.1*j)/.6)
                g.save();g.translate(540+(j-1)*88*a,1056+33*(j-1)+180*(1-a));g.rotate((j-1)*.116*a)
                g.globalAlpha*=a
                g.shadowColor='#00031f89';g.shadowBlur=37
                block(-261,-342,522,684,18,'#f9fbff');g.shadowColor='transparent'
                image('art'+[3,2,1][j],0,-120,476,0,1,false,7)
                text('0'+(3-j),-220,294,140,44,'#283144')
                text('PDF',210,294,140,44,'#38498c',700,'right')
                g.restore()
              }
              caption('Телефон  →  Для группы',1633)
          }
        })
      }
      const fade=t<.25?1-both(t/.25):both((t-d+.31)/.31)
      if(fade){
        g.save();g.globalAlpha*=fade
        block(0,0,W,H,0,'#080a18');g.restore()
      }
      brand()
      center(index===timeline.length-2?'fxfd24.github.io/Melotte':'Атлейра 2.6.0  ·  Windows',1755,35,'#b0bbd6',500)
      const total=timeline.at(-1)
      block(171,1819,738,5,3,'#b9e4ff42')
      block(171,1819,738*seconds/total,5,3,subtle)
    }

    function header() {
      size(1920,954)
      background(1)
      light(1380,355,650,'#296d9c')
      image('logo',160,138,78,0,1,false)
      text('Мелотт',218,156,610,54)
      text('Атлейра',110,414,910,178)
      text('для Windows',111,555,941,146,gradient(114,0,1035,0,'#9bfff0','#8ed2ff','#c3afff'))
      text('Островок с Айлби на твоём ПК',120,698,932,55,'#ebf5ff',600)
      text('Музыка, задачи и связь с телефоном',120,779,921,46,'#cfddfa',400)
      image('dark-chat',1468,477,556)
      return canvas.toDataURL('image/png')
    }

    function landscape(i) {
      size(1920,1080)
      const colors=['#a7f9e9','#c8b2ff','#ffa9f5','#89e7ff','#bcf1fc']
      const phrases=[
        ['15 тем','для островка','Примерь стиль и верни прошлый вид','одним нажатием.','themes',1],
        ['Кнопки','на своих местах','Выбери порядок вкладок. Скрой то,','чем редко пользуешься.','style-keys',4],
        ['Музыка','под рукой','Переключай треки прямо в островке.','Выбирай, где будут кнопки плеера.','theme-7',7],
        ['Фото группы','в одном PDF','Покажи общий QR. Собери фотографии','с телефонов и расставь по порядку.','phone-paper',2],
        ['Вернись','к задаче','Сохрани окна и папки. Выбери время,','когда Айлби напомнит о задаче.','desk-reminder',null]
      ]
      const [a,b,c,d,key,scene]=phrases[i]
      background(scene,0)
      image('logo',154,144,75,0,1,false)
      text('Мелотт',210,163,610,54)
      text('АТЛЕЙРА   /   WINDOWS',116,326,790,32,colors[i],600)
      text(a,110,492,896,130)
      text(b,110,628,894,132,colors[i])
      text(c,117,763,879,44,'#e2e9ff',500)
      text(d,117,827,879,44,'#e2e9ff',500)
      text('fxfd24.github.io/Melotte',119,980,740,32,'#b7bdd5',500)
      image(key,1458,540,i===2?785:604)
      return canvas.toDataURL('image/png')
    }
    function frame(which,at,format='jpeg'){
      story(which,at)
      return canvas.toDataURL('image/'+format,.963)
    }
    function sheet(){
      const board=Object.assign(document.createElement('canvas'),{width:1350,height:960})
      const p=board.getContext('2d')
      p.imageSmoothingQuality='high'
      for(const [i,reel] of ['themes','photos'].entries()){
        for(const [j,time] of sets[reel].slice(0,5).entries()){
          story(reel,time+.97)
          p.drawImage(canvas,j*270,i*480,270,480)
        }
      }
      return board.toDataURL('image/jpeg',.93)
    }
    window.render={landscape,header,frame,sheet,sets}
  },images)
  const runtime=await page.evaluate(()=>window.render.sets)
  save(await page.evaluate(()=>window.render.sheet()),join(proof,'storyboards.jpg'))
  save(await page.evaluate(()=>window.render.header()),join(out,'header.png'))
  for(let i=0;i<shots.length;i++)
    save(await page.evaluate(i=>window.render.landscape(i),i),join(out,'screens','0'+(i+1)+'.png'))
  for(const which of ['themes','photos']){
    save(await page.evaluate(k=>window.render.frame(k,1.6,'png'),which),join(out,which+'-cover.png'))
    if(process.argv.includes('--proof')) continue
    const fps=30,count=Math.round(fps*runtime[which].at(-1))
    const encoder=spawn(process.env.ATLEYRA_FFMPEG||'ffmpeg',
      ['-hide_banner','-loglevel','error','-threads','2','-f','image2pipe','-framerate',String(fps),'-c:v','mjpeg',
       '-i','pipe:0','-an','-c:v','libx264','-threads','3','-preset','veryfast','-crf','17','-pix_fmt','yuv420p',
       '-movflags','+faststart','-y',join(out,which+'.mp4')],{windowsHide:true,stdio:['pipe','ignore','inherit']})
    const done=once(encoder,'close')
    try {
      for(let i=0;i<count;i++){
        const data=await page.evaluate(([k,t])=>window.render.frame(k,t),[which,i/fps])
        if(!encoder.stdin.write(Buffer.from(data.split(',')[1],'base64')))await once(encoder.stdin,'drain')
        if(i%120===0)console.log(which,i,'/',count)
      }
    } finally {encoder.stdin.end()}
    const [code]=await done
    if(code)throw new Error('Encoder failed '+code)
  }
  console.log('Created local proofs in',proof,'and material in',out)
} finally {await browser.close()}
