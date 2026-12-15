import * as T from 'three'
import {colors} from './art.js'
import {ambience,soundFromBoard} from './ambience.js'

// A single instanced draw call for debris, capture sparks and the victory shower.
export function sparks(board) {
  const mesh=new T.InstancedMesh(new T.OctahedronGeometry(1),new T.MeshBasicMaterial(),384)
  mesh.frustumCulled=false
  mesh.instanceMatrix.setUsage(T.DynamicDrawUsage)
  mesh.count=0
  board.add(mesh)
  const particles=[]
  const pose=new T.Object3D()
  function burst(at,type,side) {
    const won=type==='won'
    const aerial=type==='clash'||type==='breakout'
    const capture=type==='capture'||type==='light'||type==='bless'
    const amount=won?166:capture?36:type==='send'||type==='upgrade'?6:18
    const tint=type==='bless'?'#68fff1':type==='siege'||type==='wall'?'#ef8849':type==='trap'?'#ff3662':type==='upgrade'?'#fff7b6':colors[side]
    for(let i=0;i<amount && particles.length<mesh.instanceMatrix.count;i++) {
      const a=i*2.4, speed=(.5+Math.random())*(won?4.6:capture?2.5:1.6)
      const life=won?1.5+Math.random():.35+Math.random()*(capture ? .65 : .3)
      particles.push({
        x:at.x,y:at.y+(aerial ? .1 : .56),z:at.z,
        dx:Math.sin(a)*speed,dy:(1+Math.random())*(won?4:capture?2.6:1.4),dz:Math.cos(a)*speed,
        t:0,life,color:new T.Color(i%3===0?'#fff5ce':i%3===1?'#ffc137':tint)
      })
    }
  }
  function update(dt) {
    if(!particles.length && !mesh.count) return
    let n=0
    for(const p of particles) {
      p.t+=dt
      if(p.t>=p.life) continue
      const t=p.t, k=1-t/p.life
      pose.position.set(p.x+t*p.dx,p.y+t*(p.dy-4.9*t),p.z+t*p.dz)
      pose.scale.set(.073*k,.159*k,.059*k)
      pose.rotation.set(t*7,n,t*6+n)
      pose.updateMatrix()
      mesh.setMatrixAt(n,pose.matrix)
      mesh.setColorAt(n,p.color)
      particles[n++]=p
    }
    mesh.count=particles.length=n
    mesh.instanceMatrix.needsUpdate=true
    if(mesh.instanceColor) mesh.instanceColor.needsUpdate=true
  }
  return {burst,update,clear(){particles.length=mesh.count=0}}
}

const notes={
  clash:[294,185,117],breakout:[330,494],siege:[196,247,196],
  bless:[392,494,587,784,988,1175],
  light:[523,784,1047,1319,1568],
  select:[587,880],send:[392,587],hit:[147,110],support:[659,784],capture:[523,659,784,1047],
  trap:[155,98,65],wall:[196,131],blocked:[175,139],won:[392,523,659,784,1047,1319],lost:[392,330,294,196]
}
export function soundscape(enabled,board,whale) {
  let context,master,air
  const near=soundFromBoard(board,whale)
  function unlock() {
    if(!enabled || !window.AudioContext) return
    if(!context) {
      context=new AudioContext()
      master=context.createGain()
      master.gain.value=.18
      master.connect(context.destination)
      air=ambience(context,master)
    }
    if(context.state==='suspended') context.resume().catch(()=>{})
  }
  function play(type) {
    if(!context || !enabled || !notes[type]) return
    const impact=['trap','wall','hit','clash','siege'].includes(type)
    const final=type==='won'||type==='lost'
    notes[type].forEach((hz,i)=>{
      const osc=context.createOscillator(),gain=context.createGain()
      const t=context.currentTime+i*(final ? .136 : .062), end=t+(final ? .68 : .245)
      osc.type=impact?'triangle':'sine'
      osc.frequency.setValueAtTime(hz,t)
      if(impact) osc.frequency.exponentialRampToValueAtTime(hz*.41,end)
      gain.gain.setValueAtTime(0,t)
      gain.gain.linearRampToValueAtTime(impact ? .62 : .36,t+.011)
      gain.gain.exponentialRampToValueAtTime(.0001,end)
      osc.connect(gain).connect(master)
      osc.start(t)
      osc.stop(end)
    })
  }
  return {
    play,unlock,get enabled(){return enabled},
    quiet(){air?.listen(false)},
    listen(time,sky,camera,towers,watching) {
      if(!enabled || !air) return
      air.listen(true)
      air.update(time,sky,near(camera,towers,watching))
    },
    toggle(){
      enabled=!enabled
      if(!enabled) air?.listen(false)
      unlock()
      if(master) master.gain.value=enabled ? .18 : 0
      play('select')
    }
  }
}
