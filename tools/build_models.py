"""Blender --background --factory-startup --python tools/build_models.py"""
from math import cos, sin, pi, tau
from pathlib import Path

import bpy
from mathutils import Euler, Vector


IVORY, SAND, BRICK = 0xFFF1CC, 0xD8AB7D, 0xA6745A
GOLD, HONEY, TIMBER = 0xFFBF39, 0xFFEA8C, 0x703D30
INK, GLASS = 0x21283C, 0x48D7F2
TEAMS = {"Blue": (0x1364ED, 0x32B8FF, 0x163588),
         "Red": (0xEF3433, 0xFF8158, 0x9A203B),
         "Amber": (0xFF970C, 0xFFDF41, 0xA34415),
         "Jade": (0x019F78, 0x28E09C, 0x0A574E)}
objects = []


class Mesh:
    """One vertex-coloured mesh per rigid or independently animated part."""
    def __init__(self):
        self.points, self.faces, self.colors = [], [], []

    def rings(self, color, pos, rings, sides=12, rotation=(0, 0, 0)):
        matrix = Euler(rotation).to_matrix()
        base = len(self.points)
        for z, rx, ry in rings:
            start = len(self.points)
            for i in range(sides):
                a = tau * (i + .5) / sides
                v = Vector((rx*cos(a), ry*sin(a), z))
                self.points.append(matrix @ v + Vector(pos))
                self.colors.append(color)
                if start > base:
                    j, k = start+i, start+(i+1)%sides
                    self.faces.append((j-sides, k-sides, k, j))
        self.faces.append(tuple(reversed(range(base, base+sides))))
        self.faces.append(tuple(range(start, start+sides)))

    def column(self, color, x, y, z, r, height, top=None, sides=12):
        top = r if top is None else top
        self.rings(color, (x,y,z), [(0,r,r), (height,top,top)], sides)

    def box(self, color, pos, size, rotation=(0,0,0)):
        x,y,z = size
        self.rings(color, pos, [(h, x/2**.5, y/2**.5) for h in (-z/2,z/2)], 4, rotation)

    def finish(self, name):
        data = bpy.data.meshes.new(name)
        data.from_pydata(self.points, [], self.faces)
        attr = data.color_attributes.new(name='Paint', type='BYTE_COLOR', domain='POINT')
        for item, color in zip(attr.data, self.colors):
            item.color_srgb = tuple(((color >> n) & 255)/255 for n in (16,8,0)) + (1,)
        obj = bpy.data.objects.new(name, data)
        bpy.context.collection.objects.link(obj)
        objects.append(obj)
        return obj


def doorway(m, x, y, w):
    for c, scale, depth in [(BRICK,1.28,0), (IVORY,1.16,.022), (TIMBER,1,.044)]:
        r = w * scale / 2
        m.box(c, (x,y-depth,w*.49), (2*r,.063,w*.99))
        m.rings(c, (x,y-depth,w*.98), [(-.03,r,r),(.03,r,r)], 12, (pi/2,0,0))
    m.box(INK,(x,y-.08,w*.62),(.011,.012,w*1.24))
    for sign in (-1,1):
        m.box(GOLD,(x+sign*w*.14,y-.09,w*.6),(.032,.024,.032))


def fort(name, team):
    m = Mesh()
    roof, light, dark = team
    def spire(x,y,s):
        def layer(c,z,r,h,top=None):
            m.column(c,x,y,z*s,r*s,h*s,(top if top is not None else r)*s)
        layer(SAND,0,.355,.24,.317)
        layer(BRICK,.18,.34,.052)
        layer(IVORY,.23,.313,.66,.293)
        layer(SAND,.77,.31,.115,.36)
        layer(IVORY,.86,.36,.115)
        layer(GOLD,.966,.372,.047)
        for j in range(12):
            a = j*tau/12
            def detail(c,r,z,w,d,h):
                m.box(c,(x+r*s*sin(a),y-r*s*cos(a),z*s),(w*s,d*s,h*s),(0,0,a))
            detail(IVORY,.325,.798,.055,.04,.134)
            detail(SAND,.346,.935,.048,.027,.055)
            if j%2 == 0:
                detail(INK,.294,.57,.084,.036,.195)
                detail(GLASS,.314,.58,.042,.01,.126)
                detail(SAND,.307,.466,.12,.052,.04)
            else:
                detail(SAND,.302,.34,.105,.019,.05)
                detail(SAND,.294,.68,.066,.019,.037)
        for z,r,h,t in [(1,.429,.18,.283),(1.165,.32,.2,.17),(1.345,.204,.29,.018)]:
            layer(dark,z,r,.032)
            layer(roof,z+.032,r,h,t)
            layer(light,z+.031,r+.003,.023,r-.012)
        layer(GOLD,1.603,.068,.087,.045)
        layer(HONEY,1.69,.045,.071,.003)

    spire(0,.135,1)
    m.box(IVORY,(0,-.172,.21),(1,.345,.42))
    m.box(SAND,(0,-.172,.065),(1.08,.39,.13))
    m.box(dark,(0,-.184,.43),(1,.38,.065))
    for j in range(-3,4):
        m.box(IVORY,(.122*j,-.32,.501),(.075,.096,.117))
    doorway(m,0,-.37,.245)
    for sign in (-1,1):
        spire(.453*sign,-.22,.635)
        m.box(roof,(.453*sign,-.42,.25),(.132,.042,.237))
        m.box(GOLD,(.453*sign,-.446,.261),(.066,.015,.066),(0,pi/4,0))
    m.column(GOLD,0,.135,1.68,.014,.335)
    m.column(HONEY,0,.135,2.015,.03,.057,.001)
    # Folded swallowtail pennant.
    for j in range(8):
        h=.168-.031*max(0,j-4)
        m.box(roof if j!=1 else GOLD,(.02+j*.049,.135+.031*sin(j*.87),1.907),
              (.057,.026,h),(0,0,.45*cos(j*.87)))
    m.finish(name+'Fort')


def mill():
    m=Mesh()
    slate, teal = 0x35445C, 0x4E7480
    m.column(BRICK,0,0,0,.421,.175,.412)
    m.column(IVORY,0,0,.17,.404,.879,.257)
    m.column(TIMBER,0,0,.57,.383,.061)
    m.column(SAND,0,0,.97,.31,.113,.34)
    m.column(slate,0,0,1.06,.414,.063)
    m.column(teal,0,0,1.122,.411,.165,.239)
    m.column(slate,0,0,1.27,.267,.219,.021)
    m.column(GOLD,0,0,1.484,.038,.095,.004)
    for j in range(8):
        a=j*pi/4
        p=(.315*sin(a),-.315*cos(a),.797)
        m.box(TIMBER,p,(.104,.048,.152),(0,0,a))
        m.box(GOLD,(p[0]*1.072,p[1]*1.072,p[2]),(.064,.017,.108),(0,0,a))
    doorway(m,0,-.39,.193)
    m.box(SAND,(.34,0,.213),(.49,.41,.426))
    for sign in (-1,1):
        m.box(slate,(.34,.122*sign,.47),(.59,.328,.075),(-sign*.645,0,0))
    m.box(TIMBER,(.471,-.214,.247),(.13,.036,.143))
    m.box(GOLD,(.471,-.239,.247),(.087,.018,.095))
    m.box(BRICK,(.517,.11,.585),(.091,.102,.31))
    m.rings(TIMBER,(0,0,1.044),[(0,.06,.06),(.516,.06,.06)],8,(pi/2,0,0))
    m.finish('Mill')
    sails=Mesh()
    for j in range(4):
        a=j*pi/2+.37
        def blade(c, x,z,w,h,y=0):
            sails.box(c,(x*cos(a)+z*sin(a),y,z*cos(a)-x*sin(a)),(w,.035,h),(0,a,0))
        blade(TIMBER,0,.371,.041,.742)
        blade(IVORY,.08,.475,.148,.493,.008)
        blade(GOLD,.08,.702,.151,.064,-.007)
        for h in (.244,.399,.55,.72):
            blade(BRICK,.079,h,.183,.019,-.014)
        blade(TIMBER,.157,.475,.019,.513)
    sails.rings(GOLD,(0,0,0),[(-.055,.104,.104),(.062,.088,.088),(.1,.032,.032)],8,(pi/2,0,0))
    rotor=sails.finish('Sails')
    rotor.location=(0,-.525,1.044)


def beacon():
    m=Mesh()
    for z,r,t,h,c in [(0,.65,.65,.10,SAND),(.10,.6,.54,.09,IVORY),(.19,.56,.56,.04,GOLD),
                      (.23,.42,.255,.26,IVORY),(.49,.26,.49,.16,GOLD),
                      (.65,.49,.49,.067,INK),(.71,.45,.414,.056,HONEY)]:
        m.column(c,0,0,z,r,h,t)
    for j in range(6):
        a=j*tau/6
        x,y=.515*cos(a),.515*sin(a)
        m.column(GOLD,x,y,.17,.112,.115,.089,6)
        m.column(IVORY,x,y,.285,.089,.535,.069,6)
        m.column(GOLD,x,y,.82,.103,.257,.005,6)
    m.finish('Sanctum')
    m=Mesh()
    m.rings(0xFF9E0A,(0,0,0),[(-.477,.008,.008),(-.044,.30,.30),(.028,.30,.30),(.473,.006,.006)],6)
    m.column(HONEY,0,0,-.032,.31,.048,sides=6)
    m.finish('Sunstone').location=(0,0,1.36)


def courier(name, team):
    body, trim, dark = team
    m=Mesh()
    m.column(body,0,0,.045,.113,.134,.084,8)
    m.column(GOLD,0,0,.063,.115,.024,sides=8)
    m.column(INK,0,0,.17,.124,.145,sides=8)
    m.column(body,0,0,.28,.155,.095,.081,8)
    m.column(trim,0,0,.375,.081,.03,.018,8)
    m.column(GOLD,0,0,.267,.157,.029,sides=8)
    m.box(dark,(0,.12,.14),(.184,.25,.047),(-.325,0,0))
    for s in (-1,1):
        m.box(HONEY,(s*.044,-.118,.222),(.026,.024,.049))
        m.box(INK,(s*.061,-.024,.033),(.074,.12,.061))
        m.box(trim,(s*.12,-.008,.123),(.065,.075,.094))
        for j in range(3):
            m.box(IVORY,(s*(.216-j*.023),-.005+j*.047,.245-j*.012),
                  (.199-j*.038,.049,.045),(0,-s*.52,0))
    m.finish(name+'Courier')


def glider(name, team):
    hull, trim, dark = team
    m=Mesh()
    # Suspended gondola under a banded, buoyant envelope, with two swept fins.
    def band(color,y0,r0,y1,r1):
        m.rings(color,(0,0,.43),[(y0,r0,r0*.8),(y1,r1,r1*.8)],10,(pi/2,0,0))
    sections=[(-.57,.034),(-.46,.164),(-.27,.258),(.23,.258),(.43,.19),(.53,.09),(.55,.012)]
    for i,((y0,r0),(y1,r1)) in enumerate(zip(sections,sections[1:])):
        band([dark,trim,hull,IVORY,hull,GOLD][i],y0,r0,y1,r1)
    for y in (-.264,.065,.223):
        band(GOLD,y,.266,y+.031,.266)
    m.box(dark,(0,0,.095),(.232,.54,.14))
    m.box(GOLD,(0,0,.162),(.258,.575,.04))
    for s in (-1,1):
        for y in (-.187,.183):
            m.box(TIMBER,(s*.112,y,.214),(.033,.026,.168),(0,s*.39,0))
        for y in (-.148,0,.148):
            m.box(HONEY,(s*.12,y,.092),(.018,.072,.056))
        m.box(IVORY,(s*.283,.109,.399),(.44,.166,.043),(0,-s*.22,s*.46))
        m.box(GOLD,(s*.456,.197,.443),(.089,.17,.054),(0,-s*.22,s*.46))
        m.box(trim,(s*.168,.433,.441),(.266,.172,.044),(0,-s*.54,s*.57))
    m.box(dark,(0,.442,.593),(.05,.193,.244),(.49,0,0))
    m.box(HONEY,(0,.486,.683),(.06,.19,.051),(.49,0,0))
    m.finish(name+'Glider')


def obstacles():
    # The wall spans 3.5 map units and sinks as its durability falls.
    m=Mesh()
    for i in range(7):
        x=(i-3)*.465
        m.box(0x9D4022 if i%2 else 0xCE6325,(x,0,.68),(.448,.31,1.36))
        m.column(0xF99C40,x,0,1.36,.314,.32,.018,4)
    for sign in (-1,1):
        x=sign*1.57
        m.box(TIMBER,(x,0,.805),(.364,.6,1.61))
        for z in (.18,1.34):
            m.box(INK,(x,0,z),(.39,.65,.27))
            for side in [-1,1]:
                m.box(GOLD,(x,.34*side,z),(.105,.046,.105),(0,pi/4,0))
        m.column(GOLD,x,0,1.61,.286,.404,.012,4)
        for z in (.31,1.09):
            m.box(TIMBER,(0,.2*sign,z),(2.81,.086,.126))
        m.box(GOLD,(0,.235*sign,.706),(.54,.109,.54),(0,pi/4,0))
        m.box(0x892D1F,(0,.302*sign,.706),(.381,.065,.381),(0,pi/4,0))
    m.finish('Wall')
    m=Mesh()
    m.box(0x7D4B3E,(0,0,.54),(1.049,1.049,1.049))
    for side in (-1,1):
        for edge in (-1,1):
            m.box(0xD39C5D,(.484*side,.484*edge,.54),(.14,.14,1.08))
            m.box(0xE8BA7B,(.492*side,0,.54+.474*edge),(.145,1.086,.135))
            m.box(0xBB7F51,(0,.492*side,.54+.474*edge),(1.086,.145,.135))
            m.box(0xD9A355,(0,.54*side,.54),(1.21,.047,.115),(0,edge*pi/4,0))
            m.box(0xD9A355,(.54*side,0,.54),(.047,1.21,.115),(edge*pi/4,0,0))
            for z in (.09,.98):
                m.box(0x42415A,(.49*side,.49*edge,z),(.204,.204,.204))
        m.box(0xF4AF50,(0,0,1.092),(1.183,.124,.068),(0,0,side*pi/4))
    m.finish('Crate')
    m=Mesh()
    m.rings(0x3F244C,(0,0,0),[(.005,.07,.07),(.26,.407,.407),(.405,.41,.41),(.51,.23,.23)],8)
    m.column(0xFF345D,0,0,.28,.437,.064,sides=8)
    for j in range(8):
        a=j*tau/8
        m.rings(0x672349,(.305*cos(a),.305*sin(a),.326),
                [(0,.124,.124),(.373,.014,.014)],5,(0,1.18,a))
    m.column(0xFF1D50,0,0,.465,.273,.25,.144,6)
    m.column(0xFFAF84,0,0,.715,.144,.154,.006,6)
    m.finish('Trap')


def guard():
    m=Mesh()
    m.column(BRICK,0,0,0,.592,.249,.54)
    m.column(IVORY,0,0,.225,.532,.986,.438)
    for h,r,c in [(.267,.555,SAND),(.894,.486,0x3D516B),(1.035,.515,GOLD),(1.193,.614,SAND)]:
        m.column(c,0,0,h,r,.116)
    m.column(0x384C66,0,0,1.301,.519,.023)
    for j in range(10):
        a=j*tau/10
        x,y=sin(a),-cos(a)
        m.box(IVORY,(x*.53,y*.53,1.389),(.199,.158,.205),(0,0,a))
        if j%2:
            m.box(INK,(x*.49,y*.49,.648),(.102,.045,.28),(0,0,a))
        else:
            m.box(GOLD,(x*.502,y*.502,.638),(.316,.094,.316),(0,pi/4,a))
            m.box(0x364867,(x*.565,y*.565,.638),(.235,.062,.235),(0,pi/4,a))
            m.box(GLASS,(x*.612,y*.612,.638),(.116,.028,.116),(0,pi/4,a))
    m.column(GOLD,0,0,1.315,.16,.135,.096)
    m.column(GLASS,0,0,1.45,.141,.264,.005,6)
    m.finish('Guard')


def factory():
    m=Mesh()
    m.box(BRICK,(0,0,.361),(1.022,.841,.722))
    m.box(SAND,(0,0,.148),(1.123,.925,.244))
    m.box(TIMBER,(0,0,.735),(1.15,.953,.082))
    for s in (-1,1):
        m.box(0x168188,(s*.297,0,.875),(.676,.99,.112),(0,s*.396,0))
        m.box(GOLD,(0,s*.436,.462),(.63,.041,.238))
        for j in range(4):
            m.box(TIMBER,((j-1.5)*.172,s*.472,.462),(.039,.052,.28))
        x,y=s*.322,.21
        h=1.67 if s>0 else 1.397
        m.column(0x8A4E52,x,y,.87,.153,h-.87,.111,8)
        for j in range(2):
            m.column(IVORY,x,y,h-.145-j*.19,.137,.1,sides=8)
        m.column(0x3D3446,x,y,h-.047,.151,.118,sides=8)
    m.finish('Factory')
    wheel=Mesh()
    for j in range(12):
        a=j*tau/12
        wheel.box(GOLD,(.314*cos(a),0,.314*sin(a)),(.168,.108,.105),(0,-a,0))
    for z,r,c in [(0,.323,GOLD),(.071,.23,TIMBER),(.096,.108,HONEY)]:
        wheel.rings(c,(0,-z,0),[(-.05,r,r),(.051,r,r)],12,(pi/2,0,0))
    wheel.finish('Gear').location=(0,-.521,.411)


def village():
    # Leave the glazed tiles achromatic so the same roof can fly any team's colors.
    home, tiles = Mesh(), Mesh()
    home.box(BRICK,(0,0,.07),(.99,.8,.14))
    home.box(IVORY,(0,0,.34),(.91,.72,.46))
    home.rings(IVORY,(0,-.36,.656),[(0,.27,.52),(.72,.27,.52)],3,(0,pi/2,pi/2))
    home.box(TIMBER,(0,0,.53),(.98,.78,.068))
    for side in (-1,1):
        x=.448*side
        for y in (-.351,.351):
            home.box(TIMBER,(x,y,.32),(.062,.062,.5))
        home.box(TIMBER,(x*1.04,0,.33),(.042,.29,.25))
        home.box(HONEY,(x*1.09,0,.34),(.025,.2,.17))
        home.box(TIMBER,(0,.375*side,.73),(.16,.035,.18),(0,pi/4,0))
        home.box(GLASS,(0,.4*side,.73),(.09,.025,.1),(0,pi/4,0))
        for j in range(3):
            z=.585+j*.152
            tiles.box([0xBFCBDB,0xDAE4F1,0xFFFFFF][j],
                      (side*(.493-.18*j),0,z),(.304,.97,.093),(0,side*.69,0))
    tiles.box(0xFAFCFF,(0,0,1.02),(.124,1.01,.101))
    home.box(BRICK,(.3,.165,.941),(.15,.161,.382))
    home.box(SAND,(.3,.165,1.116),(.21,.22,.091))
    home.box(TIMBER,(-.139,-.369,.248),(.282,.049,.441))
    home.box(0xB26339,(-.139,-.402,.23),(.206,.04,.387))
    home.box(GOLD,(-.085,-.43,.241),(.038,.036,.051))
    home.box(TIMBER,(.203,-.378,.33),(.244,.052,.21))
    home.box(HONEY,(.203,-.409,.339),(.168,.022,.131))
    home.box(0x459457,(.203,-.455,.219),(.29,.115,.073))
    home.finish('Cottage')
    tiles.finish('Tiles')

    stall=Mesh()
    stall.box(TIMBER,(0,0,.147),(1,.58,.294))
    stall.box(SAND,(0,0,.31),(1.08,.636,.066))
    for side in (-1,1):
        stall.box(TIMBER,(side*.455,.16,.488),(.06,.062,.97))
    for j in range(7):
        c=0xEA5036 if j%2==0 else IVORY
        x=(j-3)*.165
        stall.box(c,(x,0,.944),(.168,.861,.075),(.22,0,0))
        stall.box(c,(x,-.395,.79),(.165,.065,.159))
    for j,c in enumerate([0x85D946,GOLD,0xEA4625]):
        x=(j-1)*.32
        stall.box(BRICK,(x,-.154,.393),(.308,.6,.112))
        for k in range(3):
            stall.column(c,x,(k-2)*.18,.431,.135,.147,.07,5)
    stall.finish('FruitStand')

    for patrol in (False,True):
        person=Mesh()
        for side in (-1,1):
            person.box(INK,(side*.103,-.026,.109),(.124,.205,.218))
        person.column(0xB4C4D4 if patrol else 0x1A928C,0,0,.173,.23,.34,.162,7)
        person.column(TIMBER,0,0,.638,.239,.211,.182,8)
        person.column(0xFFCE91,0,-.039,.473,.172,.265,.228,8)
        for side in (-1,1):
            person.box(INK,(side*.086,-.222,.633),(.049,.041,.067))
            person.box(0xFFCE91,(side*.218,-.04,.315),(.095,.131,.155))
        if patrol:
            person.column(0xFFFFFF,0,0,.748,.279,.214,.215,8)
            person.column(GOLD,0,0,.79,.278,.05,.268,8)
            person.column(0xFFF3D6,0,0,.965,.226,.135,.117,8)
            person.box(0xFFFFFF,(0,.182,.357),(.377,.137,.349),(-.22,0,0))
        else:
            person.column(GOLD,0,0,.739,.344,.084,.305,9)
            person.column(HONEY,0,0,.818,.21,.159,.128,8)
            person.box(BRICK,(0,.194,.391),(.248,.18,.248))
        person.finish('Steward' if patrol else 'Villager')


def giant_hand(gripping=False):
    # Local +Y exports along the WebXR ray (-Z); the index tip is the contact point.
    m=Mesh()
    stone, indigo, jade = 0x345670, 0x12294C, 0x2CFFDC
    def sleeve(c,x,z,y,r,h,top=None):
        m.rings(c,(x,y,z),[(0,r,r*.74),(h,top or r,(top or r)*.74)],8,(-pi/2,0,0))
    sleeve(indigo,.034,-.031,-.088,.083,.111,.057)
    for y,r,h in [(-.089,.086,.012),(-.04,.078,.007),(-.016,.071,.015)]:
        sleeve(GOLD,.034,-.031,y,r,h)
    sleeve(indigo,.034,-.031,-.091,.075,.003)
    sleeve(stone,.034,-.031,-.092,.048,.003)
    sleeve(indigo,.034,-.031,-.093,.039,.003)
    sleeve(jade,.034,-.031,-.094,.016,.003)
    sleeve(jade,.034,-.031,-.069,.081,.006)
    sleeve(stone,.034,-.028,-.002,.059,.078,.069)
    m.box(indigo,(.034,.03,.011),(.075,.069,.018))
    for x in [-.003,.071]:
        m.box(GOLD,(x,.029,.019),(.007,.071,.006))
    for r,c,z in [(.029,GOLD,.018),(.021,indigo,.024),(.014,jade,.029)]:
        m.column(c,.034,.031,z,r,.009,r*.79,4)
    for i in range(4):
        x=i*.031
        z=-.018 if i or gripping else 0
        sleeve(indigo,x,z,.052,.018,.046,.015)
        sleeve(SAND,x,z,.066,.018,.02)
        if i or gripping:
            m.box(stone,(x,.096,z-.023),(.031,.032,.051),(-.35,0,0))
            m.box(GOLD,(x,.102,z-.026),(.03,.031,.009))
            m.box(indigo,(x,.081,z-.054),(.028,.039,.024))
        else:
            sleeve(GOLD,x,z,.09,.017,.009)
            sleeve(stone,x,z,.099,.016,.045,.014)
            sleeve(GOLD,x,z,.141,.015,.009)
            sleeve(jade,x,z,.15,.013,.012,.008)
    m.box(stone,(-.015,.04,-.044),(.042,.069,.038),(.28,.13,.64))
    m.box(GOLD,(-.03,.064,-.036),(.034,.014,.038),(.28,.13,.64))
    m.finish('GiantFist' if gripping else 'GiantGlove')


def fog_isles():
    m=Mesh()
    for h,r,c in [(0,.68,INK),(.12,.63,GOLD),(.24,.56,IVORY),(.36,.51,0x16465D),(.48,.47,GOLD)]:
        m.column(c,0,0,h,r,.122,r*.9,8)
    for i in range(8):
        a=i*tau/8
        x,y=.49*cos(a),.49*sin(a)
        m.column(0x106574,x,y,.235,.092,.39,.068,5)
        m.column(HONEY,x,y,.625,.096,.297,.004,5)
    m.column(INK,0,0,.601,.33,.128,.219,8)
    m.column(0x44F8DA,0,0,.729,.221,.052,sides=8)
    m.finish('Lantern')
    m=Mesh()
    for i,(x,y,s) in enumerate([(0,0,1),(-.56,.04,.68),(.47,.19,.78),(.24,-.4,.52)]):
        def peak_band(c,h,r,h2,r2):
            m.rings(c,(x,y,0),[(h*s,r*s,r*s),(h2*s,r2*s,r2*s)],7,(0,0,i*.61))
        for c,h,r,h2,r2 in [
            (0x273356,-1.92,.09,-.56,.84),(0x3E5273,-.56,.84,.04,.838),
            (0x296563,.04,.86,.27,.75),(0x49738A,.27,.75,1.14,.59),
            (0x648AA2,1.14,.59,2.25,.383),(0xB3F4F8,2.25,.393,2.73,.265),
            (0xFFFADC,2.73,.265,3.58,.018)]:
            peak_band(c,h,r,h2,r2)
    for j in range(11):
        a=j*tau/11
        x,y=1.01*cos(a),.75*sin(a)
        m.column(0x4D9371,x,y,-.137,.27,.49,.197,6)
        m.column(0x164452,x,y,.35,.16,.51,.018,6)
        m.column(0x248A82,x,y,.613,.12,.33,.007,6)
    m.finish('Peak')


village()
giant_hand()
giant_hand(gripping=True)
fog_isles()
obstacles()
factory()
guard()
for name, palette in TEAMS.items():
    fort(name,palette)
    courier(name,palette)
    glider(name,palette)
mill()
beacon()
bpy.ops.object.select_all(action='DESELECT')
for obj in objects:
    obj.select_set(True)
path=Path(__file__).resolve().parents[1]/'models'/'skyrelay.glb'
bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,export_format='GLB',
                          export_materials='NONE',export_vertex_color='ACTIVE',
                          export_normals=False,export_animations=False)
