import test from 'node:test'
import assert from 'node:assert/strict'
import {Match} from './match.js'
import {portLife} from './windport.js'

test('the harbor follows live sieges and repairs without undoing construction or spending orders',()=>{
  const game=new Match()
  const port=game.towers[5]
  const life=portLife(port)
  const advance=seconds=>{
    for(let i=0;i<Math.round(seconds*10);i++) {
      game.tick(.1)
      life(game.time)
    }
    return {...life(game.time)}
  }
  const before=advance(0)
  game.send(0,5)
  assert.deepEqual(advance(2),before)
  const siege=advance(2.4)
  assert.equal(siege.owner,0)
  assert.ok(siege.damage>0 && siege.smoke>0)
  assert.deepEqual(life(game.time),siege)
  // The AI arrives just after the first flag change.
  const defense=advance(2.6)
  assert.equal(defense.owner,1)
  assert.equal(defense.repair,0)
  assert.ok(defense.build>before.build)
  const rebuilding=advance(2)
  assert.equal(rebuilding.owner,2)
  assert.ok(rebuilding.repair>0 && rebuilding.damage>0)
  const repaired=advance(3.6)
  assert.equal(repaired.damage,0)
  assert.equal(repaired.repair,0)
  assert.equal(repaired.build,defense.build)
  assert.equal(port.dispatches,0)
  assert.ok(port.recharge>0)
})
