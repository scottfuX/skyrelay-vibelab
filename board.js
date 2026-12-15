import * as T from 'three'
import {building,colors,factions,fills,island,radius} from './art.js'
import {battleArt,paintForces} from './battleArt.js'
import {combat} from './combat.js'
import {distance,flightPoint} from './routes.js'
import {dispatch,rank} from './match.js'
import {towns} from './towns.js'
import {veil} from './veil.js'
import {windport} from './windport.js'
import {wonders} from './wonders.js'

function orderMeter(ctx,w,h,stock) {
  const gap=8, span=w*.58
  const slot=(span-gap*(dispatch.limit-1))/dispatch.limit
  for(let i=0;i<dispatch.limit;i++) {
    const x=(w-span)/2+i*(slot+gap),y=h*.71
    ctx.fillStyle='#0b2038'
    ctx.beginPath()
    ctx.roundRect(x-2,y-2,slot+4,20,7)
    ctx.fill()
    const fill=Math.min(1,stock-i)
    if(fill<=0) continue
    ctx.fillStyle=fill===1?'#ffda72':'#70f3ec'
    ctx.beginPath()
    ctx.roundRect(x,y,slot*fill,16,5)
    ctx.fill()
  }
}

export function label(w,h,width) {
  const canvas=document.createElement('canvas')
  canvas.width=w
  canvas.height=h
  const ctx=canvas.getContext('2d')
  const map=new T.CanvasTexture(canvas)
  map.colorSpace=T.SRGBColorSpace
  const sprite=new T.Sprite(new T.SpriteMaterial({map,depthWrite:false}))
  sprite.scale.set(width,width*h/w,1)
  sprite.forces=(forces,progress,attack=false)=>{
    const phase=Math.max(0,Math.floor(progress*32))
    const key=`fight:${forces}:${phase}`
    if(sprite.key===key) return
    sprite.key=key
    paintForces(canvas,map,forces,phase/32,attack)
  }
  sprite.paint=(text,fill,border,font,level=0,stock=-1)=>{
    const key=`${text}${fill}${border}${level}:${stock}`
    if(sprite.key===key) return
    sprite.key=key
    ctx.clearRect(0,0,w,h)
    ctx.beginPath()
    ctx.roundRect(7,7,w-14,h-14,h/2)
    ctx.fillStyle=fill
    ctx.fill()
    const sheen=ctx.createLinearGradient(0,0,0,h)
    sheen.addColorStop(0,'#ffffff38')
    sheen.addColorStop(.5,'#ffffff00')
    sheen.addColorStop(1,'#021c3b42')
    ctx.fillStyle=sheen
    ctx.fill()
    ctx.lineWidth=8
    ctx.strokeStyle=border
    ctx.stroke()
    ctx.textAlign='center'
    ctx.textBaseline='middle'
    ctx.fillStyle='#fffbed'
    ctx.font=`bold ${font}px sans-serif`
    ctx.fillText(text,w/2+(level?6:0),h*(stock>=0 ? .43 : .52),w-(level?65:32))
    ctx.fillStyle='#ffda72'
    for(let j=0;j<level;j++) {
      ctx.beginPath()
      ctx.arc(28,h*.46+17*(j-(level-1)/2),5.4,0,Math.PI*2)
      ctx.fill()
    }
    if(stock>=0) orderMeter(ctx,w,h,stock)
    map.needsUpdate=true
  }
  sprite.release=()=>{
    map.dispose()
    sprite.material.dispose()
  }
  return sprite
}

function layout(game) {
  const {x,z,scale}=game.field
  const point=(t,y)=>new T.Vector3((t.x-x)*scale,y,(t.z-z)*scale)
  function size(t,i) {
    if(!game.level) return radius[i]
    const space=Math.min(...game.towers.filter(b=>b!==t).map(b=>distance(b,t)))
    const limit=Math.min(...game.obstacles.map(o=>distance(o,t)))
    return T.MathUtils.clamp(Math.min(space*.36,limit*.78,2.95)*scale,.69,game.towers.length<5?1.42:1.14)
  }
  return {point,size,scale}
}

const circle=new T.TorusGeometry(1,.039,6,64)
const cylinder=new T.CylinderGeometry(.66,1,1,12)
const clear=new T.MeshBasicMaterial({visible:false})
const sharedIslands=new Map()
function landMesh(r) {
  // Reuse a small set of terrain meshes throughout the 22 maps.
  const template=r>=1.35?1.47:r>=1?1.1:.95
  if(!sharedIslands.has(template)) sharedIslands.set(template,island(template))
  const land=sharedIslands.get(template).clone()
  land.scale.setScalar(r/template)
  return land
}

export function makeBoard(parent,game,parts,overrides) {
  const root=new T.Group()
  parent.add(root)
  const {point,size,scale}=layout(game)
  const targets=[], badges=[],labels=[],locations=new Map()
  function text(w,h,width) {
    const sprite=label(w,h,width)
    root.add(sprite)
    labels.push(sprite)
    return sprite
  }
  const towers=game.towers.map((tower,i)=>{
    const isPort=tower===game.harbor
    const r=isPort?1.52:size(tower,i)
    const land=isPort?new T.Group():landMesh(r)
    const port=isPort?windport(land,game,parts,r):null
    land.position.copy(game.field.islands[i])
    locations.set(tower,land.position)
    const box=new T.Mesh(cylinder,clear)
    box.scale.set(r,r*2.42,r)
    box.position.copy(land.position)
    box.position.y+=r*.55
    if(port) box.scale.set(r*1.07,r*1.65,r*.76)
    const badge=text(186,128,1.08)
    badges.push(badge)
    badge.position.copy(land.position)
    const warning=text(184,80,.93)
    warning.position.copy(badge.position)
    // Both sprites share an anchor so that tilting the board never stacks their text.
    warning.center.y=1.93
    for(const obj of [box,badge,warning,...(port?.hits??[])]) {
      obj.userData.id=i
      targets.push(obj)
    }
    const ring=new T.Mesh(circle,new T.MeshBasicMaterial())
    ring.rotation.x=Math.PI/2
    ring.position.copy(land.position)
    ring.position.y+=.027
    root.add(land,box,ring)
    return {land,box,badge,warning,ring,r,port,variants:[]}
  })
  const villages=towns(root,game,towers,parts)
  const battles=battleArt(root,game,towers,text)
  const fog=game.trial?veil(root,game,towers):null
  const magic=game.trial || game.towers.some(t=>t.elevation>0)?wonders(root,game,towers):null
  const peaks=game.obstacles.filter(o=>o.kind==='ridge').map(item=>{
    const model=parts.Peak.clone()
    const base=item.summit===undefined?0:-1
    // Only the giant trials use full-height peaks to hide targets from the starting pose.
    const top=item.summit??(game.trial?3.58:1.5)
    model.position.copy(point(item,base))
    model.scale.set(scale*1.78,(top-base)/3.58,scale*1.78)
    model.userData.id='ridge'
    locations.set(item,model.position)
    root.add(model)
    return model
  })
  const batches=[]
  for(const [kind,name] of Object.entries({crate:'Crate',wall:'Wall',trap:'Trap'})) {
    const instances=game.obstacles.filter(o=>o.kind===kind).map(item=>{
      const pos=point(item,.015)
      locations.set(item,pos)
      const hp=kind==='wall'?text(149,104,.74):null
      if(hp) hp.position.copy(pos)
      return {item,pos,hp,initial:item.hp}
    })
    if(!instances.length) continue
    const mesh=new T.InstancedMesh(parts[name].geometry,parts[name].material,instances.length)
    mesh.castShadow=true
    mesh.frustumCulled=false
    mesh.instanceMatrix.setUsage(T.DynamicDrawUsage)
    batches.push({mesh,instances,kind})
    root.add(mesh)
  }
  const fleets=new Map()
  const pose=new T.Object3D()
  const projected=new T.Vector3()
  const popups=[]
  function feedback(event,time) {
    const {type,at,units,side}=event
    if(type==='send'||type==='light'||type==='clash'||type==='siege') return
    const air=type==='breakout'
    const obstacle=type==='wall'||type==='trap'
    const near=popups.find(p=>p.object===at)
    const popup=near??popups.find(p=>!p.sprite.visible)??{sprite:text(208,96,1)}
    if(!popups.includes(popup)) popups.push(popup)
    const caption=air?(units?`余 ${units}`:'相抵'):type==='bless'?`赐福 +${units}`:
      obstacle?`-${units}`:type==='upgrade'?`Lv ${units}`:type==='capture'?'占领':
      type==='hit'?(units?`守住 ${units}`:'抵挡'):`+${units}`
    popup.sprite.paint(caption,obstacle?'#88321d':fills[side],'#ffdf8f',60)
    popup.sprite.position.copy(air?at:locations.get(at))
    popup.sprite.visible=true
    popup.sprite.renderOrder=1
    popup.object=at
    popup.badge=air||obstacle?null:towers[game.towers.indexOf(at)].badge
    popup.y=air?at.y+.85:popup.sprite.position.y+.65
    popup.start=time
  }
  function moveFleets(time) {
    for(const [flight,mesh] of fleets) {
      if(game.flights.includes(flight)) continue
      root.remove(mesh)
      mesh.dispose()
      fleets.delete(flight)
    }
    for(const f of game.flights) {
      if(!fleets.has(f)) {
        const model=parts[factions[f.side]+(f.factory?'Glider':'Courier')]
        const mesh=new T.InstancedMesh(model.geometry,model.material,f.factory?3:Math.min(7,f.units))
        mesh.frustumCulled=false
        mesh.instanceMatrix.setUsage(T.DynamicDrawUsage)
        root.add(mesh)
        fleets.set(f,mesh)
      }
      const mesh=fleets.get(f)
      mesh.count=f.factory?Math.min(3,Math.ceil(f.units/5)):Math.min(7,f.units)
      const a=towers[f.from].land.position,b=towers[f.to].land.position
      const yaw=Math.atan2(b.x-a.x,b.z-a.z)
      const target=towers[f.to]
      const approach=!f.clash && f.progress>1-f.margin && (f.arrived || game.towers[f.to].owner!==f.side)
      for(let i=0;i<mesh.count;i++) {
        const row=Math.ceil(i/2)
        const spacing=f.factory ? .28 : game.level ? .145 : .22
        const delay=row*Math.min(.2,spacing/f.duration)
        const p=T.MathUtils.clamp((f.progress-delay)/(1-delay),0,1)
        const spread=row*(i%2?1:-1)*(f.factory ? .57 : game.level ? .205 : .286)*Math.sin(p*Math.PI)
        flightPoint(game,f.from,f.to,p,pose.position)
        pose.position.x+=spread*Math.cos(yaw)
        pose.position.z-=spread*Math.sin(yaw)
        pose.position.y+=.065*Math.sin(time*11+i)
        pose.rotation.set(0,yaw,.14*Math.sin(time*8+i))
        const size=game.level ? .93 : 1.14
        if(f.clash) {
          const phase=1-(f.clash.until-game.time)/combat.clash
          const thrust=Math.sin(phase*Math.PI*3)**2
          const depth=.54+.31*row-thrust*.29
          const dx=(i%2?1:-1)*row*.26
          const blend=T.MathUtils.smoothstep(phase,0,.14)
          const x=f.clash.x-depth*Math.sin(yaw)+dx*Math.cos(yaw)
          const z=f.clash.z-depth*Math.cos(yaw)-dx*Math.sin(yaw)
          pose.position.x+=(x-pose.position.x)*blend
          pose.position.y+=(f.clash.y+.12*Math.sin(phase*18+i)-pose.position.y)*blend
          pose.position.z+=(z-pose.position.z)*blend
          pose.rotation.x=-.3*thrust
          pose.scale.setScalar(size)
        } else if(approach) {
          // Fly into an orbit instead of disappearing inside the keep on arrival.
          const blend=T.MathUtils.smoothstep(f.progress,1-f.margin,1)
          const elapsed=f.arrived?game.time-f.arrived:0
          const beat=Math.sin(elapsed*Math.PI*1.25)**2
          const angle=yaw+Math.PI+elapsed*2.35+(i%2?1:-1)*row*(f.factory ? .89 : .51)
          const radius=target.r*(1.13+.1*row-.3*beat)
          pose.position.x+=(b.x+radius*Math.sin(angle)-pose.position.x)*blend
          pose.position.z+=(b.z+radius*Math.cos(angle)-pose.position.z)*blend
          pose.position.y+=(b.y+target.r*(.7-.28*beat+.09*Math.cos(i+time*6))-pose.position.y)*blend
          pose.rotation.set(.2*beat,angle-Math.PI,.24*Math.cos(i+time*7))
          pose.scale.setScalar(T.MathUtils.lerp(size,Math.min(.78,target.r*(f.factory ? .45 : .61)),blend))
        } else {
          pose.scale.setScalar(Math.min(size,12*p,12*(1-p)))
        }
        pose.updateMatrix()
        mesh.setMatrixAt(i,pose.matrix)
      }
      mesh.instanceMatrix.needsUpdate=true
    }
  }
  const guide=new T.InstancedMesh(new T.SphereGeometry(1,7,5),new T.MeshBasicMaterial(),46)
  guide.frustumCulled=false
  root.add(guide)
  function preview(from,to,time) {
    guide.visible=from!==null && typeof to==='number' && from!==to && !game.towers[to].hidden
    if(!guide.visible) return
    const {blocked,lost,overpass}=game.preview(from,to)
    guide.material.color.set(blocked?0xff4747:lost?0xffaa29:overpass?0x3affff:0xfff58f)
    guide.count=T.MathUtils.clamp(Math.round(towers[from].land.position.distanceTo(towers[to].land.position)*3.4),8,guide.instanceMatrix.count)
    for(let i=0;i<guide.count;i++) {
      const t=(i+(blocked?0:time*2%1))/guide.count
      flightPoint(game,from,to,t,pose.position)
      pose.scale.setScalar(i%4===0 ? .081 : .046)
      pose.updateMatrix()
      guide.setMatrixAt(i,pose.matrix)
    }
    guide.instanceMatrix.needsUpdate=true
  }
  function draw({time,selected,hover,camera,xr,casting,lamps=0}) {
    villages.draw(time,camera,lamps)
    battles.draw(time)
    fog?.draw(time,hover,selected,casting)
    magic?.draw(time,casting)
    for(const p of popups) {
      const t=(time-p.start)/.86
      if(t>=1) {
        p.sprite.visible=false
        p.object=null
        continue
      }
      const rise=1-(1-t)**3
      const width=p.badge?.scale.x??1
      p.sprite.scale.set(width,width*96/208,1)
      if(p.badge) {
        p.sprite.position.copy(p.badge.position)
        const compact=!xr && projected.copy(p.badge.position).project(camera).y>.59
        if(compact) p.sprite.position.addScaledVector(projected.set(1,0,0).applyQuaternion(camera.quaternion),width*(1.09+.29*rise))
        else p.sprite.position.y+=width*(.82+.58*rise)
      } else p.sprite.position.y=p.y+.68*rise
      p.sprite.material.opacity=Math.min(1,(1-t)*2.5)
    }
    game.towers.forEach((tower,i)=>{
      const {owner,units,kind}=tower
      const t=towers[i]
      t.land.visible=t.badge.visible=t.box.visible=!tower.hidden
      if(tower.hidden) {
        t.ring.visible=t.warning.visible=false
        return
      }
      if(t.owner!==owner) {
        if(!t.port) {
          if(t.keep) t.land.remove(t.keep)
          t.variants[owner]??=building(parts,overrides[owner],owner,kind,t.r/t.land.scale.x)
          t.keep=t.variants[owner]
          t.baseScale=t.keep.scale.x
          t.land.add(t.keep)
          t.sails=t.keep.getObjectByName('Sails')??t.keep.getObjectByName('Gear')
          t.crystal=t.keep.getObjectByName('Sunstone')
          t.halo=t.keep.getObjectByName('Halo')
        }
        if(t.owner!=null) t.arrival=time
        t.owner=owner
      }
      if(t.sails) t.sails.rotation.z=time*.82+i
      if(t.crystal && t.halo) {
        t.crystal.position.y=1.36+.082*Math.sin(time*2)
        t.crystal.rotation.y=time*(tower.lit?2.2:1)
        t.halo.rotation.set(.82,time*.68,0,'YXZ')
      }
      const flash=Math.max(0,1-(time-(t.arrival??-1))/.76)
      const siege=tower.siege>0
      const progress=siege?1-(tower.siege-game.time)/combat.siege:0
      const impact=Math.sin(progress*Math.PI*3)**8
      if(t.port) t.port.draw(time,flash,lamps)
      else {
        t.keep.rotation.z=impact*.055*Math.sin(time*41)
        t.keep.scale.y=t.baseScale*(1-.08*impact-.48*flash**3+.13*flash*Math.sin(flash*9))
      }
      if(t.crystal && t.halo) t.crystal.position.y+=.45*Math.sin(flash*Math.PI)
      const blessed=tower.blessedUntil>game.time
      const eligible=casting && game.canBless(i)
      const special=kind!=='tower'
      const opening=game.state==='ready' && owner===1 && selected===null
      t.ring.visible=siege || eligible || blessed || selected===i || hover===i || special || opening || flash>0
      const pulse=selected===i ? .035*Math.sin(5*time) : opening ? .05*(1+Math.sin(3*time)) : 0
      t.ring.scale.setScalar((t.r+.055)*(1+flash*.34+pulse+.06*impact))
      const gold=kind==='beacon'||kind==='lantern'&&!tower.lit
      t.ring.material.color.set(eligible||blessed?'#50ffcc':selected===i?'#ffce23':hover===i?'#ffffff':gold?'#ffd847':tower.lit?'#5bffe4':owner?colors[owner]:'#ffd9ad')
      // Bring the count closer to the flag in close-up without moving XR targets.
      const far=xr?1:T.MathUtils.smoothstep(camera.position.distanceTo(t.land.position)/t.r,5.5,10)
      const nearHeight=t.r*(t.port?1.49:1.71)
      const portrait=!xr && camera.aspect<.78
      const farHeight=t.r*1.54+(portrait && !game.level ? 1.1 : t.port && !xr ? 0 : .6)
      t.badge.position.y=t.land.position.y+T.MathUtils.lerp(nearHeight,farHeight,far)
      if(t.crystal) t.badge.position.y+=.08*t.r*(1-far)
      t.warning.position.y=t.badge.position.y
      if(!xr && projected.copy(t.badge.position).project(camera).y>.79) {
        t.badge.visible=t.warning.visible=false
        return
      }
      const width=xr?1.07:Math.min(camera.aspect<.78?1.24:1.08,camera.position.distanceTo(t.badge.position)*.085)
      t.badge.scale.set(width,width*128/186,1)
      // Quantize the partial slot so that charging never uploads a texture per frame.
      const partial=tower.recharge?Math.floor(20*(1-tower.recharge/dispatch.seconds))/20:0
      const border=siege?'#ffac48':eligible||blessed?'#76ffda':selected===i||gold?'#ffd24f':'#fff4d6'
      t.badge.paint(String(units),fills[owner],border,owner?73:83,game.level&&owner?rank(tower):0,
        owner?tower.dispatches+partial:-1)
      const path=selected!==null?game.preview(selected,i):null
      const lantern=kind==='lantern' && !tower.lit && !path?.blocked && !path?.lost
      t.warning.visible=!!(siege || eligible || blessed || lantern || path?.blocked || path?.lost || path?.overpass)
      if(t.warning.visible) {
        const size=(!xr && camera.aspect<.78?1.03:.92)*width
        t.warning.scale.set(size,size*80/184,1)
        if(eligible) t.warning.paint('赐福','#08604c','#8effd2',54)
        else if(path?.blocked || path?.lost) {
          t.warning.paint(path.blocked?'阻断':`损 ${path.lost}`,path.blocked?'#532633':'#963c19','#ffce8c',56)
        } else if(siege) t.warning.forces(t.assault,progress,true)
        else if(path?.overpass) t.warning.paint('越峰','#155b80','#78ffff',54)
        else if(lantern) {
          const ready=game.canLight(i) && selected===null
          t.warning.paint(ready?'点亮':'星灯',ready?'#a85a04':'#086769','#ffe482',53)
        } else t.warning.paint(`双倍 ${Math.ceil(tower.blessedUntil-game.time)}s`,'#075649','#83ffdb',48)
      }
    })
    const route=selected!==null && typeof hover==='number'?game.routes[selected][hover]:null
    for(const {mesh,instances,kind} of batches) {
      let count=0
      for(const {item,pos,hp,initial} of instances) {
        if(hp) hp.visible=!item.hidden && item.hp>0
        if(item.hidden || item.hp===0) continue
        pose.position.copy(pos)
        pose.rotation.set(0,item.angle*Math.PI/180,0)
        const highlight=route?.blocked===item || (!route?.blocked && route?.hits.some(h=>h.object===item))
        pose.scale.setScalar(scale*(highlight?1.16+.06*Math.sin(time*7):1))
        if(hp) {
          pose.scale.y*=.44+.56*item.hp/initial
          hp.position.y=2*pose.scale.y+.29
          hp.paint(String(item.hp),'#703016',highlight?'#fff4be':'#ffdb88',67)
        } else if(kind==='trap') {
          pose.position.y=.135+.046*Math.sin(time*2.6+count)
          pose.rotation.y=time*.8+count
        }
        pose.updateMatrix()
        mesh.setMatrixAt(count++,pose.matrix)
      }
      mesh.count=count
      mesh.instanceMatrix.needsUpdate=true
    }
    preview(selected,hover,time)
    moveFleets(time)
  }
  function dispose() {
    parent.remove(root)
    villages.dispose()
    battles.dispose()
    fog?.dispose()
    magic?.dispose()
    for(const {mesh} of batches) mesh.dispose()
    for(const mesh of fleets.values()) mesh.dispose()
    for(const t of towers) {
      t.port?.dispose()
      t.ring.material.dispose()
    }
    for(const sprite of labels) sprite.release()
    guide.dispose()
    guide.geometry.dispose()
    guide.material.dispose()
  }
  return {draw,targets,badges,locations,towers,peaks,feedback,dispose}
}
