import test from 'node:test'
import assert from 'node:assert/strict'
import {combat} from './combat.js'
import {Match} from './match.js'

test('Four Winds: the AI intercepts on the same terms; only survivors reach the island',()=>{
  const g=new Match(3)
  g.send(0,3)
  g.tick(1.9)
  assert.equal(g.clashes.length,1)
  assert.equal(g.towers[3].dispatches,1)
  const stopped=g.flights.map(f=>f.progress)
  g.tick(.4)
  assert.deepEqual(g.flights.map(f=>f.progress),stopped)
  assert.deepEqual(g.flights.map(f=>f.units),[8,6])
  g.tick(.6)
  assert.equal(g.clashes.length,0)
  assert.equal(g.flights.length,1)
  assert.equal(g.flights[0].units,2)
  assert.ok(g.flights[0].progress>stopped[0])
  g.tick(1)
  assert.equal(g.contest(3).forces.find(([side])=>side===1)[1],2)
  assert.equal(g.events.filter(e=>e.type==='clash').length,1)
})

function cross({height=0,delay=0,team=2}={}) {
  const g=new Match(3)
  g.aiTime=60
  g.field.islands[1].y=g.field.islands[2].y=height
  Object.assign(g.towers[1],{owner:team,units:g.towers[0].units})
  g.send(0,3)
  g.tick(delay)
  g.send(1,2,team)
  g.tick(3.5)
  return g
}

test('crossings require both spatial contact and opposing colors at the same instant',()=>{
  const tie=cross()
  assert.equal(tie.flights.length,0)
  assert.deepEqual(tie.events.filter(e=>e.type==='breakout').map(e=>e.units),[0])
  assert.ok(tie.towers.every(t=>!t.siege))
  for(const cfg of [{height:1.4},{delay:.8},{team:1}]) {
    const g=cross(cfg)
    assert.ok(!g.events.some(e=>e.type==='clash'))
    assert.ok(g.towers[2].siege && g.towers[3].siege)
  }
})

test('hazards before and after an encounter affect only troops passing them',()=>{
  const g=new Match(3)
  g.aiTime=60
  const before={kind:'trap',hp:1},after={kind:'wall',hp:2}
  g.routes[0][3].hits=[{object:before,at:.25},{object:after,at:.75}]
  g.send(0,3)
  g.send(3,0,2)
  g.tick(1.6)
  assert.equal(before.hp,0)
  assert.equal(after.hp,2)
  assert.equal(g.clashes.length,1)
  g.tick(3)
  assert.equal(after.hp,1)
  assert.equal(g.flights.length,0)
  assert.equal(g.events.some(e=>e.type==='siege'),false)
})

test('an allied second wave can join an existing encounter without restarting it',()=>{
  const g=new Match(3)
  g.aiTime=60
  g.towers[3].units=18
  g.send(0,3)
  g.send(3,0,2)
  g.tick(.45)
  g.send(0,3)
  g.tick(.95)
  const [at]=g.clashes
  assert.ok(at)
  assert.equal(g.flights.filter(f=>f.clash).length,2)
  g.tick(.5)
  assert.equal(g.flights.filter(f=>f.clash===at).length,3)
  g.tick(at.until-g.time)
  assert.equal(g.clashes.length,0)
  assert.deepEqual(g.flights.map(f=>[f.side,f.units,f.to]),[[1,3,3]])
  assert.equal(g.events.filter(e=>e.type==='breakout').length,1)
})

test('reinforcements during a siege can save the incumbent without moving the deadline',()=>{
  const g=new Match(3)
  g.aiTime=60
  const post=g.towers[3]
  post.units=1
  Object.assign(g.towers[1],{owner:2,units:16})
  g.send(0,3)
  g.tick(g.flights[0].duration)
  const deadline=post.siege
  assert.equal(post.owner,2)
  assert.equal(g.contest(3).owner,1)
  assert.ok(g.send(1,3,2))
  g.tick(combat.siege-.05)
  assert.equal(post.siege,deadline)
  assert.equal(g.contest(3).owner,2)
  g.tick(.05)
  assert.equal(post.siege,0)
  assert.equal(post.owner,2)
  assert.equal(post.dispatches,2)
  assert.equal(g.events.filter(e=>e.type==='support').length,1)
  assert.equal(g.events.some(e=>e.type==='capture'),false)
})

test('rival waves resolve once regardless of arrival order and keep the last attacker alive',()=>{
  for(const reversed of [true,false]) {
    const g=new Match(3)
    g.aiTime=60
    g.towers[0].owner=2
    g.state='playing'
    const waves=[{side:1,units:11},{side:3,units:8}]
    for(const f of reversed?waves.reverse():waves) {
      g.flights.push({...f,to:1,progress:0,duration:.5})
    }
    g.tick(.5)
    assert.equal(g.state,'playing')
    assert.equal(g.towers[1].owner,0)
    g.tick(combat.siege)
    assert.equal(g.towers[1].owner,1)
    assert.equal(g.towers[1].units,3)
    assert.equal(g.towers[1].dispatches,0)
    assert.equal(g.events.filter(e=>e.type==='capture').length,1)
  }
})
