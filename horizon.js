import * as T from 'three'
import cloudsUrl from './models/cumulus.webp?url'
import peaksUrl from './models/summits.webp?url'
import skylineUrl from './models/skyways.webp?url'
import {voyage} from './voyage.js'

// Zenith, mist, cloud sea, cumulus highlights, stone, sunlight, fill, bounce.
const palettes=[
  [0x0073d2,0xabedff,0x1674ad,0xfffdf2,0x236a95,0xfff3dc,0xe2f5ff,0xeec3cd],
  [0x128ba5,0xd2fbdc,0x147e91,0xfffbd8,0x116c75,0xffebbe,0xcfffee,0xe7c99f],
  [0x577fad,0xffe4bb,0x516989,0xffedc7,0x704561,0xffdfaf,0xffead9,0xec9c77],
  [0x563a99,0xffab73,0x392f68,0xffafa0,0x54255b,0xffc47e,0xffdbd1,0xbb6b83],
  [0x04092a,0x225487,0x061232,0x4779af,0x0a1034,0xa7cdff,0xc8d9ff,0x655586],
  [0x154e8f,0xa1eade,0x10315e,0x86d5e2,0x182955,0xffedcc,0xd5f5ff,0x8880b4]
].map(row=>row.map(c=>new T.Color(c)))

const smooth=T.MathUtils.smoothstep

function dome(u) {
  return new T.Mesh(new T.SphereGeometry(88,48,24),new T.ShaderMaterial({
    uniforms:u,side:T.BackSide,
    vertexShader:`varying vec3 direction;
      void main(){
        direction=position;
        gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);
      }`,
    fragmentShader:`varying vec3 direction;
      uniform vec3 zenith,mist,sea,disc;
      uniform float night,aurora,rim,clock,shafts,storm;
      void main(){
        vec3 p=normalize(direction);
        float h=p.y-rim;
        vec3 sky=mix(mist,zenith,smoothstep(-.014,.278,h));
        sky=mix(sky,sea,smoothstep(.012,.42,-h));
        vec3 d=p-disc;
        float r=length(d);
        vec3 light=mix(vec3(1.,.75,.34),vec3(.46,.79,1.),night);
        sky+=light*(.21*exp(-r*4.)+.41*exp(-r*22.));
        if(shafts>0. && d.y<0.){
          float fan=(d.x+.27*d.z)/(.09-d.y);
          float beam=pow(.5+.5*cos(18.*fan+.43*sin(clock*.23)),5.);
          sky+=light*beam*shafts*smoothstep(.0,.14,-d.y)*(1.-smoothstep(.34,.9,abs(fan+.56)));
        }
        // Distant sheet light behind the ridge, never a full-field flash.
        float thunder=1.-smoothstep(.02,.43,length(p-vec3(.58,-.4,-.71)));
        sky+=storm*thunder*vec3(.25,.21,.35);
        float limb=1.-smoothstep(.033,.035,r);
        float shadow=1.-smoothstep(.029,.031,length(d-vec3(.011,.011,0.)));
        if(aurora>.001 && h>-.15){
          float a=p.x*5.+p.z*3.;
          float line=h-.125-.044*sin(a+clock*.071)-.026*sin(2.8*a-clock*.12);
          float curtain=smoothstep(-.021,.008,line)*(1.-smoothstep(0.,.25,line));
          float bands=.65+.21*sin(17.*a+clock*.36)+.14*sin(43.*a);
          vec3 glow=mix(vec3(.02,.76,.58),vec3(.29,.11,.59),smoothstep(0.,.095,line));
          sky+=glow*bands*curtain*aurora*(.24+.76*smoothstep(.02,.18,r));
        }
        sky=mix(sky,mix(vec3(1.,1.,.82),vec3(.93,1.,1.),night),limb*(1.-night*shadow));
        gl_FragColor=vec4(sky,1.);
        #include <colorspace_fragment>
      }`
  }))
}

// Place the two continuous paintings on different radii. Head movement gives
// depth, but rotating or lifting the playfield never moves the horizon.
function range(u,url,near) {
  const map=new T.TextureLoader().load(url)
  map.wrapS=T.RepeatWrapping
  const mesh=new T.Mesh(new T.PlaneGeometry(1,1,112,8),new T.ShaderMaterial({
    uniforms:{...u,ink:{value:map},radius:{value:near?41:68}},
    transparent:true,depthWrite:false,
    vertexShader:`varying vec2 vUv;
      uniform float sector,radius,pitch,correction;
      void main(){
        float a=position.x*6.2831853;
        float rise=(uv.y-.61)*.7854;
        // Correct meridian convergence on the upper rim of a tilted tabletop.
        a-=sin(a)*correction*rise;
        float b=rise-pitch;
        vec3 point=vec3(sin(a)*cos(b),sin(b),-cos(a)*cos(b));
        vUv=vec2(position.x+sector,uv.y);
        gl_Position=projectionMatrix*modelViewMatrix*vec4(point*radius,1.);
      }`,
    fragmentShader:`varying vec2 vUv;
      uniform sampler2D ink;
      uniform float night,clock,radius;
      uniform vec3 mist,stone,lit;
      void main(){
        vec4 sampleInk=texture2D(ink,vUv);
        float depth=radius>50.? .59:.26;
        vec3 c=mix(stone,mist,depth);
        c=mix(c,lit,sampleInk.r*sampleInk.r*.91);
        float water=.78+.12*sin(clock*3.6+vUv.y*105.);
        c=mix(c,lit,water*sampleInk.b);
        c+=vec3(1.,.59,.19)*night*sampleInk.g;
        float fog=smoothstep(.21,.69,vUv.y);
        gl_FragColor=vec4(c,sampleInk.a*fog*(radius>50. ? .77 : .92));
        #include <colorspace_fragment>
      }`
  }))
  mesh.frustumCulled=false
  mesh.renderOrder=near?-5:-6
  return mesh
}

function clouds(u) {
  const material=new T.ShaderMaterial({
    uniforms:{...u,puff:{value:new T.TextureLoader().load(cloudsUrl)}},
    transparent:true,depthWrite:false,
    vertexShader:`varying vec2 vUv;
      varying float alpha;
      uniform float clock,pitch,mistLevel;
      void main(){
        vUv=uv;
        vec4 spec=instanceMatrix[3];
        float a=spec.x+clock*(.0027+.0008*sin(spec.x));
        float b=spec.y-pitch;
        vec3 point=vec3(sin(a)*cos(b),sin(b),-cos(a)*cos(b))*spec.z;
        vec4 center=modelViewMatrix*vec4(point,1.);
        vec2 size=vec2(instanceMatrix[0].x,instanceMatrix[1].y);
        center.xy+=position.xy*size*length(modelMatrix[0].xyz);
        alpha=instanceMatrix[2].z*(1.+mistLevel*.13);
        size*=1.+mistLevel*.21;
        gl_Position=projectionMatrix*center;
      }`,
    fragmentShader:`varying vec2 vUv;
      varying float alpha;
      uniform sampler2D puff;
      uniform vec3 lit,sea,mist;
      void main(){
        vec4 p=texture2D(puff,vUv);
        vec3 c=mix(mix(sea,mist,.33),lit,smoothstep(.01,.83,p.r));
        gl_FragColor=vec4(c,alpha*p.a);
        #include <colorspace_fragment>
      }`
  })
  const bank=new T.InstancedMesh(new T.PlaneGeometry(),material,86)
  bank.frustumCulled=false
  bank.renderOrder=-4
  const matrix=new T.Matrix4()
  for(let i=0;i<bank.count;i++) {
    const a=i*2.4,s=Math.sin(i*74.23),w=15+5*Math.sin(i*29.14)
    const high=i<16,low=i>=51
    const altitude=high ? .18+s*.12 : low ? -.66+s*.28 : -.22+s*.125
    const radius=high?54:low?26:34
    matrix.makeScale(w,high?w*.19:w*.46,high ? .34 : low ? .72 : .84)
    bank.setMatrixAt(i,matrix.setPosition(a,altitude,radius))
  }
  return bank
}

function stars() {
  const mesh=new T.InstancedMesh(new T.OctahedronGeometry(),new T.MeshBasicMaterial({
    color:0xfff6d2,fog:false,transparent:true,depthWrite:false
  }),760)
  const matrix=new T.Matrix4()
  for(let i=0;i<mesh.count;i++) {
    const y=i/mesh.count*2-1
    const r=Math.sqrt(1-y*y)
    const s=i%13 ? .065 : .14
    matrix.makeScale(s,s*1.62,s).setPosition(Math.sin(i*2.4)*r*57,y*57,Math.cos(i*2.4)*r*57)
    mesh.setMatrixAt(i,matrix)
  }
  mesh.renderOrder=-7
  return mesh
}

// Two folded wings per swift. Keep the flock high and well behind every route.
function swifts(parent) {
  const geometry=new T.BufferGeometry()
  geometry.setAttribute('position',new T.Float32BufferAttribute([
    0,0,0, .47,.21,0, .35,.07,0, .35,.07,0, .47,.21,0, 1,.05,0
  ],3))
  const wings=new T.InstancedMesh(geometry,new T.MeshBasicMaterial({
    color:0x254260,side:T.DoubleSide,fog:false,transparent:true,depthWrite:false,forceSinglePass:true
  }),14)
  wings.frustumCulled=false
  wings.renderOrder=-3
  const pose=new T.Object3D()
  parent.add(wings)
  return (time,pitch,night)=>{
    wings.visible=night<.78
    if(!wings.visible) return
    wings.material.opacity=.77*(1-smooth(night,.1,.78))
    const heading=time*.019-.28
    for(let j=0;j<7;j++) {
      const a=heading-j*.029
      const b=.127-pitch+(j%2?1:-1)*j*.006+.01*Math.sin(time*.67+j)
      pose.position.set(Math.sin(a)*Math.cos(b),Math.sin(b),-Math.cos(a)*Math.cos(b)).multiplyScalar(29)
      const s=.26+.036*Math.sin(9*j)
      const flap=Math.sin(time*4.1+j*1.4)*.31+.12
      for(let side=0;side<2;side++) {
        pose.rotation.set(b,-a,side?-flap:flap,'YXZ')
        pose.scale.set(side?-s:s,s,s)
        pose.updateMatrix()
        wings.setMatrixAt(j*2+side,pose.matrix)
      }
    }
    wings.instanceMatrix.needsUpdate=true
  }
}

export function horizon(parent,sun,ambient,balloon,windows) {
  const scene=new T.Group()
  parent.add(scene)
  const u={
    zenith:{value:new T.Color()},mist:{value:new T.Color()},sea:{value:new T.Color()},
    lit:{value:new T.Color()},stone:{value:new T.Color()},disc:{value:new T.Vector3()},
    night:{value:0},aurora:{value:0},rim:{value:0},clock:{value:0},sector:{value:0},
    shafts:{value:0},storm:{value:0},mistLevel:{value:0},
    pitch:{value:0},correction:{value:0}
  }
  const colors=[u.zenith.value,u.mist.value,u.sea.value,u.lit.value,u.stone.value,
    sun.color,ambient.color,ambient.groundColor]
  const skyStars=stars()
  const fly=swifts(scene)
  const travel=voyage(scene,u)
  balloon.scale.setScalar(.69)
  scene.add(dome(u),range(u,peaksUrl,false),range(u,skylineUrl,true),skyStars,clouds(u),balloon)
  let region=0,level=0,start,whaleStart
  const air={whale:0,storm:0,rain:0}
  function change(chapter,number=0) {
    start=whaleStart=undefined
    region=chapter
    level=number
    u.sector.value=[.125,.375,.625,.875,.875,.125][region]
  }
  function update(time,camera,xr,matchTime=0,mode='',watch=false) {
    const portrait=!xr && camera.aspect<.78
    scene.rotation.y=watch ? Math.PI-.087 : portrait || (!xr && level===3) ? -Math.PI/2 : 0
    // Portrait opens facing east from high above, but inspection faces north.
    // Relax the projection correction on the way down. Never reframe in XR.
    const high=portrait ? smooth(camera.position.length()*camera.aspect,7,15) : 1
    const pitch=xr ? .22 : watch ? .3 : portrait ? .435+.425*high : level===3 ? .565 : level ? .66 : .405
    u.correction.value=Math.tan(pitch)*1.18*high
    // Only Windport supplies a mode. An idle board, pause or XR grab holds the sun.
    let dusk=Number(region===3 || mode==='dusk')
    let night=Number(region===4 || mode==='night')
    if(mode==='auto') {
      const t=matchTime%64
      dusk=smooth(t,5,16)-smooth(t,46,62)
      night=smooth(t,16,29)-smooth(t,39,49)
    }
    for(let i=0;i<colors.length;i++) {
      colors[i].copy(palettes[region][i]).lerp(palettes[3][i],dusk).lerp(palettes[4][i],night)
    }
    u.clock.value=time
    u.night.value=night
    u.aurora.value=region===5 ? .54 : night*.79
    u.pitch.value=pitch
    u.rim.value=-Math.sin(pitch)
    u.mistLevel.value=region===1 ? .8+.2*Math.sin(time*.22) : 0
    u.shafts.value=(region===1 ? .21 : .11)*(1-night)
    const rain=region===4
    u.storm.value=rain ? 1-smooth(Math.abs((time+1.4)%13-6.5),0,1.37) : 0
    air.storm=u.storm.value
    air.rain=Number(rain)
    const a=xr ? .63 : watch ? (portrait ? -.079 : .366) : portrait ? -.101 : level ? .264 : .357
    const h=(xr ? .32 : portrait ? .163 : level ? .155 : .169)-.035*dusk*(1-night)-pitch
    u.disc.value.set(Math.sin(a)*Math.cos(h),Math.sin(h),-Math.cos(a)*Math.cos(h))
    skyStars.visible=night>0 || region>2
    skyStars.material.opacity=(region>2 ? .27+.5*night : .77*night)*(.89+.11*Math.sin(time*1.1))
    start??=time
    // Start a little way into the first crossing, clear of the screen edge.
    whaleStart??=time-(portrait ? 5 : 3.6)
    air.whale=travel.update(time-start,mode ? time-whaleStart : null,region,camera.aspect,xr,watch)
    balloon.visible=region<3 && !mode
    balloon.position.set(-15.6+1.16*Math.sin(time*.074),-19*Math.sin(pitch)+.51*Math.sin(.35*time),-12.7)
    fly(time,pitch,night)
    const lamps=region===5 ? .48 : night+(1-night)*dusk*.69
    windows.emissiveIntensity=1.33*lamps
    return lamps
  }
  return {change,update,air,whale:travel.whale,call(time){whaleStart=time-1.6}}
}
