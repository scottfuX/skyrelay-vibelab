import * as T from 'three'
import {canDispatch,Match,nextLevel} from './match.js'
import {colors,loadModels,loadOverride,sky} from './art.js'
import {makeBoard} from './board.js'
import {atlas,chapterFor,clock,hint,initialMap,obstruction,profile,record,save,showReport,skies} from './campaign.js'
import {soundscape,sparks} from './effects.js'
import {tabletop} from './view.js'
import {cockpit,handInputs} from './vr.js'

const $ = s => document.querySelector(s)
const renderer = new T.WebGLRenderer({antialias:true})
renderer.xr.enabled = true
renderer.xr.setReferenceSpaceType('local')
renderer.setPixelRatio(Math.min(devicePixelRatio,2))
renderer.shadowMap.enabled=true
renderer.shadowMap.type=T.PCFShadowMap
document.body.append(renderer.domElement)
const scene = new T.Scene(), camera = new T.PerspectiveCamera(43,1,.025,180)
const world = new T.Group()
scene.add(world)
const board=new T.Group()
const backdrop=new T.Group()
world.add(backdrop,board)
const drift=sky(backdrop)
const models=import.meta.glob('./models/{neutral,blue,red}.glb',{query:'?url',import:'default',eager:true})
const [parts,overrides]=await Promise.all([
  loadModels(),Promise.all(['neutral','blue','red'].map(async name=>{
    const url=models[`./models/${name}.glb`]
    if(url) return loadOverride(url).catch(console.warn)
  }))
])
const effects=sparks(board)
const sound=soundscape(profile.sound,board,drift.whale)
const toggleSound=()=>{
  sound.toggle()
  profile.sound=sound.enabled
  save()
}
window.addEventListener('pointerdown',sound.unlock)
window.addEventListener('pointerup',sound.unlock)
const query=new URLSearchParams(location.search)
let skyMode=Object.hasOwn(skies,query.get('sky'))?query.get('sky'):'auto'
const menu=atlas(start,toggleSound,setSky)
const vr=cockpit(world,board)
let game,stage,targets,marks,selected=null,hover=null,paused=false,casting=false,notice='',until=0
let last=0,time=0,press,exhausted=null,reportAt=0
const view=tabletop(renderer,camera,world,board,backdrop,scene,()=>{
  // A newly captured island can be inspected before its first order is ready.
  const battle=game.flights.findLast(f=>f.side===1 && game.towers[f.to].owner!==1)
  const home=game.harbor??game.towers.find(t=>t.owner===1)
  const focus=exhausted?game.towers.indexOf(exhausted):battle?.to??game.towers.indexOf(home)
  return stage.towers[selected??Math.max(0,focus)]
})
function start(level,harbor=false) {
  stage?.dispose()
  effects.clear()
  vr.toggle(false)
  selected=hover=press=null
  exhausted=null
  paused=false
  casting=false
  notice=''
  until=0
  reportAt=0
  game=new Match(level)
  if(!level && harbor) game.harbor=game.towers[5]
  drift.change(chapterFor(level),level)
  stage=makeBoard(board,game,parts,overrides)
  marks=game.towers.map(()=>document.createElement('i'))
  updateMarks()
  targets=[...stage.targets,...vr.buttons]
  if(!game.trial && !game.harbor) {
    profile.level=level
    save()
  }
  menu.refresh(level,!!game.harbor,skyMode)
  const url=new URL(location.href)
  url.searchParams.delete('level')
  url.searchParams.delete('trial')
  url.searchParams.delete('harbor')
  url.searchParams.delete('sky')
  if(view.watching || !game.harbor && url.searchParams.get('view')==='whale') url.searchParams.delete('view')
  if(game.harbor && skyMode!=='auto') url.searchParams.set('sky',skyMode)
  if(game.harbor) url.searchParams.set('harbor','1')
  else if(game.trial) url.searchParams.set('trial',game.trial)
  else if(level) url.searchParams.set('level',level)
  history.replaceState(null,'',url)
  view.reset(level)
  showReport(game,null)
  draw()
  world.updateMatrixWorld(true)
}
function setSky(mode) {
  if(!game.harbor) return
  skyMode=mode
  const url=new URL(location.href)
  if(mode==='auto') url.searchParams.delete('sky')
  else url.searchParams.set('sky',mode)
  history.replaceState(null,'',url)
  menu.refresh(game.level,true,skyMode)
}
function updateMarks() {
  $('#marks').replaceChildren(...marks.filter((_,i)=>!game.towers[i].hidden))
}
const finished=()=>game.state==='won'||game.state==='lost'
function choose(id,selectOnly=false) {
  if(selectOnly && (selected!==null || casting)) return false
  if(id==='map') {
    casting=false
    return vr.toggle()
  }
  if(vr.open) {
    if(id==='sky') {
      const modes=Object.keys(skies)
      return setSky(modes[(modes.indexOf(skyMode)+1)%modes.length])
    }
    if(id==='harbor') return game.harbor?vr.toggle(false):start(0,true)
    if(typeof id==='string' && id.startsWith('level')) {
      const index=Number(id.slice(5))
      if(index!==game.level || game.harbor) start(index)
      else vr.toggle(false)
    }
    return
  }
  if(id==='reset') return start(game.level,!!game.harbor)
  if(id==='sound') return toggleSound()
  if(id==='next') return start(nextLevel(game.level))
  if(id==='pause' && !finished()) {
    casting=false
    paused=!paused
    showReport(game,paused?'paused':null)
    return
  }
  if(paused||finished()) return
  until=0
  exhausted=null
  if(id==='bless') {
    if(!game.charges) {
      notice=game.lanterns.every(t=>t.lit)?'本局赐福已用尽':'点亮一盏星灯，获得一次赐福'
      until=time+1.8
      return
    }
    selected=null
    casting=!casting
    sound.play('select')
    return true
  }
  if(casting) {
    if(id===null) casting=false
    else if(game.bless(id)) {
      casting=false
      notice='赐福生效，增兵速度翻倍'
      until=time+1.5
      return true
    } else {
      notice='请选择尚未获得赐福的蓝塔'
      until=time+1.5
      sound.play('blocked')
    }
    return
  }
  if(id==='ridge') {
    notice='山脊挡住了视线，转动沙盘再试'
    until=time+1.6
    return
  }
  if(selected===null && game.light(id)) {
    updateMarks()
    notice='雾区苏醒，获得 1 次星辉赐福'
    until=time+1.5
    return true
  }
  if(selected!==null && id!==null && id!==selected) {
    const route=game.preview(selected,id)
    if(route?.blocked) {
      notice=obstruction(route.blocked)
      until=time+1.7
      effects.burst(stage.locations.get(route.blocked),'hit',2)
      sound.play('blocked')
      return
    }
    const sent=game.send(selected,id)
    selected=null
    return sent
  } else if(selected===null && game.towers[id]?.owner===1) {
    const source=game.towers[id]
    if(canDispatch(source)) {
      selected=id
      sound.play('select')
      return true
    } else if(!source.dispatches) {
      exhausted=source
      sound.play('blocked')
      return null
    } else {
      notice='兵力不足，至少 2 人才能出发'
      until=time+1.7
    }
    return
  }
  selected=null
}
$('#reset').onclick=()=>choose('reset')
function watchWhale() {
  if(!game.harbor || game.state!=='ready' || paused || renderer.xr.isPresenting) return
  selected=hover=press=null
  view.watch()
  drift.call(time)
}
$('#watch').onclick=watchWhale
$('#power').onclick=()=>choose('bless')
$('#map').addEventListener('click',()=>{casting=false})
$('#pause').onclick=()=>choose('pause')
$('#toMap').onclick=()=>$('#map').click()
$('#again').onclick=()=>choose('reset')
$('#continue').onclick=()=>choose(paused?'pause':game.state==='won'?'next':'reset')
document.addEventListener('keydown',event=>{
  if(renderer.xr.isPresenting || event.repeat || document.querySelector('dialog[open]')) return
  if(event.code==='KeyP') choose('pause')
  if(event.code==='KeyB' && !event.ctrlKey && !event.metaKey && game.trial) choose('bless')
  if(event.code==='Escape') {
    casting=false
    if(paused) choose('pause')
    else selected=null
  }
})
function settle() {
  casting=false
  selected=null
  notice=record(game)
  menu.refresh()
  sound.play(game.state)
  if(game.state==='won') effects.burst(new T.Vector3(),'won',1)
  // Leave the final flag and victory wave visible before covering the table.
  reportAt=time+1.2
}
function set(selector,value) {
  const node=$(selector)
  if(node.textContent!==String(value)) node.textContent=value
}
function draw() {
  const xr=renderer.xr.isPresenting
  const lamps=drift.update(time,camera,xr,game.time,game.harbor?skyMode:'',view.watching)
  if(selected!==null && !canDispatch(game.towers[selected])) selected=null
  if(exhausted && (exhausted.owner!==1 || exhausted.dispatches)) exhausted=null
  stage.draw({time,selected,hover,camera,xr,casting,lamps})
  $('#watch').hidden=xr || !game.harbor || game.state!=='ready' || selected!==null || paused
  if($('#score').hidden!==view.watching) {
    $('#score').hidden=view.watching
    set('#watch span',view.watching?'再看一次':'观鲸')
    const url=new URL(location.href)
    if(view.watching) url.searchParams.set('view','whale')
    else url.searchParams.delete('view')
    history.replaceState(null,'',url)
  }
  if(view.watching) for(const t of stage.towers) t.badge.visible=t.ring.visible=false
  let player=0,enemy=0
  game.towers.forEach(({owner,hidden},i)=>{
    if(hidden) return
    if(owner===1) player++
    if(owner>1) enemy++
    if(marks[i].team!==owner) {
      marks[i].team=owner
      marks[i].style.background=colors[owner]
    }
  })
  set('#score b',player)
  set('#score b:last-of-type',enemy)
  $('#timer').hidden=game.state==='ready'
  set('#timer',clock(game.time))
  const power=$('#power')
  power.hidden=!game.trial || paused || finished()
  if(!power.hidden) {
    power.disabled=!game.charges
    if(power.ariaPressed!==String(casting)) power.ariaPressed=String(casting)
    set('#power span',casting?'取消赐福':'星辉赐福')
    set('#power small',casting?'选择蓝塔':game.charges?'可施放':game.lanterns.every(t=>t.lit)?'已用尽':'点灯蓄能')
    set('#power em',game.charges)
  }
  const cooldown=exhausted && (hover===null || game.towers[hover]===exhausted)?
    `派兵准备中 · ${Math.ceil(exhausted.recharge)} 秒后可出发`:''
  const message=finished()||until>time?notice:cooldown
  const [title,detail]=view.watching?['风汐港 · 观鲸','点击「全景」返回沙盘']:hint(game,selected,hover,paused,message,xr,casting)
  set('footer strong',title)
  set('footer span',detail)
  const pauseButton=$('#pause')
  if(pauseButton.ariaPressed!==String(paused)) pauseButton.ariaPressed=String(paused)
  vr.draw({xr,game,hover,paused,sound:sound.enabled,title,detail,gripHint:view.grab.caption(),casting,skyMode})
}
const opening=initialMap(query)
start(opening.level,opening.harbor)
if(query.get('view')==='town') view.inspect(false)
if(query.get('view')==='whale') watchWhale()

const ray=new T.Raycaster()
// Controller rays, unlike screen rays, don't set the camera needed by Sprite.raycast.
ray.camera=camera
function hit() {
  if(vr.open) return ray.intersectObjects(vr.atlasTargets,false)[0]
  // A projected count is a deliberate target, even behind a nearby island's broad hit cylinder.
  const pick=ray.intersectObjects(stage.badges.filter(t=>t.visible),false)[0] ??
    ray.intersectObjects(targets.filter(t=>t.visible),false)[0]
  if(!stage.peaks.length || typeof pick?.object.userData.id==='string') return pick
  const ridge=ray.intersectObjects(stage.peaks,false)[0]
  return ridge && (!pick || ridge.distance<pick.distance)?ridge:pick
}
const canvas=renderer.domElement
function pointer(e) {
  if(renderer.xr.isPresenting || view.watching) return
  if(e.type==='pointerdown') {
    press=e.isPrimary && e.button===0 ? e : null
    return
  }
  if(press && Math.hypot(e.clientX-press.clientX,e.clientY-press.clientY)>6) press=null
  if(e.type==='pointermove' && e.buttons) {
    hover=null
    return
  }
  camera.updateMatrixWorld()
  ray.setFromCamera(new T.Vector2(e.clientX/innerWidth*2-1,1-e.clientY/innerHeight*2),camera)
  hover=hit()?.object.userData.id??null
  canvas.style.cursor=hover===null?'grab':'pointer'
  if(e.type==='pointerup') {
    if(press?.pointerId===e.pointerId) choose(hover)
    press=null
  }
}
for(const event of ['pointermove','pointerdown','pointerup']) canvas.addEventListener(event,pointer)
canvas.onpointercancel=()=>{press=null}
canvas.onpointerleave=()=>{hover=null}

const crystalPosition=new T.Vector3()
function touching(tip) {
  if(vr.open || paused || selected!==null) return null
  if(casting) {
    const id=stage.towers.findIndex((t,i)=>{
      if(!game.canBless(i)) return false
      return t.box.localToWorld(crystalPosition.set(0,.13,0)).distanceTo(tip)<.105
    })
    return id<0?null:id
  }
  const i=stage.towers.findIndex((t,id)=>game.canLight(id) && t.crystal &&
    t.crystal.getWorldPosition(crystalPosition).distanceTo(tip)<.095)
  return i<0?null:i
}
const aim=handInputs(renderer,scene,ray,choose,hit,view.grab,parts,touching)
renderer.xr.addEventListener('sessionstart',()=>{
  if(game.harbor && game.state==='ready') drift.call(time)
  hover=null
  casting=false
  press=null
  const session=renderer.xr.getSession()
  session.addEventListener('visibilitychange',()=>{
    if(session.visibilityState!=='visible') {
      aim.cancel()
      sound.quiet()
    }
    if(session.visibilityState!=='visible' && game.state==='playing' && !paused) {
      vr.toggle(false)
      selected=null
      choose('pause')
    }
  })
})
renderer.xr.addEventListener('sessionend',()=>{
  vr.toggle(false)
  casting=false
  hover=null
  selected=null
  if(game.state==='playing' && !paused) choose('pause')
})
$('#vr').onclick=async()=>{
  try {
    if(!navigator.xr) throw new Error('WebXR 不可用')
    const session=await navigator.xr.requestSession('immersive-vr')
    await renderer.xr.setSession(session)
  } catch(e) {
    $('#vrHelp p').textContent=e.name==='NotAllowedError'?
      '请允许浏览器进入沉浸模式，再点「进入 VR」。':
      '请用头显浏览器通过 HTTPS 或 USB 转发的 localhost 打开本页，再点「进入 VR」。电脑和手机可以直接玩。'
    $('#vrHelp').showModal()
  }
}
document.addEventListener('visibilitychange',()=>{
  if(document.hidden) sound.quiet()
  if(document.hidden && !renderer.xr.isPresenting && game.state==='playing' && !paused) choose('pause')
})
const played=new Set()
renderer.setAnimationLoop((now,frame)=>{
  const dt=T.MathUtils.clamp((now-last)/1000,0,.1)
  last=now
  view.update(dt,frame)
  if(frame) hover=aim(game.trial && !vr.open,dt,casting)
  const hidden=frame ? frame.session.visibilityState!=='visible' : document.hidden
  const running=!hidden && !paused && !view.grab.paired && !vr.open && !menu.dialog.open && !$('#vrHelp').open
  if(running) {
    time+=dt
    const playing=game.state==='playing'
    game.tick(dt)
    played.clear()
    for(const event of game.events) {
      effects.burst(stage.locations.get(event.at)??event.at,event.type,event.side)
      stage.feedback(event,time)
      if(!played.has(event.type) && (event.side===1 || event.type!=='send')) {
        sound.play(event.type)
        played.add(event.type)
      }
    }
    game.events.length=0
    if(playing && finished()) settle()
    if(reportAt && time>=reportAt) {
      showReport(game,game.state,notice)
      reportAt=0
    }
    effects.update(dt)
  }
  draw()
  if(running && !finished()) sound.listen(time,drift.air,camera,stage.towers,view.watching)
  else sound.quiet()
  renderer.render(scene,camera)
})
