import * as T from 'three'
import {OrbitControls} from 'three/addons/controls/OrbitControls.js'
import {maxScale,minScale,tableGrab} from './grab.js'

// Orbit the camera on screen, but move only the game pieces in VR.
export function tabletop(renderer,camera,world,board,backdrop,scene,focus) {
  const controls = new OrbitControls(camera,renderer.domElement)
  controls.minPolarAngle = .1
  controls.maxPolarAngle = Math.PI*.44
  controls.minDistance = 3.4
  controls.maxTargetRadius = 6.7
  controls.screenSpacePanning = false
  controls.rotateSpeed = .65
  controls.zoomToCursor = true
  controls.cursorStyle = 'grab'
  const home = new T.Vector3()
  const center = new T.Vector3(0,.3,0)
  const switchView = document.querySelector('#view')
  const caption = switchView.querySelector('span')
  let motion, overview=true, place=false,level=0,watching=false

  function setOverview(active) {
    overview=active
    caption.textContent=active?'近看':'全景'
    switchView.setAttribute('aria-pressed',String(!active))
  }
  function frame(target,position,animate) {
    if(animate) {
      motion={from:camera.position.clone(),start:controls.target.clone(),target,position,time:0}
    } else {
      motion=null
      controls.target.copy(target)
      camera.position.copy(position)
      controls.update()
    }
  }
  function reset(animate) {
    if(watching) animate=false
    watching=false
    setOverview(true)
    frame(center,home,animate)
  }
  function resize() {
    if(renderer.xr.isPresenting) return
    renderer.setSize(innerWidth,innerHeight)
    camera.aspect=innerWidth/innerHeight
    const portrait=camera.aspect<.78
    const zoom=Math.max(1,(portrait ? Math.max(.94,1.45*camera.aspect) : 1.27)/camera.aspect)
    camera.fov=42
    camera.far=180*zoom
    camera.updateProjectionMatrix()
    controls.maxDistance=20*zoom
    if(portrait) home.set(-9.8,14.3,0)
    else if(level===3) home.set(-12.6,11.6,-.7)
    else if(level) home.set(-.6,12.7,11.68)
    else home.set(-.85,8.82,14.44)
    home.multiplyScalar(zoom).add(center)
    if(watching) watch()
    else reset(false)
  }
  function inspect(animate=true) {
    setOverview(false)
    const {land,r,port}=focus()
    const target=land.position.clone()
    if(port) {
      // Look across the pier so the lighthouse clears the crystal tower behind it.
      target.y+=r*.48
      if(camera.aspect<.88) target.x+=r*.21
      const distance=r*Math.max(1,.88/camera.aspect)
      frame(target,new T.Vector3(-.61,2.24,3.09).multiplyScalar(distance).add(target),animate)
      return
    }
    target.y+=r*.6+.04
    const distance=r*Math.max(1,.74/camera.aspect)
    frame(target,new T.Vector3(1.35,1.84,3.76).multiplyScalar(distance).add(target),animate)
  }
  // Look out to sea from the inland side. This is never applied to a headset.
  function watch() {
    watching=true
    setOverview(false)
    const distance=Math.max(5.8,5.86/camera.aspect)
    const target=focus().land.position.clone()
    target.y+=1.18+.042*distance
    frame(target,target.clone().add(new T.Vector3(.18,.255,-1).multiplyScalar(distance)),false)
  }
  switchView.onclick=()=>overview?inspect():reset(true)
  controls.addEventListener('start',()=>{motion=null})
  controls.addEventListener('change',()=>{
    if(motion || watching) return
    const active=camera.position.distanceTo(home)<.035 && controls.target.distanceTo(center)<.035
    if(active!==overview) setOverview(active)
  })
  window.addEventListener('resize',resize)
  window.addEventListener('keydown',e=>{
    if(e.key==='Escape' && !renderer.xr.isPresenting) reset(true)
  })
  resize()
  const fog=scene.fog=new T.Fog(0xc6e6f1,18,52)
  function atmosphere(scale) {
    fog.near=18*scale
    fog.far=52*scale
  }
  function recenter() {
    place=true
    board.position.setScalar(0)
    board.rotation.set(.19,level===3?Math.PI/2:0,0)
    board.scale.setScalar(1)
  }
  const grab=tableGrab(board,recenter)
  const grips=[0,1].map(i=>renderer.xr.getControllerGrip(i))
  const position=grip=>grip.visible?grip.position:null
  renderer.xr.addEventListener('sessionstart',()=>{
    watching=false
    controls.enabled=false
    renderer.shadowMap.enabled=false
    backdrop.scale.setScalar(1)
    world.scale.setScalar(.115)
    atmosphere(.115)
    recenter()
  })
  renderer.xr.addEventListener('sessionend',()=>{
    grab.cancel()
    world.position.setScalar(0)
    world.scale.setScalar(1)
    world.rotation.set(0,0,0)
    board.position.setScalar(0)
    board.rotation.set(0,0,0)
    board.scale.setScalar(1)
    controls.enabled=true
    renderer.shadowMap.enabled=true
    resize()
  })

  function update(dt,xrFrame) {
    if(!xrFrame) {
      if(motion) {
        motion.time=Math.min(1,motion.time+dt/.68)
        const t=T.MathUtils.smoothstep(motion.time,0,1)
        camera.position.lerpVectors(motion.from,motion.position,t)
        controls.target.lerpVectors(motion.start,motion.target,t)
        controls.update()
        if(t===1) motion=null
      }
      const scale=Math.max(1,camera.position.length()/16.5)
      backdrop.scale.setScalar(scale)
      atmosphere(scale)
      return
    }
    if(place) {
      const pose=xrFrame.getViewerPose(renderer.xr.getReferenceSpace())
      if(!pose) return
      const {position,orientation}=pose.transform
      world.rotation.y=new T.Euler().setFromQuaternion(new T.Quaternion().copy(orientation),'YXZ').y
      world.position.set(0,-.64,-1.24).applyEuler(world.rotation).add(position)
      place=false
    }
    if(grab.held) grab.update(position(grips[0]),position(grips[1]))
    else if(board.visible) for(const input of xrFrame.session.inputSources) {
      const axes=input.gamepad?.axes
      if(!axes || axes.length<4) continue
      if(Math.abs(axes[2])>.18) board.rotation.y-=axes[2]*dt*1.35
      if(Math.abs(axes[3])>.18) board.scale.setScalar(T.MathUtils.clamp(board.scale.x-axes[3]*dt*.45,minScale,maxScale))
    }
    world.updateMatrixWorld(true)
  }
  return {update,grab,inspect,watch,get watching(){return watching},reset(number) {
    grab.cancel()
    watching=false
    level=number
    if(renderer.xr.isPresenting) recenter()
    else resize()
  }}
}
