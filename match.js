import levels from './levels.json' with {type:'json'}
import {battle,combat,encounters,strength} from './combat.js'
import {battlefield,distance,flightPoint,trace} from './routes.js'
import {trials} from './trials.js'

export {levels,trials}
export const trialNumber=level=>trials[level-levels.length-1]?level-levels.length:0
export function nextLevel(level) {
  if(level===levels.length || trialNumber(level)===trials.length) return 0
  return level+1
}
export const positions = [[-5.55,0],[-2.75,-3.65],[2.75,-3.65],[0,0],[-2.35,3.55],[2.35,3.55],[5.55,0]]
export const rank = t => 1+Number(t.units>=10)+Number(t.units>=20)
export const blessing={units:6,seconds:8}
export const dispatch={limit:2,seconds:5}
export const canDispatch=(t,side=1)=>!!side && t?.owner===side && !t.hidden && t.units>=2 && t.dispatches>0
export const types = {tower:'哨塔',guard:'盾塔',factory:'工坊',beacon:'晶塔',lantern:'星灯'}

const free = {
  towers:[32,7,7,14,5,5,32].map((units,i)=>({
    x:positions[i][0],z:positions[i][1],owner:i===0?1:i===6?2:0,
    units,kind:i===3?'beacon':'tower',max:60,tier:0
  })),
  obstacles:[]
}

function resolve(t,amount,side,factory) {
  if(side===t.owner) return {owner:side,units:t.units+amount}
  const left=t.units-strength(t,amount,factory)
  return {owner:left<0?side:t.owner,units:Math.abs(left)}
}

export class Match {
  constructor(level=0) {
    this.level=level
    this.trial=trialNumber(level)
    const map=this.trial?trials[this.trial-1]:level?levels[level-1]:free
    this.reward=map.reward??0
    this.obstacles=map.obstacles.map(o=>({...o,hidden:o.gate!==undefined}))
    // The supplied layouts assume continuous production. A one-shot opening needs a reserve.
    const reserve=level===11?22:level===15?16:12
    this.towers=map.towers.map(t=>({...t,growth:0,hidden:t.gate!==undefined,
      dispatches:dispatch.limit,recharge:0,siege:0,
      units:level && t.owner===1 ? Math.max(reserve,t.units) : t.units
    }))
    this.lanterns=this.towers.filter(t=>t.kind==='lantern')
    this.field=battlefield(this)
    this.clashes=[]
    this.charges=0
    this.updateRoutes()
    this.flights = []
    // The open central lane on Four Winds teaches interception on the first push.
    this.aiTime = level===3 ? 1 : level ? 6 : 3.8
    this.state = 'ready'
    this.time=0
    this.events=[]
    this.orders=0
  }
  updateRoutes() {
    const towers=this.towers.filter(t=>!t.hidden)
    const obstacles=this.obstacles.filter(o=>!o.hidden)
    this.routes=this.towers.map(a=>this.towers.map(b=>{
      if(a.hidden || b.hidden) return null
      return this.level && a!==b?trace(a,b,towers,obstacles):{hits:[]}
    }))
  }
  canLight(index) {
    const t=this.towers[index]
    return this.state==='playing' && t?.kind==='lantern' && t.owner===1 && !t.hidden && !t.lit && !t.siege
  }
  light(index) {
    if(!this.canLight(index)) return false
    const lamp=this.towers[index]
    lamp.lit=true
    this.charges++
    for(const item of [...this.towers,...this.obstacles]) {
      if(item.gate===index) item.hidden=false
    }
    // Existing flights retain their original collision list through the reveal.
    this.updateRoutes()
    this.events.push({type:'light',at:lamp,side:1})
    return true
  }
  canBless(index) {
    const t=this.towers[index]
    return this.state==='playing' && this.charges>0 && t?.owner===1 && !t.hidden &&
      !(t.blessedUntil>this.time)
  }
  bless(index) {
    if(!this.canBless(index)) return false
    const t=this.towers[index]
    this.charges--
    t.units+=blessing.units
    t.blessedUntil=this.time+blessing.seconds
    this.events.push({type:'bless',at:t,side:1,units:blessing.units})
    return true
  }
  preview(from,to) {
    const route=this.routes[from]?.[to]
    if(!route || from===to) return null
    if(route.blocked) return {blocked:route.blocked}
    const a=this.towers[from], b=this.towers[to]
    const sent=Math.floor(a.units/2)
    const lost=Math.min(sent,route.hits.reduce((n,h)=>n+h.object.hp,0))
    const result=resolve(b,sent-lost,a.owner,a.kind==='factory')
    return {sent,lost,result,overpass:route.overpass}
  }
  send(from,to,side = 1) {
    const tower = this.towers[from]
    if (!['ready','playing'].includes(this.state) || !canDispatch(tower,side) ||
        !this.routes[from][to] || from === to || this.routes[from][to].blocked) return false
    this.state = 'playing'
    if(side===1) this.orders++
    // Spending the second order never restarts the first one's countdown.
    if(tower.dispatches===dispatch.limit) tower.recharge=dispatch.seconds
    tower.dispatches--
    const units = Math.floor(tower.units / 2)
    tower.units -= units
    const length=distance(tower,this.towers[to])
    this.flights.push({from,to,side,units,progress:0,duration:this.level ? .55+length/7.5 : length/3,
      position:{},margin:Math.min(.24,.8/(length*this.field.scale)),
      factory:tower.kind==='factory',hits:this.routes[from][to].hits,next:0})
    this.events.push({type:'send',at:tower,side,units})
    return true
  }
  think(side=2) {
    let best = -Infinity, order
    this.towers.forEach((a,i) => {
      if (!canDispatch(a,side) || a.units < 8-a.tier) return
      this.towers.forEach((b,j) => {
        if (i === j || b.hidden || this.routes[i][j].blocked || this.flights.some(f => f.side === side && f.to === j && f.progress<1)) return
        if(b.siege && this.contest(j).owner===side && b.owner!==side) return
        const incoming = this.flights.filter(f => f.to === j && f.side !== side)
          .reduce((sum,f) => sum + f.units, 0)
        if (b.owner === side && incoming <= b.units) return
        const {sent,lost,result}=this.preview(i,j)
        const spare=result.owner===side?result.units:-result.units
        const travel=distance(a,b)*(this.level ? .31 : 1)
        const intercept=b.owner && b.owner!==side && !lost && this.flights.some(f=>
          f.to===i && f.from===j && f.side!==side && !f.clash && f.progress<.65)
        const score = b.owner === side ? 15-lost : intercept ? 8 :
          spare-travel+(b.kind==='beacon'?5:0)+(b.owner?3:0)-(lost===sent?7:0)
        if (score > best) {
          best = score
          order = [i,j]
        }
      })
    })
    if (order && (best > (this.level?-3:-9) || this.towers[order[0]].units>=this.towers[order[0]].max)) {
      this.send(...order,side)
    }
  }
  advance(f,dt) {
    if(f.clash || f.arrived!==undefined) return true
    f.progress=Math.min(1,f.progress+dt/f.duration)
    if(f.progress>1-1e-8) f.progress=1
    while(f.hits && f.next<f.hits.length && f.hits[f.next].at<=f.progress) {
      const {object}=f.hits[f.next++]
      if(!object.hp) continue
      const cost=Math.min(f.units,object.hp)
      f.units-=cost
      object.hp-=cost
      this.events.push({type:object.kind,at:object,side:f.side,units:cost})
      if(!f.units) return false
    }
    f.airborne=f.progress>f.margin && f.progress<1-f.margin
    if(f.airborne) flightPoint(this,f.from,f.to,f.progress,f.position)
    if(f.progress<1) return true
    const t=this.towers[f.to]
    if(t.owner===f.side) {
      t.units+=f.units
      this.events.push({type:'support',at:t,side:f.side,units:f.units})
      return false
    }
    if(!t.siege) {
      t.siege=this.time+combat.siege
      this.events.push({type:'siege',at:t,side:f.side})
    }
    f.arrived=this.time
    return true
  }
  contest(index) {
    const attackers=this.flights.filter(f=>f.to===index && f.progress===1)
    return battle(attackers,this.towers[index])
  }
  resolveSiege(t,index) {
    const {owner,units}=this.contest(index)
    const capture=owner!==t.owner
    this.events.push({type:capture?'capture':'hit',at:t,side:owner,units:capture?units:units-t.units})
    if(capture) {
      t.owner=owner
      t.growth=0
      t.blessedUntil=0
      t.dispatches=0
      t.recharge=dispatch.seconds
    }
    t.units=units
    t.siege=0
    this.flights=this.flights.filter(f=>f.to!==index || f.progress<1)
  }
  tick(dt) {
    // Bound relative motion even on slow frames and large simulation ticks.
    const steps=Math.ceil(dt/.02)
    for(let i=0;i<steps && this.state==='playing';i++) this.step(dt/steps)
  }
  step(dt) {
    this.time+=dt
    this.towers.forEach(t => {
      if (!t.owner || t.hidden) return
      // Carry excess time into the next slot, but never bank time while full.
      if(t.dispatches<dispatch.limit) {
        t.recharge-=dt
        while(t.dispatches<dispatch.limit && t.recharge<=1e-8) {
          t.dispatches++
          t.recharge=t.dispatches===dispatch.limit?0:dispatch.seconds+Math.min(0,t.recharge)
        }
      }
      const before=rank(t)
      const speed=this.level ? (t.owner===1 ? 1 : .66+.09*t.tier)*(1+.1*(before-1)) : 1
      // Only double the part of a tick that falls inside the blessing window.
      const extra=t.blessedUntil?Math.max(0,Math.min(dt,t.blessedUntil-this.time+dt)):0
      t.growth += (dt+extra) * (t.kind==='beacon'?2:1)*speed
      const n = Math.floor(t.growth+1e-8)
      t.growth=Math.max(0,t.growth-n)
      if (t.units < t.max) t.units = Math.min(t.max,t.units+n)
      if(this.level && t.owner===1 && rank(t)>before) {
        this.events.push({type:'upgrade',at:t,side:1,units:rank(t)})
      }
    })
    this.flights=this.flights.filter(f=>this.advance(f,dt))
    encounters(this)
    // Count all arrivals on the deadline before resolving any flags or checking victory.
    this.towers.forEach((t,i)=>{
      if(t.siege && t.siege<=this.time+1e-8) this.resolveSiege(t,i)
    })
    const alive=this.towers.some(t=>t.owner===1)||this.flights.some(f=>f.side===1)
    const enemies=new Set(this.towers.filter(t=>!t.hidden && t.owner>1).map(t=>t.owner))
    const won=!enemies.size && !this.flights.some(f=>f.side!==1) &&
      (!this.level || this.towers.every(t=>!t.hidden && t.owner===1))
    if (!alive || won) {
      this.state = alive ? 'won' : 'lost'
      return
    }
    this.aiTime -= dt
    if (this.aiTime <= 1e-8) {
      for(const side of enemies) this.think(side)
      this.aiTime = this.level ? Math.max(2.8,5.5-this.level*.115) : 2.7
    }
  }
}
