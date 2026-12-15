import test from 'node:test'
import assert from 'node:assert/strict'
import {Match,levels} from './match.js'
import {combat} from './combat.js'

test('all campaign maps have an opening order and every tower is reachable by relay',()=>{
  assert.equal(levels.length,22)
  for(let number=1;number<=levels.length;number++) {
    const g=new Match(number)
    const reachable=new Set(g.towers.flatMap((t,i)=>t.owner===1?[i]:[]))
    const hazards=new Set()
    const blocks=new Set()
    assert.ok([...reachable].some(i=>g.towers[i].units>=2 && g.routes[i].some((r,j)=>j!==i&&!r.blocked)))
    for(const i of reachable) {
      for(const [j,path] of g.routes[i].entries()) {
        if(path.blocked) blocks.add(path.blocked)
        else {
          reachable.add(j)
          for(const hit of path.hits) hazards.add(hit.object)
        }
        assert.equal(!!path.blocked,!!g.routes[j][i].blocked)
      }
    }
    assert.equal(reachable.size,g.towers.length,`level ${number}`)
    assert.equal(hazards.size,g.obstacles.filter(o=>o.hp).length,`unused hazard on level ${number}`)
    for(const o of g.obstacles) {
      if(!o.hp && o.summit===undefined) assert.ok(blocks.has(o),`unused ${o.kind} on level ${number}`)
    }
  }
})

test('the waterfall shortcuts depend on holding high ground, not just a clear screen',()=>{
  for(const level of [11,19,22]) {
    const g=new Match(level)
    const from=g.towers.findIndex(t=>t.elevation>0 && !t.owner)
    const to=g.towers.findIndex(t=>t.elevation>0 && t.owner>1)
    assert.ok(g.preview(from,to).overpass,`no high route on level ${level}`)
    g.towers[from].elevation=0
    g.updateRoutes()
    assert.equal(g.preview(from,to).blocked?.kind,'ridge')
  }
})

test('one order sends only half and the source grows even during travel',()=>{
  const g=new Match(1)
  assert.equal(g.send(0,1),true)
  assert.equal(g.towers[0].units,10)
  g.tick(1)
  assert.equal(g.towers[0].units,11)
  assert.equal(g.flights.length,1)
  g.tick(3)
  assert.equal(g.state,'playing')
  assert.equal(g.towers[1].owner,0)
  assert.ok(g.towers[1].siege>g.time)
  g.tick(1)
  assert.equal(g.state,'won')
  assert.equal(g.towers[1].units,3)
  assert.equal(g.flights.length,0)
})

test('a blocked route cannot start a game or spend units; walls absorb units at contact',()=>{
  const g=new Match(17)
  const source=g.towers.findIndex(t=>t.owner===1)
  const wall=g.obstacles.find(o=>o.kind==='wall')
  const invalid=g.routes[source].findIndex(r=>r.blocked?.kind==='crate')
  const to=g.routes[source].findIndex(r=>!r.blocked && r.hits.some(h=>h.object===wall))
  assert.notEqual(invalid,-1)
  assert.equal(g.send(source,invalid),false)
  assert.equal(g.state,'ready')
  assert.equal(g.towers[source].dispatches,2)
  assert.equal(g.towers[source].recharge,0)
  assert.equal(g.preview(source,to).lost,4)
  assert.equal(g.send(source,to),true)
  assert.equal(wall.hp,4)
  g.tick(1.4)
  assert.equal(wall.hp,0)
  assert.equal(g.flights[0].units,6)
  assert.equal(g.preview(source,to).lost,0)
  assert.equal(new Match(17).obstacles.find(o=>o.kind==='wall').hp,4)
})

test('two groups on one route do not pay twice for a cleared trap',()=>{
  const g=new Match(20)
  const from=g.towers.findIndex(t=>t.owner===1)
  const to=g.routes[from].findIndex(r=>!r.blocked && r.hits.length)
  const cost=g.preview(from,to).lost
  assert.ok(cost>0)
  g.send(from,to)
  g.send(from,to)
  g.tick(5)
  assert.equal(g.events.filter(e=>e.type==='trap').length,cost)
  assert.equal(g.preview(from,to).lost,0)
})

test('several rival teams can issue independent orders, neutral towers never do',()=>{
  const g=new Match(6)
  for(const t of g.towers) if(t.owner>1) t.units=24
  assert.equal(g.send(g.towers.findIndex(t=>t.owner===0),0,0),false)
  for(const team of [2,3,4]) g.think(team)
  assert.deepEqual(g.flights.map(f=>f.side),[2,3,4])
})

test('factory bonus applies only to surviving attackers, never to reinforcements',()=>{
  const g=new Match(15)
  const from=g.towers.findIndex(t=>t.owner===1 && t.kind==='factory')
  const to=g.towers.findIndex((t,i)=>i!==from && t.kind==='factory' && !g.routes[from][i].blocked)
  const before=g.towers[to].units
  const {sent,lost,result}=g.preview(from,to)
  assert.equal(lost,0)
  assert.equal(sent,10)
  g.send(from,to)
  g.tick(g.flights[0].duration)
  g.tick(combat.siege)
  assert.equal(g.towers[to].units,sent+2-before)
  assert.equal(result.units,g.towers[to].units)
  assert.equal(g.towers[to].owner,1)
  const next=g.preview(from,to)
  assert.ok(next.sent>=5)
  assert.equal(next.result.units,g.towers[to].units+next.sent)
})

test('a tie leaves the flag standing, a subsequent arrival can capture the empty shield tower',()=>{
  const g=new Match(1)
  g.towers[0].units=12
  g.send(0,1)
  g.tick(5)
  assert.equal(g.towers[1].units,0)
  assert.equal(g.towers[1].owner,0)
  assert.equal(g.state,'playing')
  const {sent}=g.preview(0,1)
  g.send(0,1)
  g.tick(5)
  assert.equal(g.state,'won')
  assert.equal(g.towers[1].units,sent)
})

test('a failed push permanently weakens a wall, without spawning another wave',()=>{
  const g=new Match(17)
  const from=g.towers.findIndex(t=>t.owner===1)
  const to=g.routes[from].findIndex(r=>!r.blocked && r.hits.length)
  const target=g.towers[to]
  const defenders=target.units
  g.towers[from].units=6
  g.send(from,to)
  g.tick(4)
  assert.equal(g.flights.length,0)
  assert.equal(g.orders,1)
  assert.equal(g.towers[from].dispatches,1)
  assert.equal(target.units,defenders)
  assert.equal(g.preview(from,to).lost,1)
  assert.equal(g.events.filter(e=>e.type==='wall').length,1)
})

test('multiple incoming fleets are considered before deciding a campaign win',()=>{
  const g=new Match(3)
  g.towers.forEach(t=>{t.owner=1;t.units=5})
  g.state='playing'
  g.flights.push({side:2,to:1,units:1,progress:0,duration:1},
    {side:3,to:2,units:15,progress:0,duration:2})
  g.tick(1)
  assert.equal(g.state,'playing')
  g.tick(1)
  assert.equal(g.towers[2].owner,1)
  g.tick(combat.siege)
  assert.equal(g.towers[2].owner,3)
  assert.equal(g.state,'playing')
})
