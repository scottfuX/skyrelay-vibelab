export const combat={clash:.9,siege:2.4,contact:.65}

export function strength(t,units,factory) {
  const bonus=factory?Math.floor(units/5):0
  const shield=t.kind==='guard' && t.units>0?2:0
  return Math.max(0,units+bonus-shield)
}

// Simultaneous attrition: each faction loses one point per round until one remains.
// The largest force therefore keeps its lead over the runner-up, independent of order.
export function battle(squads,defender) {
  const totals=new Map()
  for(const f of squads) {
    const power=defender?strength(defender,f.units,f.factory):f.units
    totals.set(f.side,(totals.get(f.side)??0)+power)
  }
  if(defender) totals.set(defender.owner,defender.units)
  const forces=[...totals].sort((a,b)=>b[1]-a[1] || a[0]-b[0])
  const units=forces[0][1]-forces[1][1]
  return {forces,units,owner:units?forces[0][0]:defender?.owner??0}
}

function close(a,b) {
  return (a.x-b.x)**2+(a.y-b.y)**2+(a.z-b.z)**2<=combat.contact**2
}

export function encounters(game) {
  const {flights,clashes,time,events}=game
  if(flights.length<2) return
  for(let i=0;i<flights.length;i++) {
    const a=flights[i]
    if(!a.airborne || a.clash) continue
    const p=a.position
    const active=clashes.find(c=>close(c,p))
    if(active) {
      a.clash=active
      continue
    }
    for(let j=i+1;j<flights.length;j++) {
      const b=flights[j]
      if(!b.airborne || b.clash || a.side===b.side || !close(p,b.position)) continue
      const q=b.position
      const at={x:(p.x+q.x)/2,y:(p.y+q.y)/2,z:(p.z+q.z)/2,until:time+combat.clash}
      a.clash=b.clash=at
      clashes.push(at)
      events.push({type:'clash',at,side:a.side})
      break
    }
  }
  for(let i=clashes.length-1;i>=0;i--) {
    const at=clashes[i]
    if(at.until>time+1e-8) continue
    const squads=flights.filter(f=>f.clash===at)
    const {owner,units}=battle(squads)
    // Older orders absorb losses first. Survivors retain their own routes and hazards.
    let left=units
    for(let j=squads.length-1;j>=0;j--) {
      const f=squads[j]
      f.units=f.side===owner?Math.min(left,f.units):0
      left-=f.units
      f.clash=null
    }
    events.push({type:'breakout',at,side:owner,units})
    clashes.splice(i,1)
    game.flights=game.flights.filter(f=>f.units>0)
  }
}
