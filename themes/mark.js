// Melotte artwork mark v1. The only message is the public artwork number.
// This is a source hint, not an authenticator. No installation or user data.
'use strict'
globalThis.MelottePrint=(()=>{
  const W=864,H=600,period=12
  function tiles(id,visit) {
    let state=Math.imul(0x31c385b5,id+1)^0x4d454c31
    for(let y=0;y<H;y+=period)for(let x=0;x<W;x+=period){
      state^=state<<13;state^=state>>>17;state^=state<<5
      visit(x,y,state<0?-1:1)
    }
  }
  function press(ctx,id,step=period) {
    const width=W*step/period,height=H*step/period
    const image=ctx.getImageData(0,0,width,height),data=image.data
    tiles(id,(x,y,s)=>{
      const left=x*step/period,top=y*step/period
      for(let j=0;j<step;j++)for(let i=0;i<step;i++){
        const at=((top+j)*width+left+i)*4
        const delta=(i<step/2)===(j<step/2)?s:-s
        for(let k=at;k<at+3;k++)data[k]+=delta
      }
    })
    ctx.putImageData(image,0,0)
  }
  return Object.freeze({press,tiles})
})()
