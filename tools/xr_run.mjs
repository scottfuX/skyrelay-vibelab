import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
import {chromium} from 'playwright-core'
import {createServer} from 'vite'
import {Match,levels,trials} from '../match.js'
import {decide} from './play_campaign.mjs'

// No test API or emulation code ships in the game.
const server=await createServer({
  server:{host:'127.0.0.1',port:5201,hmr:false,watch:null},cacheDir:'node_modules/.vite-xr',
  plugins:[{name:'xr-observer',transform(source,id) {
    if(!id.endsWith('/main.js')) return
    return source+`
      window.inspectXR=()=>({T,board,stage,game,buttons:[...vr.buttons,...vr.atlasTargets],camera,renderer,selected,hover,paused,casting,whale:drift.whale})
    `
  }}]
})
await server.listen()
const browser=await chromium.launch({args:['--enable-unsafe-swiftshader']})
const page=await browser.newPage({viewport:process.env.CAMPAIGN?{width:936,height:512}:{width:1320,height:720}})
page.setDefaultTimeout(12000)
const errors=[]
page.on('pageerror',e=>{errors.push(e.message);console.error(e.message)})
page.on('console',m=>{if(m.type()==='error')console.error(m.text().slice(0,200))})
const iwer=await readFile(new URL('../node_modules/iwer/build/iwer.min.js',import.meta.url),'utf8')
await page.addInitScript({content:iwer+`
  const device=window.device=new IWER.XRDevice(IWER.metaQuest3)
  device.installRuntime({forceInstall:true})
  device.stereoEnabled=true
  device.quaternion.set(Math.sin(-.215),0,0,Math.cos(-.215))
`})
const frames=()=>page.evaluate(()=>new Promise(resolve=>{
  const session=inspectXR().renderer.xr.getSession()
  session.requestAnimationFrame(()=>session.requestAnimationFrame(()=>resolve()))
}))
async function aim(id,hand='right',height=-.24) {
  await page.evaluate(({id,hand,height})=>{
    const {T,stage,buttons}=inspectXR()
    const target=typeof id==='string'?buttons.find(o=>o.visible&&o.userData.id===id):stage.towers[id].badge
    const p=target.getWorldPosition(new T.Vector3())
    const origin=new T.Vector3(hand==='right' ? .185 : -.185,height,-.15)
    const q=new T.Quaternion().setFromUnitVectors(new T.Vector3(0,0,-1),p.sub(origin).normalize())
    const ctl=device.controllers[hand]
    ctl.position.set(origin.x,device.position.y+origin.y,origin.z)
    ctl.quaternion.set(q.x,q.y,q.z,q.w)
  },{id,hand,height})
  await frames()
}
async function trigger(hand,amount,button='trigger') {
  await page.evaluate(({hand,amount,button})=>device.controllers[hand].updateButtonValue(button,amount),{hand,amount,button})
  await frames()
}
async function tap(id,hand='right') {
  await aim(id,hand)
  await trigger(hand,1)
  await trigger(hand,0)
}
async function reachLamp() {
  return page.evaluate(()=>{
    const {T,stage}=inspectXR()
    const p=stage.towers[1].crystal.getWorldPosition(new T.Vector3())
    const ctl=device.controllers.right
    ctl.position.set(p.x,p.y+device.position.y,p.z+.162)
    ctl.quaternion.set(0,0,0,1)
    return p.toArray()
  })
}
async function grabTable() {
  const grip=(hand,value)=>trigger(hand,value,'squeeze')
  const state=()=>page.evaluate(()=>{
    const {board,game,selected,paused}=inspectXR()
    return {position:board.position.toArray(),yaw:board.rotation.y,scale:board.scale.x,
      time:game.time,orders:game.orders,recharge:game.towers[0].recharge,lit:!!game.towers[1].lit,selected,paused}
  })
  async function move(left,right) {
    await page.evaluate(({left,right})=>{
      for(const [side,[x,y,z]] of Object.entries({left,right})) {
        const ctl=device.controllers[side]
        ctl.position.set(x,y+device.position.y,z)
        ctl.quaternion.set(-.16,0,0,Math.sqrt(1-.16**2))
      }
    },{left,right})
    await frames()
  }
  await aim(0,'left')
  await trigger('left',1)
  assert.equal((await state()).selected,0)
  await grip('left',1)
  await aim(1,'left')
  await trigger('left',0)
  assert.equal((await state()).selected,null)
  await move([-.16,-.27,-.25],[.16,-.27,-.25])
  await grip('right',1)
  const start=await state()
  await move([-.15,-.21,-.15],[.22,-.21,-.33])
  await trigger('right',1)
  await trigger('right',0)
  const placed=await state()
  assert.ok(placed.scale>1.1 && placed.scale<=1.25)
  assert.ok(placed.yaw>.25)
  assert.ok(placed.position[0]>.2 && placed.position[1]>.4)
  assert.equal(placed.time,start.time)
  assert.equal(placed.recharge,start.recharge)
  assert.equal(placed.orders,start.orders)
  assert.equal(placed.lit,false)
  if(process.env.GRAB_SHOT) await page.screenshot({path:process.env.GRAB_SHOT})
  await grip('left',0)
  await move([-.28,-.32,-.22],[.24,-.3,-.24])
  assert.deepEqual(await state(),placed)
  // Let the held controller open directly over an owned, unlit lamp.
  await reachLamp()
  await frames()
  await grip('right',0)
  await page.waitForFunction(t=>inspectXR().game.time>t+.38,start.time)
  const dropped=await state()
  assert.equal(dropped.lit,false)
  assert.deepEqual(dropped.position,placed.position)
  assert.equal(dropped.scale,placed.scale)
  assert.equal(dropped.yaw,placed.yaw)
  await tap('pause')
  assert.equal((await state()).paused,true)
  await grip('right',1)
  await grip('left',1)
  await page.evaluate(()=>{device.controllers.right.connected=false})
  await frames()
  await grip('right',0)
  await grip('left',0)
  await page.evaluate(()=>{device.controllers.right.connected=true})
  await frames()
  assert.deepEqual((await state()).position,placed.position)
  assert.equal((await state()).paused,true)
  await grip('left',1)
  await grip('left',0)
  const reset=await state()
  assert.deepEqual(reset.position,[0,0,0])
  assert.equal(reset.yaw,0)
  assert.equal(reset.scale,1)
  await tap('pause')
  assert.equal((await state()).paused,false)
  console.log('Two-hand grip: motion, scale, yaw, clock, no stray dispatch or light, disconnect, pause and recenter passed')
}
async function campaign(giant=false) {
  const offset=giant?levels.length:0
  const start=offset+Number(process.env.FIRST??1)
  const end=offset+Number(process.env.LAST??(giant?trials.length:levels.length))
  const snapshot=()=>page.evaluate(()=>{
    const {game,selected,hover,renderer}=inspectXR()
    const {calls,triangles}=renderer.info.render
    return {game,selected,hover,calls,triangles}
  })
  await tap('map')
  await tap(`level${start}`)
  let wins=0,misses=0
  for(let n=start;n<=end;n++) {
    const began=Date.now()
    let next=0,count=0,miss=0
    const stats={calls:0,triangles:0}
    for(;;) {
      const s=await snapshot()
      assert.equal(s.game.level,n)
      stats.calls=Math.max(stats.calls,s.calls)
      stats.triangles=Math.max(stats.triangles,s.triangles)
      if(['won','lost'].includes(s.game.state) || s.game.time>180 || Date.now()-began>360000 || miss>=3) {
        if(s.game.state==='won') wins++
        misses+=miss
        console.log(new Date().toISOString(),n,s.game.state,s.game.time.toFixed(1)+'s',{count,miss,...stats})
        break
      }
      if(s.game.time+.01<next) {
        await page.waitForTimeout(Math.min(1000,(next-s.game.time)*1000))
        continue
      }
      const match=Object.assign(new Match(n),s.game)
      const action=decide(match)
      next+=Number(process.env.PACE??2.5)
      if(giant) {
        const i=match.towers.findIndex((_,k)=>match.canLight(k))
        if(i>=0) {
          await tap(i)
          if(!(await snapshot()).game.towers[i].lit) await tap(i,'left')
          assert.ok((await snapshot()).game.towers[i].lit,`Unlit star ${i} on map ${n}`)
          continue
        }
      }
      if(!action) continue
      const [a,b]=action
      let hand=count%2?'left':'right'
      if(s.selected!==null) await tap(s.selected,hand)
      await aim(a,hand)
      if(giant && (await snapshot()).hover!==a) {
        hand=hand==='left'?'right':'left'
        await aim(a,hand)
        if((await snapshot()).hover==='ridge') await aim(a,hand,-.045)
      }
      await trigger(hand,1)
      const press=await snapshot()
      if(press.game.state==='won' || press.game.state==='lost') {
        await trigger(hand,0)
        continue
      }
      if(press.selected!==a && press.game.towers[a].owner===1 && press.game.towers[a].units>=2) {
        console.log('Selection mismatch',n,a,b,press.selected,press.hover,press.game.time,press.game.state)
        miss++
      }
      await aim(b,hand)
      // Once dragging, raise the same hand over a peak. Switching hands for
      // the destination before pressing can put the source behind a ridge.
      if(giant && (await snapshot()).hover==='ridge') await aim(b,hand,-.045)
      await trigger(hand,0)
      const release=await snapshot()
      if(release.selected!==null) {
        console.log('Release mismatch',n,a,b,release.selected,release.hover)
        miss++
      }
      count++
    }
    if(n<end) await tap('next')
  }
  console.log('Immersive clears:',wins,'/',end-start+1)
  assert.equal(wins,end-start+1)
  assert.equal(misses,0)
}
try {
  await page.goto(`${server.resolvedUrls.local[0]}?level=17`)
  await page.waitForFunction(()=>window.inspectXR)
  await page.click('#vr')
  await page.waitForFunction(()=>inspectXR().renderer.xr.isPresenting||document.querySelector('dialog[open]'))
  assert.equal(await page.locator('dialog[open]').count(),0,await page.locator('#vrHelp p').textContent())
  await frames()
  const info=await page.evaluate(()=>{
    const {renderer,board,camera}=inspectXR()
    return {eyes:renderer.xr.getCamera().cameras.length,world:board.parent.position.toArray(),head:camera.position.toArray()}
  })
  console.log('XR started',info)
  assert.equal(info.eyes,2)
  await aim(2,'left')
  await trigger('left',1)
  if(process.env.SHOT) await page.screenshot({path:process.env.SHOT})
  assert.equal(await page.evaluate(()=>inspectXR().selected),2)
  await aim(1,'left')
  await trigger('left',0)
  await page.waitForFunction(()=>inspectXR().game.obstacles.some(o=>o.kind==='wall' && o.hp===0))
  await tap('pause')
  assert.equal(await page.evaluate(()=>inspectXR().paused),true)
  await tap('reset')
  assert.equal(await page.evaluate(()=>inspectXR().game.state),'ready')
  await tap(2)
  await tap(0)
  assert.equal(await page.evaluate(()=>inspectXR().game.state),'ready')
  await tap(1)
  assert.equal(await page.evaluate(()=>inspectXR().game.state),'playing')
  await tap(2,'left')
  await tap(1,'left')
  await aim(2)
  await trigger('right',1)
  assert.ok(await page.evaluate(()=>{
    const {game,selected}=inspectXR()
    return selected===null && game.orders===2 && game.towers[2].dispatches===0
  }))
  if(process.env.DISPATCH_SHOT) await page.screenshot({path:process.env.DISPATCH_SHOT})
  // Even holding a rejected trigger across a recharge must not queue a new order.
  await page.waitForFunction(()=>inspectXR().game.towers[2].dispatches===1)
  await trigger('right',0)
  assert.ok(await page.evaluate(()=>inspectXR().selected===null && inspectXR().game.orders===2))
  await tap(2)
  await tap(1)
  assert.equal(await page.evaluate(()=>inspectXR().game.orders),3)
  console.log('Stereo dispatch: both hands share one tower limit; hold-through-refill and retry passed')
  await page.evaluate(()=>device.controllers.right.updateAxes('thumbstick',.8,-.72))
  await frames()
  await page.evaluate(()=>device.controllers.right.updateAxes('thumbstick',0,0))
  assert.ok(await page.evaluate(()=>inspectXR().board.scale.x>1 && inspectXR().board.rotation.y<0))
  await trigger('right',1,'squeeze')
  await trigger('right',0,'squeeze')
  assert.equal(await page.evaluate(()=>inspectXR().board.scale.x),1)
  await tap('next')
  assert.equal(await page.evaluate(()=>inspectXR().game.level),18)
  await tap('map')
  await frames()
  if(process.env.CHART) await page.screenshot({path:process.env.CHART})
  await tap('level19')
  assert.equal(await page.evaluate(()=>inspectXR().game.level),19)
  if(process.env.DENSE) await page.screenshot({path:process.env.DENSE})
  if(process.env.HARBOR) {
    await tap('map')
    await tap('harbor')
    assert.equal(await page.evaluate(()=>inspectXR().game.harbor.owner),0)
    await tap('map')
    for(const mode of ['day','dusk','night']) {
      await tap('sky')
      assert.equal(new URL(page.url()).searchParams.get('sky'),mode)
    }
    await tap('map')
    if(process.env.NIGHT_SHOT) await page.screenshot({path:process.env.NIGHT_SHOT})
    await page.waitForFunction(()=>inspectXR().whale.visible)
    const swimmer=()=>page.evaluate(()=>inspectXR().whale.matrixWorld.elements)
    const position=await swimmer()
    await frames()
    assert.notDeepEqual(await swimmer(),position)
    await tap(0,'left')
    await tap(5)
    await page.waitForFunction(()=>inspectXR().game.harbor.siege>0)
    await trigger('left',1,'squeeze')
    await trigger('right',1,'squeeze')
    const freeze=()=>page.evaluate(()=>inspectXR().game.time)
    const before=await freeze()
    const held=await swimmer()
    await frames()
    assert.equal(await freeze(),before)
    assert.deepEqual(await swimmer(),held)
    if(process.env.PORT_SHOT) await page.screenshot({path:process.env.PORT_SHOT})
    await trigger('left',0,'squeeze')
    await trigger('right',0,'squeeze')
    await page.waitForFunction(()=>inspectXR().game.harbor.owner===1)
    assert.equal(await page.evaluate(()=>inspectXR().game.harbor.dispatches),0)
    await tap('reset')
    assert.equal(await page.evaluate(()=>inspectXR().game.harbor.owner),0)
    await tap('map')
    await tap('level0')
    assert.equal(await page.evaluate(()=>inspectXR().game.harbor),undefined)
    assert.equal(new URL(page.url()).searchParams.has('sky'),false)
    console.log('Stereo Windport: both hands, frozen siege, capture and return to free play passed')
  }
  if(process.env.COMBAT) {
    await tap('map')
    await tap('level3')
    await tap(0,'left')
    await tap(3,'left')
    await page.waitForFunction(()=>inspectXR().game.clashes.length===1)
    if(process.env.CLASH_SHOT) await page.screenshot({path:process.env.CLASH_SHOT})
    await page.waitForFunction(()=>inspectXR().game.towers[3].siege>0)
    assert.equal(await page.evaluate(()=>inspectXR().game.flights[0].units),2)
    await trigger('left',1,'squeeze')
    await trigger('right',1,'squeeze')
    const left=()=>page.evaluate(()=>inspectXR().game.towers[3].siege-inspectXR().game.time)
    const frozen=await left()
    assert.ok(frozen>0)
    await frames()
    assert.equal(await left(),frozen)
    await trigger('left',0,'squeeze')
    await trigger('right',0,'squeeze')
    await page.waitForFunction(()=>!inspectXR().game.towers[3].siege)
    assert.equal(await page.evaluate(()=>inspectXR().game.towers[3].owner),2)
    console.log('Stereo interception, 2 survivors, frozen siege and successful defense passed')
  }
  if(process.env.SWEEP) {
    const missed=[]
    for(let n=0;n<=22;n++) {
      await tap('map')
      await tap(`level${n}`)
      assert.equal(await page.evaluate(()=>inspectXR().game.level),n)
      const count=await page.evaluate(()=>inspectXR().stage.towers.length)
      for(let i=0;i<count;i++) {
        await aim(i)
        const target=await page.evaluate(()=>inspectXR().hover)
        if(target!==i) missed.push({level:n,tower:i,target})
      }
    }
    console.log('Aim mismatches:',missed)
    assert.equal(missed.length,0)
  }
  if(process.env.CAMPAIGN) await campaign()
  if(process.env.TRIAL) {
    await tap('map')
    await tap(`level${levels.length+1}`)
    assert.equal(await page.evaluate(()=>inspectXR().game.trial),1)
    await aim(0,'left')
    await trigger('left',1)
    await aim(1,'left')
    if(process.env.GLOVE) await page.screenshot({path:process.env.GLOVE})
    await trigger('left',0)
    await page.waitForFunction(()=>inspectXR().game.towers[1].siege>0)
    assert.equal(await page.evaluate(()=>inspectXR().game.canLight(1)),false)
    if(process.env.SIEGE_SHOT) await page.screenshot({path:process.env.SIEGE_SHOT})
    await page.waitForFunction(()=>inspectXR().game.canLight(1))
    await grabTable()
    // The right fingertip, not its ray, contacts the crystal for a quarter second.
    const reach=await reachLamp()
    await page.waitForFunction(()=>inspectXR().game.towers[1].lit)
    assert.equal(await page.evaluate(()=>inspectXR().game.towers.some(t=>t.hidden)),false)
    if(process.env.CONTACT) await page.screenshot({path:process.env.CONTACT})
    await tap('bless')
    assert.ok(await page.evaluate(()=>inspectXR().casting))
    await tap(4)
    assert.equal(await page.evaluate(()=>inspectXR().game.charges),1)
    await tap(0,'left')
    assert.ok(await page.evaluate(()=>{
      const {game,casting}=inspectXR()
      return !casting && game.charges===0 && game.orders===1 && game.towers[0].blessedUntil>game.time
    }))
    if(process.env.BLESS_SHOT) await page.screenshot({path:process.env.BLESS_SHOT})
    await tap('next')
    assert.equal(await page.evaluate(()=>inspectXR().game.trial),2)
    await frames()
    if(process.env.SECOND) await page.screenshot({path:process.env.SECOND})
    await tap(0)
    assert.equal(await page.evaluate(()=>inspectXR().selected),0)
    // The ridge deliberately blocks the far lantern from this hand, but not after a turn.
    await tap(1)
    assert.equal(await page.evaluate(()=>inspectXR().hover),'ridge')
    assert.equal(await page.evaluate(()=>inspectXR().game.orders),0)
    await page.evaluate(()=>device.controllers.right.updateAxes('thumbstick',-1,0))
    await page.waitForFunction(()=>inspectXR().board.rotation.y>.58)
    await page.evaluate(()=>device.controllers.right.updateAxes('thumbstick',0,0))
    await frames()
    await tap(1)
    assert.equal(await page.evaluate(()=>inspectXR().game.flights[0]?.to),1)
    await page.waitForFunction(()=>inspectXR().game.canLight(1))
    await tap(1)
    assert.equal(await page.evaluate(()=>inspectXR().game.towers[1].lit),true)
    assert.equal(await page.evaluate(()=>inspectXR().game.towers[5].hidden),true)
    await tap('bless')
    await trigger('left',1,'squeeze')
    await trigger('left',0,'squeeze')
    assert.ok(await page.evaluate(()=>!inspectXR().casting && inspectXR().game.charges===1))
    await tap('bless')
    await page.evaluate(()=>{
      const {stage,T}=inspectXR()
      const p=stage.towers[0].land.getWorldPosition(new T.Vector3())
      const ctl=device.controllers.left
      ctl.position.set(p.x,p.y+device.position.y+.1,p.z+.162)
      ctl.quaternion.set(0,0,0,1)
    })
    await page.waitForFunction(()=>inspectXR().game.towers[0].blessedUntil>inspectXR().game.time)
    assert.ok(await page.evaluate(()=>!inspectXR().casting && inspectXR().game.charges===0 && inspectXR().game.orders===1))
    console.log('Giant atlas, left drag, right fingertip, blessing, independent sectors and seated activation passed',reach)
  }
  if(process.env.TRIAL_CAMPAIGN) await campaign(true)
  await page.evaluate(()=>inspectXR().renderer.xr.getSession().end())
  await page.waitForFunction(()=>!inspectXR().renderer.xr.isPresenting)
  assert.equal(await page.evaluate(()=>inspectXR().board.parent.scale.x),1)
  assert.equal(await page.evaluate(()=>inspectXR().board.position.length()),0)
  assert.deepEqual(errors,[])
  console.log('Stereo, left drag, right tap, wall, blockade, pause, reset, stick, squeeze, level switch, atlas and XR exit passed')
} finally {
  await browser.close()
  await server.close()
}
