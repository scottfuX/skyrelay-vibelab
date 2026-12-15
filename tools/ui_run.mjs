// Exercise the production page, including navigation and browser-local progression.
import assert from 'node:assert/strict'
import {chromium} from 'playwright-core'
import {preview} from 'vite'

const server=await preview({preview:{host:'127.0.0.1',port:5205,open:false}})
const browser=await chromium.launch({args:['--enable-unsafe-swiftshader']})
const url=server.resolvedUrls.local[0]
const errors=[]
const key='skyrelay.progress.v1'
async function viewport(width,height,touch) {
  const page=await browser.newPage({viewport:{width,height},hasTouch:touch,isMobile:touch})
  page.setDefaultTimeout(12000)
  page.on('pageerror',e=>errors.push(e.message))
  page.on('console',msg=>{if(msg.type()==='error') errors.push(msg.text())})
  const button=async selector=>{
    const element=page.locator(selector)
    if(touch) await element.tap()
    else await element.click()
  }
  const locate=async level=>{
    await button('#map')
    await button(`[data-level="${level}"]`)
    await page.waitForSelector('#atlas',{state:'hidden'})
  }
  const open=async()=>{
    await page.goto(url)
    await page.waitForSelector('#marks i')
  }
  await open()
  assert.equal(await page.locator('#marks i').count(),7)
  assert.equal(await page.locator('#current').textContent(),'风汐港')
  assert.ok(await page.locator('#watch').isVisible())
  await button('#map')
  assert.equal(await page.locator('#atlas button[data-level]').count(),23)
  await button('#sound')
  await button('[data-level="1"]')
  assert.equal(await page.locator('#marks i').count(),2)
  await button('#pause')
  const report=page.locator('#report')
  assert.equal(await report.getAttribute('data-mode'),'paused')
  const visible=await page.locator('#continue').evaluate(el=>{
    const r=el.getBoundingClientRect()
    return document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)===el
  })
  assert.ok(visible,`Continue not visible in ${width}x${height}`)
  await button('#continue')
  // The opening route runs slightly uphill and turns with the portrait camera.
  const input=touch?page.touchscreen:page.mouse
  const tap=(x,y)=>touch?input.tap(x,y):input.click(x,y)
  const first=touch?[width*.55,height*.64]:[width*.28,height*.51]
  const second=touch?[width*.45,height*.36]:[width*.72,height*.43]
  async function play() {
    await tap(...first)
    await page.waitForFunction(()=>document.querySelector('footer strong').textContent==='派出 9 人')
    await tap(...second)
    await page.waitForSelector('#report[data-mode="won"]:visible')
    assert.equal(await page.locator('#orders').textContent(),'派兵 1 次')
  }
  await play()
  assert.match(await report.textContent(),/首胜/)
  await button('#again')
  await play()
  assert.doesNotMatch(await report.textContent(),/首胜/)
  await button('#continue')
  assert.equal(new URL(page.url()).searchParams.get('level'),'2')
  await open()
  assert.equal(new URL(page.url()).searchParams.get('level'),'2')
  await button('#map')
  assert.equal(await page.locator('#dust').textContent(),'10')
  assert.equal(await page.locator('#cleared').textContent(),'1')
  assert.equal(await page.locator('#sound').textContent(),'音效：关')
  await button('[data-level="22"]')
  assert.equal(await page.locator('#current').textContent(),'22  天穹之巅')
  await button('#map')
  const close=page.getByRole('button',{name:'关闭选关'})
  assert.ok(await close.evaluate(el=>{
    const {x,y,width,height}=el.getBoundingClientRect()
    return document.elementFromPoint(x+width/2,y+height/2)===el
  }),`Map close button scrolled offscreen in ${width}x${height}`)
  await button('button[aria-label="关闭选关"]')
  await locate(0)
  await open()
  assert.ok(await page.locator('#watch').isHidden())
  await page.evaluate(storageKey=>localStorage.setItem(storageKey,'{'),key)
  await open()
  assert.equal(await page.locator('#marks i').count(),7)
  await page.close()
  console.log(`${width}x${height}: pause, win, replay, advance, restore, mute, final map and storage recovery passed`)
}
try {
  await viewport(1280,800,false)
  await viewport(375,760,true)
  assert.deepEqual(errors,[])
} finally {
  await browser.close()
  await server.close()
}
