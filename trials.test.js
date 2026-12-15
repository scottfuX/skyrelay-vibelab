import assert from 'node:assert/strict'
import test from 'node:test'
import {levels,Match,nextLevel,trials} from './match.js'
import {decide} from './tools/play_campaign.mjs'
import {combat} from './combat.js'

const first=levels.length+1

test('fog hides routes and freezes opposing garrisons until the player lights a captured island',()=>{
  const g=new Match(first)
  const enemy=g.towers[4]
  assert.equal(g.preview(0,4),null)
  assert.equal(g.send(0,4),false)
  assert.equal(g.light(1),false)
  assert.equal(g.state,'ready')
  assert.equal(g.send(0,1),true)
  assert.equal(g.towers[0].units,15)
  assert.equal(g.light(1),false)
  g.tick(3)
  assert.ok(g.towers[1].siege>g.time)
  assert.equal(g.light(1),false)
  assert.equal(enemy.hidden,true)
  g.tick(1.2)
  assert.equal(g.canLight(1),true)
  g.send(0,2)
  g.tick(12)
  assert.equal(g.state,'playing','clearing only the foreground cannot win')
  assert.equal(enemy.units,8)
  assert.equal(g.send(4,0,2),false)
  assert.equal(g.flights.length,0)
  const units=g.towers[1].units
  assert.equal(g.light(1),true)
  assert.equal(g.light(1),false)
  assert.equal(g.towers[1].units,units)
  assert.equal(g.orders,2)
  assert.equal(g.preview(0,4).blocked.kind,'ridge')
  assert.ok(g.preview(1,4).sent>0)
  g.towers[1].owner=2
  g.tick(2)
  assert.ok(enemy.units>8)
  assert.equal(enemy.hidden,false)
  assert.equal(new Match(first).towers[4].hidden,true)
})

test('parallel lanterns reveal only their own sector and its obstacles',()=>{
  const g=new Match(first+1)
  g.send(0,2)
  g.tick(4.5)
  assert.ok(g.light(2))
  assert.equal(g.preview(0,3),null)
  assert.equal(g.towers[4].hidden,true)
  assert.equal(g.towers[5].hidden,false)
  assert.equal(g.preview(2,5).lost,3)
  assert.equal(g.light(1),false)
})

test('a second lantern can itself be concealed, and cannot be lit by a defeated player',()=>{
  const g=new Match(first+2)
  assert.equal(g.preview(0,3),null)
  g.send(0,1)
  g.tick(4.5)
  assert.ok(g.light(1))
  assert.equal(g.towers[3].hidden,false)
  assert.equal(g.towers[7].hidden,true)
  g.towers[3].owner=1
  g.state='lost'
  assert.equal(g.light(3),false)
})

test('each lamp grants one optional blessing; charges cannot be wasted or stacked',()=>{
  const g=new Match(first+1)
  assert.equal(g.bless(0),false)
  g.send(0,1)
  g.send(0,2)
  g.tick(g.flights[0].duration)
  g.tick(combat.siege)
  assert.ok(g.light(1))
  assert.equal(g.light(1),false)
  assert.equal(g.charges,1)
  assert.equal(g.bless(3),false)
  assert.equal(g.bless(4),false)
  assert.equal(g.bless(6),false)
  assert.ok(g.light(2))
  assert.equal(g.charges,2)
  const before=g.towers[1].units
  assert.ok(g.bless(1))
  assert.equal(g.bless(1),false)
  assert.equal(g.charges,1)
  assert.equal(g.towers[1].units,before+6)
  assert.equal(g.orders,2)
  assert.equal(g.towers[0].dispatches,0)
  assert.equal(g.towers[1].dispatches,0)
  assert.equal(g.towers[1].recharge,5)
  assert.ok(g.bless(2))
  assert.equal(g.bless(0),false)
  assert.equal(new Match(first+1).charges,0)
})

test('production bonus ends precisely across a tick boundary and is lost on capture',()=>{
  const g=new Match(first+1)
  g.send(0,1)
  g.send(0,2)
  g.tick(4.5)
  g.light(1)
  g.light(2)
  g.bless(1)
  g.bless(2)
  const t=g.towers[1]
  t.units=20
  t.growth=0
  g.aiTime=30
  g.tick(7.75)
  assert.equal(t.units,38)
  const other=g.towers[2]
  assert.ok(other.blessedUntil>g.time)
  other.units=1
  g.tick(.5)
  assert.equal(t.units,39)
  assert.ok(Math.abs(t.growth-.5)<1e-6)
  other.blessedUntil=g.time+8
  g.flights.push({from:6,to:2,progress:0,duration:.1,units:15,side:4})
  g.tick(.1)
  assert.ok(other.blessedUntil>g.time)
  g.tick(combat.siege)
  assert.equal(other.owner,4)
  assert.equal(other.blessedUntil,0)
})

test('Cloudfall uses the upper pass in both directions but blocks the lower approaches',()=>{
  const g=new Match(first+3)
  g.send(0,1)
  g.tick(4.5)
  g.light(1)
  assert.equal(g.preview(0,3).blocked.kind,'ridge')
  assert.equal(g.preview(1,4).blocked.kind,'ridge')
  assert.equal(g.preview(2,3).overpass,true)
  assert.equal(g.preview(3,2).overpass,true)
  assert.equal(g.send(0,3),false)
  assert.equal(g.orders,1)
})

test('all trials can be cleared with ordinary one-shot orders and manual lights, without blessings',()=>{
  assert.equal(nextLevel(levels.length),0)
  assert.equal(nextLevel(levels.length+trials.length),0)
  for(let n=0;n<trials.length;n++) {
    const g=new Match(first+n)
    for(let frame=0;frame<1200 && g.state!=='won';frame++) {
      if(frame%25===0) {
        const index=g.towers.findIndex((_,i)=>g.canLight(i))
        if(index>=0) g.light(index)
        else {
          const move=decide(g)
          if(move) g.send(...move)
        }
      }
      g.tick(.1)
    }
    assert.equal(g.state,'won',trials[n].name)
    assert.equal(g.events.filter(e=>e.type==='light').length,g.lanterns.length)
    assert.equal(g.reward,0)
    for(const o of g.obstacles.filter(item=>item.kind!=='ridge')) {
      assert.ok(g.routes.flat().some(route=>!route.blocked && route.hits.some(hit=>hit.object===o)),
        `No passable route crosses ${o.x}, ${o.z}`)
    }
  }
})
