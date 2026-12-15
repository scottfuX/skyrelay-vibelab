import * as T from 'three'

const {smoothstep:smooth}=T.MathUtils

// The board moves toward the viewer in XR; desktop inspection moves the camera.
// Resolve both in board coordinates so the nearest visible street sounds closest.
export function soundFromBoard(board,whale) {
  const eye=new T.Vector3(),right=new T.Vector3(),offset=new T.Vector3()
  const mix={village:0,water:0,pan:0,bearing:0}
  return (camera,towers,watching)=>{
    board.worldToLocal(eye.copy(camera.position))
    right.set(1,0,0).applyQuaternion(camera.quaternion).add(camera.position)
    board.worldToLocal(right).sub(eye).normalize()
    if(whale.visible) {
      whale.getWorldPosition(offset)
      mix.bearing=right.dot(board.worldToLocal(offset).sub(eye).normalize())
    }
    let closest=Infinity
    mix.village=mix.water=mix.pan=0
    for(const {land,port,r} of towers) {
      if(!land.visible) continue
      const distance=offset.subVectors(land.position,eye).length()/r
      const near=1-smooth(distance,3.2,8.8)
      if(distance<closest) {
        closest=distance
        mix.village=near
        if(!watching) mix.pan=right.dot(offset.normalize())
      }
      if(port) {
        mix.water=watching?1:near
        if(watching) mix.pan=right.dot(offset.normalize())
      }
    }
    return mix
  }
}

// All voices share the existing master mute. One loop of noise supplies both
// the low wind and higher waterfall; no samples, timers or audio per building.
export function ambience(context,master) {
  const bus=context.createGain()
  bus.gain.value=0
  bus.connect(master)
  const shore=context.createStereoPanner()
  const sea=context.createStereoPanner()
  shore.connect(bus)
  sea.connect(bus)
  const buffer=context.createBuffer(1,context.sampleRate*4,context.sampleRate)
  const samples=buffer.getChannelData(0)
  for(let i=0;i<samples.length;i++) samples[i]=Math.random()*2-1
  const source=context.createBufferSource()
  source.buffer=buffer
  source.loop=true
  function band(hz,type,destination) {
    const filter=context.createBiquadFilter(),amp=context.createGain()
    filter.type=type
    filter.frequency.value=hz
    filter.Q.value=.68
    amp.gain.value=0
    source.connect(filter).connect(amp).connect(destination)
    return amp.gain
  }
  const wind=band(340,'lowpass',bus)
  const water=band(1740,'bandpass',shore)
  const rumble=band(105,'lowpass',bus)
  source.start()

  function voice(hz,output) {
    const tone=context.createOscillator(),amp=context.createGain()
    tone.frequency.value=hz
    amp.gain.value=0
    tone.connect(amp).connect(output)
    tone.start()
    return {pitch:tone.frequency,gain:amp.gain}
  }
  const call=voice(155,sea),overtone=voice(310,sea)
  const bells=[523,1048,1401].map(hz=>voice(hz,shore))
  let active=false,last=-Infinity
  function listen(on) {
    if(on===active) return
    active=on
    bus.gain.setTargetAtTime(on?1:0,context.currentTime,on ? .18 : .025)
    last=-Infinity
  }
  function update(time,air,near) {
    const now=context.currentTime
    if(!active || now-last<.05) return
    last=now
    const fade=(param,value)=>param.setTargetAtTime(value,now,.075)
    fade(wind,.26+.064*Math.sin(time*.64)+air.rain*.16)
    fade(water,near.water*(.176+.02*Math.sin(time*2.57))+air.rain*.044)
    fade(rumble,air.storm*.98)
    fade(shore.pan,near.pan*.74)
    fade(sea.pan,near.bearing*.9)
    const pitch=147+32*Math.sin(time*1.35)+2*Math.sin(time*12)
    const song=air.whale*(.059+.054*Math.sin(time*1.79))
    fade(call.pitch,pitch)
    fade(overtone.pitch,2.01*pitch)
    fade(call.gain,song)
    fade(overtone.gain,.27*song)
    const toll=time%15
    for(let i=0;i<bells.length;i++) {
      const t=toll-1.7
      const volume=t<0?0:Math.exp(-t*(1.6+i*.7))/(1+i*2)
      fade(bells[i].gain,.104*volume*Math.max(near.village,near.water))
    }
  }
  return {listen,update}
}
