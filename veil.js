import * as T from 'three'

function moonSeal() {
  const canvas=document.createElement('canvas')
  canvas.width=canvas.height=256
  const ctx=canvas.getContext('2d')
  ctx.translate(128,128)
  const glow=ctx.createRadialGradient(0,0,0,0,0,122)
  glow.addColorStop(0,'#123865cf')
  glow.addColorStop(.66,'#23599988')
  glow.addColorStop(1,'#2279a600')
  ctx.fillStyle=glow
  ctx.fillRect(-128,-128,256,256)
  ctx.strokeStyle='#baeeff'
  ctx.lineWidth=3
  ctx.beginPath()
  ctx.arc(0,0,90,0,Math.PI*2)
  ctx.stroke()
  ctx.fillStyle='#fff0ae'
  ctx.beginPath()
  ctx.moveTo(-6,-58)
  ctx.bezierCurveTo(-98,-31,-48,97,54,23)
  ctx.bezierCurveTo(-11,46,-36,-22,-6,-58)
  ctx.fill()
  ctx.beginPath()
  ctx.moveTo(27,-60)
  ctx.lineTo(35,-31)
  ctx.lineTo(56,-24)
  ctx.lineTo(35,-17)
  ctx.lineTo(27,10)
  ctx.lineTo(19,-17)
  ctx.lineTo(-2,-24)
  ctx.lineTo(19,-31)
  ctx.closePath()
  ctx.fill()
  const map=new T.CanvasTexture(canvas)
  map.colorSpace=T.SRGBColorSpace
  return new T.SpriteMaterial({map,depthWrite:false,fog:false})
}

// Share the same banks, motes, and travelling ripples across all veiled islands.
export function veil(root,game,towers) {
  const pose=new T.Object3D()
  const seal=moonSeal()
  const banks=[]
  game.towers.forEach((tower,i)=>{
    if(!tower.hidden) return
    const moon=new T.Sprite(seal)
    root.add(moon)
    banks.push({tower,center:towers[i].land.position,moon})
  })
  const waves=game.lanterns.map(t=>({lamp:t,pos:towers[game.towers.indexOf(t)].land.position}))
  function batch(geometry,material,capacity) {
    const mesh=new T.InstancedMesh(geometry,material,capacity)
    mesh.frustumCulled=false
    mesh.instanceMatrix.setUsage(T.DynamicDrawUsage)
    root.add(mesh)
    return mesh
  }
  const mist=batch(new T.IcosahedronGeometry(1,2),
    new T.MeshLambertMaterial({transparent:true,opacity:.81,depthWrite:false,emissive:0x23384b}),banks.length*13)
  mist.renderOrder=-1
  const stars=batch(new T.OctahedronGeometry(),
    new T.MeshBasicMaterial({color:0xfff7cb}),banks.length*8)
  const threads=batch(new T.OctahedronGeometry(),
    new T.MeshBasicMaterial({color:0x72fff1}),banks.length*15)
  const rings=batch(new T.TorusGeometry(1,.012,5,72),
    new T.MeshBasicMaterial({color:0x9affde,transparent:true,opacity:.78,blending:T.AdditiveBlending,depthWrite:false}),waves.length*2)
  const shades=[0x5778aa,0x7096c0,0x93bfd1,0xd3f6ff].map(c=>new T.Color(c))
  const ripple=new T.Color()
  function place(mesh) {
    pose.updateMatrix()
    mesh.setMatrixAt(mesh.count++,pose.matrix)
  }
  const meshes=[mist,stars,threads,rings]
  function draw(time,hover,selected,casting) {
    mist.count=stars.count=threads.count=rings.count=0
    for(const bank of banks) {
      const {center,tower,moon}=bank
      if(!tower.hidden) bank.start??=time
      const reveal=tower.hidden?0:T.MathUtils.smoothstep(time,bank.start,bank.start+.88)
      moon.visible=tower.hidden
      moon.position.copy(center)
      moon.position.y+=1.47+.075*Math.sin(time*1.44+center.x)
      const gate=tower.gate
      const linked=!casting && (hover===gate || (selected===null && game.canLight(gate)))
      moon.scale.setScalar(linked?1.28+.1*Math.sin(time*5):1.07)
      if(linked && tower.hidden && !game.towers[gate].hidden) {
        const from=towers[gate].land.position
        for(let i=0;i<15;i++) {
          const t=(i+time*4%1)/15
          pose.position.lerpVectors(from,moon.position,t)
          pose.position.y+=1.3*(1-t)+.82*Math.sin(t*Math.PI)
          pose.scale.setScalar(i%3===0 ? .066 : .036)
          place(threads)
        }
      }
      if(reveal>=1) continue
      const phase=time*.31+center.x
      for(let i=0;i<13;i++) {
        const angle=i*2.4+phase*.14
        const dist=i===12?0:1.38-.071*i
        const radius=(.57+.025*i)*(1-reveal)
        pose.position.set(center.x+Math.sin(angle)*(dist+1.45*reveal),
          center.y-.13+i*.062+.15*Math.sin(phase*3+i)+reveal*.55,center.z+Math.cos(angle)*(dist+1.45*reveal)*.81)
        pose.rotation.set(.12,angle,0)
        pose.scale.set(radius*1.22,radius*.67,radius*.96)
        mist.setColorAt(mist.count,shades[Math.floor(i/4)])
        place(mist)
      }
      for(let i=0;i<8;i++) {
        const a=i*Math.PI/4+phase
        const size=(.065+.03*Math.sin(phase*7+i))*(1-reveal)
        pose.position.set(center.x+1.23*Math.cos(a),center.y+.87+.22*Math.sin(i*6.5+time*1.8),center.z+1.12*Math.sin(a))
        pose.scale.set(size,size*2.4,size)
        place(stars)
      }
    }
    for(const wave of waves) {
      if(!wave.lamp.lit) continue
      wave.start??=time
      for(const delay of [0,.2]) {
        const elapsed=time-wave.start-delay
        if(elapsed<0 || elapsed>1.05) continue
        pose.position.copy(wave.pos)
        pose.position.y+=.45+elapsed*.48
        pose.rotation.set(Math.PI/2,0,0)
        pose.scale.setScalar(1+elapsed*5.8)
        rings.setColorAt(rings.count,ripple.setScalar(1-elapsed/1.05))
        place(rings)
      }
    }
    for(const mesh of meshes) {
      mesh.instanceMatrix.needsUpdate=true
      if(mesh.instanceColor) mesh.instanceColor.needsUpdate=true
    }
  }
  function dispose() {
    seal.map.dispose()
    seal.dispose()
    for(const mesh of meshes) {
      mesh.dispose()
      mesh.material.dispose()
      mesh.geometry.dispose()
    }
  }
  return {draw,dispose}
}
