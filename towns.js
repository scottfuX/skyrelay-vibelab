import * as T from 'three'
import {rank} from './match.js'
import {haze} from './harbor/weather.js'

const roofs=[0x62858b,0x368aff,0xf25037,0xffac23,0x22d599].map(c=>new T.Color(c))
const uniforms=[0xffffff,0x87bbff,0xff9182,0xffcc75,0x7cffc8].map(c=>new T.Color(c))
const plots=[
  // Angle around the island, facing, footprint, first town level.
  [-1.34,.57,.285,1], [1.34,-.57,.29,2], [-2.27,.75,.275,2],
  [2.27,-.75,.287,3], [-.68,.36,.272,3]
]
const smokeGeometry=new T.IcosahedronGeometry(1,0)
const smokeMaterial=new T.MeshBasicMaterial({color:0xfff5da,transparent:true,opacity:.57,depthWrite:false})

// Geometry is shared by all boards. Only the instance buffers belong to a match.
export function towns(root,game,towers,parts) {
  const batches=[]
  function batch(model,perIsland) {
    const mesh=new T.InstancedMesh(model.geometry,model.material,towers.length*perIsland)
    mesh.name=model.name
    mesh.frustumCulled=false
    mesh.instanceMatrix.setUsage(T.DynamicDrawUsage)
    root.add(mesh)
    batches.push(mesh)
    return mesh
  }
  const homes=batch(parts.Cottage,plots.length)
  const tiles=batch(parts.Tiles,plots.length)
  const market=batch(parts.FruitStand,1)
  const walkers=batch(parts.Villager,4)
  const patrol=batch(parts.Steward,3)
  const smoke=batch({geometry:smokeGeometry,material:smokeMaterial,name:'Chimney'},6)
  const pose=new T.Object3D(),eye=new T.Vector3()
  const streets=towers.flatMap(({land,r,port},i)=>{
    if(port) return []
    const tower=game.towers[i]
    const origin=land.position.clone()
    origin.y+=.018*land.scale.x
    const high=tower.elevation>0
    const stallsLeft=high && tower.x>0
    const lots=plots.map(([angle,yaw,size,level],j)=>{
      // Move the front house behind the keep to leave the waterfall lip clear.
      if(high && j===4) {angle=Math.PI;yaw=Math.PI}
      return {angle,yaw,size,level}
    })
    lots.push({angle:stallsLeft ? -.68 : .68,yaw:stallsLeft ? .36 : -.36,size:.285,level:3,stall:true})
    return {tower,origin,r,lots,level:0,road:.019*land.scale.x}
  })
  const gates=haze(root,[],0xffa63d,true,streets.length*2)
  gates.name='GateLights'
  function lightGate({origin,r}) {
    pose.matrix.makeScale(.4*r,.38*r,1)
    for(const side of [-1,1]) {
      pose.matrix.setPosition(origin.x+side*.168*r,origin.y+.178*r,origin.z+.91*r)
      gates.setMatrixAt(gates.count++,pose.matrix)
    }
    gates.instanceMatrix.needsUpdate=true
  }
  function place(batch,tint) {
    pose.updateMatrix()
    if(tint) batch.setColorAt(batch.count,tint)
    batch.setMatrixAt(batch.count++,pose.matrix)
  }
  function building(lot,street,time,near) {
    const {origin,r,tower}=street
    const {angle,yaw,stall}=lot
    const elapsed=time-lot.start
    if(elapsed<0) return
    const rise=T.MathUtils.smoothstep(elapsed,0,.63)
    const s=lot.size*r
    pose.position.set(Math.sin(angle)*r*.839,0,Math.cos(angle)*r*.839).add(origin)
    pose.rotation.set(0,yaw,0)
    pose.scale.set(s,s*rise,s)
    if(rise>0) place(stall?market:homes)
    if(stall || elapsed<.42) return
    const drop=1-T.MathUtils.smoothstep(elapsed,.42,.97)
    pose.position.y+=drop*s*.58
    place(tiles,roofs[tower.owner])
    if(!near || drop || lot.level!==1) return
    pose.position.set(.3,1.16,-.165).applyMatrix4(pose.matrix)
    const {x,y,z}=pose.position
    for(let j=0;j<6;j++) {
      const t=(time*.53+j/6+Math.abs(origin.x))%1
      pose.position.set(x+r*(.24*t*t+.015*Math.sin(9*t)),y+r*.48*t,z)
      pose.scale.setScalar(r*(.013+.039*Math.sin(t*Math.PI))*(1-t*t))
      place(smoke)
    }
  }
  function walk(street,time,index,guard) {
    const {origin,road,r,tower}=street
    const phase=time*(guard?-.52:.34)+origin.z*.38
    const route=guard?phase+index*.25:phase+.69+index*2.1+.26*Math.sin(phase*3+index)
    const muster=guard?(index-1)*.26:street.lots[index].angle
    const delta=muster-route
    const a=route+Math.atan2(Math.sin(delta),Math.cos(delta))*street.alarm
    const path=(guard ? .594 : .67+.1*street.alarm)*r
    const step=Math.sin(a*33)
    pose.position.set(path*Math.sin(a),road+r*.013*Math.abs(step),path*Math.cos(a)).add(origin)
    pose.rotation.set(0,a+(guard?-1:1)*Math.PI/2*(1-street.alarm),step*.115,'YXZ')
    pose.scale.setScalar((guard ? .161 : .155*(1-street.alarm**4))*r)
    place(guard?patrol:walkers,guard?uniforms[tower.owner]:null)
  }
  function porter({origin,r,road},time) {
    // Walk to the dock, pause to turn, and return to the castle gate.
    const phase=(time+Math.abs(origin.x))%6
    const turn=T.MathUtils.smoothstep(phase,2.4,3)-T.MathUtils.smoothstep(phase,5.4,6)
    const trip=Math.min(1,(phase%3)/2.4)
    const z=phase<3?trip:1-trip
    const step=Math.sin(trip*Math.PI*10)
    pose.position.set(.046*r,road*2+Math.abs(step)*.012*r,(.44+z*.47)*r).add(origin)
    pose.rotation.set(0,turn*Math.PI,.12*step,'YXZ')
    pose.scale.setScalar(r*.16)
    place(walkers)
  }
  function draw(time,camera,lamps=0) {
    gates.visible=lamps>0
    gates.material.uniforms.opacity.value=lamps
    root.worldToLocal(eye.copy(camera.position))
    for(const mesh of batches) mesh.count=0
    for(const street of streets) {
      const {tower,lots,origin,r}=street
      if(tower.hidden) continue
      // Fog only clears once; add each gate when its street first becomes visible.
      if(!street.level) lightGate(street)
      if(!!tower.siege!==street.underAttack) {
        street.underAttack=!!tower.siege
        street.changed=time
        street.previous=street.alarm??0
      }
      const response=T.MathUtils.smoothstep(time-street.changed,0,.65)
      street.alarm=T.MathUtils.lerp(street.previous,Number(street.underAttack),response)
      // Homes outlast a dispatch. Occupation changes the colors, not the town plan.
      const level=tower.owner?rank(tower):1
      if(level>street.level) {
        let delay=0
        for(const lot of lots) {
          if(lot.level>level || lot.start!==undefined) continue
          lot.start=street.level?time+delay:-1
          delay+=.19
        }
        street.level=level
      }
      // Keep the silhouette at a distance; reserve crowds and smoke for close inspection.
      const distance=eye.distanceToSquared(origin)/(r*r)
      const near=distance<9*9
      for(const lot of lots) if(lot.start!==undefined) building(lot,street,time,near)
      if(distance>14*14) continue
      if(street.alarm<1) for(let j=0;j<(near?street.level:1);j++) walk(street,time,j,false)
      if(near && street.level===3 && !tower.siege) porter(street,time)
      if(tower.owner && tower.units) {
        for(let j=0;j<(near?level:1);j++) walk(street,time,j,true)
      }
    }
    for(const mesh of batches) {
      if(!mesh.count) continue
      mesh.instanceMatrix.needsUpdate=true
      if(mesh.instanceColor) mesh.instanceColor.needsUpdate=true
    }
  }
  return {draw,dispose(){
    for(const mesh of batches) mesh.dispose()
    gates.dispose()
    gates.geometry.dispose()
    gates.material.dispose()
  }}
}
