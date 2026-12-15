import * as T from 'three'
import {mergeGeometries} from 'three/addons/utils/BufferGeometryUtils.js'

const stone=0xffe1aa,brick=0xb56542,ink=0x15334c,wood=0x793f31
const blue=0x1260df,sky=0x46baff,gold=0xffb731,ivory=0xfff3d3
const surface=new T.MeshStandardMaterial({vertexColors:true,flatShading:true,roughness:1})
const cube=new T.BoxGeometry(),rock=new T.DodecahedronGeometry()

// One draw per independently moving piece. Positions are relative to its pivot.
export function kit() {
  const pieces=[],bands=[]
  let offset=0
  function add(shape,tint,x,y,z,w,h,d,yaw=0,roll=0) {
    const g=shape.index?shape.toNonIndexed():shape.clone()
    g.deleteAttribute('normal')
    g.deleteAttribute('uv')
    g.scale(w,h,d).rotateZ(roll).rotateY(yaw).translate(x,y,z)
    const rgb=new Float32Array(g.attributes.position.count*3)
    const c=new T.Color(tint)
    for(let i=0;i<rgb.length;i+=3) c.toArray(rgb,i)
    if(tint===blue || tint===sky) bands.push([offset,offset+rgb.length,tint===sky])
    offset+=rgb.length
    g.setAttribute('color',new T.BufferAttribute(rgb,3))
    pieces.push(g)
  }
  const box=(...args)=>add(cube,...args)
  const boulder=(...args)=>add(rock,...args)
  function drum(c,x,y,z,bottom,top,h,sides=10,depth=1) {
    add(new T.CylinderGeometry(top,bottom,h,sides),c,x,y,z,1,1,depth)
  }
  function bake(parent,x=0,y=0,z=0) {
    const mesh=new T.Mesh(mergeGeometries(pieces),surface)
    // Only painted stripes, canvas and pennants change when the port changes hands.
    if(bands.length) mesh.repaint=(base,highlight)=>{
      const colors=mesh.geometry.attributes.color
      for(const [start,end,bright] of bands) {
        const c=new T.Color(bright?highlight:base)
        for(let i=start;i<end;i+=3) c.toArray(colors.array,i)
      }
      colors.needsUpdate=true
    }
    mesh.receiveShadow=mesh.castShadow=true
    mesh.position.set(x,y,z)
    parent.add(mesh)
    return mesh
  }
  return {box,stone:boulder,drum,bake}
}

function bluff(k,x,y,z,r,depth) {
  const column=(color,h,base,top,height)=>k.drum(color,x,y+h,z,base*r,top*r,height,14,depth)
  column(0x394462,-1.055,.34,.95,1.51)
  column(0xa15e4c,-.34,.91,1.01,.32)
  column(0x518648,-.153,1.012,1,.16)
  column(0x9ccc56,-.042,1,.97,.085)
  for(let j=0;j<14;j++) {
    const a=(j+.5)*Math.PI/7,s=Math.sin(a),c=Math.cos(a)
    const h=.57+.37*(1+Math.cos(j*7.3))
    k.stone([0x705870,0x4d5571,0x88665f][j%3],x+s*r*.686,y-.29-h/2,z+c*r*depth*.686,
      .294*r,h*.695,.298*r*depth,a)
    if(j%3) {
      k.stone(0x388356,x+s*r*.96,y-.163,z+c*r*depth*.96,.26,.149,.208)
      k.stone(0x87ba3d,x+s*r*.95,y-.068,z+c*r*depth*.95,.16,.092,.162)
    }
  }
}

function pine(k,x,y,z,size) {
  k.box(wood,x,y+size*.27,z,.08,size*.54,.08)
  for(let i=0;i<3;i++) {
    k.drum([0x07535d,0x118267,0x64b947][i],x,y+size*(.43+i*.21),z,
      size*(.29-.048*i),0,size*.55,7)
  }
}

export function terrain(parent) {
  const k=kit()
  bluff(k,-1.36,.52,-.28,1.45,.93)
  bluff(k,1.18,0,-.07,1.84,.91)
  bluff(k,1.36,.48,-1.04,1.21,.72)
  // Two quays at different heights, linked by the sloping timber footbridge.
  for(const [x,y,z,r] of [[-1.36,.52,-.28,1.02],[1.21,0,.18,1.2],[1.36,.48,-1.04,.94]]) {
    k.drum(0xe7a46b,x,y+.009,z,r,r,.025,16,.87)
    k.drum(0xffda93,x,y+.024,z,r*.96,r*.96,.012,16,.87)
  }
  for(let i=0;i<8;i++) {
    k.box(i%2?stone:ivory,.83,.47-.063*i,-.745+i*.108,.53,.104,.135)
    k.box(0xa46640,1.44,.041,.65+.132*i,.39,.035,.115)
  }
  for(const side of [-1,1]) {
    k.box(wood,-.31,.173,.69+side*.213,1.89,.125,.082,0,-.285)
    k.box(0xbf6a35,-.31,.529,.69+side*.23,1.93,.045,.059,0,-.285)
  }
  for(let i=0;i<=16;i++) {
    const x=-1.22+i*.113,y=.554-i*.032
    k.box(i%3?0xce8b50:0xe9af6b,x,y,.69,.108,.075,.55,0,-.285)
    if(i%4===0) for(const s of [-1,1]) {
      k.box(wood,x,y+.067,.69+s*.233,.068,.51,.068)
      k.box(gold,x,y+.324,.69+s*.233,.088,.046,.088)
    }
  }
  for(const args of [[-2.49,.52,-.31,.78],[-2.19,.52,-.96,1.06],[-1.91,.52,-1.29,.67],
    [-.42,.52,-.94,.64],[.09,0,-.87,.95],[.53,.48,-1.35,.74],[1.89,.48,-1.45,.7],
    [2.15,.48,-1.1,.93],[2.71,0,-.42,1.03],[2.86,0,-.13,.68],[-2.28,.52,.39,.47]]) pine(k,...args)
  for(const [x,y,z] of [[-2.07,.52,.73],[-1.78,.52,.84],[-.3,.52,.16],[.12,0,.73],
    [.44,0,1.14],[.85,0,1.32],[2.49,0,.76],[1.77,.48,-.47],[2.14,.48,-.62]]) {
    k.stone(0x40934b,x,y+.043,z,.28,.19,.22)
    k.stone(0x86c743,x+.15,y+.077,z+.014,.16,.144,.162)
    for(let j=0;j<5;j++) k.stone(j%2?ivory:gold,x+.12*Math.sin(j*4),y+.2+.044*Math.sin(j),z+.09,.041,.042,.038)
  }
  k.bake(parent)
}

export function lighthouse(parent) {
  const k=kit()
  const tier=(c,y,r,t,h)=>k.drum(c,0,y+h/2,0,r,t,h,12)
  tier(brick,0,.63,.61,.15)
  tier(stone,.15,.592,.52,.27)
  tier(ink,.41,.55,.55,.062)
  tier(blue,.47,.535,.49,.31)
  tier(ivory,.78,.49,.411,.58)
  tier(blue,1.36,.411,.38,.21)
  tier(ink,1.57,.39,.534,.133)
  tier(gold,1.703,.54,.54,.044)
  tier(ink,1.744,.521,.521,.086)
  tier(0xffca4c,1.83,.309,.309,.47)
  tier(ink,2.3,.438,.48,.065)
  tier(blue,2.365,.48,.16,.238)
  tier(sky,2.602,.155,.108,.071)
  tier(gold,2.67,.084,.04,.103)
  tier(wood,2.74,.021,.021,.516)
  tier(gold,3.255,.05,.005,.071)
  for(let i=0;i<12;i++) {
    const a=i*Math.PI/6
    const radial=(c,r,y,w,h,d)=>k.box(c,r*Math.sin(a),y,r*Math.cos(a),w,h,d,a)
    radial(ink,.32,2.07,.036,.49,.058)
    radial(wood,.489,1.925,.032,.21,.033)
    radial(gold,.472,2.013,.263,.027,.032)
    if(i%2===0) {
      radial(ink,.449,1.097,.122,.27,.076)
      radial(0x45c9ee,.491,1.094,.078,.19,.021)
      radial(stone,.486,.954,.16,.037,.077)
    }
  }
  k.box(wood,0,.293,.544,.345,.549,.09)
  k.box(0xc3723c,0,.261,.604,.237,.459,.038)
  k.box(gold,.062,.24,.634,.052,.05,.026)
  k.box(blue,0,.595,.615,.531,.104,.297)
  const body=k.bake(parent,-1.36,.55,-.28)
  const flag=kit()
  for(let i=0;i<10;i++) flag.box(i===1?gold:i<6?blue:sky,.031+i*.064,.02*Math.sin(i*.65),
    .053*Math.sin(i*.65),.078,.306-.048*Math.max(0,i-5),.028,-.49*Math.cos(i*.65))
  return {body,flag:flag.bake(parent,-1.36,3.61,-.28)}
}

export function pier(parent) {
  const k=kit()
  for(let i=0;i<16;i++) k.box(i%3?0xc57a40:0xe3a159,i*.109-.79,0,0,.104,.084,.635)
  for(const s of [-1,1]) {
    k.box(wood,0,-.09,s*.219,1.76,.123,.1)
    for(const x of [-.762,0,.772]) {
      k.drum(wood,x,-.203,s*.277,.057,.075,.739,7)
      k.drum(stone,x,.107,s*.277,.079,.079,.047,7)
    }
  }
  for(const x of [-.593,-.369]) {
    k.box(0x874225,x,.151,.043,.203,.22,.188)
    k.box(0xd59350,x,.15,.043,.212,.144,.197)
    k.box(wood,x,.15,.15,.192,.023,.013,0,.702)
  }
  return k.bake(parent,1.292,.038,1.69)
}

export function boat(parent) {
  const k=kit()
  k.drum(ink,0,.066,0,.54,.831,.353,10,.421)
  k.drum(0xab552a,0,.229,0,.836,.892,.128,10,.42)
  k.drum(gold,0,.309,0,.901,.919,.046,10,.42)
  k.drum(0xe5aa69,0,.341,0,.823,.858,.036,10,.411)
  k.box(wood,-.09,1,0,.055,1.46,.054)
  k.box(wood,-.09,1.51,0,.964,.047,.051)
  // The sail bows out between the yards; the blue stripe reads at tabletop scale.
  for(let i=0;i<11;i++) {
    const a=i*Math.PI/10
    k.box([1,2,8].includes(i)?blue:ivory,-.09,.622+.083*i,.041+.154*Math.sin(a),
      1.08-.027*i,.097,.047)
  }
  k.box(gold,-.09,1.063,.227,.25,.244,.029,0,Math.PI/4)
  k.box(blue,-.09,1.063,.246,.123,.118,.031,0,Math.PI/4)
  k.box(blue,.077,1.651,0,.324,.132,.038)
  for(let i=-2;i<=2;i++) {
    k.box(0xe69d3a,i*.243,.195,.35-.039*i*i,.087,.086,.028,0,.785)
  }
  for(const s of [-1,1]) {
    k.box(wood,s*.717,.423,0,.099,.257,.08)
    k.box(0xffda70,s*.717,.58,0,.103,.121,.094)
  }
  return k.bake(parent)
}
