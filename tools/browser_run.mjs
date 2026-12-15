// In-process Vite plugin: read game state for assertions only. Orders use browser input.
import {chromium} from 'playwright-core'
import {createServer} from 'vite'
import assert from 'node:assert/strict'
import {Match,levels,trials} from '../match.js'
import {decide} from './play_campaign.mjs'

const mobile=process.argv.includes('--mobile')
const trial=process.argv.includes('--trials')
const usePower=process.argv.includes('--bless')
const offset=trial?levels.length:0
const start=offset+Number(process.env.FIRST??1)
const end=offset+Number(process.env.LAST??(trial?trials.length:levels.length))
const pace=Number(process.env.PACE??2.5)
const server=await createServer({
  server:{host:'127.0.0.1',port:5199,hmr:false,watch:null},
  cacheDir:'node_modules/.vite-check',
  plugins:[{name:'observe',transform(source,id) {
    if(!id.endsWith('/main.js')) return
    return source+`
      window.voyage=()=>({watching:view.watching,visible:drift.whale.visible,x:drift.whale.position.x})
      window.snapshot=()=>({
        game,selected,paused,casting,lamps:parts.Cottage.material.emissiveIntensity,marks:stage.towers.map(t=>{
          return [t.badge.position,t.land.position.clone().add(new T.Vector3(0,.46,0))].map(pos=>{
            const p=pos.clone().project(camera)
            return [(p.x+1)*innerWidth/2,(1-p.y)*innerHeight/2]
          })
        }),gpu:renderer.info.memory
      })
    `
  }}]
})
await server.listen()
const browser=await chromium.launch({args:['--enable-unsafe-swiftshader']})
const page=await browser.newPage({viewport:mobile?{width:390,height:844}:{width:960,height:640},hasTouch:mobile})
const errors=[]
page.on('pageerror',e=>errors.push(e.message))
page.on('console',m=>{if(m.type()==='error') errors.push(m.text())})
page.setDefaultTimeout(12000)
async function click(pos) {
  if(mobile) await page.touchscreen.tap(...pos)
  else await page.mouse.click(...pos)
}
const snapshot=()=>page.evaluate(()=>window.snapshot())
async function testHarbor() {
  await page.goto(`${server.resolvedUrls.local[0]}?level=3`)
  await page.waitForFunction(()=>window.snapshot)
  const saved=await page.evaluate(()=>localStorage.getItem('skyrelay.progress.v1'))
  const button=id=>mobile?page.tap(id):page.click(id)
  await button('#map')
  await button('#harbor')
  const {marks}=await snapshot()
  const tap=i=>click(marks[i][0])
  assert.equal((await snapshot()).game.harbor.owner,0)
  assert.equal(new URL(page.url()).searchParams.get('harbor'),'1')
  const whale=()=>page.evaluate(()=>window.voyage())
  await button('#watch')
  await page.waitForFunction(()=>voyage().watching && voyage().visible)
  await tap(0)
  await tap(5)
  assert.equal((await snapshot()).game.state,'ready')
  assert.equal((await snapshot()).selected,null)
  await button('#pause')
  const still=await whale()
  await page.waitForTimeout(250)
  assert.deepEqual(await whale(),still)
  await button('#continue')
  await page.waitForFunction(x=>voyage().x!==x,still.x)
  await button('#view')
  await page.waitForFunction(()=>!voyage().watching)
  await tap(0)
  await button('#map')
  await button('[data-sky="night"]')
  await page.waitForFunction(()=>snapshot().lamps>1)
  assert.equal((await snapshot()).selected,0)
  assert.equal(new URL(page.url()).searchParams.get('sky'),'night')
  await click(marks[5][1])
  await button('#view')
  await page.waitForFunction(()=>snapshot().game.harbor.siege>0)
  assert.match(await page.locator('footer').innerText(),/风汐港争夺/)
  assert.equal((await snapshot()).game.harbor.owner,0)
  await page.waitForFunction(()=>snapshot().game.harbor.owner===1)
  await page.waitForFunction(()=>snapshot().game.harbor.owner===2)
  assert.equal((await snapshot()).game.harbor.dispatches,0)
  await button('#map')
  await button('[data-sky="auto"]')
  assert.equal((await snapshot()).game.orders,1)
  await button('#reset')
  assert.equal((await snapshot()).game.harbor.owner,0)
  assert.equal((await snapshot()).lamps,0)
  for(let i=0;i<2;i++) {
    await tap(0)
    await tap(5)
  }
  assert.equal((await snapshot()).game.orders,2)
  await page.waitForFunction(()=>snapshot().game.harbor.owner===1)
  await page.waitForFunction(()=>snapshot().game.harbor.dispatches===1)
  const evening=await snapshot()
  assert.equal(evening.game.harbor.owner,1)
  assert.ok(evening.lamps>0 && evening.lamps<1)
  await button('#pause')
  const stopped=await snapshot()
  await page.waitForTimeout(350)
  assert.equal((await snapshot()).lamps,stopped.lamps)
  await button('#continue')
  await tap(5)
  await tap(0)
  assert.equal((await snapshot()).game.orders,3)
  assert.ok(await page.locator('#watch').isHidden())
  assert.equal(await page.evaluate(()=>localStorage.getItem('skyrelay.progress.v1')),saved)
  await button('#map')
  await button('[data-level="0"]')
  assert.equal((await snapshot()).game.harbor,undefined)
  assert.equal((await whale()).visible,false)
  assert.equal((await snapshot()).lamps,0)
  assert.equal(await page.locator('#sky').isVisible(),false)
  assert.equal(new URL(page.url()).searchParams.has('harbor'),false)
  await button('#map')
  await button('#harbor')
  await button('#watch')
  await button('#map')
  await button('[data-level="1"]')
  await page.waitForFunction(()=>snapshot().game.level===1)
  assert.equal((await whale()).watching,false)
  assert.equal(new URL(page.url()).searchParams.has('view'),false)
  assert.ok(await page.locator('#score').isVisible())
  console.log('Windport: whale viewing, live takeover, AI countercapture, double-order defense, dispatch and map isolation passed')
}
async function testCombat() {
  await page.goto(`${server.resolvedUrls.local[0]}?level=3`)
  await page.waitForFunction(()=>window.snapshot)
  const {marks}=await snapshot()
  await click(marks[0][0])
  await click(marks[3][0])
  await page.waitForFunction(()=>window.snapshot().game.clashes.length===1)
  assert.match(await page.locator('footer').innerText(),/空中遭遇/)
  await page.click('#pause')
  const stop=await snapshot()
  assert.equal(stop.game.clashes.length,1)
  await page.waitForTimeout(1050)
  assert.equal((await snapshot()).game.time,stop.game.time)
  await page.click('#continue')
  await page.waitForFunction(()=>window.snapshot().game.towers[3].siege>0)
  const clash=await snapshot()
  assert.equal(clash.game.flights.length,1)
  assert.equal(clash.game.flights[0].units,2)
  assert.equal(clash.game.towers[3].owner,2)
  await page.click('#reset')
  assert.equal((await snapshot()).game.towers[3].siege,0)
  await click(marks[0][0])
  await click(marks[1][0])
  await page.click('#view')
  await page.waitForFunction(()=>window.snapshot().game.towers[1].siege>0)
  const siege=await snapshot()
  assert.equal(siege.game.towers[1].owner,0)
  assert.ok(Math.abs(siege.marks[1][0][0]-page.viewportSize().width/2)<3)
  await page.click('#pause')
  const frozen=await snapshot()
  await page.waitForTimeout(400)
  assert.equal((await snapshot()).game.time,frozen.game.time)
  await page.click('#continue')
  await page.waitForFunction(()=>window.snapshot().game.towers[1].owner===1)
  const captured=await snapshot()
  assert.ok(captured.game.time>=siege.game.towers[1].siege-1e-8)
  assert.equal(captured.game.towers[1].dispatches,0)
  console.log('Aerial contact, siege, pause, reset, inspection and delayed capture passed')
}
async function testDispatch() {
  await page.goto(`${server.resolvedUrls.local[0]}?level=0`)
  await page.waitForFunction(()=>window.snapshot)
  const {marks}=await snapshot()
  const tap=i=>click(marks[i][0])
  for(const target of [1,3]) {
    await tap(0)
    await tap(target)
  }
  await tap(0)
  const spent=await snapshot()
  assert.equal(spent.selected,null)
  assert.equal(spent.game.orders,2)
  assert.equal(spent.game.towers[0].dispatches,0)
  await page.waitForFunction(()=>document.querySelector('footer span').textContent.includes('派兵准备中'))
  await page.click('#pause')
  const frozen=(await snapshot()).game.towers[0].recharge
  await page.waitForTimeout(400)
  assert.equal((await snapshot()).game.towers[0].recharge,frozen)
  await page.click('#continue')
  await page.waitForFunction(()=>window.snapshot().game.towers[1].owner===1)
  await tap(1)
  const captured=await snapshot()
  assert.equal(captured.game.towers[1].dispatches,0)
  assert.equal(captured.selected,null)
  await page.click('#view')
  await page.waitForFunction(()=>{
    const [x,y]=window.snapshot().marks[1][0]
    return Math.abs(x-innerWidth/2)<2 && y<innerHeight*.35
  })
  assert.equal((await snapshot()).game.orders,2)
  await page.click('#view')
  await page.waitForFunction(([x,y])=>{
    const [a,b]=window.snapshot().marks[0][0]
    return Math.hypot(a-x,b-y)<2
  },marks[0][0])
  await page.waitForFunction(()=>window.snapshot().game.towers[1].dispatches===1)
  await tap(1)
  await tap(0)
  assert.equal((await snapshot()).game.orders,3)
  await page.waitForFunction(()=>window.snapshot().game.towers[0].dispatches===1)
  await tap(0)
  await tap(6)
  const after=await snapshot()
  assert.equal(after.game.orders,4)
  assert.equal(after.game.towers[0].dispatches,0)
  console.log('Per-building dispatch, pause, capture lockout, reinforcement and recovery passed')
}
async function testBlessing() {
  const before=await snapshot()
  const tapPower=()=>mobile?page.tap('#power'):page.click('#power')
  await tapPower()
  assert.equal((await snapshot()).casting,true)
  await tapPower()
  assert.equal((await snapshot()).casting,false)
  await tapPower()
  // Don't aim the negative test at an island about to turn blue mid-gesture.
  const {game,marks}=await snapshot()
  const invalid=game.towers.findIndex((t,i)=>!t.hidden && t.owner!==1 &&
    !game.flights.some(f=>f.to===i && f.side===1))
  assert.notEqual(invalid,-1)
  await click(marks[invalid][0])
  assert.equal((await snapshot()).game.charges,before.game.charges)
  await click(before.marks[0][0])
  const after=await snapshot()
  assert.ok(after.game.towers[0].blessedUntil>after.game.time)
  assert.equal(after.game.charges,before.game.charges-1)
  assert.equal(after.game.orders,before.game.orders)
  assert.equal(after.casting,false)
  if(process.env.BLESS_SHOT) {
    await page.waitForTimeout(950)
    await page.screenshot({path:process.env.BLESS_SHOT})
  }
}
const misses=[]
let victories=0
try {
  if(process.argv.includes('--harbor')) await testHarbor()
  if(process.argv.includes('--combat')) await testCombat()
  if(process.argv.includes('--dispatch')) await testDispatch()
  await page.goto(`${server.resolvedUrls.local[0]}?${trial?'trial':'level'}=${start-offset}`)
  await page.waitForFunction(()=>typeof window.snapshot==='function')
  for(let n=start;n<=end;n++) {
    await page.waitForFunction(level=>window.snapshot().game.level===level,n)
    const began=Date.now()
    let next=0,orders=0,failures=0,state
    while(Date.now()-began<360000) {
      state=await snapshot()
      if(['won','lost'].includes(state.game.state)||state.game.time>180||errors.length) break
      if(state.game.time+.01<next) {
        await page.waitForTimeout(Math.min(900,(next-state.game.time)*1000))
        continue
      }
      const game=Object.assign(new Match(n),state.game)
      if(trial) {
        const lamp=game.towers.findIndex((_,i)=>game.canLight(i))
        if(lamp>=0) {
          if(state.selected!==null) await click([16,mobile?422:320])
          await click(state.marks[lamp][0])
          assert.ok((await snapshot()).game.towers[lamp].lit,`Lighting failed at ${n}/${lamp}`)
          if(usePower && !game.towers[0].blessedUntil) await testBlessing()
          next+=pace
          continue
        }
      }
      const action=decide(game)
      if(action) {
        const [a,b]=action
        if(state.selected!==null) await click([16,mobile?422:320])
        await click(state.marks[a][0])
        if((await snapshot()).selected!==a) {
          await click(state.marks[a][1])
        }
        if((await snapshot()).selected===a) await click(state.marks[b][0])
        const after=await snapshot()
        if(['won','lost'].includes(after.game.state)) continue
        const source=after.game.towers[a]
        // An arrival can change the source's owner between deciding and the two taps.
        const stillEligible=source.owner===1 && source.units>=2
        if(after.selected!==null || (stillEligible && after.game.orders===game.orders)) {
          failures++
          misses.push({n,a,b,selected:after.selected,time:after.game.time})
          if(failures>=3) break
        } else if(after.game.orders>game.orders) orders++
      }
      next+=pace
    }
    const outcome=state.game.state
    console.log(new Date().toISOString(),n,outcome,`${state.game.time.toFixed(1)}s`,{orders,failures,...state.gpu})
    if(errors.length) throw Error(errors.join('\n'))
    if(outcome==='won') victories++
    if(n!==end) {
      if(outcome==='won') await page.click('#continue')
      else {
        await page.click('#map')
        await page.click(`[data-${trial?'trial':'level'}="${n+1-offset}"]`)
      }
    }
  }
  console.log('Cleared:',victories,'Input misses:',JSON.stringify(misses))
  if(trial) {
    const data=await page.evaluate(()=>JSON.parse(localStorage.getItem('skyrelay.progress.v1')))
    assert.equal(Object.keys(data.best).length,0)
    assert.equal(Object.keys(data.trialBest).length,victories)
    assert.equal(data.level,0)
  }
  if(victories!==end-start+1||misses.length) process.exitCode=1
} finally {
  await browser.close()
  await server.close()
}
