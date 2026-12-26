// Run with Node 22+ alongside the WebXR checkout. No browser is needed by Unity.
import {createRequire} from 'node:module'
import {writeFileSync,readFileSync} from 'node:fs'
import {fileURLToPath} from 'node:url'
const web=fileURLToPath(new URL('../../../skyrelay-vibelab/',import.meta.url))
const out=fileURLToPath(new URL('../Assets/Skyrelay/Resources/',import.meta.url))
const skyOnly=process.argv.includes('--sky')
const portOnly=process.argv.includes('--port')
const require=createRequire(web+'package.json')
const {chromium}=require('playwright-core')
const {createServer}=await import(require.resolve('vite'))
const server=await createServer({root:web,cacheDir:fileURLToPath(new URL('../Library/skyrelay-vite/',import.meta.url)),server:{host:'127.0.0.1',watch:null,hmr:false},
  plugins:[{name:'bake',transform(code,id){
    // Use a fixed tangent plane per cloud so cubemap edges agree.
    if(id.endsWith('/voyage.js'))return code
      .replace('gate.scale.setScalar(portrait ? .64 : 1)','gate.scale.setScalar(.43)')
      .replace('pose.scale.setScalar(i===0?1.2:.92)','pose.scale.setScalar(i===0?.54:.39)')
      .replace('sail(port || region===2,','sail(false,')
      .replace('weather(region)','weather(0)') // Rain moves in the native scene.
    if(id.endsWith('/horizon.js'))return code
      // A shallow horizon, smaller ranges and more aerial perspective for the level tabletop.
      .replace('const pitch=xr ? .22','const pitch=xr ? .116')
      .replace('xr ? .32','xr ? .112')
      .replace('*.7854','*.373')
      .replace('position.x+sector','2.*position.x+sector')
      .replace('.59:.26','.74:.54')
      .replace('.77 : .92','.63 : .72')
      // Native animates the flock and aircraft in tracking space.
      .replace('fly(time,pitch,night)','')
      .replace('const fly=swifts(scene)','')
      .replace('balloon.visible=region<3 && !mode','balloon.visible=false')
      .replace('high?54:low?26:34','high?67:low?39:45')
      .replace('material,86','material,144')
      .replace('i>=51','i>=73')
      .replace('-.66+s*.28','-.77+s*.42')
      .replace('-.22+s*.125','-.26+s*.117')
      .replace('center.xy+=position.xy*size*length(modelMatrix[0].xyz);',`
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
  if(!skyOnly){
  if(!portOnly)await page.screenshot({path:fileURLToPath(new URL('../Web-reference.png',import.meta.url))})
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
    // Keep the moving parts out of the static harbor. Reuse the original local ship pivot.
    const {land:port,port:{hits:[body,ship]}}=stage.towers[5]
    port.traverse(o=>{
      if(o.isInstancedMesh && (o.name==='Villager'||o.name==='Steward'))o.visible=false
      if(o.repaint && o!==body && o!==ship)o.visible=false // Unity supplies its own standard.
    })
    for(const obj of [body,ship]) {
      obj.repaint(0x1260df,0x46baff)
      const c=obj.geometry.attributes.color
      for(let i=0;i<c.count;i++){
        const color=new T.Color().fromBufferAttribute(c,i).getHex()
        if(color===0x1260df||color===0x46baff)c.setXYZ(i,color===0x1260df?2:3,0,0)
      }
    }
    bake('Ferry',ship,true)
    ship.visible=false
    bake('Windport',port)
    for(const [index,name] of [[0,'Island'],[1,'Islet']]){
      const {land,keep}=stage.towers[index]
      keep.visible=false
      bake(name,land)
    }
    return {meshes,maps}
  })
  if(!portOnly)writeFileSync(out+'Voyage.json',JSON.stringify({maps}))
  const blocks=[]
  if(portOnly) {
    const pack=readFileSync(out+'Isles.bytes')
    for(let i=0;i<pack.length;){
      const start=i, size=pack[i++], name=pack.toString('utf8',i,i+size)
      i+=size
      i+=4+24*pack.readInt32LE(i)
      if(name!=='Windport' && name!=='Ferry')blocks.push(pack.subarray(start,i))
    }
  }
  for(const [name,values] of Object.entries(meshes)){
    if(portOnly && name!=='Windport' && name!=='Ferry')continue
    if(!values.length)continue
    const header=Buffer.alloc(5+name.length)
    header.writeUInt8(name.length)
    header.write(name,1)
    header.writeInt32LE(values.length/6,1+name.length)
    blocks.push(header,Buffer.from(new Float32Array(values).buffer))
    console.log(name,values.length/18)
  }
  writeFileSync(out+'Isles.bytes',Buffer.concat(blocks))
  }
  // Capture the distant atmosphere alone. All nearby objects stay stereoscopic.
  for(let region=0;!portOnly&&region<5;region++){
    const faces=await page.evaluate(region=>{
      const {T,drift,backdrop,renderer,camera}=kit
      renderer.setAnimationLoop(null)
      renderer.setSize(1536,1536)
      const eye=new T.PerspectiveCamera(90,1,.025,180)
      drift.change(region,0)
      drift.update(4,camera,true,0,region===0?'day':'')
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
