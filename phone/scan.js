// Rectify a photographed sheet on the phone. Only the result selected for
// transfer crosses the network. No upload, camera stream or external library.
globalThis.pageScanner = (() => {
  const canvas = document.getElementById('page')
  const ctx = canvas.getContext('2d')
  let source, points, moving = -1, selected = 0
  const distance = (a,b) => Math.hypot(a.x-b.x, a.y-b.y)
  const local = e => {
    const r = canvas.getBoundingClientRect()
    return {x:(e.clientX-r.left)*canvas.width/r.width,y:(e.clientY-r.top)*canvas.height/r.height}
  }
  function draw() {
    if (!source) return
    ctx.drawImage(source,0,0)
    ctx.strokeStyle = '#72f6ff'
    ctx.lineWidth = canvas.width / 150
    ctx.beginPath()
    ctx.rect(0,0,canvas.width,canvas.height)
    ctx.moveTo(points[0].x,points[0].y)
    for (const p of points) ctx.lineTo(p.x,p.y)
    ctx.closePath()
    ctx.fillStyle = 'rgba(5,9,18,.56)'
    ctx.fill('evenodd')
    ctx.stroke()
    points.forEach((p,i) => {
      ctx.beginPath()
      ctx.arc(p.x,p.y,canvas.width/36,0,2*Math.PI)
      ctx.fillStyle = i === selected ? '#73f0eb' : 'white'
      ctx.fill()
      ctx.strokeStyle = '#09131a'
      ctx.lineWidth = canvas.width/240
      ctx.stroke()
    })
  }
  function reset() {
    if (!source) return
    const w = canvas.width, h = canvas.height
    points = [{x:w*.06,y:h*.06},{x:w*.94,y:h*.06},{x:w*.94,y:h*.94},{x:w*.06,y:h*.94}]
    draw()
  }
  function move(i,p) {
    const next = points.slice()
    next[i] = {x:Math.max(0,Math.min(canvas.width-1,p.x)),y:Math.max(0,Math.min(canvas.height-1,p.y))}
    if (next.some((a,n) => {
      const b = next[(n+1)%4], c = next[(n+2)%4]
      return (b.x-a.x)*(c.y-a.y) - (c.x-a.x)*(b.y-a.y) < canvas.width*canvas.height*.012
    })) return
    points=next
    draw()
  }
  canvas.addEventListener('pointerdown',e => {
    const p = local(e)
    const d = points.map(point=>distance(point,p))
    selected = moving = d.indexOf(Math.min(...d))
    canvas.setPointerCapture(e.pointerId)
    move(moving,p)
  })
  canvas.addEventListener('pointermove',e => {if (moving>=0) move(moving,local(e))})
  canvas.addEventListener('lostpointercapture',()=>{moving=-1})
  canvas.addEventListener('keydown',e=>{
    const p=points[selected], step=e.shiftKey?12:3
    const byKey={ArrowUp:[0,-step],ArrowDown:[0,step],ArrowLeft:[-step,0],ArrowRight:[step,0]}
    if (e.key==='Enter') { selected=(selected+1)%4; draw(); e.preventDefault() }
    if (!byKey[e.key]) return
    const [x,y]=byKey[e.key]
    move(selected,{x:p.x+x,y:p.y})
    e.preventDefault()
  })
  async function open(file) {
    const url=URL.createObjectURL(file)
    try {
      const image=new Image()
      image.src=url
      await image.decode()
      const scale=Math.min(1,1920/Math.max(image.naturalWidth,image.naturalHeight))
      const width=Math.round(image.naturalWidth*scale), height=Math.round(image.naturalHeight*scale)
      if (width<64 || height<64) throw new Error('image size')
      source=document.createElement('canvas')
      source.width=canvas.width=width
      source.height=canvas.height=height
      const surface=source.getContext('2d',{willReadFrequently:true})
      surface.fillStyle='white'
      surface.fillRect(0,0,width,height)
      surface.drawImage(image,0,0,width,height)
      selected=0
      reset()
    } finally {URL.revokeObjectURL(url)}
  }
  async function render() {
    // Unit rectangle → convex image quad. Sample only from the original,
    // never from the preview containing the handles.
    const [a,b,c,d]=points
    const width=Math.round(Math.max(distance(a,b),distance(c,d)))
    const height=Math.round(Math.max(distance(a,d),distance(b,c)))
    const dx1=b.x-c.x,dx2=d.x-c.x,dx3=a.x-b.x+c.x-d.x
    const dy1=b.y-c.y,dy2=d.y-c.y,dy3=a.y-b.y+c.y-d.y
    const det=dx1*dy2-dx2*dy1
    if (Math.abs(det)<1 || width*height>6000000) throw new Error('corners')
    const g=(dx3*dy2-dx2*dy3)/det, h=(dx1*dy3-dx3*dy1)/det
    const ux=b.x*(1+g)-a.x, uy=b.y*(1+g)-a.y
    const vx=d.x*(1+h)-a.x, vy=d.y*(1+h)-a.y
    const sw=source.width, sh=source.height
    const original=source.getContext('2d').getImageData(0,0,sw,sh).data
    const out=document.createElement('canvas')
    out.width=width; out.height=height
    const dst=out.getContext('2d'), pixels=dst.createImageData(width,height), arr=pixels.data
    for(let y=0,i=0;y<height;y++){
      const v=y/(height-1)
      for(let x=0;x<width;x++,i+=4){
        const u=x/(width-1), k=1/(1+g*u+h*v)
        const ax=Math.max(0,Math.min(sw-1.001,(ux*u+vx*v+a.x)*k))
        const ay=Math.max(0,Math.min(sh-1.001,(uy*u+vy*v+a.y)*k))
        const left=Math.floor(ax),top=Math.floor(ay),fx=ax-left,fy=ay-top
        const tl=(top*sw+left)*4,bl=tl+sw*4
        for(let ch=0;ch<3;ch++){
          const t=original[tl+ch]*(1-fx)+original[tl+4+ch]*fx
          const bottom=original[bl+ch]*(1-fx)+original[bl+4+ch]*fx
          arr[i+ch]=t*(1-fy)+bottom*fy
        }
        arr[i+3]=255
      }
    }
    dst.putImageData(pixels,0,0)
    const blob=await new Promise(resolve=>out.toBlob(resolve,'image/jpeg',.94))
    if (!blob) throw new Error('jpeg')
    return new File([blob],'Scan.jpg',{type:'image/jpeg'})
  }
  async function clean(file){
    await open(file)
    try {
      for(const q of [.9,.79,.62,.48]) {
        const blob=await new Promise(resolve=>source.toBlob(resolve,'image/jpeg',q))
        if(blob && blob.size<=2*1024*1024) return new File([blob],'Page.jpg',{type:'image/jpeg'})
      }
      throw new Error('size')
    } finally {clear()}
  }
  function clear(){source=points=null;canvas.width=canvas.height=1;moving=-1}
  return {open, reset, render, clean, clear}
})()

globalThis.markPhoto = (() => {
  const canvas=document.getElementById('drawing'), ctx=canvas.getContext('2d')
  const colors=['#ff746d','#72f6ff','#fff']
  let picture, lines=[], active=null, color=0
  function draw(){
    if(!picture) return
    ctx.drawImage(picture,0,0,canvas.width,canvas.height)
    ctx.lineWidth=Math.max(2,canvas.width/114)
    ctx.lineJoin=ctx.lineCap='round'
    for(const stroke of lines){
      ctx.beginPath()
      ctx.strokeStyle=stroke.color
      stroke.points.forEach(([x,y],i)=>i===0?ctx.moveTo(x,y):ctx.lineTo(x,y))
      ctx.stroke()
    }
  }
  function point(e){
    if(!active || active.points.length>=1600) return
    const r=canvas.getBoundingClientRect()
    active.points.push([(e.clientX-r.left)*canvas.width/r.width,(e.clientY-r.top)*canvas.height/r.height])
    draw()
  }
  canvas.addEventListener('pointerdown',e=>{
    if(!picture||active||lines.length>=60) return
    canvas.setPointerCapture(e.pointerId)
    active={color:colors[color],points:[]}
    lines.push(active)
    point(e)
  })
  canvas.addEventListener('pointermove',point)
  canvas.addEventListener('lostpointercapture',()=>active=null)
  document.getElementById('undo').onclick=()=>{active=null;lines.pop();draw()}
  document.getElementById('pen').onclick=e=>{
    color=(color+1)%colors.length
    e.currentTarget.dataset.color=String(color)
    e.currentTarget.textContent=['Коралл','Бирюза','Белый'][color]
  }
  return {
    async open(bytes) {
      const image=new Image(), url=URL.createObjectURL(new Blob([bytes],{type:'image/png'}))
      try{
        image.src=url
        await image.decode()
        if(image.naturalWidth*image.naturalHeight>6500000) throw new Error('size')
        picture=image
        canvas.width=image.naturalWidth;canvas.height=image.naturalHeight
        lines=[]
        draw()
      } finally {URL.revokeObjectURL(url)}
    },
    clear(){picture=active=null;lines=[];canvas.width=canvas.height=1},
    async result(){
      if(!picture || !lines.some(line=>line.points.length>1)) throw new Error('draw')
      const blob=await new Promise(resolve=>canvas.toBlob(resolve,'image/jpeg',.94))
      if(!blob) throw new Error('size')
      return new File([blob],'Markup.jpg',{type:'image/jpeg'})
    }
  }
})()
