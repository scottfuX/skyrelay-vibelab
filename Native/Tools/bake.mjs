// Run with Node 22+ alongside the WebXR checkout. No browser is needed by Unity.
import {createRequire} from 'node:module'
import {writeFileSync} from 'node:fs'
import {fileURLToPath} from 'node:url'
const web=fileURLToPath(new URL('../../skyrelay-vibelab/',import.meta.url))
const out=fileURLToPath(new URL('../Assets/Skyrelay/Resources/',import.meta.url))
const require=createRequire(web+'package.json')
const {chromium}=require('playwright-core')
const {createServer}=await import(require.resolve('vite'))
const server=await createServer({root:web,server:{host:'127.0.0.1',watch:null,hmr:false},
  plugins:[{name:'bake',transform(code,id){
    // Use a fixed tangent plane per cloud so cubemap edges agree.
    if(id.endsWith('/horizon.js'))return code.replace('center.xy+=position.xy*size*length(modelMatrix[0].xyz);',`
      vec3 right=vec3(cos(a),0.,sin(a));
      vec3 up=normalize(cross(right,point));
      center=modelViewMatrix*vec4(point+right*position.x*size.x+up*position.y*size.y,1.);
    `)
    if(id.endsWith('/main.js'))return code+`
      window.kit={T,parts,renderer,drift,backdrop,scene,board,stage,game,camera,Match,chapterFor}
    `
  }}]})
await server.listen()
const browser=await chromium.launch({args:['--enable-unsafe-swiftshader']})
try {
  const page=await browser.newPage()
  page.on('pageerror',console.error)
  await page.setViewportSize({width:1600,height:1000})
  await page.goto(server.resolvedUrls.local[0]+'?harbor=1')
  await page.waitForFunction(()=>window.kit)
  await page.waitForTimeout(700)
  await page.screenshot({path:fileURLToPath(new URL('../Web-reference.png',import.meta.url))})
  const {meshes,maps}=await page.evaluate(async()=>{
    const {T,parts,drift,stage,Match,chapterFor}=kit
    const {names}=await import('/campaign.js')
    const maps=Array.from({length:23},(_,i)=>{
      const m=new Match(i),{scale,x,z,islands}=m.field
      const routes=[]
      m.routes.forEach((row,a)=>row.forEach(({blocked,hits},b)=>{
        routes.push({blocked:!!blocked,hits:blocked?[]:hits.map(h=>({index:m.obstacles.indexOf(h.object),at:h.at}))})
      }))
      return {title:i?names[i]:'风汐港',region:chapterFor(i),scale,routes,
        towers:m.towers.map((t,j)=>({...t,point:islands[j]})),
        obstacles:m.obstacles.map(o=>({...o,x:(o.x-x)*scale,z:(o.z-z)*scale}))}
    })
    // Flatten Three instance transforms, keeping the low-poly face colors.
    const meshes={}
    function bake(name,root,local=false){
      const data=[]
      const p=new T.Vector3(),c=new T.Color(),tint=new T.Color(),matrix=new T.Matrix4()
      root.updateWorldMatrix(true,true)
      const inverse=root.matrixWorld.clone().invert()
      root.traverseVisible(o=>{
        if(!o.isMesh||!o.material.visible||o.material.opacity<.5)return
        const {index,attributes:{position,color}}=o.geometry
        for(let j=0;j<(o.isInstancedMesh?o.count:1);j++){
          matrix.identity()
          tint.set(0xffffff)
          if(o.isInstancedMesh){
            o.getMatrixAt(j,matrix)
            if(o.instanceColor)o.getColorAt(j,tint)
          }
          if(o.material.color)tint.multiply(o.material.color)
          if(!local)matrix.premultiply(o.matrixWorld).premultiply(inverse)
          for(let k=0;k<(index??position).count;k++){
            const i=index?index.getX(k):k
            p.fromBufferAttribute(position,i).applyMatrix4(matrix)
            c.set(0xffffff)
            if(color)c.fromBufferAttribute(color,i)
            c.multiply(tint)
            data.push(p.x,p.y,-p.z,c.r,c.g,c.b)
          }
        }
      })
      meshes[name]=data
    }
    for(const [name,obj] of Object.entries(parts))bake(name,obj)
    bake('Whale',drift.whale)
    const port=stage.towers[5].land
    bake('Windport',port)
    for(const [index,name] of [[0,'Island'],[1,'Islet']]){
      const {land,keep}=stage.towers[index]
      keep.visible=false
      bake(name,land)
    }
    return {meshes,maps}
  })
  writeFileSync(out+'Voyage.json',JSON.stringify({maps}))
  const blocks=[]
  for(const [name,values] of Object.entries(meshes)){
    if(!values.length)continue
    const header=Buffer.alloc(5+name.length)
    header.writeUInt8(name.length)
    header.write(name,1)
    header.writeInt32LE(values.length/6,1+name.length)
    blocks.push(header,Buffer.from(new Float32Array(values).buffer))
    console.log(name,values.length/18)
  }
  writeFileSync(out+'Isles.bytes',Buffer.concat(blocks))
  // Capture the distant atmosphere alone. All nearby objects stay stereoscopic.
  for(let region=0;region<5;region++){
    const faces=await page.evaluate(region=>{
      const {T,drift,backdrop,renderer,camera}=kit
      renderer.setAnimationLoop(null)
      renderer.setSize(1536,1536)
      const eye=new T.PerspectiveCamera(90,1,.025,180)
      drift.change(region,0)
      drift.update(4,camera,false,0,region===0?'day':'')
      drift.whale.visible=false
      return [[0,0,-1],[1,0,0],[0,0,1],[-1,0,0],[0,1,0],[0,-1,0]].map(([x,y,z])=>{
        eye.up.set(0,y?0:1,y)
        eye.lookAt(x,y,z)
        renderer.render(backdrop,eye)
        return renderer.domElement.toDataURL('image/jpeg',.96).split(',')[1]
      })
    },region)
    faces.forEach((face,i)=>writeFileSync(out+`Sky${region}_${i}.jpg`,Buffer.from(face,'base64')))
  }
} finally {await browser.close();await server.close()}
