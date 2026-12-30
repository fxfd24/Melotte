// Bake two optically thin clouds and the theme contact sheet once. There
// is no per-pixel noise calculation, network import or external font at runtime.
import {readFileSync,writeFileSync,existsSync} from 'node:fs'
import {createRequire} from 'node:module'
import {resolve,join} from 'node:path'

const deps=resolve(process.env.ATLEYRA_TEST_MODULES||'build/.checks/link-deps')
const {chromium}=createRequire(join(deps,'package.json'))('playwright-core')
const browser=await chromium.launch({headless:true,executablePath:[process.env.ATLEYRA_TEST_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&existsSync(p)),
  args:['--disable-background-networking','--disable-component-update','--no-first-run','--disable-webgl']})
try {
  const page=await browser.newPage()
  await page.addScriptTag({path:resolve('themes/mark.js')})
  const skies=Array.from({length:15},(_,id)=>readFileSync('themes/sky-'+id+'.jpg').toString('base64'))
  const result=await page.evaluate(async sources=>{
    const {hypot,exp,abs,PI,atan2,sin,cos,max,min,floor,log,sqrt}=Math
    const clamp=x=>max(0,min(1,x)),smooth=x=>x*x*(3-2*x),mix=(a,b,t)=>a+(b-a)*t
    const field=(w,h)=>Object.assign(document.createElement('canvas'),{width:w,height:h})
    const sheet=field(288*3,200*5),catalog=sheet.getContext('2d')
    catalog.imageSmoothingQuality='high'
    for(let i=0;i<15;i++){
      const im=new Image();im.src='data:image/jpeg;base64,'+sources[i];await im.decode()
      catalog.drawImage(im,i%3*288,floor(i/3)*200,288,200)
    }
    let seed=22041915
    const rnd=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
    const values=Float64Array.from({length:65536},()=>rnd()*2-1)
    const v=(x,y)=>values[(x&255)+(y&255)*256]
    function noise(x,y) {
      const i=floor(x),j=floor(y),u=smooth(x-i),w=smooth(y-j)
      return mix(mix(v(i,j),v(i+1,j),u),mix(v(i,j+1),v(i+1,j+1),u),w)
    }
    function cloud(x,y,count,fall=.56){
      let v=0,amp=.63
      for(let k=0;k<count;k++){
        v+=noise(x,y)*amp
        const z=1.54*x-1.386*y
        y=1.386*x+1.54*y+46.2
        x=z+6.83
        amp*=fall
      }
      return v
    }
    const n=864,plates=field(n*2,n),mount=plates.getContext('2d')
    const tile=field(n,n),ctx=tile.getContext('2d',{willReadFrequently:true})
    for(let route=0;route<2;route++){
      const image=ctx.createImageData(n,n),d=image.data
      const tones=route?
        [[2,0,5],[36,14,88],[102,46,190],[176,82,236],[248,140,191],[255,207,151],[255,245,240]]:
        [[0,0,6],[6,23,92],[28,71,202],[28,133,247],[76,221,241],[160,241,255],[252,253,255]]
      for(let j=0;j<n;j++)for(let i=0;i<n;i++){
        const x=((i+.5)*2/n-1),y=((j+.5)*2/n-1)
        const r=hypot(x,y)
        if(r>=1)continue
        const theta=atan2(y,x)
        const t=theta*(route?-1:1)+.84*log(.065+r)+r*.25+route*1.97
        const u=cos(t)*r,v=sin(t)*r
        // Domain-warped turbulence in a stream of orbiting ice. Foreground
        // lanes attenuate the back light, with narrow warm or cool forward rims.
        const shear=.26*cloud(3.5*u+7.2,4.1*v-5,5)
        const a=u+shear+.065*cloud(12*u,6*v,4),b=v+.31*cloud(3*u,3.5*v+9,6)
        const edge=cloud(4.1*a+.27,6.5*b,8,.63)
        const gas=cloud(5.7*b+3+edge*.33,3.4*a-.12*edge,8,.62)
        const wisp=cloud(12.5*a+gas*.31,11*b+.95*edge,6)
        const lane=cloud(3.3*u+.9*b,4.22*v+shear,6)
        const ribbon=.5+.5*cos(4*t+2.3*lane+wisp*.53)
        const front=r+.13*edge+.065*gas+.042*sin(3*t-.6*edge)
        const wave=exp(-(((front-.51)/.24)**2))*.8+exp(-(((front-.26)/.093)**2))*.6
        const density=(.13+wave+.18*edge+.3*gas+.13*wisp)*(.63+.66*ribbon)
        const ridge=abs(gas+.28*wisp+lane*.51-.16)
        const scatter=exp(-ridge*3.2)*.48+exp(-ridge*29)*.16
        const shadow=exp(-2.4*max(0,lane+.42*edge+.18*wisp-.095))
        const fine=cloud(43*u+edge,37*v,4)
        const light=max(0,(density+scatter)*shadow*(.5+.32*edge+.24*gas+.13*fine)+.047*rnd())
        const rim=exp(-abs(.44-front)*47)*.4+exp(-abs(.21-front)*121)*.3
        const mask=smooth(clamp((1-r)*2.6))*smooth(clamp((r-.041)*7.6))
        const k=clamp((light+rim*.53+.072*fine)*.74)*5.999
        const lo=floor(k)
        for(let c=0;c<3;c++)d[(j*n+i)*4+c]=mix(tones[lo][c],tones[lo+1][c],k-lo)*mask
        d[(j*n+i)*4+3]=255
      }
      ctx.putImageData(image,0,0)
      ctx.globalCompositeOperation='lighter'
      for(let s=0;s<6800;s++) {
        const t=2*PI*rnd(),r=.08+sqrt(rnd())*.85
        const x=n*.5*(1+r*cos(t)),y=n*.5*(1+r*sin(t))
        const m=rnd()**12
        ctx.fillStyle='rgba(221,240,255,'+((.26+.45*m)*clamp((1-r)*5))+')'
        ctx.beginPath();ctx.arc(x,y,.24+.91*m,0,2*PI);ctx.fill()
        if(m<.82)continue
        const haze=ctx.createRadialGradient(x,y,0,x,y,5)
        haze.addColorStop(0,'#c8ffff84');haze.addColorStop(.16,route?'#ff779535':'#58a4fe35');haze.addColorStop(1,'#6699ff00')
        ctx.fillStyle=haze;ctx.fillRect(x-5,y-5,10,10)
      }
      ctx.globalCompositeOperation='source-over'
      window.MelottePrint.press(ctx,16+route)
      mount.fillStyle='black';mount.fillRect(route*n,0,n,n)
      mount.drawImage(tile,route*n,0)
    }
    // Sample refracted starlight at three wavelengths. Intensities add in
    // linear space before exposure. A small secondary pair of vanes and the
    // off-axis halo remain attached to the lens as a star moves.
    const eye=field(192,192),lens=eye.getContext('2d')
    const disc=lens.createImageData(192,192)
    for(let j=0;j<192;j++)for(let i=0;i<192;i++) {
      const x=(i-95.5)/96,y=(j-95.5)/96,r=hypot(x,y)
      if(r>=1)continue
      const phi=atan2(y,x)+.165
      const u=r*cos(phi),v=r*sin(phi)
      const age=cloud(x*11,y*11,3)
      const spike=(u,v,l)=>{
        const a=abs(u),b=abs(v)
        const falloff=exp(-3.7*a)*(.91+.09*cos(32*a/l))
        return (exp(-b/(.006*l+.007*a))*1.8+exp(-b/.032)*.57*exp(-3*a))*falloff
      }
      const rgb=[1.15,1,.86].map((wavelength,k)=>{
        const z=r*wavelength
        const core=exp(-z*z*612)*10.5
        const light=exp(-14*z)*1.52+exp(-5.5*z)*.27
        const caustic=.026*exp(-abs(z-.206)*54)+.01*exp(-abs(z-.373)*75)
        const rays=spike(u,v,wavelength)+.91*spike(v,u,wavelength)
        const ghost=spike((v+u)*.85,(v-u)*.8,wavelength)+spike((v-u)*.85,(v+u)*.8,wavelength)
        const flux=core+(light+caustic)*(1+.11*age)+rays+ghost*.096
        return (1-exp(-flux*[.84,1.18,1.56][k]))*smooth(clamp(2.5*(1-r)))
      })
      const alpha=max(...rgb)
      const at=(j*192+i)*4
      for(let k=0;k<3;k++)disc.data[at+k]=alpha?8*Math.round(31.875*rgb[k]/alpha):0
      disc.data[at+3]=alpha>.16?alpha*255:2*Math.round(alpha*127.5)
    }
    lens.putImageData(disc,0,0)
    // Four independently lit planetary surfaces. Sample 3D normals once,
    // using turbulence for atmosphere, belts, shadow and a grazing rim.
    const orbs=field(512,128),sky=orbs.getContext('2d')
    for(const [id,palette] of [
      [[13,25,96],[39,124,211],[150,253,251]],
      [[28,16,85],[117,60,196],[250,159,244]],
      [[81,21,39],[228,91,46],[255,230,135]],
      [[16,26,58],[79,112,153],[212,237,255]]
    ].entries()){
      const plate=sky.createImageData(128,128)
      for(let j=0;j<128;j++)for(let i=0;i<128;i++){
        const x=(i-63.5)/60,y=(j-63.5)/60,r=hypot(x,y)
        if(r>=1.049)continue
        const z=sqrt(max(0,1-r*r))
        const u=atan2(x,z),v=y+.24*x+.11*z,at=(j*128+i)*4
        const wind=cloud(1.8*u,id*4.1+4*v,5)
        const ocean=cloud(4.1*u+14*id,3.6*v+wind*.26,6)
        const storm=cloud(1.5*u+14*id,16.8*v+wind*.81,6)
        const lat=sin(36*v+1.4*wind+.54*storm)
        const relief=id===3?ocean+.39*storm:.28*ocean+.63*storm+.19*lat
        const density=clamp(relief*.76+.45)
        const l=clamp(-.69*x-.68*y+.23*z+.06*ocean)
        const a=(.16+.9*sqrt(l))*(.96+.08*relief)
        const rim=exp(-max(0,1-r)*28)*(.17+.71*l)
        const spec=exp(-((x+.43)**2+(y+.66)**2)*9)
        for(let ch=0;ch<3;ch++){
          const light=mix(palette[1][ch],palette[2][ch],density)
          plate.data[at+ch]=mix(palette[0][ch],light,a)+rim*(ch===2?250:188)+spec*58
        }
        plate.data[at+3]=255*clamp((1.041-r)*24)*clamp(1.125-(r-.984)*18)
      }
      sky.putImageData(plate,id*128,0)
    }
    // Directional light scattering along the five principal stars. Render
    // the fine filaments once rather than recomputing noise in the WPF UI.
    const veil=field(900,280),gas=veil.getContext('2d'),pix=gas.createImageData(900,280)
    const emitters=[[142,82,.59],[154,36,1],[179,65,.68],[205,30,1.2],[220,82,.55]]
    for(let j=0;j<280;j++)for(let i=0;i<900;i++){
      const x=i*.4,y=j*.4,at=(i+900*j)*4
      const fade=smooth(clamp(min(x,360-x)/64))*smooth(clamp(min(y,112-y)/19))
      let energy=0
      for(const [px,py,power] of emitters)
        energy+=power*exp(-hypot((x-px)*.037,(y-py)*.047))
      const wave=cloud(x*.019,y*.033,3)
      const tilt=y+.32*x+4*sin(x*.072)+8*wave
      const dust=cloud(x*.042+wave*.23,tilt*.094,5,.61)
      const strands=cloud(x*.032,dust*.45+tilt*.24,5,.53)
      const band=exp(-abs(tilt-107-7*dust)*.064)
      const texture=clamp(.48+.56*dust+.48*strands+(.5-rnd())*.24)
      const alpha=fade*(band*.48+.81*energy)*texture*texture
      if(alpha<.022)continue
      const violet=smooth(clamp((x-116)/119+.085*dust))
      pix.data[at]=mix(30,116,violet)+20*strands
      pix.data[at+1]=mix(162,93,violet)+31*strands
      pix.data[at+2]=255
      pix.data[at+3]=3*Math.round(clamp(alpha)*85)
    }
    gas.putImageData(pix,0,0)
    return {'veil.png':veil.toDataURL(),'theme-strip.webp':sheet.toDataURL('image/webp',.62),'drift.webp':plates.toDataURL('image/webp',.57),
      'optics.png':eye.toDataURL(),'moons.webp':orbs.toDataURL('image/webp',.91)}
  },skies)
  for(const [name,value] of Object.entries(result)){
    const buffer=Buffer.from(value.split(',')[1],'base64')
    console.log(name,buffer.length)
    writeFileSync((name.endsWith('.png')?'shared/':'site/presets/atlas/')+name,buffer)
  }
}finally{await browser.close()}
