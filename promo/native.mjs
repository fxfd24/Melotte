// Render only the fixture surfaces captured by Atleyra-Preview --check.
// Run with ATLEYRA_ART_PROOF=1 on the preview build before this script.
import {resolve,join} from 'node:path'
import {execFileSync} from 'node:child_process'
import {readFileSync,mkdirSync} from 'node:fs'
const out=resolve('build/promo'),dir=resolve('build/preview/motion')
mkdirSync(out,{recursive:true})
function encode(name,inputs,filter) {
  execFileSync('ffmpeg',['-hide_banner','-nostdin','-v','error','-y','-filter_complex_threads','2',...inputs,
    '-filter_complex',filter+'[movie]','-map','[movie]','-c:v','libx264','-threads','3','-crf','16',
    '-preset','fast','-pix_fmt','yuv420p','-an','-movflags','+faststart',join(out,name+'.mp4')],{cwd:dir,stdio:'inherit'})
}
const raw=(id,size,fps)=>['-f','rawvideo','-pixel_format','bgra','-video_size',size,'-framerate',String(fps),'-i',id+'.bgra']
const chat=[],pair=[]
for(const [i,stem] of ['dawn','dusk'].entries()){
  const [x,y,w,h]=readFileSync(join(dir,stem+'.txt'),'utf8').trim().split(/\s+/).map(Number)
  if(!(w>0&&h>0&&y>0))throw Error('No visible constellation')
  chat.push('-loop','1','-framerate','30','-i',stem+'.png',...raw(stem,'720x224',30))
  pair.push('['+(2*i+1)+']scale='+w+':'+h+':flags=lanczos,format=rgba[stars'+i+'];['+(2*i)+']format=rgba[base'+i+'];[base'+i+'][stars'+i+']overlay='+x+':'+y+':shortest=1:alpha=premultiplied:format=rgb,format=rgb24,crop=iw:526:0:0[p'+i+']')
}
encode('melotte',chat,pair.concat('[p0][p1]vstack=2,setsar=1').join(';'))
const ids=[0,9,1,2,3,4,8,7,10,11,12,13,5,6,14]
const layout=ids.map((_,i)=>i%3*360+'_'+Math.floor(i/3)*204).join('|')
encode('skies',ids.flatMap(id=>raw('sky-'+id,'360x204',15)),ids.map((_,i)=>'['+i+']').join('')+'xstack=inputs='+ids.length+':layout='+layout+',setsar=1')
