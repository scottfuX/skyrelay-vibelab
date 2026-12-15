import * as T from 'three'
import {cloudwhale} from './cloudwhale.js'
import {boat,kit} from './harbor/model.js'

const tau=Math.PI*2

function aboveSea(object,heading,rise,distance) {
  object.position.set(Math.sin(heading)*Math.cos(rise),Math.sin(rise),-Math.cos(heading)*Math.cos(rise))
    .multiplyScalar(distance)
}

// Reuse Windport's bowed sails, but no team paint, pennant labels or hit boxes.
function merchants(parent) {
  const model=boat(new T.Group())
  model.repaint(0x967049,0xe5ac68)
  const material=new T.MeshLambertMaterial({vertexColors:true,flatShading:true,fog:false,transparent:true,opacity:.64})
  const fleet=new T.InstancedMesh(model.geometry,material,3)
  fleet.name='MerchantFleet'
  fleet.renderOrder=-5
  fleet.frustumCulled=false
  parent.add(fleet)
  const pose=new T.Object3D()
  return (enabled,time,pitch,night)=>{
    fleet.visible=enabled
    if(!enabled) return
    const course=1.04-time*tau/151
    material.emissive.setHex(0x361805).multiplyScalar(night*.52)
    for(let i=0;i<3;i++) {
      const a=course+i*.136
      aboveSea(pose,a,-.27-.05*(i%2)-pitch+.015*Math.sin(1.2*time+i),31+i*1.42)
      pose.rotation.set(-.21,-a-.24,.065*Math.sin(time+i)+.23*Math.sin(a),'YXZ')
      pose.scale.setScalar(i===0?1.2:.92)
      pose.updateMatrix()
      fleet.setMatrixAt(i,pose.matrix)
    }
    fleet.instanceMatrix.needsUpdate=true
  }
}

function relic(parent) {
  const k=kit()
  const shadow=0x364169,slate=0x7385a1,marble=0xcddfe2,brass=0xffca71
  for(let i=0;i<32;i++) {
    if([2,3,12,21,22,26].includes(i)) continue
    const a=i*tau/32,x=Math.cos(a),y=Math.sin(a)
    const r=i===23?4.38:4
    k.box(i%2?slate:marble,x*r,y*r,0,.74,.68,.67,0,a)
    k.box(shadow,x*r,y*r,.34,.51,.61,.06,0,a)
    k.box(i%4?0x75ece7:brass,x*r,y*r,.39,i%4?.089:.37,.49,.08,0,a)
    if(!(i%4)) k.box(brass,x*(r+.58),y*(r+.58),0,.64,.64,.57,0,a+Math.PI/4)
  }
  for(let i=0;i<13;i++) {
    const x=(i-6)*.82,y=-4.64-.56*Math.sin(i*23)
    k.stone(slate,x,y-.62,0,.72,1.25+.48*Math.cos(i*7),.72)
    k.box(marble,x,y,0,.81,.27,1.36)
    if(i%3===0) {
      const h=1.63+1.03*Math.cos(i*17)
      k.drum(slate,x,y+.5*h,0,.29,.23,h,7)
      k.box(brass,x,y+h,0,.67,.25,.67)
    }
  }
  const gate=k.bake(parent)
  gate.material=new T.MeshLambertMaterial({vertexColors:true,flatShading:true,fog:false,transparent:true,opacity:.68})
  gate.name='BrokenOrrery'
  gate.castShadow=gate.receiveShadow=false
  gate.renderOrder=-5
  return (time,pitch,region,portrait)=>{
    gate.visible=region>=3
    if(!gate.visible) return
    const a=portrait?-.214:-.747
    aboveSea(gate,a,.058-pitch+.012*Math.sin(time*.27),36)
    gate.rotation.set(-pitch,-a+.12,-.22+.045*Math.sin(time*.21),'YXZ')
    gate.scale.setScalar(portrait ? .64 : 1)
  }
}

// A curtain of rain or snow outside the playable volume, not a screen overlay.
function shower(parent,u) {
  const material=new T.ShaderMaterial({
    uniforms:{clock:u.clock,pitch:u.pitch,snow:{value:0}},
    transparent:true,depthWrite:false,
    vertexShader:`uniform float clock,pitch,snow;
      varying vec2 vUv;
      varying float alpha;
      void main(){
        vUv=uv;
        vec4 seed=instanceMatrix[3];
        float t=fract(seed.y+clock*mix(.31,.045,snow));
        float a=seed.x+t*.16+sin(clock*.87+seed.y*120.)*.031*snow;
        float h=.41-pitch-t*1.13;
        vec3 p=vec3(sin(a)*cos(h),sin(h),-cos(a)*cos(h))*seed.z;
        vec4 center=modelViewMatrix*vec4(p,1.);
        vec2 dims=mix(vec2(.037,.53),vec2(.112),snow);
        vec2 xy=position.xy*dims;
        xy.x-=xy.y*.16;
        center.xy+=xy*length(modelMatrix[0].xyz);
        alpha=(.22+snow*.49)*smoothstep(.0,.14,t)*(1.-smoothstep(.77,1.,t));
        gl_Position=projectionMatrix*center;
      }`,
    fragmentShader:`varying vec2 vUv;
      varying float alpha;
      void main(){
        gl_FragColor=vec4(.8,.94,1.,alpha*(1.-smoothstep(.11,.5,length(vUv-.5))));
        #include <colorspace_fragment>
      }`
  })
  const flakes=new T.InstancedMesh(new T.PlaneGeometry(),material,920)
  flakes.frustumCulled=false
  flakes.renderOrder=-2
  const axis=new T.Matrix4()
  for(let i=0;i<flakes.count;i++) {
    flakes.setMatrixAt(i,axis.makeTranslation(i*2.4,(i*.41421356)%1,16+(i*7%15)))
  }
  parent.add(flakes)
  return region=>{
    flakes.visible=region===4 || region===5
    material.uniforms.snow.value=Number(region===5)
  }
}

export function voyage(parent,u) {
  const swimmer=cloudwhale(parent,u)
  const sail=merchants(parent)
  const ruins=relic(parent)
  const weather=shower(parent,u)
  function update(elapsed,whaleTime,region,aspect,xr,watch) {
    const pitch=u.pitch.value
    const port=whaleTime!==null
    sail(port || region===2,elapsed,pitch,u.night.value)
    ruins(elapsed,pitch,region,!xr && aspect<.78)
    weather(region)
    return swimmer.update(whaleTime,pitch,aspect,xr,watch)
  }
  return {update,whale:swimmer.whale}
}
