"""Blender --background --factory-startup --python Native/Tools/enamel.py"""
import math
import struct
from pathlib import Path

import bpy
from mathutils import Euler, Vector


ROOT = Path(__file__).resolve().parents[1]
TAU = math.tau
INK, SLATE, SEA = "23334d", "405371", "217b82"
IVORY, STONE, SAND = "fff1d4", "d5aa81", "ac705a"
BRASS, HONEY, COPPER = "da8936", "ffda79", "aa5140"
GLASS, LIGHT = "48cfd1", "bffff2"
TEAM, TRIM = "227cca", "154579"
palette = {}
parts = []
faces, points, paints = [], [], []


def color(hexcode):
    return tuple((int(hexcode[i:i+2], 16) / 255)**2.2 for i in (0, 2, 4))


def surface(vertices, polygons, paint):
    offset = len(points)
    points.extend(vertices)
    for polygon in polygons:
        faces.append(tuple(offset + i for i in polygon))
        paints.append(paint)


def box(center, size, paint, rotation=(0, 0, 0)):
    rot = Euler(rotation).to_matrix()
    verts = [Vector(center) + rot @ Vector((x*size[0]/2, y*size[1]/2, z*size[2]/2))
             for z in (-1, 1) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    surface(verts, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5),
                    (2, 3, 7, 6), (3, 0, 4, 7)], paint)


def roundel(center, bottom, top, height, paint, sides=12, rotation=(0, 0, 0)):
    rot = Euler(rotation).to_matrix()
    angles = [(i+.5)*TAU/sides for i in range(sides)]
    verts = [Vector(center) + rot @ Vector((r*math.cos(a), r*math.sin(a), z*height))
             for z, r in ((-.5, bottom), (.5, top)) for a in angles]
    polygons = [tuple(reversed(range(sides))), tuple(range(sides, 2*sides))]
    for i in range(sides):
        j = (i+1) % sides
        polygons.append((i, j, j+sides, i+sides))
    surface(verts, polygons, paint)


def stack(x, y, base, layers, sides=12):
    for lower, upper, height, paint in layers:
        roundel((x, y, base + height/2), lower, upper, height, paint, sides)
        base += height
    return base


def orbit(center, radius, width, paint, rot=(0, 0, 0), count=36):
    rotation = Euler(rot).to_matrix()
    verts, polys = [], []
    for i in range(count):
        a = TAU*i/count
        for dr, z in ((1, 0), (0, 1), (-1, 0), (0, -1)):
            r = radius + dr*width
            verts.append(Vector(center) + rotation @ Vector((math.cos(a)*r, math.sin(a)*r, z*width)))
        for k in range(4):
            p, q = i*4, (i+1) % count * 4
            j = (k+1) % 4
            polys.append((p+k, q+k, q+j, p+j))
    surface(verts, polys, paint)


def radial(n, radius, z, size, paint, start=0, tilt=0):
    for i in range(n):
        a = start + TAU*i/n
        box((radius*math.sin(a), -radius*math.cos(a), z), size, paint, (tilt, 0, a))


def finish(name, location):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    colors = list(dict.fromkeys(paints))
    for paint in colors:
        if paint not in palette:
            mat = bpy.data.materials.new("Glaze " + paint)
            mat.diffuse_color = (*color(paint), 1)
            palette[paint] = mat
        mesh.materials.append(palette[paint])
    for face, paint in zip(mesh.polygons, paints):
        face.material_index = colors.index(paint)
    mesh.update()
    item = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(item)
    item.location = location
    parts.append((mesh, colors))
    faces.clear()
    points.clear()
    paints.clear()


def crown():
    stack(0, 0, 0, [(.72, .67, .1, SLATE), (.67, .61, .1, STONE), (.62, .61, .04, BRASS),
                    (.56, .53, .4, IVORY), (.56, .58, .07, STONE), (.59, .57, .05, HONEY),
                    (.54, .42, .16, TRIM)])
    radial(12, .53, .43, (.09, .035, .2), INK)
    radial(12, .55, .44, (.035, .02, .12), GLASS)
    for x, y, r, h in [(0, .1, .32, 1.24), (-.46, -.16, .185, .77), (.46, -.16, .185, .77),
                        (-.38, .34, .16, .97), (.38, .34, .16, .97)]:
        stack(x, y, .06, [(r*1.16, r, .16, SAND), (r, r*.93, h-.3, IVORY),
                          (r, r*1.1, .06, BRASS), (r*1.12, r*1.12, .08, STONE),
                          (r*1.32, r*1.3, .055, TRIM), (r*1.3, r*.76, r*.69, TEAM),
                          (r*.85, r*.78, .035, HONEY), (r*.77, r*.11, r*1.19, TEAM),
                          (r*.14, .012, .08, HONEY)], 10)
        for a in (-.77, 0, .77):
            for depth, w, paint in [(r*.92, .32, INK), (r*.97, .14, GLASS)]:
                box((x+math.sin(a)*depth, y-math.cos(a)*depth, h-.1), (r*w, .035, r*.65),
                    paint, (0, 0, a))
    box((0, -.53, .29), (.39, .21, .55), STONE)
    box((0, -.65, .22), (.28, .05, .36), INK)
    for i in range(9):
        a = math.pi*i/8
        box((.184*math.cos(a), -.654, .36+.184*math.sin(a)), (.095, .075, .059),
            HONEY if i == 4 else IVORY, (0, -a, 0))
    for x in (-.09, -.03, .03, .09):
        box((x, -.685, .225), (.025, .025, .325), BRASS)
    for i in range(3):
        box((0, -.78+.05*i, .035+i*.043), (.44, .16, .05), STONE if i == 1 else IVORY)
    finish("Citadel", (-3, 0, 0))


def observatory():
    stack(0, 0, .01, [(.7, .67, .1, SLATE), (.66, .61, .09, STONE), (.63, .62, .04, HONEY),
                      (.59, .54, .12, IVORY), (.55, .49, .06, BRASS), (.48, .41, .12, SEA),
                      (.42, .44, .04, HONEY), (.42, .42, .05, INK), (.32, .28, .05, GLASS)])
    radial(12, .55, .275, (.09, .09, .16), BRASS)
    for x in (-.51, .51):
        stack(x, 0, .24, [(.139, .135, .12, BRASS), (.105, .08, .41, IVORY),
                           (.11, .095, .09, BRASS), (.09, .018, .18, GLASS)], 8)
    orbit((0, 0, 1.17), .596, .042, BRASS, (math.pi/2, 0, 0))
    orbit((0, 0, 1.17), .551, .014, HONEY, (math.pi/2, 0, 0))
    for i in range(8):
        a = TAU*i/8
        box((.59*math.cos(a), 0, 1.17+.59*math.sin(a)), (.112, .081, .112), HONEY, (0, .785, 0))
    finish("Orrery", (0, 0, 0))
    stack(0, 0, -.45, [(.009, .238, .34, SEA), (.238, .267, .1, GLASS), (.267, .236, .084, LIGHT),
                        (.236, .008, .38, GLASS)], 6)
    orbit((0, 0, 0), .415, .029, HONEY, (.52, .12, 0))
    for s in (-1, 1):
        stack(s*.42, 0, -.125-s*.05, [(.005, .077, .125, BRASS), (.077, .005, .125, HONEY)], 5)
    finish("Polaris", (0, 0, 1.17))


def works():
    stack(0, 0, 0, [(.69, .67, .12, SLATE), (.65, .62, .09, BRASS)], 12)
    box((0, .03, .49), (1, .8, .63), COPPER)
    for s in (-1, 1):
        box((s*.266, .03, .975), (.69, .96, .095), SEA, (0, s*.56, 0))
        for y in (-.45, -.2, .06, .31, .5):
            box((s*.266, y, 1.01), (.72, .04, .06), BRASS, (0, s*.56, 0))
        for y in (-.19, .04, .27):
            box((s*.505, y, .55), (.05, .172, .34), IVORY)
            box((s*.536, y, .55), (.02, .117, .279), INK)
            for z in (.49, .61):
                box((s*.548, y, z), (.02, .09, .09), HONEY)
        for x in (.37, .47):
            box((s*x, -.395, .52), (.06, .13, .64), STONE)
        stack(s*.36, .235, .81, [(.18, .15, .22, INK), (.148, .11, .45+s*.091, COPPER),
                                  (.13, .13, .047, HONEY), (.12, .12, .11, SLATE),
                                  (.159, .16, .064, BRASS), (.135, .135, .015, INK)], 10)
    box((0, .03, 1.176), (.11, 1, .077), HONEY)
    roundel((0, -.396, .605), .382, .37, .11, INK, 16, (math.pi/2, 0, 0))
    finish("Foundry", (3, 0, 0))
    orbit((0, 0, 0), .258, .066, BRASS, (math.pi/2, 0, 0))
    for i in range(12):
        a = i*TAU/12
        box((.334*math.cos(a), 0, .334*math.sin(a)), (.1, .085, .081), HONEY, (0, -a, 0))
        if i % 2 == 0:
            box((.142*math.cos(a), 0, .142*math.sin(a)), (.21, .07, .04), BRASS, (0, -a, 0))
    roundel((0, 0, 0), .112, .112, .14, STONE, 10, (math.pi/2, 0, 0))
    roundel((0, -.08, 0), .078, .066, .05, GLASS, 8, (math.pi/2, 0, 0))
    finish("Flywheel", (3, -.47, .605))


def bastion():
    stack(0, 0, 0, [(.72, .64, .17, SLATE), (.65, .63, .08, BRASS), (.61, .43, .52, IVORY),
                    (.47, .52, .13, STONE), (.54, .58, .11, SLATE), (.59, .59, .074, HONEY),
                    (.54, .54, .11, INK), (.46, .32, .19, TEAM), (.3, .24, .075, BRASS),
                    (.17, .015, .27, LIGHT)])
    radial(12, .54, .51, (.137, .13, .6), SLATE, 0, -.29)
    for size, y, paint in [(1, -.62, HONEY), (.79, -.66, TEAM), (.38, -.7, LIGHT)]:
        box((0, y, .62), (size*.372, .067, size*.372), paint, (0, .785, 0))
    finish("Bastion", (6, 0, 0))
    # An independently traversing crown with a pair of projecting shield plates.
    radial(12, .49, 1.19, (.18, .16, .266), IVORY)
    radial(12, .49, 1.347, (.19, .18, .055), BRASS)
    for side in (-1, 1):
        for size, radius, paint in [(.34, .596, HONEY), (.275, .635, TEAM), (.12, .672, GLASS)]:
            box((0, side*radius, 1.215), (size, .049, size), paint, (0, math.pi/4, 0))
    finish("Rampart", (6, 0, 0))


def details():
    stack(0, 0, 0, [(.042, .025, .62, BRASS), (.05, .003, .09, HONEY)], 6)
    for i in range(9):
        x, w = .06*i, .06
        tip = max(0, i-6)*.033
        front = [(x, 0, .34+tip), (x+w, 0, .34+tip), (x+w, 0, .61-tip), (x, 0, .61-tip)]
        surface(front, [(0, 1, 2, 3)], IVORY if i == 2 else TEAM)
    finish("Standard", (-3, .1, 1.99))
    # A narrow gondola under a pair of swept enamel wings, nose on Blender +Y.
    roundel((0, 0, 0), .144, .036, .84, TEAM, 8, (-math.pi/2, 0, 0))
    roundel((0, -.42, 0), .144, .122, .109, BRASS, 8, (-math.pi/2, 0, 0))
    roundel((0, -.48, 0), .094, .094, .046, LIGHT, 8, (-math.pi/2, 0, 0))
    for s in (-1, 1):
        for i, paint in enumerate((HONEY, TEAM, IVORY, TEAM)):
            a, b = .23-i*.128, .23-(i+1)*.128
            wing = [(.045*s, a, .023), ((.82-i*.09)*s, a-.36, .24),
                    ((.73-i*.09)*s, b-.36, .175), (.045*s, b, .023), (.33*s, a-.21, .16)]
            surface(wing, [(0, 1, 4), (4, 1, 2), (4, 2, 3), (4, 3, 0)], paint)
        box((s*.12, -.32, .122), (.049, .23, .25), TEAM, (.4, s*.76, 0))
    stack(0, -.035, .055, [(.129, .078, .096, BRASS), (.08, .035, .057, LIGHT)], 8)
    finish("Skylark", (0, -2, .65))
    for i in range(8):
        a = TAU*i/8
        for j in range(-3, 4):
            angle = a+j*.057
            box((math.sin(angle), -math.cos(angle), 0), (.058, .024, .018), HONEY, (0, 0, angle))
        box((math.sin(a), -math.cos(a), .012), (.085, .085, .03), HONEY, (0, 0, a+.785))
    finish("Compass", (0, 0, .132))


bpy.ops.wm.read_factory_settings(use_empty=True)
crown()
observatory()
works()
bastion()
details()
(ROOT.parent / "build").mkdir(exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT.parent / "build" / "Skyrelay-Enamel.blend"))
with (ROOT / "Assets/Skyrelay/Resources/Regalia.bytes").open("wb") as stream:
    for mesh, colors in parts:
        mesh.calc_loop_triangles()
        stream.write(bytes([len(mesh.name)]) + mesh.name.encode())
        stream.write(struct.pack("<i", 3*len(mesh.loop_triangles)))
        for tri in mesh.loop_triangles:
            paint = colors[tri.material_index]
            # Red above one tags the two dyes replaced at runtime, not a new material per face.
            rgb = (2, 0, 0) if paint == TEAM else (3, 0, 0) if paint == TRIM else color(paint)
            for index in tri.vertices:
                x, y, z = mesh.vertices[index].co
                stream.write(struct.pack("<6f", x, z, y, *rgb))
        print(mesh.name, len(mesh.loop_triangles), "triangles")
