// Take a single snapshot per press. The tool must never follow its own moving
// contact point as dirt builds up under the tracks.
const ease = t => {
  t = Math.max(0, Math.min(1, t))
  return t*t*(3-2*t)
}

export function rampStroke(T, x, z, yaw, mode) {
  const u = Math.sin(yaw), v = Math.cos(yaw)
  const cells = []
  const radius = mode === 1 ? 24 : 18
  for (let Z=Math.ceil(z-radius); Z<=z+radius; Z++) {
    for (let X=Math.ceil(x-radius); X<=x+radius; X++) {
      if (X<T.x0+1 || Z<T.z0+1 || X>=T.x0+T.nx-1 || Z>=T.z0+T.nz-1) continue
      const side = (X-x)*v-(Z-z)*u
      const along = (X-x)*u+(Z-z)*v
      const across = ease((6-Math.abs(side))/2.5)
      if (!across) continue
      const d = mode === 1 ? -along : along
      const length = mode === 1 ? 22 : 16
      const weight = across * (mode===2 ? ease((9-Math.abs(d))/4) :
        d<=0 ? Math.max(0,1+d/length)**1.85 : ease(1-d/6))
      if (!weight) continue
      const i=T.cell(X,Z)
      // Symmetric samples retain the existing grade and bank, removing small
      // holes without iterating over partially updated neighbours.
      let sum=0
      for(let j=-2;j<=2;j++) for(let k=-2;k<=2;k++)
        sum+=T.height(X+j,Z+k)*(3-Math.abs(j))*(3-Math.abs(k))
      cells.push({i,h:T.H[i],smooth:sum/81,weight})
    }
  }
  return {x,z,yaw,radius,mode,seconds:0,delta:0,cells}
}

export function sculpt(stroke, direction, dt, write) {
  stroke.seconds+=dt
  stroke.delta=Math.max(-4,Math.min(4,stroke.delta+direction*dt*1.65))
  const smoothing=stroke.mode===2
  const blend=(smoothing?1:.6)*(1-Math.exp(-4*stroke.seconds))
  for(const {i,h,smooth,weight} of stroke.cells){
    const target=h+weight*((smooth-h)*blend+(smoothing?0:stroke.delta))
    if(Math.abs(target-h)>1e-6)write(i,target)
  }
}
