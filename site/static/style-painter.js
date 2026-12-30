// Static browser proof of the numeric drawing in src/ThemePainter.cs.
// The caller validates the digits. No user text, external images or model calls.
async function paintLook(target,code,id) {
  const {min,max,round,abs,cos,sin,PI}=Math
  const kind=+code[0],light=+code[1],W=864,H=600
  let state=Number(code.slice(8))+34497
  const random=()=>((state=Math.imul(1664525,state)+1013904223>>>0)/4294967296)
  const mix=(a,b,u)=>a.map((x,i)=>min(255,max(0,round(x+(b[i]-x)*u))))
  const ink=(color,opacity=255)=>'rgba('+color.join(',')+','+opacity/255+')'
  const tint=(hue,value,sat)=>[0,-2.094395,2.094395].map(t=>min(255,max(0,round(value+sat*cos(PI*hue/18+t)))))
  const a=tint(+code.slice(4,6),light?187:84,light?53:87)
  const b=tint(+code.slice(6,8),light?201:144,light?54:105)
  const base=light?[62,85,122]:[6,10,29],snow=[255,251,233]
  const sun=220+random()*426,level=139+random()*140,radius=47+random()*94
  const token=code+'/'+id
  target.dataset.job=token
  target.width=W
  const g=target.getContext('2d',{willReadFrequently:true})
  const gradient=(y,h,c,d)=>{
    const fill=g.createLinearGradient(0,y,0,y+h)
    fill.addColorStop(0,c);fill.addColorStop(1,d);return fill
  }
  function box(x,y,w,h,c){g.fillStyle=c;g.fillRect(x,y,w,h)}
  function ellipse(x,y,w,h,color){
    g.beginPath();g.ellipse(x,y,w,h,0,0,2*PI);g.fillStyle=color;g.fill()
  }
  function halo(x,y,w,h,c,opacity) {
    g.save();g.translate(x,y);g.scale(w,h)
    const soft=g.createRadialGradient(0,0,0,0,0,1)
    soft.addColorStop(0,ink(c,opacity));soft.addColorStop(1,ink(c,0))
    ellipse(0,0,1,1,soft);g.restore()
  }
  function tree(x,y,h,fill){
    g.fillStyle=fill;g.beginPath();g.moveTo(x,y-h)
    for(const dir of [1,-1])for(let n=0;n<3;n++){
      const i=dir>0?n:2-n
      g.lineTo(x+dir*h*(.10+.046*i),y-h*(.48-.24*i))
      if(n<2)g.lineTo(x+dir*h*.043,y-h*(.54-.24*i))
    }
    g.closePath();g.fill()
  }
  function slopes(points,j) {
    const saved=state
    for(let i=1;i<points.length;i++){
      const [x,y]=points[i-1],[x1,y1]=points[i]
      const wind=x<sun?-1:1,bright=(y1-y)*wind<0
      const span=6+random()*52,dx=wind*(13+random()*21)
      if((i+j)%2)continue
      g.beginPath();g.moveTo(x,y);g.lineTo(x1,y1)
      g.lineTo(x1+dx*.52,y1+span*.46);g.lineTo(x1+dx,y1+span)
      g.lineTo(x+dx*.3,y+span*.35);g.closePath()
      g.fillStyle=bright?ink(snow,75-j*10):ink(base,34+j*5);g.fill()
    }
    state=saved
  }
  if(kind===6){
    const source=new Image()
    source.src='../assets/sky-'+id+'.jpg'
    try{await source.decode()}catch{return false}
    if(target.dataset.job!==token)return false
    g.drawImage(source,0,0,W,H)
    box(0,0,W,H,gradient(0,H,ink(a,92),ink(b,48)))
    halo(sun,level,radius*2,radius*2,b,85)
  }else{
    box(0,0,W,H,gradient(0,H,ink(light?mix(a,snow,.27):mix(base,a,.46)),ink(b)))
    halo(sun,level,radius*2.51,radius*2.51,mix(b,snow,.48),172)
    for(let i=0;i<182;i++){
      const x=random()*W,y=random()*H,r=.3+random()*1.26
      ellipse(x,y,r,r,ink(snow,141))
    }
    if(kind!==3){
      if(kind===2){
        g.save();g.translate(sun,level);g.rotate(-23*PI/180)
        function rings(front){
          g.lineWidth=front?1.8:1.6;g.strokeStyle=ink(snow,front?187:136)
          for(let j=0;j<(front?11:12);j++){
            g.beginPath();g.ellipse(0,0,radius*1.53+3*j,31+.7*j,0,0,front?PI:PI*2);g.stroke()
          }
        }
        rings(false)
        const stone=g.createRadialGradient(-.52*radius,-.68*radius,0,-.36*radius,-.32*radius,radius*1.26)
        stone.addColorStop(0,ink(mix(a,b,.29)));stone.addColorStop(1,ink(base))
        ellipse(0,0,radius,radius,stone);g.strokeStyle=ink(snow);g.stroke()
        rings(true);g.restore()
      } else ellipse(sun,level,radius,radius,gradient(level-radius,radius*2,ink(snow),ink(mix(b,snow,.37))))
      const saved=state
      for(let i=0;i<46;i++)halo(random()*W,level-118+random()*182,25+random()*204,1+random()*9,i%5===0?base:snow,i%5===0?25:31)
      halo(sun,level,219,9,snow,129)
      for(let i=0;i<14;i++){
        const x=random()*W,y=random()*level
        if(abs(x-sun)>146){const r=6+12*random();halo(x,y,r,r,snow,66);halo(x,y,r,.8,snow,99)}
      }
      state=saved
    }
    const layers=kind===3?9:6
    for(let j=0;j<layers;j++){
      const f=j/layers,dx=random()*7,wide=80+113*random()
      const rock=mix(b,base,.2+.87*f),edge=mix(a,rock,light?.62:.76)
      if(kind===1){
        for(let x=-30;x<W;){
          const bw=16+random()*83,y=243+j*58-random()*144+56*sin(x/159+dx)
          box(x,y,bw,H-y,ink(rock));box(x+bw*.62,y-19,2,20,ink(rock))
          for(let col=x+5;col<x+bw-4;col+=8)
            for(let at=y+9;at<min(H,y+113);at+=11)if(random()>.47)box(col,at,4,4,ink(snow,139))
          x+=bw
        }
        continue
      }
      const top=kind===2?411:kind===3?188:273,points=[]
      let low=H,noise=0
      for(let x=-2;x<=W+4;x+=4){
        noise=noise*.952+(random()-.5)*(kind===3||kind===4?0:10)
        let y=top+f*(H-top+26)+sin(x/wide+dx)*(kind===3?96:43)+21*cos(x/(wide*.52)+dx)+noise
        if(kind===0)y+=9*sin(.061*x+dx)+6*cos(.107*x+3*dx)
        if(kind===5&&j>1&&random()>.53)tree(x,y+10,15+random()*(j*19),ink(rock))
        points.push([x,y]);low=min(low,y)
      }
      g.beginPath();g.moveTo(-2,H+2)
      for(const [x,y] of points)g.lineTo(x,y)
      g.lineTo(W+3,H+2);g.closePath()
      g.fillStyle=gradient(low,H+2-low,ink(kind===4?mix(rock,snow,.31):rock),ink(edge))
      g.fill();g.strokeStyle=ink(snow,kind===3?152:72);g.lineWidth=kind===3?2:1;g.stroke()
      if(kind===0)slopes(points,j)
      if(kind===0||kind===5)halo(sun,top+f*(H-top)+31,581,45,mix(snow,b,.35),62-j*8)
    }
  }
  // Under file:// some browsers disallow reading the pixels of an already
  // marked JPEG. Its tint still displays locally.
  try { MelottePrint.press(g,15) } catch(e){ if(e.name!=='SecurityError')throw e }
  return true
}
