import * as T from 'three'
import {mergeGeometries} from 'three/addons/utils/BufferGeometryUtils.js'
import {GLTFLoader} from 'three/addons/loaders/GLTFLoader.js'
import pack from './models/skyrelay.glb?url'
import {horizon} from './horizon.js'

const surface = new T.MeshStandardMaterial({vertexColors:true,flatShading:true,roughness:1})
const windows=surface.clone()
windows.emissive.setHex(0xffb434)
windows.emissiveIntensity=0
// The Blender kit uses GLASS and HONEY for windows, GOLD for mill and factory
// panes. Tag the vertices once, not the flags or trim that share the same gold.
function markWindows(model,panes=[0x48d7f2,0xffea8c]) {
  const colors=panes.map(hex=>new T.Color(hex))
  const tint=model.geometry.attributes.color
  const mask=new Uint8Array(tint.count)
  for(let i=0;i<tint.count;i++) {
    for(const c of colors) {
      if(Math.abs(c.r-tint.getX(i))+Math.abs(c.g-tint.getY(i))+Math.abs(c.b-tint.getZ(i))<.01) mask[i]=1
    }
  }
  model.geometry.setAttribute('pane',new T.BufferAttribute(mask,1))
  model.material=windows
}
windows.onBeforeCompile=shader=>{
  shader.vertexShader='attribute float pane; varying float vPane;\n'+
    shader.vertexShader.replace('#include <begin_vertex>','#include <begin_vertex>\nvPane=pane;')
  shader.fragmentShader='varying float vPane;\n'+
    shader.fragmentShader.replace('#include <emissivemap_fragment>','totalEmissiveRadiance*=vPane;')
}
const loader = new GLTFLoader()
export async function loadModels() {
  const {scene} = await loader.loadAsync(pack)
  const parts = {}
  for (const obj of scene.children) {
    if(obj.name==='Mill' || obj.name==='Factory') markWindows(obj,[0xffbf39])
    else if(obj.name.endsWith('Fort') || obj.name==='Cottage' || obj.name==='Guard') markWindows(obj)
    else obj.material=surface
    obj.castShadow = true
    parts[obj.name] = obj
  }
  return parts
}

export async function loadOverride(url) {
  const {scene:model} = await loader.loadAsync(url)
  const bounds = new T.Box3().setFromObject(model)
  const size = bounds.getSize(new T.Vector3())
  if (!size.y) throw new Error(`Empty model: ${url}`)
  const root = new T.Group()
  model.position.sub(bounds.getCenter(new T.Vector3()))
  model.position.y += size.y/2
  model.traverse(child=>{ child.castShadow=true })
  root.add(model)
  root.scale.setScalar(Math.min(1.95/size.y,1.55/Math.max(size.x,size.z)))
  return root
}

export const radius = [1.47,1.1,1.1,1.23,1.1,1.1,1.47]
let seed = 76
function rand() {
  seed = seed * 16807 % 2147483647
  return seed / 2147483647
}

// Bake the little architectural details into one draw call per rigid piece.
function kit() {
  const pieces = []
  function add(geometry,c,x,y,z,w,h,d,yaw=0) {
    const g = geometry.index ? geometry.toNonIndexed() : geometry
    g.scale(w,h,d).rotateY(yaw).translate(x,y,z)
    const color = new T.Color(c)
    const rgb = new Float32Array(g.attributes.position.count*3)
    for(let i=0;i<rgb.length;i+=3) color.toArray(rgb,i)
    g.setAttribute('color',new T.BufferAttribute(rgb,3))
    pieces.push(g)
  }
  return {
    box: (...args) => add(new T.BoxGeometry(),...args),
    rock: (...args) => add(new T.DodecahedronGeometry(),...args),
    drum: (c,x,y,z,r,b,h,n=8) => add(new T.CylinderGeometry(r,b,h,n),c,x,y,z,1,1,1),
    bake: () => new T.Mesh(mergeGeometries(pieces),surface)
  }
}

export function island(r) {
  const k = kit()
  k.drum(0x454868,0,-.86,0,r,.19,1.42,11)
  k.drum(0xa65c3e,0,-.237,0,r*1.01,r*.91,.285,14)
  k.drum(0x509744,0,-.105,0,r,r*1.015,.122,14)
  k.drum(0x98cb42,0,-.023,0,r*.99,r,.08,14)
  k.drum(0xbf8650,0,.021,0,r*.728,r*.738,.012,32)
  k.drum(0xf6ca83,0,.029,0,r*.705,r*.717,.012,32)
  k.drum(0xc78957,0,.038,0,r*.557,r*.565,.012,24)
  for(let j=0;j<32;j++) {
    const a=j*Math.PI/16,dist=(j%2 ? .67 : .59)*r
    k.box(j%3?0xfad99b:0xe4ab6e,Math.sin(a)*dist,.036,Math.cos(a)*dist,.093*r,.004,.04*r,a)
  }
  for(let j=0;j<18;j++) {
    const a=j*2*Math.PI/18, x=Math.sin(a)*r,z=Math.cos(a)*r
    const h=.35+rand()*.67
    k.rock([0x525373,0x6a627a,0x826473][j%3],x*.72,-.32-h*.45,z*.72,.26*r,h*.81,.24*r,a)
    if(j%3===0) {
      k.rock(0x69ae37,x*.88,-.068,z*.88,.205,.153,.185)
      k.rock(0x408649,x*.974,-.185,z*.974,.089,.23,.114)
    }
    if([5,8,10,13].includes(j)) {
      const s=(.53+rand()*.25)*r
      k.box(0x79372d,x*.85,.15*s,z*.85,.082*s,.31*s,.082*s)
      for(let l=0;l<3;l++) k.drum([0x106959,0x229459,0x67b63a][l],x*.85,(.34+l*.164)*s,z*.85,0,(.219-l*.032)*s,.425*s,7)
    } else if([1,3,6,12,15,17].includes(j)) {
      k.rock(0x438e41,x*.88,.065*r,z*.88,.096*r,.07*r,.095*r)
      for(let b=0;b<4;b++) {
        k.rock(b%2?0xffdc45:0xfff7d9,x*.88+(rand()-.5)*.12*r,.13*r,z*.88+(rand()-.5)*.12*r,.027*r,.026*r,.028*r)
      }
    }
  }
  for(let j=0;j<6;j++) k.box(0xffdfaa,0,.044,(.4+j*.101)*r,.202*r,.02,.088*r)
  for(const x of [-.168*r,.168*r]) {
    k.box(0x71372c,x,.098*r,r*.868,.049*r,.19*r,.049*r)
    k.box(0xffe297,x,.186*r,r*.868,.072*r,.078*r,.072*r)
    k.drum(0x915642,x,.25*r,r*.868,0,.076*r,.064*r,4)
  }
  const land=k.bake()
  land.receiveShadow=true
  return land
}

export const factions=['Neutral','Blue','Red','Amber','Jade']
export const colors=['#94a5b6','#4cb6ff','#ff6651','#ffbf37','#28dc99']
export const fills=['#344252','#1058b9','#bc372a','#995302','#096449']

const haloGeometry=new T.TorusGeometry(.49,.018,6,36)
const haloMaterial=new T.MeshBasicMaterial({color:0xffdf63})
const lightMaterial=new T.MeshBasicMaterial({color:0x50fff0})
const starGeometry=new T.OctahedronGeometry(.34)
export function building(parts,override,owner,kind,r) {
  const group=new T.Group()
  group.position.y=.048
  if(kind==='lantern') {
    const star=new T.Mesh(starGeometry,lightMaterial)
    star.name='Sunstone'
    star.scale.y=1.45
    const halo=new T.Mesh(haloGeometry,haloMaterial)
    halo.name='Halo'
    halo.position.y=1.36
    group.add(parts.Lantern.clone(),star,halo)
  } else if(kind==='factory') {
    group.add(parts.Factory.clone(),parts.Gear.clone())
  } else if(kind==='guard') {
    group.add(parts.Guard.clone())
  } else if(kind==='beacon') {
    group.add(parts.Sanctum.clone(),parts.Sunstone.clone())
    const halo=new T.Mesh(haloGeometry,haloMaterial)
    halo.name='Halo'
    halo.position.y=1.36
    group.add(halo)
  } else if(override) {
    group.add(override.clone())
  } else if(!owner) {
    group.add(parts.Mill.clone(),parts.Sails.clone())
  } else {
    group.add(parts[factions[owner]+'Fort'].clone())
  }
  group.scale.setScalar(r*(owner && kind==='tower' ? .71 : .79))
  return group
}

function airship(color) {
  const k=kit()
  const bands=[[-.97,.19],[-.64,.47],[-.21,.82],[.27,.86],[.66,.67],[.94,.31],[1,.008]]
  for(let i=1;i<bands.length;i++) {
    const [bottom,r]=bands[i-1], [top,t]=bands[i]
    k.drum(i%2?color:0xffebcf,0,(top+bottom)/2,0,t,r,top-bottom,12)
  }
  k.drum(0x81543d,0,-1.45,0,.24,.19,.269)
  k.drum(0xe5aa58,0,-1.303,0,.258,.258,.052)
  for(const x of [-.144,.144]) for(const z of [-.144,.144]) {
    k.box(0x81543d,x,-1.1,z,.023,.478,.023)
  }
  return k.bake()
}

export function sky(scene) {
  const ambient=new T.HemisphereLight(0xf4ffff,0xf0c2cd,1.72)
  scene.add(ambient)
  const sun=new T.DirectionalLight(0xfff0d3,2.35)
  sun.position.set(-8,12,5)
  sun.castShadow=true
  sun.shadow.mapSize.set(2048,2048)
  Object.assign(sun.shadow.camera,{left:-9,right:9,top:9,bottom:-9,near:1,far:36})
  sun.shadow.camera.updateProjectionMatrix()
  sun.shadow.normalBias=.016
  sun.shadow.bias=-.0002
  sun.shadow.radius=2
  scene.add(sun)
  scene.add(sun.target)
  return horizon(scene,sun,ambient,airship(0xff8649),windows)
}
