import * as T from 'three'
import {combat} from './combat.js'
import {rank} from './match.js'
import {harbor} from './harbor/harbor.js'

// Only the match may decide the flag or start a siege. Repair is cosmetic.
export function portLife(tower) {
  const state={build:0,damage:0,alarm:0,repair:0,leave:0}
  const stages=[0,1.2,2.3]
  let previous=0,capacity=0,peace=0
  return time=>{
    const dt=time-previous
    previous=time
    const approach=(value,target,speed)=>value+T.MathUtils.clamp(target-value,-speed*dt,speed*dt)
    capacity=Math.max(capacity,stages[rank(tower)-1])
    state.build=Math.min(capacity,state.build+dt)
    state.owner=tower.owner
    const siege=tower.siege>0
    const impact=siege?time-(tower.siege-combat.siege)-.59:-1
    peace=siege?0:peace+dt
    state.impact=impact
    state.alarm=approach(state.alarm,siege?1:0,1.65)
    if(impact>=0) state.damage=approach(state.damage,1,1.8)
    if(peace>1.3) state.damage=approach(state.damage,0,.37)
    state.smoke=state.damage*(1-T.MathUtils.smoothstep(peace,0,1.55))
    state.repair=approach(state.repair,peace>.35 && state.damage>0?1:0,2.4)
    state.leave=approach(state.leave,siege||state.damage>0?1:0,1.24)
    return state
  }
}

export function windport(land,game,parts,r) {
  const life=portLife(game.harbor)
  const town=harbor(land,parts)
  land.scale.setScalar(r/3.1)
  const hits=[town.body,town.ship,town.dock]
  // Kit meshes and instance buffers belong to this match; the Blender pack does not.
  const shared=new Set(Object.values(parts).flatMap(part=>[part.geometry,part.material]))
  function dispose() {
    const owned=new Set()
    land.traverse(mesh=>{
      if(!mesh.isMesh) return
      if(mesh.isInstancedMesh) mesh.dispose()
      for(const resource of [mesh.geometry,mesh.material]) {
        if(!shared.has(resource)) owned.add(resource)
      }
    })
    for(const resource of owned) resource.dispose()
  }
  return {hits,dispose,draw(time,flash,lamps) {
    const state=life(game.time)
    state.night=Math.max(lamps,state.alarm*.58)
    state.flash=flash
    town.draw(time,state)
  }}
}
