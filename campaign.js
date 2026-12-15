import {battle} from './combat.js'
import {blessing,dispatch,levels,trials,trialNumber,nextLevel,types} from './match.js'

export const names=[
  '自由战','黎明堡','双子港','四方风','潮汐守卫','孤峰','四旗之争','翡翠关','以一敌四',
  '铁壁湾','齿轮谷','逆流','日耀祭坛','迷航','破阵','熔炉之心','流星台','破晓关',
  '双重门','群峰要塞','荆棘港','风暴眼','天穹之巅',...trials.map(t=>t.name)
]
export const skies={auto:'昼夜',day:'晴昼',dusk:'黄昏',night:'星夜'}
const lessons={
  guard:'盾塔有守军时，每次抵消 2 点进攻',
  factory:'工坊每 5 名抵达的进攻兵额外增加 1 点战力',
  beacon:'晶塔增兵速度翻倍',
  lantern:'占领后再点一次星灯，照亮雾区',
  tower:'选中蓝塔，再点目标派出一半兵力'
}
const chapters=['初入云海','群岛争夺','匠造之境','空中要塞','风暴航线']
const ranges=[[1,5],[6,9],[10,12],[13,18],[19,22]]
export const chapterFor=n=>trials[trialNumber(n)-1]?.sky??ranges.findIndex(([,end])=>n<=end)
const key='skyrelay.progress.v1'
const initial={level:0,best:{},trialBest:{},sound:true}
function times(data,count) {
  const valid={}
  for(let n=1;n<=count;n++) {
    if(Number.isFinite(data?.[n]) && data[n]>0) valid[n]=data[n]
  }
  return valid
}
function load() {
  try {
    const p=JSON.parse(localStorage.getItem(key))
    if(p && typeof p.best==='object' && p.best) {
      return {best:times(p.best,levels.length),trialBest:times(p.trialBest,trials.length),
        level:p.level,sound:p.sound!==false}
    }
  } catch { /* Private browser sessions can disable storage. */ }
  return initial
}
export const profile=load()
export const bestFor=n=>trialNumber(n)?profile.trialBest[trialNumber(n)]:profile.best[n]
export function save() {
  try { localStorage.setItem(key,JSON.stringify(profile)) }
  catch { /* Still allow a complete session without persistence. */ }
}
export function initialMap(query) {
  const firstVisit=profile===initial && !query.has('level') && !query.has('trial') && !query.has('harbor')
  if(firstVisit || query.get('harbor')==='1') return {level:0,harbor:true}
  const trial=Number(query.get('trial'))
  if(Number.isInteger(trial) && trials[trial-1]) return {level:levels.length+trial}
  const n=Number(query.get('level')??profile.level)
  return {level:Number.isInteger(n) && n>=0 && n<=levels.length?n:0}
}
export function record(game) {
  const n=game.level
  if(!n || game.state!=='won') return ''
  const previous=bestFor(n)
  const seconds=Number(game.time.toFixed(1))
  if(!previous || seconds<previous) {
    if(game.trial) profile.trialBest[game.trial]=seconds
    else profile.best[n]=seconds
    save()
  }
  if(!previous) {
    if(game.trial) return Object.keys(profile.trialBest).length===trials.length?'雾境全部点亮':'巨人试炼 · 首次通关'
    const all=Object.keys(profile.best).length===levels.length
    return `${all?'全境通关':'首胜'} +${game.reward} 星砂`
  }
  return seconds<previous?'刷新纪录':`最佳 ${previous} 秒`
}

export function clock(seconds) {
  const two=n=>String(Math.floor(n)).padStart(2,'0')
  return `${two(seconds/60)}:${two(seconds%60)}`
}

export function showReport(game,mode,notice) {
  const panel=document.querySelector('#report')
  panel.hidden=!mode
  if(!mode) return
  const win=mode==='won',pause=mode==='paused'
  const n=game.level
  panel.dataset.mode=mode
  panel.dataset.free=!n
  panel.dataset.trial=!!game.trial
  panel.scrollTop=0
  panel.querySelector('.ribbon').textContent=game.harbor?'自由战  /  风汐港':game.trial?`巨人试炼  /  ${names[n]}`:n?`第 ${n} 关  /  ${names[n]}`:'七岛自由战'
  panel.querySelector('h2').textContent=pause?'已暂停':win?'云海大捷':'哨塔失守'
  const goal=game.trial?'点亮星灯，驱散迷雾，收复所有岛屿':n?'占领全部据点，击退在途对手':'占领红方据点，击退在途对手'
  panel.querySelector('p').textContent=pause?goal:win?notice||'七岛制空权属于蓝方':'下次试试先占兵力较少的邻岛'
  panel.querySelector('#elapsed').textContent=`用时 ${clock(game.time)}`
  panel.querySelector('#orders').textContent=`派兵 ${game.orders} 次`
  panel.querySelector('#owned').textContent=`据点 ${game.towers.filter(t=>t.owner===1).length}/${game.towers.filter(t=>!t.hidden).length}`
  panel.querySelector('#again').hidden=!win
  panel.querySelector('#continue').textContent=pause?'继续':!win?'再来一局':!n?'开始战役':
    !nextLevel(n)?'自由战':game.trial?'下一试炼':'下一关'
}

export function atlas(start,toggleSound,setSky) {
  const dialog=document.querySelector('#atlas')
  const soundButton=document.querySelector('#sound')
  const current=document.querySelector('#current')
  const grid=document.querySelector('#islands')
  const trialsRow=document.querySelector('#trials')
  const items=[]
  let active=profile.level,inPort=false
  function add(number,parent) {
    const button=document.createElement('button')
    button.type='button'
    const trial=trialNumber(number)
    if(trial) button.dataset.trial=trial
    else button.dataset.level=number
    const mark=trial?['I','II','III','IV'][trial-1]:number?String(number).padStart(2,'0'):'∞'
    button.innerHTML=`<em>${mark}</em><span>${names[number]}</span><small></small>`
    button.onclick=()=>{
      dialog.close()
      if(number!==active || inPort) start(number)
    }
    parent.append(button)
    items.push(button)
  }
  add(0,document.querySelector('#free'))
  const port=document.querySelector('#harbor')
  const sky=document.querySelector('#sky')
  for(const [mode,label] of Object.entries(skies)) {
    const button=document.createElement('button')
    button.textContent=label
    button.dataset.sky=mode
    button.onclick=()=>{
      setSky(mode)
      dialog.close()
    }
    sky.append(button)
  }
  port.onclick=()=>{
    dialog.close()
    if(!inPort) start(0,true)
  }
  ranges.forEach(([first,last],index)=>{
    const row=document.createElement('section')
    const header=document.createElement('h3')
    header.textContent=`0${index+1}  /  ${chapters[index]}`
    row.append(header)
    for(let n=first;n<=last;n++) add(n,row)
    grid.insertBefore(row,trialsRow)
  })
  trials.forEach((_,i)=>add(levels.length+i+1,trialsRow))
  function refresh(n=active,harbor=inPort,skyMode) {
    active=n
    inPort=harbor
    port.classList.toggle('here',inPort)
    sky.hidden=!inPort
    if(skyMode) for(const button of sky.children) {
      button.ariaPressed=String(button.dataset.sky===skyMode)
    }
    current.textContent=inPort?'风汐港':trialNumber(n)?`巨人 · ${names[n]}`:n?`${String(n).padStart(2,'0')}  ${names[n]}`:'战役选关'
    document.querySelector('#cleared').textContent=Object.keys(profile.best).length
    document.querySelector('#dust').textContent=levels.reduce((a,l,i)=>a+(profile.best[i+1]?l.reward:0),0)
    soundButton.textContent=profile.sound?'音效：开':'音效：关'
    items.forEach((button,i)=>{
      const best=bestFor(i)
      button.classList.toggle('cleared',!!best)
      button.classList.toggle('here',!inPort && i===n)
      button.querySelector('small').textContent=best?`✓ ${best} 秒`:trialNumber(i)?'点亮星灯':i?'+'+levels[i-1].reward:'七岛对决'
    })
  }
  document.querySelector('#map').onclick=()=>{
    refresh()
    dialog.showModal()
    grid.scrollTop=0
    if(active) items[active].scrollIntoView({block:'center'})
  }
  soundButton.onclick=()=>{toggleSound();refresh()}
  dialog.onclick=e=>{if(e.target===dialog) dialog.close()}
  return {refresh,dialog}
}

export function obstruction(item) {
  if(item.summit!==undefined) return '低处被山峰阻断，试试从高台中转'
  if(item.kind==='ridge') return '山脊挡路，先占侧翼岛中转'
  if(item.kind==='crate') return '木箱挡路，先从侧翼中转'
  return '中间有塔，需要先占它'
}

function orderInfo(t) {
  const recovery=t.recharge?`${Math.ceil(t.recharge)} 秒后补 1 次`:`每 ${dispatch.seconds} 秒补 1 次`
  return `可派 ${t.dispatches}/${dispatch.limit} 次 · ${recovery}`
}

function battleHint(game,hover) {
  const air=game.flights.find(f=>f.clash && f.side===1)
  if(air) {
    const {forces}=battle(game.flights.filter(f=>f.clash===air.clash))
    return ['空中遭遇',`${forces.map(([,n])=>n).join(' 对 ')} · 余兵继续前进`]
  }
  const i=game.towers[hover]?.siege?hover:game.towers.findIndex(t=>t.siege && t.owner===1)
  const index=i>=0?i:game.flights.find(f=>f.side===1 && f.progress===1)?.to
  const t=game.towers[index]
  if(!t) return
  const {forces}=game.contest(index)
  const attacks=forces.filter(([side])=>side!==t.owner).map(([,n])=>n).join('/')
  const title=t===game.harbor?(t.owner===1?'风汐港受袭':'风汐港争夺'):t.owner===1?'据点受袭':`${types[t.kind]}争夺`
  const left=Math.ceil((t.siege-game.time)*10-1e-8)/10
  return [title,`攻 ${attacks} · 守 ${t.units} · 还剩 ${left.toFixed(1)} 秒`]
}

export function hint(game,selected,hover,paused,notice,xr=false,casting=false) {
  const level=game.level
  if(game.state==='won') return ['云海大捷',level?`${game.time.toFixed(1)} 秒 · ${notice}`:'所有敌方据点已收复']
  if(game.state==='lost') return ['哨塔失守','先占低兵力据点，再集中增援']
  if(paused) return ['已暂停',game.trial?'占领星灯后再点亮 · 照亮所有雾区':level?'占领全部据点 · 再按继续返回':'击退红方 · 再按继续返回']
  if(notice) return ['提示',notice]
  if(hover==='ridge') return ['视线受阻','转动沙盘或换个角度瞄准']
  if(casting) {
    if(typeof hover==='number' && !game.canBless(hover)) {
      return ['不能赐福',game.towers[hover].owner===1?'已有赐福，不能叠加':'只能选择蓝方据点']
    }
    return [xr?'点按或触碰蓝塔':'选择蓝塔',`立即 +${blessing.units} 人，${blessing.seconds} 秒双倍增兵`]
  }
  if(selected!==null) {
    const from=game.towers[selected], sent=Math.floor(from.units/2)
    const path=game.preview(selected,hover)
    const title=`${from===game.harbor?'风汐港 · ':''}派出 ${sent} 人`
    if(path?.blocked) return ['直线受阻',obstruction(path.blocked)]
    if(path) {
      const remain=path.sent-path.lost, target=game.towers[hover]
      if(!remain) return [title,'全部用于清障，本次无人抵达']
      const action=target.owner===1?'增援':target.kind==='guard'&&target.units?'盾塔抵消 2':'进攻'
      const bonus=from.kind==='factory'&&target.owner!==1?Math.floor(remain/5):0
      if(target===game.harbor) return [title,`${action}风汐港 · 预计抵达 ${remain} 人`]
      return [title,`${path.overpass?'越峰 · ':''}${path.lost?`路损 ${path.lost} · `:''}预计抵达 ${remain} · ${action}${bonus?` +${bonus}`:''}`]
    }
    return [title,orderInfo(from)]
  }
  const target=game.towers[hover]
  const fight=battleHint(game,hover)
  if(fight) return fight
  if(game.harbor && target===game.harbor) {
    return [`风汐港 · ${target.units} 人`,target.owner?orderInfo(target):'中立哨塔 · 占领后每秒增兵 1 人']
  }
  if(target?.owner && target.recharge && !game.canLight(hover)) {
    return [`${types[target.kind]} · ${target.units} 人`,orderInfo(target)]
  }
  if(game.trial) {
    const lit=game.lanterns.filter(t=>t.lit).length
    const remaining=game.towers[hover]?.blessedUntil-game.time
    if(remaining>0) return ['星辉赐福',`双倍增兵还剩 ${Math.ceil(remaining)} 秒`]
    if(game.towers.some((t,i)=>game.canLight(i))) {
      return ['点亮星灯',xr?'扳机点按星灯，或用指尖触碰水晶':'再点一次金环星灯，唤醒相连的雾岛']
    }
    if(lit===1 && game.towers.some(t=>t.elevation>0)) {
      const high=game.towers.find(t=>t.elevation>0 && t.owner===1)
      return ['越峰航道',high?'从瀑布高台派兵占领第二盏星灯':'先占瀑布高台，再飞向第二盏星灯']
    }
    if(lit<game.lanterns.length) return [`星灯 ${lit}/${game.lanterns.length}`,'先选蓝塔，再派兵占领金环星灯']
    if(game.towers[hover]?.kind==='lantern') return ['星灯已亮','迷雾已散 · 星灯可作为普通据点派兵']
  }
  if(level && typeof hover==='number') {
    return [`${types[target.kind]} · ${target.units} 人`,target.kind==='tower'?'10 / 20 人升级，增兵速度提升':lessons[target.kind]]
  }
  if(game.harbor && game.state==='ready') return ['你是蓝方','先选蓝塔，再点目标派出一半兵力']
  if(!level) return game.state==='ready'?['你是蓝方',lessons.tower]:['消灭红方','金环塔双倍增兵 · 选友塔可增援']
  if(game.state==='playing') {
    const left=game.towers.filter(t=>t.owner!==1).length
    if(!left) return ['守住据点','对手仍有在途部队，注意增援']
    return [`还剩 ${left} 座`,'占领全部据点 · 可选友塔增援']
  }
  const kinds=game.obstacles.map(o=>o.kind)
  const intro=game.towers.some(t=>t.elevation>0)?'先占瀑布高台，越峰直达对面高台':
    kinds.includes('ridge')?'山峰阻挡直飞，先占侧翼岛中转':
    kinds.includes('trap')?'每颗荆雷消耗 1 人，触发后消失':
    level===15?lessons.factory:
    kinds.includes('wall')?'木墙消耗同等兵力，打通后可重复通行':
    kinds.includes('crate')?'木箱阻断直线，先占相邻岛中转':
    level===1?'派兵抵达后，金条走满才换旗':
    level===2?'选友塔增援，10 / 20 人提升增兵速度':
    level===3?'直攻红塔可迎战 · 或先占两翼':
    level===6?'多方混战 · 其他颜色也会互相进攻':
    lessons[game.towers.find(t=>t.kind!=='tower')?.kind??'tower']
  return [names[level],intro]
}
