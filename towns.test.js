import test from 'node:test'
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
import * as T from 'three'
import {GLTFLoader} from 'three/addons/loaders/GLTFLoader.js'
import {levels,Match} from './match.js'
import {towns} from './towns.js'

test('towns grow on visible islands, retain homes and change colors on capture',async()=>{
  const file=await readFile(new URL('./models/skyrelay.glb',import.meta.url))
  const {scene}=await new GLTFLoader().parseAsync(file.buffer.slice(file.byteOffset,file.byteOffset+file.length),'')
  const parts=Object.fromEntries(scene.children.map(mesh=>[mesh.name,mesh]))
  const game=new Match(levels.length+1)
  const root=new T.Group(),camera=new T.PerspectiveCamera()
  const islands=game.towers.map(({x,z})=>{
    const land=new T.Group()
    land.position.set(x*.5,0,z*.5)
    return {land,r:1}
  })
  const town=towns(root,game,islands,parts)
  const homes=root.getObjectByName('Cottage'),tiles=root.getObjectByName('Tiles')
  const crowd=root.getObjectByName('Villager')
  const gates=root.getObjectByName('GateLights')
  town.draw(0,camera,1)
  assert.equal(gates.count,2*game.towers.filter(t=>!t.hidden).length)
  const initial=homes.count
  const blue=new T.Color()
  tiles.getColorAt(0,blue)
  // Every island east of the ridge is still hidden.
  for(const mesh of root.children) {
    for(let i=0;i<mesh.count;i++) {
      const matrix=new T.Matrix4()
      mesh.getMatrixAt(i,matrix)
      assert.ok(matrix.elements[12]<0,mesh.name)
    }
  }
  game.send(0,1)
  town.draw(1,camera)
  assert.equal(gates.visible,false)
  assert.equal(homes.count,initial)
  const positions=crowd.instanceMatrix.array.slice()
  town.draw(1,camera)
  assert.deepEqual(crowd.instanceMatrix.array,positions)
  game.tick(4.2)
  town.draw(3,camera)
  assert.notDeepEqual(crowd.instanceMatrix.array,positions)
  assert.equal(homes.count,initial)
  town.draw(4.5,camera)
  assert.ok(homes.count>initial)
  const grown=homes.count
  game.flights.push({side:2,to:0,units:30,progress:0,duration:.1})
  game.tick(2.6)
  town.draw(5,camera)
  const red=new T.Color()
  tiles.getColorAt(0,red)
  assert.notDeepEqual(red,blue)
  assert.equal(homes.count,grown)
  assert.ok(game.light(1))
  town.draw(6,camera,1)
  assert.equal(gates.count,2*game.towers.length)
  assert.equal(gates.visible,true)
  assert.ok(homes.count>grown)
  town.dispose()
})
