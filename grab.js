import * as T from 'three'

export const minScale=.7, maxScale=1.25
const minOffset=new T.Vector3(-2.6,-1.25,-2.2)
const maxOffset=new T.Vector3(2.6,1.35,1.65)

// Use controller poses in XR metres; only the playfield moves in table-local units.
export function tableGrab(board,recenter) {
  const held=new Set()
  const start=new T.Vector3(),center=new T.Vector3(),span=new T.Vector3()
  const offset=new T.Vector3()
  let paired=false,baseDistance=0,baseAngle,baseYaw,baseScale

  function press(index) {
    if(!board.visible) return
    held.add(index)
    if(held.size===2) paired=true
  }
  function release(index) {
    if(!held.delete(index)) return
    baseDistance=0
    if(!held.size) paired=false
  }
  function squeeze(index) {
    // Only a completed single squeeze recenters. Tracking loss can emit just squeezeend.
    if(held.has(index) && !paired) recenter()
  }
  function cancel() {
    held.clear()
    paired=false
    baseDistance=0
  }
  function update(a,b) {
    if(held.size!==2) return
    if(!a || !b || span.subVectors(b,a).lengthSq()<.01 || Math.hypot(span.x,span.z)<.085) {
      // A vertical or crossed pair has no stable yaw. Re-anchor on reacquisition.
      baseDistance=0
      return
    }
    const angle=Math.atan2(-span.z,span.x)
    board.parent.worldToLocal(center.addVectors(a,b).multiplyScalar(.5))
    if(!baseDistance) {
      start.copy(center)
      offset.copy(board.position)
      baseDistance=span.length()
      baseAngle=angle
      baseYaw=board.rotation.y
      baseScale=board.scale.x
    }
    board.position.subVectors(center,start).add(offset).clamp(minOffset,maxOffset)
    board.rotation.y=baseYaw+angle-baseAngle
    board.scale.setScalar(T.MathUtils.clamp(baseScale*span.length()/baseDistance,minScale,maxScale))
  }
  function caption() {
    if(!held.size) return ''
    if(!paired) return '松手回正  ·  同时握住另一侧可抓取沙盘'
    if(held.size<2) return '沙盘已放下  ·  松开另一只手继续'
    if(!baseDistance) return '请将双手左右分开，保持手柄可见'
    return `沙盘 ${Math.round(100*board.scale.x)}%  ·  移动 / 转动 / 拉伸  ·  松手放下`
  }
  return {press,squeeze,release,cancel,update,caption,
    holding:index=>held.has(index),
    get held(){return held.size>0},
    get paired(){return paired},
    get moving(){return baseDistance>0}
  }
}
