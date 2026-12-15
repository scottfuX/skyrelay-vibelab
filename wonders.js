import * as T from 'three'

// Bake the current and its foamy edges into a single translucent ribbon mesh.
function waterfall() {
  const vertices=[],colors=[],faces=[]
  const blue=new T.Color(0x0aa4ce),white=new T.Color(0xc2fffa)
  const steps=[
    [.67,.09,1,1],[.99,.09,1.1,1],[1.16,.02,1.17,1],[1.28,-.18,1.04,.96],
    [1.36,-.68,.93,.93],[1.42,-1.54,.79,.79],[1.56,-2.24,.74,.48],[1.81,-3.26,1.15,0]
  ]
  for(let i=0;i<9;i++) {
    const color=blue.clone().lerp(white,[1,.4,.07,.54,.16,.1,.34,.18,1][i])
    for(const [j,[z,y,width,alpha]] of steps.entries()) {
      const n=vertices.length/3
      for(const x of [i-4.5,i-3.5]) {
        vertices.push(x*.076*width,y*(1+.07*Math.cos(x*3)),z+.021*Math.sin(x*7))
        colors.push(color.r,color.g,color.b,alpha)
      }
      if(j) faces.push(n-2,n-1,n,n,n-1,n+1)
    }
  }
  const geometry=new T.BufferGeometry()
  geometry.setAttribute('position',new T.Float32BufferAttribute(vertices,3))
  geometry.setAttribute('color',new T.Float32BufferAttribute(colors,4))
  geometry.setIndex(faces)
  const material=new T.MeshBasicMaterial({vertexColors:true,transparent:true,depthWrite:false,side:T.DoubleSide})
  material.forceSinglePass=true
  return new T.Mesh(geometry,material)
}

export function wonders(root,game,towers) {
  let water
  const falls=[]
  game.towers.forEach((tower,i)=>{
    if(!(tower.elevation>0)) return
    water??=waterfall()
    const mesh=water.clone()
    const {land,r}=towers[i]
    mesh.position.copy(land.position)
    mesh.scale.set(r,1,r)
    mesh.rotation.y=tower.x<0?-.78:.7
    mesh.updateMatrix()
    root.add(mesh)
    falls.push({mesh,tower})
  })
  const gems=new T.InstancedMesh(new T.OctahedronGeometry(),new T.MeshBasicMaterial(),
    falls.length*30+game.towers.length*20)
  gems.frustumCulled=false
  gems.instanceMatrix.setUsage(T.DynamicDrawUsage)
  root.add(gems)
  const pose=new T.Object3D()
  const pearl=new T.Color(0xe5fffb),mint=new T.Color(0x52ffcf),gold=new T.Color(0xffdf75)
  function gem(color,w,h) {
    pose.scale.set(w,h,w)
    pose.updateMatrix()
    gems.setMatrixAt(gems.count,pose.matrix)
    gems.setColorAt(gems.count++,color)
  }
  function draw(time,casting) {
    gems.count=0
    for(const {mesh,tower} of falls) {
      mesh.visible=!tower.hidden
      if(!mesh.visible) continue
      for(let j=0;j<30;j++) {
        const t=(j*.618+time*(.63+.07*(j%5)))%1
        const edge=j%2?-1:1
        pose.position.set(edge*(.14+.28*Math.sin(j*3.1)),.06-2.9*t*t,1.1+t*.64)
        pose.position.applyMatrix4(mesh.matrix)
        const size=.035*(1-t)
        gem(pearl,size,size*(1+t*13))
      }
    }
    game.towers.forEach((tower,i)=>{
      const active=tower.blessedUntil>game.time
      if(!active && !(casting && game.canBless(i))) return
      const {land,r}=towers[i]
      for(let j=0;j<20;j++) {
        const a=j*Math.PI/10+time*.8
        const t=(time*.56+j*.618)%1
        const radius=r*(active ? .86+.1*Math.sin(t*6) : 1.1)
        pose.position.set(Math.cos(a)*radius,active ? .1+1.9*t : .15+.045*Math.sin(a*4),Math.sin(a)*radius)
        pose.position.add(land.position)
        const size=active ? .068*Math.sin(t*Math.PI) : .042
        gem(j%3?mint:gold,size,size*2)
      }
    })
    if(gems.count) {
      gems.instanceMatrix.needsUpdate=true
      gems.instanceColor.needsUpdate=true
    }
  }
  function dispose() {
    water?.geometry.dispose()
    water?.material.dispose()
    gems.dispose()
    gems.geometry.dispose()
    gems.material.dispose()
  }
  return {draw,dispose}
}
