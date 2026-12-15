import * as T from 'three'

const tau=2*Math.PI
const smooth=T.MathUtils.smoothstep

// Camera-facing soft discs, with the model scale included for the two XR eyes.
export function haze(parent,discs,color,additive=false,capacity=discs.length) {
  const material=new T.ShaderMaterial({
    uniforms:{tint:{value:new T.Color(color)},opacity:{value:1}},
    transparent:true,depthWrite:false,blending:additive?T.AdditiveBlending:T.NormalBlending,
    vertexShader:`varying vec2 p;
      void main(){
        p=uv-.5;
        vec4 center=modelViewMatrix*instanceMatrix[3];
        center.xy+=position.xy*vec2(instanceMatrix[0].x,instanceMatrix[1].y)*length(modelMatrix[0].xyz);
        gl_Position=projectionMatrix*center;
      }`,
    fragmentShader:`varying vec2 p;uniform vec3 tint;uniform float opacity;
      void main(){
        float a=1.-smoothstep(.04,.5,length(p));
        gl_FragColor=vec4(tint,a*a*opacity);
        #include <colorspace_fragment>
      }`
  })
  const mesh=new T.InstancedMesh(new T.PlaneGeometry(),material,capacity)
  mesh.count=discs.length
  discs.forEach(([x,y,z,w,h],i)=>mesh.setMatrixAt(i,new T.Matrix4().makeScale(w,h,1).setPosition(x,y,z)))
  mesh.frustumCulled=false
  mesh.renderOrder=additive?2:-2
  parent.add(mesh)
  return mesh
}

export function cascade(parent) {
  const positions=[],colors=[],indices=[]
  const path=[[-.51,.558,1],[.21,.562,1],[.33,.537,1.03],[.425,.389,.95],[.54,.11,.96],
    [.71,.06,1],[1.02,.066,1.19],[1.13,.021,1.29],[1.26,-.17,1.22],
    [1.37,-.95,1.16],[1.43,-1.64,1.08],[1.49,-2.45,1.32]]
  for(let i=0;i<12;i++) {
    const c=new T.Color([0xd8fff8,0x65eafd,0x139bce,0x37deed,0x2eabdc,0x0bc6d9][Math.min(i,11-i)])
    for(const [j,[z,y,w]] of path.entries()) {
      const n=positions.length/3
      for(const x of [i-6,i-5]) {
        positions.push(-.465+x*.052*w,y,z+.021*Math.sin(x*4))
        colors.push(c.r,c.g,c.b,1-smooth(-y,.8,2.45))
      }
      if(j) indices.push(n-2,n-1,n,n,n-1,n+1)
    }
  }
  const g=new T.BufferGeometry()
  g.setAttribute('position',new T.Float32BufferAttribute(positions,3))
  g.setAttribute('color',new T.Float32BufferAttribute(colors,4))
  g.setIndex(indices)
  const river=new T.Mesh(g,new T.MeshLambertMaterial({vertexColors:true,side:T.DoubleSide,
    transparent:true,depthWrite:false,forceSinglePass:true}))
  const foam=new T.InstancedMesh(new T.IcosahedronGeometry(.03),new T.MeshBasicMaterial({color:0xc5fff8}),54)
  foam.frustumCulled=false
  parent.add(river,foam)
  const pose=new T.Object3D()
  return time=>{
    for(let i=0;i<foam.count;i++) {
      const t=(i*.618+time*(.62+i%3*.09))%1
      const x=-.465+.32*Math.sin(i*9)
      if(i<36) {
        pose.position.set(x,.046-2.2*t*t,1.164+.33*Math.sqrt(t))
        pose.scale.set(.42,1+12*t,.47).multiplyScalar(1-t)
      } else {
        pose.position.set(x,.09+.139*Math.sin(t*Math.PI),.5+.38*t)
        pose.scale.setScalar(1.65*(1-t))
      }
      pose.updateMatrix()
      foam.setMatrixAt(i,pose.matrix)
    }
    foam.instanceMatrix.needsUpdate=true
  }
}

export function signal(parent) {
  const lamp=new T.Mesh(new T.CylinderGeometry(.303,.303,.457,12),new T.MeshBasicMaterial({color:0xffee93}))
  lamp.position.set(-1.36,2.616,-.28)
  const cone=new T.CylinderGeometry(.106,.87,4.7,20,1,true).rotateZ(Math.PI/2).translate(2.35,0,0)
  const tint=[]
  for(let i=0;i<cone.attributes.position.count;i++) {
    tint.push(1,.86,.37,cone.attributes.position.getX(i)<1?.345:0)
  }
  cone.setAttribute('color',new T.Float32BufferAttribute(tint,4))
  const beam=new T.Mesh(cone,new T.MeshBasicMaterial({transparent:true,vertexColors:true,
    depthWrite:false,side:T.DoubleSide,forceSinglePass:true,blending:T.AdditiveBlending}))
  beam.position.copy(lamp.position)
  const halo=haze(parent,[[-1.36,2.616,-.28,2.43,2.15]],0xffbf56,true)
  parent.add(lamp,beam)
  return (time,night)=>{
    beam.rotation.y=-time*tau/8
    beam.material.opacity=night*.64
    lamp.scale.x=lamp.scale.z=1+night*.045
    halo.material.uniforms.opacity.value=night*.74
    halo.visible=beam.visible=lamp.visible=night>.01
  }
}
