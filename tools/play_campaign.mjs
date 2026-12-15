// A simple player using visible information: pick cheap captures, then concentrate force.
import {canDispatch,Match,levels} from '../match.js'
import {distance} from '../routes.js'
import {pathToFileURL} from 'node:url'

export function decide(game) {
  let best=-Infinity,order
  const hostile=game.towers.some(t=>!t.hidden && t.owner>1)
  for(const [i,a] of game.towers.entries()) {
    if(!canDispatch(a) || a.units<6) continue
    for(const [j,b] of game.towers.entries()) {
      if(i===j || game.flights.some(f=>f.side===1 && f.to===j && f.progress<1)) continue
      if(b.siege && b.owner!==1 && game.contest(j).owner===1) continue
      const path=game.preview(i,j)
      if(!path || path.blocked) continue
      const {sent,lost,result}=path
      const incoming=game.flights.filter(f=>f.to===j && f.side!==1).reduce((n,f)=>n+f.units,0)
      const front=game.towers.some((t,k)=>!t.hidden && t.owner!==1 && !game.routes[j][k].blocked)
      const exposed=game.towers.some((t,k)=>!t.hidden && t.owner!==1 && !game.routes[i][k].blocked)
      let score
      if(b.owner===1) {
        if(incoming>=b.units && incoming>0) score=45
        else if(front && (!exposed || a.units>b.units*2)) score=sent-9
        else continue
      } else {
        const value=result.owner===1?28+Math.min(result.units,7):sent-b.units*.25
        score=value+(b.owner>1?9:0)+(b.kind==='beacon'?4:0)-lost*1.2
        if(hostile && a.units<9 && result.owner!==1) continue
      }
      score-=distance(a,b)/5
      if(score>best) { best=score;order=[i,j] }
    }
  }
  return order
}

if(process.argv[1] && pathToFileURL(process.argv[1]).href===import.meta.url) {
  const pace=Number(process.argv[2]??2.5)
  let wins=0
  for(let level=1;level<=levels.length;level++) {
    const game=new Match(level)
    for(let frame=0;frame<2400;frame++) {
      if(frame%Math.round(10*pace)===0) {
        const order=decide(game)
        if(order) game.send(...order)
      }
      game.tick(.1)
      game.events.length=0
      if(['won','lost'].includes(game.state)) break
    }
    if(game.state==='won') wins++
    const remaining=game.towers.map(t=>`${t.owner}:${t.units}`).join(' ')
    console.log(`${level} ${game.state} ${game.time.toFixed(1)}s`,game.state==='won'?'':remaining)
  }
  console.log(`Wins: ${wins}/${levels.length} at ${pace}s/order`)
  if(wins!==levels.length) process.exitCode=1
}
