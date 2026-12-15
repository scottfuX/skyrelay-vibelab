import assert from 'node:assert/strict'
import test from 'node:test'
import {Group,Vector3} from 'three'
import {tableGrab} from './grab.js'

function setup() {
  const world=new Group(),board=new Group()
  world.add(board)
  world.rotation.y=Math.PI/2
  world.scale.setScalar(.1)
  world.position.set(.35,-.6,-1.24)
  board.rotation.set(.19,.36,0)
  board.position.set(.1,.3,0)
  const grab=tableGrab(board,()=>assert.fail('unexpected recenter'))
  grab.press(1)
  grab.press(0)
  grab.update(new Vector3(-.2,0,0),new Vector3(.2,0,0))
  return {grab,board}
}

test('the table follows two hands in reference space without accumulating drift',()=>{
  const {grab,board}=setup()
  for(let i=0;i<50;i++) grab.update(new Vector3(.05,.04,.31),new Vector3(.05,.04,-.15))
  assert.ok(board.position.distanceTo(new Vector3(-.7,.7,.5))<1e-8)
  assert.ok(Math.abs(board.scale.x-1.15)<1e-8)
  assert.ok(Math.abs(board.rotation.y-.36-Math.PI/2)<1e-8)
  assert.equal(board.rotation.x,.19)
  assert.equal(board.rotation.z,0)
  grab.squeeze(1)
  grab.release(1)
  const placed=board.position.clone()
  grab.update(new Vector3(),new Vector3(1,0,0))
  assert.deepEqual(board.position,placed)
  grab.squeeze(0)
  grab.release(0)
  assert.equal(grab.paired,false)
})

test('a lost grip or near-vertical span re-anchors instead of flipping the table',()=>{
  const {grab,board}=setup()
  grab.update(new Vector3(-2,3,4),new Vector3(3,3,4))
  assert.equal(board.scale.x,1.25)
  assert.ok(board.position.length()<4)
  board.updateMatrix()
  const saved=board.matrix.clone()
  for(const pair of [[null,new Vector3()],[new Vector3(),new Vector3(0,.4,0)]]) {
    grab.update(...pair)
    assert.equal(grab.moving,false)
    grab.update(new Vector3(.17,0,0),new Vector3(-.17,0,0))
    board.updateMatrix()
    assert.ok(saved.elements.every((x,i)=>Math.abs(board.matrix.elements[i]-x)<1e-8))
  }
  grab.cancel()
  grab.squeeze(0)
  grab.release(0)
  assert.equal(grab.held,false)
})
