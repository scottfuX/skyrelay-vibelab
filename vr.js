import * as T from 'three'
import {label} from './board.js'
import {bestFor,names,profile,skies} from './campaign.js'
import {nextLevel,trialNumber,trials} from './match.js'

export function cockpit(world,board) {
  const panel=label(1584,146,11.7)
  panel.position.set(0,5.72,-1.45)
  world.add(panel)
  function control(id,at,width) {
    const obj=label(300,128,width)
    obj.position.copy(at)
    obj.userData.id=id
    obj.visible=false
    world.add(obj)
    return obj
  }
  const buttons=['map','pause','bless','reset','sound','next'].map((id,i)=>
    control(id,new T.Vector3((i-2)*1.79,-.8,6.45),1.59))
  // A curved selection board stays in the same reference space as the islands.
  const atlas=names.map((name,i)=>{
    const trial=trialNumber(i)
    const column=trial ? trial-(trials.length+1)/2 : i%6-2.5, row=trial?4:Math.floor(i/6)
    const obj=control(`level${i}`,new T.Vector3(column*2.06,3.54-row*1.3,.44+column*column*.14),1.84)
    return obj
  })
  const close=control('map',new T.Vector3(2.5*2.06,3.54-3*1.3,1.315),1.84)
  const port=control('harbor',new T.Vector3(2.5*2.06,3.54-4*1.3,1.315),1.84)
  const sky=control('sky',new T.Vector3(-2.5*2.06,3.54-4*1.3,1.315),1.84)
  const atlasTargets=[...atlas,close,port,sky]
  let open=false
  function toggle(value=!open) {
    open=value
    board.visible=!open
  }
  function draw({xr,game,hover,paused,sound,title,detail,gripHint,casting,skyMode}) {
    panel.visible=xr
    const power=game.trial && game.state!=='won' && game.state!=='lost'
    buttons.forEach((b,i)=>{
      b.visible=!!(xr && !open && (b.userData.id!=='bless' || power))
      b.position.x=power?(i-2.5)*1.67:((i>2?i-1:i)-2)*1.79
    })
    for(const b of atlasTargets) b.visible=xr&&open
    sky.visible=sky.visible && !!game.harbor
    if(!xr) return
    if(open) {
      const match=atlas.findIndex(o=>o.userData.id===hover)
      const best=bestFor(match)
      const text=hover==='sky'?'切换风汐港天色 · 昼夜随战局变化':hover==='harbor'?'风汐港  ·  七岛自由战':match<0?`云海航图  ·  已通关 ${Object.keys(profile.best).length} / 22`:
        `${names[match]}  ·  ${best?`最佳 ${best} 秒`:match===0?'七岛自由战':'选择进入本关'}`
      panel.paint(text,'#152e47','#ffd47e',74)
      atlas.forEach((b,i)=>{
        const trial=trialNumber(i)
        const here=!game.harbor && game.level===i
        const fill=here?'#96551c':bestFor(i)?'#13544b':trial?'#085969':'#152e47'
        const border=b.userData.id===hover?'#ffff70':here?'#ffcf50':'#fff0d4'
        b.paint(trial?`巨人 ${trial}`:i?`${i} ${names[i]}`:names[i],fill,border,54)
      })
      close.paint('返回','#7c3e2d',hover==='map'?'#ffff70':'#ffd47e',58)
      port.paint('风汐港',game.harbor?'#96551c':'#125674',hover==='harbor'?'#ffff70':game.harbor?'#ffcf50':'#fff0d4',54)
      if(sky.visible) sky.paint(`天色 ${skies[skyMode]}`,'#164e73',hover==='sky'?'#ffff70':'#fff0d4',48)
      return
    }
    const next=nextLevel(game.level)
    const captions=['选关',paused?'继续':'暂停',casting?'取消':`赐福 ${game.charges}`,
      '重开',sound?'静音':'开声音',!next?'自由战':'下一关']
    const powerHint=game.lanterns.every(t=>t.lit)?'本局赐福已用尽':'点亮星灯获得赐福'
    const help=[
      game.harbor?'自由战 · 风汐港 · 打开航图':`${game.trial?'巨人试炼':`第 ${game.level || '∞'} 关`} · ${names[game.level]} · 打开航图`,
      paused?'继续游戏':'暂停游戏 · 双侧握可抓取沙盘',
      paused?'继续游戏后可使用赐福':casting?'取消星辉赐福':game.charges?'选赐福后点按或触碰蓝塔':powerHint,
      '重新开始当前关卡',
      sound?'关闭声音':'开启声音',
      `切换至 ${names[next]}`
    ]
    const hoverIndex=buttons.findIndex(o=>hover===o.userData.id)
    const text=hoverIndex<0?`${title} · ${detail}`:help[hoverIndex]
    panel.paint(gripHint||text,gripHint?'#0a5056':'#152e47',gripHint?'#78fce0':'#ffd47e',70)
    buttons.forEach((b,i)=>{
      const ready=b.userData.id==='bless' && game.charges
      b.paint(captions[i],ready?(casting?'#996012':'#086460'):hoverIndex===i?'#2b5b7c':'#152e47',
        hoverIndex===i?'#ffc541':ready?'#7bffeb':'#fff0d4',66)
    })
  }
  return {draw,toggle,buttons,atlasTargets,get open(){return open}}
}

export function handInputs(renderer,scene,ray,choose,hit,grab,parts,touching) {
  let drag=null,primary=null
  function cancel() {
    drag=primary=null
    grab.cancel()
    for(const hand of hands) {
      hand.contact=null
      hand.waitForExit=true
    }
  }
  function pulse(event,strength) {
    const motor=event.data?.gamepad?.hapticActuators?.[0]
    motor?.pulse?.(strength,32)?.catch(()=>{})
  }
  const hands=[0,1].map(i=>{
    const ctl=renderer.xr.getController(i)
    const glove=parts.GiantGlove.clone()
    glove.material=glove.material.clone()
    glove.material.transparent=true
    glove.visible=false
    glove.scale.set(.79,.79,1)
    ctl.add(glove)
    ctl.addEventListener('connected',e=>{
      glove.scale.x=e.data.handedness==='left'?-.79:.79
    })
    const beam=new T.Line(new T.BufferGeometry().setFromPoints([new T.Vector3(),new T.Vector3(0,0,-1)]),
      new T.LineBasicMaterial({color:0xffdc62,transparent:true}))
    const tip=new T.Mesh(new T.SphereGeometry(.006,8,6),new T.MeshBasicMaterial({color:0xffea77,depthTest:false}))
    tip.renderOrder=5
    ctl.add(beam,tip)
    scene.add(ctl)
    function point() {
      ctl.updateMatrixWorld()
      ray.setFromXRController(ctl)
      return hit()
    }
    ctl.addEventListener('selectstart',event=>{
      if(drag || grab.held) return
      primary=ctl
      const start=point()?.object.userData.id??null
      // The first press selects a source. A second press or a drag commits the same order.
      const picked=typeof start==='number' && choose(start,true)
      // A press on an exhausted tower must not turn into an order on release.
      if(picked===null) return
      if(picked) pulse(event,.16)
      drag={ctl,start,picked}
    })
    ctl.addEventListener('selectend',event=>{
      if(drag?.ctl!==ctl) return
      const end=point()?.object.userData.id??null
      const {start,picked}=drag
      drag=null
      if(typeof start==='string') {
        if(start===end && choose(end)) pulse(event,.18)
      } else if(typeof end!=='string' && (!picked || end!==start)) {
        if(choose(end)) pulse(event,.33)
      }
    })
    ctl.addEventListener('disconnected',cancel)
    ctl.addEventListener('squeezestart',event=>{
      grab.press(i)
      if(!grab.held) return
      drag=null
      choose(null)
      for(const hand of hands) hand.waitForExit=true
      if(grab.paired) pulse(event,.24)
    })
    ctl.addEventListener('squeeze',()=>grab.squeeze(i))
    ctl.addEventListener('squeezeend',()=>grab.release(i))
    return {ctl,beam,tip,point,glove,contact:null,dwell:0,direction:new T.Quaternion()}
  })
  const finger=new T.Vector3()
  const cord=new T.BufferAttribute(new Float32Array(17*3),3).setUsage(T.DynamicDrawUsage)
  const guide=new T.Line(new T.BufferGeometry().setAttribute('position',cord),
    new T.LineBasicMaterial({color:0x75ffdf,transparent:true,opacity:.9}))
  guide.frustumCulled=false
  guide.visible=false
  const handle=new T.Mesh(new T.OctahedronGeometry(.014),new T.MeshBasicMaterial({color:0x8cffe1}))
  const ends=[handle,handle.clone()]
  const gem=new T.Mesh(new T.OctahedronGeometry(.017),new T.MeshBasicMaterial({color:0xffdf81}))
  gem.scale.y=1.5
  guide.add(...ends,gem)
  scene.add(guide)
  function drawCord() {
    for(let n=0;n<cord.count;n++) {
      const t=n/(cord.count-1)
      finger.lerpVectors(ends[0].position,ends[1].position,t)
      finger.y-=.3*t*(1-t)
      if(n===8) gem.position.copy(finger)
      cord.setXYZ(n,finger.x,finger.y,finger.z)
    }
    cord.needsUpdate=true
  }
  let wasCasting=false
  function aim(giant,dt,casting) {
    let hover=null
    if(wasCasting!==casting) {
      // A finger already touching a tower when the mode changes isn't a new cast.
      for(const hand of hands) {
        hand.waitForExit=true
        hand.beam.material.color.set(casting?0x61ffdb:0xffdc62)
        hand.tip.material.color.set(casting?0x61ffdb:0xffea77)
        hand.tip.scale.setScalar(casting?1.6:1)
      }
      wasCasting=casting
    }
    guide.visible=grab.moving && hands.every(hand=>hand.ctl.visible)
    for(const [i,hand] of hands.entries()) {
      const {ctl,beam,tip,point,glove}=hand
      glove.visible=!!giant
      glove.geometry=grab.holding(i)?parts.GiantFist.geometry:parts.GiantGlove.geometry
      if(!ctl.visible) {
        hand.contact=null
        continue
      }
      const active=!grab.held && (!drag || drag.ctl===ctl)
      beam.visible=!grab.held
      if(guide.visible) {
        ctl.localToWorld(ends[i].position.set(0,-.03,-.124))
      }
      const pick=active && point()
      if(active && ctl.quaternion.angleTo(hand.direction)>.035) {
        primary=ctl
        hand.direction.copy(ctl.quaternion)
      }
      const id=pick?.object?.userData.id
      const button=typeof id==='string' && id!=='ridge'
      glove.material.opacity=T.MathUtils.damp(glove.material.opacity,button ? .16 : active||grab.held ? 1 : .32,24,dt)
      glove.material.depthWrite=glove.material.opacity>.9
      // A brief direct touch can light a nearby lantern. The normal trigger works seated.
      const contact=giant && !drag && !grab.held?touching(ctl.localToWorld(finger.set(0,0,-.162))):null
      if(!grab.held && contact===null) hand.waitForExit=false
      if(contact!==hand.contact) hand.dwell=0
      hand.contact=contact
      if(contact!==null && !hand.waitForExit) {
        hand.dwell+=dt
        if(hand.dwell>=.24 && choose(contact)) hand.waitForExit=true
      }
      beam.scale.z=pick?pick.distance:1.08
      beam.material.opacity=pick ? .85 : active ? .32 : .08
      tip.visible=!!pick
      if(pick) {
        tip.position.z=-pick.distance
        if(hover===null || primary===ctl) hover=id
      }
    }
    if(guide.visible) drawCord()
    return hover
  }
  aim.cancel=cancel
  renderer.xr.addEventListener('sessionend',()=>{
    cancel()
    guide.visible=false
  })
  return aim
}
