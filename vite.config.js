import {defineConfig} from 'vite'
import {existsSync,readFileSync} from 'node:fs'

function httpsConfig() {
  if(process.env.SKYRELAY_HTTPS!=='1') return undefined
  const key=new URL('./certs/skyrelay-server.key',import.meta.url)
  const cert=new URL('./certs/skyrelay-server.crt',import.meta.url)
  if(!existsSync(key) || !existsSync(cert)) {
    throw new Error('缺少局域网 HTTPS 证书，请先运行 npm run cert:https')
  }
  return {key:readFileSync(key),cert:readFileSync(cert)}
}

// Keep the shared engine cacheable when only maps, art or game rules change.
export default defineConfig({
  base:'./',
  server:{
    https:httpsConfig()
  },
  build:{
    rollupOptions:{
      output:{
        manualChunks(id) {
          if(id.endsWith('/three/build/three.core.js')) return 'three-core'
          if(id.endsWith('/three/build/three.module.js')) return 'three-renderer'
        }
      }
    }
  }
})
