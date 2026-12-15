export const distance = (a,b) => Math.hypot(a.x-b.x,a.z-b.z)
export const sizes = {crate:[1.2,1.2],wall:[3.5,.6],trap:[1.8,1.8]}
const heights=[.04,.58,.35,.1,-.26,-.18,.04]

// Formation contacts use the same board-local XYZ coordinates as the flight animation.
export function battlefield({level,towers,obstacles}) {
  const all=[...towers,...obstacles]
  const xs=all.map(t=>t.x),zs=all.map(t=>t.z)
  const left=Math.min(...xs),right=Math.max(...xs),top=Math.min(...zs),bottom=Math.max(...zs)
  const scale=level?Math.min(.77,11.85/(right-left),7.34/(bottom-top)):1
  const x=level?(left+right)/2:0,z=level?(top+bottom)/2:0
  const islands=towers.map((t,i)=>({x:(t.x-x)*scale,y:level?t.elevation??0:heights[i],z:(t.z-z)*scale}))
  return {x,z,scale,islands}
}

export function flightPoint(game,from,to,p,out) {
  const a=game.field.islands[from],b=game.field.islands[to]
  const dx=b.x-a.x,dy=b.y-a.y,dz=b.z-a.z
  const length=Math.hypot(dx,dy,dz)
  const lift=game.level ? .38+.065*length : 1+.13*length
  out.x=a.x+dx*p
  out.y=a.y+dy*p+(game.level ? .32 : .5)+lift*Math.sin(p*Math.PI)
  out.z=a.z+dz*p
  return out
}

// Work in map coordinates, before any headset/table rotation or visual height offset.
function entry(a,b,object) {
  const dx=b.x-a.x, dz=b.z-a.z
  const x=a.x-object.x, z=a.z-object.z
  if(object.kind==='trap' || !sizes[object.kind]) {
    const t=-(x*dx+z*dz)/(dx*dx+dz*dz)
    const r=object.kind==='trap' ? .92 : 1.35
    return t>0 && t<1 && Math.hypot(x+t*dx,z+t*dz)<=r ? t : null
  }
  const angle=object.angle*Math.PI/180
  const c=Math.cos(angle), s=Math.sin(angle)
  const [w,d]=sizes[object.kind]
  let low=0,high=1
  for(const [start,delta,extent] of [[x*c-z*s,dx*c-dz*s,w/2],[x*s+z*c,dx*s+dz*c,d/2]]) {
    if(Math.abs(delta)<1e-8) {
      if(Math.abs(start)>extent) return null
      continue
    }
    const first=(-extent-start)/delta, last=(extent-start)/delta
    low=Math.max(low,Math.min(first,last))
    high=Math.min(high,Math.max(first,last))
    if(low>high) return null
  }
  return (low+high)/2
}

export function trace(a,b,towers,obstacles) {
  const hits=[]
  let overpass=false
  for(const object of [...obstacles,...towers]) {
    if(object===a || object===b) continue
    const at=entry(a,b,object)
    if(at===null) continue
    // Only the straight supply corridor counts; the animated flight arc is cosmetic.
    if(object.summit!==undefined && (a.elevation??0)*(1-at)+(b.elevation??0)*at>object.summit) {
      overpass=true
      continue
    }
    hits.push({at,object})
  }
  hits.sort((a,b)=>a.at-b.at)
  const block=hits.find(h=>h.object.hp===undefined)
  return {hits,blocked:block?.object,overpass:overpass && !block}
}
