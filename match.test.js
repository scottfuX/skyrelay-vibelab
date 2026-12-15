import test from 'node:test'
import assert from 'node:assert/strict'
import {Match} from './match.js'
import {combat} from './combat.js'

test('first valid order starts the clock; center doubles production after capture',()=>{
  const game=new Match()
  game.tick(10)
  assert.equal(game.send(6,3),false)
  assert.equal(game.send(0,0),false)
  assert.equal(game.send(0,3),true)
  assert.equal(game.towers[0].units,16)
  game.aiTime=5.8
  game.tick(game.flights[0].duration)
  assert.equal(game.towers[3].owner,0)
  game.tick(combat.siege)
  assert.equal(game.towers[3].owner,1)
  assert.equal(game.towers[3].units,2)
  game.tick(1)
  assert.equal(game.towers[3].units,4)
  assert.equal(game.towers[0].units,21)
  game.tick(1)
  assert.equal(game.flights[0].side,2)
})

test('last airborne group can retake a lost base before victory',()=>{
  const game=new Match()
  game.send(0,6)
  game.towers[6].units=3
  game.flights.push({side:2,to:6,units:20,progress:0,duration:7})
  game.aiTime=60
  game.tick(6.2)
  assert.equal(game.towers[6].owner,1)
  assert.equal(game.state,'playing')
  game.tick(1)
  assert.equal(game.state,'playing')
  assert.equal(game.towers[6].owner,1)
  game.tick(combat.siege)
  assert.equal(game.towers[6].owner,2)
  game.send(0,6)
  game.towers[6].units=0
  game.tick(7)
  assert.equal(game.state,'won')
  assert.equal(game.send(0,1),false)
})

test('an idle player loses after opening, and restart creates a fresh match',()=>{
  const game=new Match()
  game.send(0,6)
  for(let i=0;i<3000;i++) game.tick(.1)
  assert.equal(game.state,'lost')
  assert.equal(new Match().state,'ready')
})

test('orders refill serially per building; spending the second does not delay the first',()=>{
  const g=new Match()
  g.aiTime=60
  const [home,port]=g.towers
  assert.ok(g.send(0,1))
  g.tick(2)
  assert.equal(port.owner,0)
  const deadline=port.siege
  assert.ok(g.send(0,1)) // A second wave joins the same battle.
  assert.equal(home.units,9)
  assert.equal(g.send(0,6),false)
  assert.equal(home.units,9)
  assert.equal(g.orders,2)
  assert.equal(g.flights.length,2)
  g.tick(deadline-g.time)
  assert.equal(port.owner,1)
  assert.equal(port.dispatches,0)
  assert.equal(port.recharge,5)
  assert.equal(g.send(1,3),false)
  g.tick(4.9-g.time)
  assert.equal(home.dispatches,0)
  assert.ok(home.units>9)
  g.tick(.1)
  assert.equal(home.dispatches,1)
  assert.equal(port.dispatches,0)
  assert.ok(Math.abs(port.recharge-deadline)<1e-6)
  assert.ok(g.send(0,1))
  assert.equal(g.send(0,6),false)
  g.tick(6)
  assert.equal(home.dispatches,1)
  assert.ok(Math.abs(home.recharge-4)<1e-6)
  assert.equal(port.dispatches,1)
  g.tick(3)
  assert.equal(port.dispatches,2)
  assert.ok(g.send(1,3))
  g.tick(20)
  assert.equal(home.dispatches,2)
  assert.ok(g.send(0,6))
  assert.equal(home.recharge,5)
})

test('fast AI cannot overspend a tower and can redirect to a different garrison',()=>{
  const g=new Match()
  const base=g.towers[6]
  base.units=80
  for(let i=0;i<50;i++) g.think(2)
  assert.equal(g.flights.length,2)
  assert.equal(base.units,20)
  assert.equal(g.send(6,0,2),false)
  Object.assign(g.towers[2],{owner:2,units:30})
  g.think(2)
  assert.equal(g.flights.length,3)
  assert.equal(g.flights[2].from,2)
  assert.equal(g.orders,0)
  g.aiTime=60
  for(let i=0;i<50;i++) g.tick(.1)
  assert.ok(g.send(6,0,2))
  assert.equal(g.send(6,0,2),false)
})

test('each conquest starts from zero, even when retaking a tower mid-refill',()=>{
  const g=new Match()
  g.aiTime=60
  const home=g.towers[0]
  g.send(0,1)
  g.tick(2)
  assert.equal(home.dispatches,1)
  assert.ok(Math.abs(home.recharge-3)<1e-6)
  const attack=(side,units)=>{
    g.flights.push({side,to:0,units,progress:0,duration:.1})
    g.tick(.1)
    g.tick(combat.siege)
  }
  attack(2,30)
  assert.equal(home.owner,2)
  assert.equal(home.dispatches,0)
  assert.equal(home.recharge,5)
  assert.equal(g.send(0,3,2),false)
  home.max=home.units
  g.tick(1.5)
  attack(1,home.units) // A tie holds the flag, including the recovery progress.
  assert.equal(home.owner,2)
  assert.equal(home.units,0)
  assert.ok(Math.abs(home.recharge-1)<1e-6)
  attack(1,20)
  assert.equal(home.owner,1)
  assert.equal(home.recharge,5)
  for(let i=0;i<99;i++) g.tick(.05)
  assert.equal(g.send(0,3),false)
  g.tick(.05)
  assert.equal(home.recharge,5)
  assert.ok(g.send(0,3))
  assert.equal(g.send(0,3),false)
  assert.equal(new Match().towers[0].dispatches,2)
})
