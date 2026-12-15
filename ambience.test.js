import assert from 'node:assert/strict'
import test from 'node:test'
import * as T from 'three'
import {soundFromBoard} from './ambience.js'

test('a hidden island is silent; only the board, not the passing call, follows XR grips',()=>{
  const board=new T.Group(),whale=new T.Group(),camera=new T.PerspectiveCamera()
  const port=new T.Group()
  const towers=[{land:port,r:1.5,port:true}]
  board.add(port)
  const hear=soundFromBoard(board,whale)
  board.scale.setScalar(.115)
  board.position.set(.06,-.6,-1.22)
  whale.position.set(-2,1,-3)
  const distant={...hear(camera,towers)}
  assert.ok(distant.water<.1)
  assert.ok(distant.bearing<0)
  board.position.set(.19,-.23,-.42)
  board.rotation.y=Math.PI
  const close={...hear(camera,towers)}
  assert.equal(close.water,1)
  assert.ok(close.pan>0)
  assert.ok(Math.abs(close.bearing-distant.bearing)<1e-6)
  port.visible=false
  const hidden=hear(camera,towers)
  assert.equal(hidden.water+hidden.village,0)
})
