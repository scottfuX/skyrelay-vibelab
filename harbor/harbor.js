import * as T from 'three'
import {boat,kit,lighthouse,pier,terrain} from './model.js'
import {cascade,haze,signal} from './weather.js'

const {lerp,smoothstep:smooth}=T.MathUtils
const paints=[
  [0x647682,0x9cafb4,0xd3d4ca],
  [0x1260df,0x46baff,0x78aeff],
  [0xc12522,0xff6446,0xff8871]
]
// Position, yaw, size and construction start.
const storehouse=[2.3,0,.306,-.71,.61,-1]
const plots=[
  [-1.93,.53,.361,.42,.57,-1],
  [1.87,.5,-.89,-.48,.682,-1],
  [.52,0,-.209,.28,.57,-1],
  [1.1,.5,-1.243,.17,.62,0],
  storehouse,
  [1.74,0,-.133,-.17,.543,.2],
  [-.588,.52,-.558,-.26,.46,1.2]
]

function batch(parent,part,capacity) {
  const mesh=new T.InstancedMesh(part.geometry,part.material,capacity)
  mesh.name=part.name
  mesh.frustumCulled=false
  mesh.castShadow=!!part.castShadow
  mesh.instanceMatrix.setUsage(T.DynamicDrawUsage)
  parent.add(mesh)
  return mesh
}

function scaffold(parent) {
  const k=kit()
  for(const x of [-.39,.39]) for(const z of [-.34,.34]) {
    k.box(0x623833,x,.47,z,.046,.98,.049)
    for(const y of [.29,.66]) k.box(0xffcd7c,x,y,z,.057,.063,.06)
  }
  for(const y of [.22,.59]) {
    k.box(0xd1874a,0,y,.353,.882,.066,.142)
    for(const x of [-.385,.385]) k.box(0xbd713d,x,y,0,.084,.062,.78)
  }
  for(const s of [-1,1]) k.box(0xf2bc70,0,.582,.362+s*.015,1.046,.044,.03,0,s*.705)
  return k.bake(parent,2.31,.02,.353)
}

export function harbor(parent,parts) {
  terrain(parent)
  const tower=new T.Group()
  parent.add(tower)
  const {body,flag}=lighthouse(tower),light=signal(tower),water=cascade(parent)
  const dock=pier(parent),ship=boat(parent),frame=scaffold(parent)
  let faction
  const homes=batch(parent,parts.Cottage,plots.length)
  const tiles=batch(parent,parts.Tiles,plots.length)
  const crowd=batch(parent,parts.Villager,7),guards=batch(parent,parts.Steward,3)
  const bulbs=batch(parent,new T.Mesh(new T.BoxGeometry(),new T.MeshBasicMaterial()),32)
  const dust=batch(parent,new T.Mesh(new T.IcosahedronGeometry(),new T.MeshBasicMaterial()),64)
  const groups=[homes,tiles,crowd,guards,bulbs,dust]
  const pose=new T.Object3D(),color=new T.Color(),windowFrame=new T.Object3D()
  const market=parts.FruitStand.clone()
  market.position.set(.666,.031,.214)
  market.rotation.y=.26
  parent.add(market)
  const posts=kit()
  const lamps=[[-1.29,.52,.833],[-2.04,.52,-.15],[.55,.02,.962],[.951,.02,1.378],
    [1.849,.01,.871],[1.362,.51,-.61],[2.29,.012,-.17]]
  for(const [x,y,z] of lamps) {
    posts.box(0x733a20,x,y+.175,z,.048,.351,.048)
    posts.box(0xbb7436,x,y+.436,z,.163,.037,.163)
    posts.drum(0x193d57,x,y+.5,z,.135,.009,.111,4)
    posts.box(0xffc141,x,y+.36,z,.086,.133,.086)
  }
  posts.bake(parent)
  const halos=haze(parent,lamps.map(([x,y,z])=>[x,y+.36,z+.04,.95,.92]),0xffa139,true)
  // A few additive, ground-hugging pools avoid a shadow light per lantern in VR.
  const halo=new T.PlaneGeometry(.76,.76).rotateX(-Math.PI/2)
  const glow=batch(parent,new T.Mesh(halo,new T.ShaderMaterial({
    uniforms:{alpha:{value:0}},transparent:true,depthWrite:false,blending:T.AdditiveBlending,
    vertexShader:`varying vec2 p;
      void main(){p=uv-.5;gl_Position=projectionMatrix*modelViewMatrix*instanceMatrix*vec4(position,1.);}`,
    fragmentShader:`uniform float alpha;varying vec2 p;
      void main(){gl_FragColor=vec4(1.,.51,.12,alpha*pow(max(0.,1.-length(p)*2.),2.));}`
  })),lamps.length)
  lamps.forEach(([x,y,z],i)=>glow.setMatrixAt(i,new T.Matrix4().makeTranslation(x,y+.059,z)))
  function add(mesh,tint) {
    pose.updateMatrix()
    mesh.setMatrixAt(mesh.count,pose.matrix)
    if(tint!==undefined) mesh.setColorAt(mesh.count,color.setHex(tint))
    mesh.count++
  }
  function puff(x,y,z,r,tint) {
    pose.position.set(x,y,z)
    pose.scale.setScalar(r)
    add(dust,tint)
  }
  function windowLight(x,y,z,w,h,d) {
    windowFrame.position.set(x,y,z)
    windowFrame.scale.set(w,h,d)
    windowFrame.updateMatrix()
    bulbs.setMatrixAt(bulbs.count++,windowFrame.matrix.premultiply(pose.matrix))
  }
  function street(time,t,damage,night) {
    for(const plot of plots) {
      const [x,y,z,yaw,s,start]=plot
      const rise=smooth(t,start,start+.68)
      if(!rise) continue
      const broken=plot===storehouse?damage:0
      pose.rotation.set(0,yaw,0)
      pose.position.set(x,y,z)
      pose.scale.set(s,s*rise*(1-.38*broken),s)
      add(homes)
      if(night>.12 && !broken) {
        for(const side of [1,-1]) windowLight(side*.495,.34,0,.021,.18,.214)
        windowLight(.203,.338,.426,.171,.135,.023)
      }
      const drop=smooth(t,start+.4,start+.99)
      pose.scale.setScalar(s*drop)
      pose.position.y+=.431*(1-drop)-.128*broken
      pose.position.x+=.176*broken
      pose.rotation.z=-broken*.59
      if(drop) add(tiles,paints[faction][plot===storehouse?1:0])
    }
    market.scale.setScalar(.436*smooth(t,1.58,2.3))
    for(const [x,y,z] of lamps) {
      pose.rotation.set(0,0,0)
      pose.position.set(x,y+.36,z)
      pose.scale.set(.105,.125,.105)
      add(bulbs)
    }
    bulbs.visible=night>.12
    bulbs.material.color.setRGB(1,.54+night*.29,.05+night*.29)
    glow.material.uniforms.alpha.value=night*.89
    halos.material.uniforms.opacity.value=night*.87
    glow.visible=halos.visible=night>0
    for(let i=0;i<9;i++) {
      const p=(time*.39+i/9)%1
      puff(-1.81-p*.32,1.191+p*.92,.193,.075*Math.sin(p*Math.PI),night>.6?0x697fa0:0xe8f6fa)
    }
  }
  function citizens(time,alarm,repair) {
    function walk(mesh,x,y,z,yaw,phase,size) {
      if(size<=0) return
      pose.position.set(x,y+Math.abs(Math.sin(phase))*.017,z)
      pose.rotation.set(0,yaw,Math.sin(phase)*.108,'YXZ')
      pose.scale.setScalar(size)
      add(mesh,mesh===guards?paints[faction][2]:undefined)
    }
    // The road continues down the footbridge and onto the market square.
    const ground=x=>.072+.52*T.MathUtils.clamp((.59-x)/1.8,0,1)
    for(let i=0;i<4;i++) {
      const travel=(time*.105+i/4)%1
      const u=1-Math.abs(travel*2-1)
      const x=lerp(lerp(-1.35,1.83,u),i%2?1.74:-1.62,alarm)
      const z=lerp(travel<.5 ? .61 : .77,i%2 ? .184 : .334,alarm)
      walk(crowd,x,ground(x),z,travel<.5?Math.PI/2:-Math.PI/2,time*11+i,
        .235*(1-alarm**5))
    }
    for(let i=0;i<3;i++) {
      const a=time*.82+i*.39
      const x=lerp(-.086+1.41*Math.sin(a),1.16+i*.269,alarm)
      walk(guards,x,ground(x),.695+.175*alarm,lerp(Math.cos(a)*3,.413,alarm),time*9+i,.243)
    }
    const trip=(1+Math.cos(time*1.72))/2
    walk(crowd,1.53,.09,.83+trip*.9,Math.sin(time*1.72)>0?Math.PI:0,
      time*11,.253*(1-alarm))
    for(const side of [-1,1]) {
      const u=.5+.5*Math.sin(time*2.76+side)
      walk(crowd,1.67+.657*u,.046,1.207-.365*u+side*.115,u*2.55,time*14,.247*repair)
    }
  }
  function assault(time,damage,repair,impact,smoke) {
    frame.scale.y=repair
    frame.visible=repair>0
    for(let i=0;i<16 && smoke;i++) {
      const p=(i/16+time*.49)%1
      puff(2.26+p*p*.78+.083*Math.sin(i),.556+1.94*p,.31+.132*Math.cos(i),
        (.16+.17*p)*smoke*Math.sin(p*Math.PI),[0x353046,0x514755,0x716279][i%3])
    }
    if(damage) for(let j=0;j<10;j++) {
      puff(2.33+.436*Math.sin(21*j),.055,.46+.364*Math.cos(j),.093*damage,j%2?0x633a34:0xad6639)
    }
    for(let i=0;i<26;i++) {
      const p=repair?(time*2+i/26)%1:(impact-i*.013)*1.63
      if(p<0||p>1) continue
      const r=(repair ? .46 : 1.19)*p
      puff(2.25+r*Math.cos(i),.527+1.83*p*(1-p),.417+r*Math.sin(i),
        .072*(1-p)*(repair||1),i%3?0xffac24:0xfff6c1)
    }
  }
  function draw(time,{owner,build,damage,repair,alarm,leave,impact,smoke,night,flash=0}) {
    if(faction!==owner) {
      faction=owner
      for(const mesh of [body,flag,ship]) mesh.repaint(...paints[owner])
    }
    for(const mesh of groups) mesh.count=0
    tower.scale.y=1-.19*flash**3
    tower.position.y=.55*(1-tower.scale.y)
    flag.rotation.y=.162*Math.sin(time*3.25)
    light(time,night)
    water(time)
    dock.rotation.z=-damage*.287
    dock.position.y=.038-damage*.097
    // A departing civilian ship must not cross a playable flight path.
    ship.scale.setScalar(1-leave)
    ship.visible=ship.scale.x>0
    ship.position.set(3.156+.44*leave,.013+.056*Math.sin(time*1.55)+leave,
      1.691+.062*Math.cos(time))
    ship.rotation.set(.07*Math.cos(time),.039,.051*Math.sin(time*1.82))
    street(time,build,damage,night)
    citizens(time,alarm,repair)
    assault(time,damage,repair,impact,smoke)
    for(const mesh of groups) {
      mesh.instanceMatrix.needsUpdate=true
      if(mesh.instanceColor) mesh.instanceColor.needsUpdate=true
    }
  }
  return {draw,body,ship,dock}
}
