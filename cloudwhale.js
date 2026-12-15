import * as T from 'three'

const smooth=T.MathUtils.smoothstep
const indigo=0x203678,blue=0x296ac3,teal=0x32bada,pearl=0xfff4cd,gold=0xffbd55

// Axial stations from the tailstock to the chin: x, centre, height, beam.
const hull=[
  [-3.91,.16,.18,.24],[-3.45,.07,.26,.28],[-2.8,.05,.39,.43],
  [-2.14,.11,.54,.56],[-1.44,.12,.74,.76],[-.52,.13,.99,.97],
  [.28,.13,1.15,1.14],[1.23,.11,1.26,1.26],[2.13,.14,1.23,1.21],
  [2.96,.15,1.09,1.07],[3.63,.18,.9,.92],[4.11,.17,.65,.69],
  [4.39,.13,.33,.41],[4.47,.1,.01,.01]
]

function whaleGeometry() {
  const positions=[],colors=[],weights=[]
  const color=new T.Color()
  // Two weights per vertex: flexible fin tips and luminous inlay.
  function face(c,points,light=0) {
    color.setHex(c)
    for(let i=2;i<points.length;i++) {
      for(const [x,y,z,w=0] of [points[0],points[i-1],points[i]]) {
        positions.push(x,y,z)
        colors.push(color.r,color.g,color.b)
        weights.push(w,light)
      }
    }
  }
  function row([x,y,h,r],angle,side) {
    return [x,y+h*Math.cos(angle),side*r*Math.sin(angle)]
  }
  function jewel(x,y,z,r,side,c,light) {
    const tip=[x,y,z+side*r*.52]
    for(let i=0;i<8;i++) {
      const edge=a=>[x+r*Math.cos(a),y+r*Math.sin(a),z]
      face(c,[edge(i*Math.PI/4),edge((i+1)*Math.PI/4),tip],light)
    }
  }
  for(const side of [-1,1]) {
    const bands=[indigo,0x24478e,0x245bab,blue,0x2e91cf,teal,0x143e70,pearl,0xfce4b5,0xe9ccb2,0xadc6d6]
    const angles=[0,.33,.67,1,1.27,1.51,1.79,1.85,2.15,2.48,2.8,Math.PI]
    for(let i=1;i<hull.length;i++) {
      const a=hull[i-1],b=hull[i]
      for(let j=0;j<bands.length;j++) {
        const lo=angles[j],hi=angles[j+1]
        face(bands[j],[row(a,lo,side),row(b,lo,side),row(b,hi,side),row(a,hi,side)])
        if(j>=7 && j<10 && i>6 && i<13) {
          // The darker pleats below the jaw follow each faceted belly panel.
          const groove=(station,t)=>{
            const [x,y,z]=row(station,hi,side)
            const [,low,r]=row(station,lo,side)
            return [x,y+(low-y)*t,z+(r-z)*t+side*.007]
          }
          face(0xad8a6a,[groove(a,0),groove(b,0),groove(b,.065),groove(a,.065)])
        }
      }
    }
    // Swept, tapered flukes and long pectoral fins. The leading edge is gilded.
    function fin(stations,flipper) {
      let last
      for(const [x,y,z,chord] of stations) {
        const bend=flipper ? (z-1)/2 : 0
        const edge=(t,h)=>[x-t*chord,y+h*chord,side*z,bend]
        const band=[edge(0,0),edge(.1,.048),edge(.4,.11),edge(.89,.04),edge(1,0),edge(.38,-.09)]
        const paint=[gold,teal,blue,indigo,pearl,0xb4e0ed]
        if(last) for(let i=0;i<band.length;i++) {
          const j=(i+1)%band.length
          face(paint[i],[last[i],last[j],band[j],band[i]],i===0 ? .54 : 0)
        }
        last=band
      }
    }
    fin([[-3.62,.11,0,1.04],[-3.61,.2,.56,1.26],[-3.92,.43,1.24,1.24],
      [-4.51,.81,1.88,.93],[-5.71,1.05,2.34,.01]],false)
    fin([[1.48,-.24,1,.91],[1.25,-.46,1.55,1.4],[.69,-.74,2.19,1.56],
      [-.18,-1.04,2.87,1.13],[-1.72,-1.13,3.41,.01]],true)
    face(indigo,[[-2.17,.52,0],[-2.36,1.32,0],[-1.66,1.1,.08*side],[-.99,.76,0]])
    face(blue,[[-2.17,.52,0],[-2.36,1.32,0],[-1.83,.74,.18*side]])
    // Amber iris, pupil and tiny catch light.
    jewel(2.37,.074,1.176*side,.224,side,indigo,0)
    jewel(2.37,.074,1.22*side,.177,side,gold,1)
    jewel(2.383,.074,1.271*side,.121,side,0x14233f,0)
    jewel(2.427,.118,1.322*side,.042,side,0xfffbee,1)
    for(let j=0;j<32;j++) {
      const i=2+j%9
      const [x,y,h,r]=hull[i], [nx,ny,nh,nr]=hull[i+1]
      const f=j*.618%1,b=.69+.68*(j*.347%1)
      const size=j%5 ? .042 : .091
      jewel(x+(nx-x)*f,y+(ny-y)*f+(h+(nh-h)*f)*Math.cos(b),
        side*((r+(nr-r)*f)*Math.sin(b)+.014),size,side,j%5?0x9af9ff:gold,1)
    }
  }
  const geometry=new T.BufferGeometry()
  geometry.setAttribute('position',new T.Float32BufferAttribute(positions,3))
  geometry.setAttribute('color',new T.Float32BufferAttribute(colors,3))
  geometry.setAttribute('weight',new T.Float32BufferAttribute(weights,2))
  return geometry
}

function breath(parent) {
  const mesh=new T.InstancedMesh(new T.OctahedronGeometry(),new T.MeshBasicMaterial({
    color:0xceffff,fog:false,transparent:true,depthWrite:false
  }),112)
  mesh.renderOrder=-2
  mesh.frustumCulled=false
  const matrix=new T.Matrix4()
  parent.add(mesh)
  return t=>{
    mesh.visible=t>0 && t<2.6
    if(!mesh.visible) return
    mesh.count=0
    for(let i=0;i<112;i++) {
      const age=(t-i*.009)/1.61
      if(age<=0 || age>=1) continue
      const size=(1-age)*(.048+.025*Math.sin(i*23))
      const height=age*(1-age)*(5+2.5*Math.sin(i*3.972))
      matrix.makeScale(size,size*(1+3*(1-age)),size)
      matrix.setPosition(2.1+age*(Math.cos(i*2.4)*1.35-1.52),1.33+height,age*Math.sin(i*2.4))
      mesh.setMatrixAt(mesh.count++,matrix)
    }
    mesh.instanceMatrix.needsUpdate=true
  }
}

export function cloudwhale(parent,u) {
  const material=new T.ShaderMaterial({
    vertexColors:true,side:T.DoubleSide,transparent:true,forceSinglePass:true,
    uniforms:{...u,veil:{value:0},surface:{value:1}},
    vertexShader:`attribute vec2 weight;
      uniform float clock;
      varying vec3 point,paint;
      varying float inlay;
      void main(){
        vec3 p=position;
        float wave=clock*1.75;
        float tail=smoothstep(-.55,5.75,-p.x);
        p.y+=tail*(.87*sin(wave+p.x*.63)-.68*p.z)+weight.x*.51*sin(wave-.64);
        p.z+=tail*.42*sin(.71*wave+p.x*.56);
        paint=color;
        inlay=weight.y;
        point=p;
        gl_Position=projectionMatrix*modelViewMatrix*vec4(p,1.);
      }`,
    fragmentShader:`varying vec3 point,paint;
      varying float inlay;
      uniform float night,veil,surface;
      uniform vec3 mist,lit;
      void main(){
        vec3 n=normalize(cross(dFdx(point),dFdy(point)));
        float light=.63+.45*dot(n,vec3(-.22,.91,.35));
        vec3 shade=paint*(.35+lit*.78)*light;
        vec3 c=mix(shade,paint*(1.2+night*.85),inlay);
        float foam=smoothstep(-1.,1.,surface*5.-2.+point.y*.27);
        gl_FragColor=vec4(mix(c,mist,veil*(1.-inlay*.7)),foam);
        #include <colorspace_fragment>
      }`
  })
  const whale=new T.Mesh(whaleGeometry(),material)
  whale.renderOrder=-4.5
  whale.name='Cloudwhale'
  parent.add(whale)
  const exhale=breath(whale)
  function update(elapsed,pitch,aspect,xr,watch) {
    const portrait=!xr && aspect<.78
    const period=watch?23:49
    const pass=(elapsed+period*.5-6.2)%period-period*.5
    // The long return leg stays below the cloud deck.
    whale.visible=elapsed!==null && Math.abs(pass)<10
    if(!whale.visible) return 0
    const surface=1-smooth(Math.abs(pass),4,12)
    const heading=pass*(portrait ? .064 : .108)
    const high=xr ? .661 : watch ? .297 : portrait ? .247+.121*smooth(aspect,.51,.74) : .264
    const rise=high-pitch-(1-surface)*(xr ? .86 : .55)
    const radius=30
    whale.position.set(Math.sin(heading)*Math.cos(rise),Math.sin(rise),-Math.cos(heading)*Math.cos(rise)).multiplyScalar(radius)
    whale.rotation.set(.15-pitch*.64,-heading-.1,-.027*pass+.045*Math.sin(elapsed*1.12),'YXZ')
    whale.scale.setScalar(xr ? 2.16 : watch ? (portrait ? .92 : 1.71) : portrait ? .78 : 1.12)
    material.uniforms.surface.value=surface
    material.uniforms.veil.value=(watch || xr ? .063 : .164)+.64*(1-surface)
    exhale(pass+2.84)
    return 1-smooth(Math.abs(pass),1,6)
  }
  return {whale,update}
}
