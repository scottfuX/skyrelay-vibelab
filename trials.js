// gate is the index of the lantern that wakes this island or obstacle.
function keep(x,z,units,owner=0,kind='tower',gate) {
  return {x,z,units,owner,kind,gate,max:40,tier:0}
}
const ridge=(x,z)=>({x,z,kind:'ridge',angle:0})
const wall=(x,z,angle,hp,gate)=>({x,z,angle,kind:'wall',hp,gate})
const terrace=(elevation,...args)=>({...keep(...args),elevation})

export const trials=[
  {
    name:'唤醒云谷', sky:1,
    towers:[
      keep(-10,1,30,1),keep(-3,5.6,4,0,'lantern'),keep(-4,-5.6,5),
      keep(4,-5,4,0,'factory',1),keep(10,1,8,2,'tower',1),keep(5,5.6,3,0,'tower',1)
    ],
    obstacles:[ridge(.35,.3)]
  },
  {
    name:'双灯渡口', sky:3,
    towers:[
      keep(-11,0,34,1),keep(-4,-6,4,0,'lantern'),keep(-4,6,5,0,'lantern'),
      keep(4,-6,6,0,'beacon',1),keep(11,-4,9,2,'tower',1),
      keep(4,6,3,0,'factory',2),keep(11,4,11,4,'tower',2)
    ],
    obstacles:[ridge(-2,0),ridge(5,0),wall(0,6,-90,3,2)]
  },
  {
    name:'长夜天梯', sky:4,
    towers:[
      keep(-12,0,32,1,'factory'),keep(-6,6,5,0,'lantern'),keep(-6,-6,5,2),
      keep(0,-6,6,0,'lantern',1),keep(1,5,6,0,'guard',1),
      keep(7,-6,6,0,'factory',3),keep(12,0,14,3,'tower',3),
      keep(8,6,8,2,'beacon',3)
    ],
    obstacles:[ridge(-3,0),ridge(5,0),wall(4,5.5,-82,4,3),
      ...[-2,0,2].map(z=>({kind:'trap',x:z===0?7.5:9,z,hp:1,angle:0,gate:3}))]
  },
  {
    name:'云瀑天阶', sky:5,
    towers:[
      terrace(-.32,-11,0,32,1,'factory'),
      terrace(-.72,-5.5,5.6,5,0,'lantern'),
      terrace(1.12,-5.8,-4.8,4),
      terrace(1.12,4.2,-4.8,6,0,'lantern',1),
      terrace(-.72,4.6,5.6,5,0,'guard',1),
      terrace(0,11,0,14,2,'tower',3),
      terrace(.76,11,-6,7,0,'beacon',3),
      terrace(-.55,11,6,8,2,'factory',3)
    ],
    obstacles:[
      {...ridge(-.3,-4.25),summit:.88},
      ridge(.25,.2),{...ridge(-.5,5.6),summit:1.34}
    ]
  }
]
