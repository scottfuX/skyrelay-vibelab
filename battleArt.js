import * as T from 'three'
import {colors,fills} from './art.js'
import {battle,combat} from './combat.js'

const team=colors.map(c=>new T.Color(c))
const gold=new T.Color(0xffc339),pearl=new T.Color(0xfff6bd),aqua=new T.Color(0x48ffef)
const turn=2*Math.PI

// The two halves of an encounter marker belong to the formations, not to the map.
export function paintForces(canvas,map,forces,progress,attack) {
  const {width:w,height:h}=canvas,ctx=canvas.getContext('2d')
  ctx.clearRect(0,0,w,h)
  ctx.save()
  ctx.beginPath()
  ctx.roundRect(5,5,w-10,h-10,h*.32)
  ctx.fillStyle='#13253d'
  ctx.fill()
  ctx.clip()
  const width=w/forces.length
  ctx.textAlign='center'
  ctx.textBaseline='middle'
  ctx.font=`bold ${h*.62}px sans-serif`
  forces.forEach(([side,n],i)=>{
    ctx.fillStyle=fills[side]
    ctx.fillRect(i*width+2,0,width-4,h*.81)
    ctx.fillStyle='#fffcdf'
    ctx.fillText(attack && forces.length===1?`攻 ${n}`:String(n),width*(i+.5),h*.46,width-16)
  })
  ctx.fillStyle='#ffdf70'
  ctx.fillRect(9,h*.81,(w-18)*progress,h*.15)
  ctx.restore()
  ctx.strokeStyle='#ffe09c'
  ctx.lineWidth=6
  ctx.stroke()
  map.needsUpdate=true
}

export function battleArt(root,game,towers,text) {
  const sparks=new T.InstancedMesh(new T.OctahedronGeometry(),new T.MeshBasicMaterial(),
    game.towers.length*128)
  sparks.frustumCulled=false
  sparks.instanceMatrix.setUsage(T.DynamicDrawUsage)
  root.add(sparks)
  const pose=new T.Object3D(),markers=[]
  function gem(at,tint,angle,radius,y,w,h,d=w) {
    if(sparks.count>=sparks.instanceMatrix.count) return
    pose.position.set(at.x+radius*Math.sin(angle),at.y+y,at.z+radius*Math.cos(angle))
    pose.rotation.set(0,angle,0)
    pose.scale.set(w,h,d)
    pose.updateMatrix()
    sparks.setMatrixAt(sparks.count,pose.matrix)
    sparks.setColorAt(sparks.count++,tint)
  }

  function encounter(at,index) {
    const p=1-(at.until-game.time)/combat.clash
    const {forces}=battle(game.flights.filter(f=>f.clash===at))
    const marker=markers[index]??=text(236,94,1.42)
    marker.visible=true
    marker.position.copy(at)
    marker.position.y+=1.34
    marker.forces(forces,p)
    const pulse=Math.sin(p*Math.PI*3)**2
    for(let i=0;i<24;i++) {
      const a=turn*i/24+p*3
      const tint=team[forces[Math.floor(i*forces.length/24)][0]]
      gem(at,tint,a,.44+pulse*.21,.14,.11,.039,.046)
      if(i%3===0) gem(at,pearl,-a,.12+pulse*.19,.2,.045,.07,.21*pulse)
    }
    gem(at,pearl,0,0,.16,.13+pulse*.09,.25+pulse*.38)
  }

  function surround(t,tower,i) {
    const {r,land}=t,at=land.position
    const p=1-(tower.siege-game.time)/combat.siege
    const forces=game.contest(i).forces.filter(([side])=>side!==tower.owner)
    t.assault=forces
    const size=r*1.16
    // A filling crown tracks the deadline; two spirals sweep inward with each pulse.
    for(let j=0;j<40;j++) {
      const lit=j<40*p
      const tint=lit?gold:team[forces[j%forces.length][0]]
      gem(at,tint,Math.PI-j*turn/40,size,.1*r,.089*r,lit ? .047*r : .029*r,.035*r)
    }
    for(let side=0;side<2;side++) {
      const tint=team[forces[side%forces.length][0]]
      for(let j=0;j<14;j++) {
        const a=side*Math.PI+turn*p*1.5-j*.074
        const k=1-j/14
        const y=(.28+.39*k+.11*Math.sin(p*turn*3))*r
        gem(at,j?tint:pearl,a,r*(1.13-.25*k),y,r*.097*k,r*.046*k)
      }
    }
  }

  function coronation(t,tower,p) {
    const {r,land}=t,at=land.position
    const star=tower.kind==='lantern'||tower.kind==='beacon'
    const accent=star?aqua:gold
    const fade=1-p
    const crest=r*Math.sin(Math.PI*p)
    for(let j=0;j<32;j++) {
      const a=j*turn/32
      gem(at,j%4?team[tower.owner]:pearl,a,(1.6-.65*fade**3)*r,.12*r,
        .16*r*fade,.06*r*fade)
      if(j%2) continue
      const h=crest*(j%4 ? .31 : .6)
      gem(at,accent,a+p,1.02*r,h,.028*r*fade,h)
      gem(at,pearl,a+p,1.02*r,h*2+.09*r,.047*crest,.089*crest)
    }
  }

  function draw(time) {
    sparks.count=0
    game.clashes.forEach(encounter)
    for(let i=game.clashes.length;i<markers.length;i++) markers[i].visible=false
    game.towers.forEach((tower,i)=>{
      if(tower.hidden) return
      const t=towers[i]
      if(tower.siege) surround(t,tower,i)
      if(time-t.arrival<1) coronation(t,tower,time-t.arrival)
    })
    sparks.visible=sparks.count>0
    if(sparks.visible) {
      sparks.instanceMatrix.needsUpdate=true
      sparks.instanceColor.needsUpdate=true
    }
  }
  return {draw,dispose(){
    sparks.dispose()
    sparks.geometry.dispose()
    sparks.material.dispose()
  }}
}
