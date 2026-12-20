import assert from 'node:assert/strict'
import {rampStroke, sculpt} from '../src/kit/moto/shape.js'
import {whipRate, whipRoll} from '../src/kit/moto/ride.js'
const T={x0:-32,z0:-32,nx:65,nz:65,H:new Float32Array(65*65),cell:(x,z)=>(z+32)*65+x+32}
T.height=(x,z)=>T.H[T.cell(x,z)]
const write=(i,h)=>T.H[i]=h
for(const fps of [30,60,120]){
 for(const mode of [0,1]){
  T.H.fill(0)
  const stroke=rampStroke(T,0,0,0,mode)
  for(let n=0;n<fps;n++)sculpt(stroke,1,1/fps,write)
  assert.ok(Math.abs(T.height(0,0)-1.65)<.001)
  for(let i=1;i<16;i++){
    const sign=mode?1:-1
    assert.ok(T.height(0,i*sign)<T.height(0,(i-1)*sign))
    assert.equal(T.height(0,i*sign),T.height(3,i*sign))
  }
 }
 T.H.fill(0);T.H[T.cell(0,0)]=2
 sculpt(rampStroke(T,0,0,0,2),1,1,write)
 assert.ok(T.height(0,0)<.3)
 for(const dir of [-1,1]){
  let yaw=0,rate=0
  for(let i=0;i<fps;i++){
    rate=whipRate(yaw,rate,dir,8.5,3.2,5,0,1/fps)
    yaw+=rate/fps
    assert.ok(Math.abs(whipRoll(yaw,dir))<=.37)
  }
  assert.ok(dir*yaw>.8 && dir*yaw<1)
  for(let i=0;i<fps*.6;i++){
    rate=whipRate(yaw,rate,0,8.5,3.2,1,-4,1/fps)
    yaw+=rate/fps
  }
  assert.ok(Math.abs(yaw)<.04)
 }
}
