"""Bake the packet zeppelin in the same flat triangle format as Isles."""
import math
import struct
from pathlib import Path

out = Path(__file__).resolve().parents[1] / "Assets/Skyrelay/Resources/Airliner.bytes"
ink, copper, ivory, red, amber, teal = 0x253254, 0x9d4828, 0xffedc0, 0xee522b, 0xffca42, 0x11788a
points = []


def face(color, *corners):
    rgb = tuple((((color >> shift) & 255) / 255) ** 2.2 for shift in (16, 8, 0))
    for i in range(2, len(corners)):
        for x, y, z in (corners[0], corners[i-1], corners[i]):
            points.append(struct.pack('<6f', x, y, -z, *rgb))


def save(stream, name):
    stream.write(struct.pack('<B', len(name)) + name.encode() + struct.pack('<i', len(points)))
    stream.writelines(points)
    points.clear()


def hull(stations, paint, y=0, z=0, beam=1, sides=16):
    last = None
    for i, (x, r) in enumerate(stations):
        ring = [(x, y+r*math.cos(j*math.tau/sides), z+beam*r*math.sin(j*math.tau/sides)) for j in range(sides)]
        if last:
            for j in range(sides):
                face(paint[i-1], last[j-1], ring[j-1], ring[j], last[j])
        last = ring


def beam(a, b, r, color):
    x, y, z = a
    u, v, w = b
    face(color, (x-r, y, z), (u-r, v, w), (u+r, v, w), (x+r, y, z))
    face(color, (x, y, z-r), (u, v, w-r), (u, v, w+r), (x, y, z+r))


with out.open('wb') as stream:
    hull([(-2,0),(-1.64,.32),(-1.32,.49),(-1.25,.52),(-.83,.65),(-.3,.73),
          (.38,.74),(.95,.67),(1.04,.65),(1.48,.47),(1.75,.23),(1.8,0)],
         [ink,red,amber,red,ivory,red,ivory,amber,red,ivory,amber])
    hull([(-.94,0),(-.54,.22),(.62,.22),(.97,0)], [copper,ink,copper], -.98, beam=1.3)
    for side in (-1, 1):
        for x in (-.58, .62):
            beam((x*1.31,-.42,.39*side),(x,-1,.16*side),.025,ink)
        for i in range(5):
            x = -.44+i*.236
            face(amber, *[(x+u,-.95+v,.291*side) for u,v in [(-.072,-.077),(.072,-.077),(.072,.077),(-.072,.077)]])
        for vertical in (True, False):
            def tip(x, r):
                return (x, side*r, 0) if vertical else (x, 0, side*r)
            face(teal, tip(-1.22,.1),tip(-1.83,.99),tip(-2.28,.97),tip(-1.84,.08))
            face(amber, tip(-1.83,.99),tip(-1.9,1.1),tip(-2.34,1.1),tip(-2.28,.97))
    hull([(-2.46,0),(-2.36,.14),(-1.85,.14)], [amber,ink], sides=8)
    save(stream, 'Packet')
    for i in range(3):
        def blade(x,r,w):
            a = math.tau*i/3
            return (x,r*math.cos(a)-w*math.sin(a),r*math.sin(a)+w*math.cos(a))
        face(copper,blade(-.04,0,0),blade(-.06,.72,-.14),blade(.08,.72,.11),blade(.03,.27,.09))
        face(amber,blade(-.06,.72,-.14),blade(-.06,.86,-.1),blade(.08,.86,.06),blade(.08,.72,.11))
    save(stream,'Screw')
