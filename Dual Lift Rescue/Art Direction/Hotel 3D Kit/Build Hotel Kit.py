"""Generate the Hotel library, a playable-height visual mock-up, and per-asset FBX files."""
from collections import Counter
from math import cos, sin, pi, ceil, sqrt, radians
from pathlib import Path
import csv
import sys

import bmesh
import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
PITCH = 3.0
TRACK = 0.85
BAY = 4.0
DEPTH = 2.45
MATERIALS = {}
ASSETS = {}
ROWS = []

PALETTE = {
    "Ivory": ("F1D8B4", .72, .0), "Stone": ("C3A083", .73, .0),
    "Plaster": ("D9AF90", .85, .0), "Terra": ("A9513B", .63, .0),
    "Plum": ("69404F", .66, .0), "Wine": ("482C38", .72, .0),
    "Brass": ("D79C48", .38, .42), "PaleGold": ("F0C97C", .38, .25),
    "Rail": ("373743", .48, .38), "Steel": ("76727A", .50, .27),
    "Navy": ("1E416B", .55, .0), "Blue": ("276CB5", .43, .0),
    "Orange": ("CB5D20", .48, .0), "Glass": ("659CA7", .29, .18),
    "Frost": ("D4D2BF", .39, .0), "Cream": ("F4DFBD", .72, .0),
    "Wood": ("634137", .62, .0), "Rose": ("AF6977", .82, .0),
    "Rim": ("261F28", .66, .0), "Leaf": ("65753B", .74, .0),
    "Lime": ("A6A04D", .75, .0), "Red": ("A93136", .48, .0),
    "Exit": ("316D57", .53, .0), "Chip": ("8F655C", .87, .0),
    "Bulb": ("FFE5B8", .40, .0), "Screen": ("292D3C", .34, .13),
}


def linear(n):
    return n / 12.92 if n < .04045 else ((n + .055) / 1.055) ** 2.4


def material(key):
    if key not in MATERIALS:
        hex_code, roughness, metal = PALETTE[key]
        color = tuple(linear(int(hex_code[i:i+2], 16) / 255) for i in (0, 2, 4)) + (1,)
        mat = bpy.data.materials.new("MAT_Hotel_" + key)
        mat.diffuse_color = color
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metal
        if key == "Bulb":
            bsdf.inputs["Emission Color"].default_value = color
            bsdf.inputs["Emission Strength"].default_value = .28
        MATERIALS[key] = mat
    return MATERIALS[key]


def chamfer(x, y, corner):
    c = min(corner, x * .49, y * .49) if corner >= .022 else 0
    if c <= 0:
        return [(-x, -y), (x, -y), (x, y), (-x, y)]
    return [(-x+c, -y), (x-c, -y), (x, -y+c), (x, y-c),
            (x-c, y), (-x+c, y), (-x, y-c), (-x, -y+c)]


def circle(rx, ry=None, sides=10, phase=0):
    ry = rx if ry is None else ry
    return [(rx*cos(phase+2*pi*i/sides), ry*sin(phase+2*pi*i/sides)) for i in range(sides)]


def arc(rx, rz, z, sides=10, x=0):
    return [(x+rx*cos(pi*i/sides), z+rz*sin(pi*i/sides)) for i in range(sides+1)]


def scallop(width, bottom, spring, rise, sides=4):
    crown = arc(width, rise, spring, sides)
    return crown if bottom == spring else [(-width, bottom), (width, bottom), *crown]


class Geometry:
    def __init__(self):
        self.verts, self.faces, self.colors = [], [], []

    def face(self, indexes, color):
        self.faces.append(tuple(indexes))
        self.colors.append(color)

    def rings(self, rings, color, caps=True):
        step = len(rings[0])
        start = len(self.verts)
        for ring in rings:
            self.verts.extend(ring)
        if caps:
            self.face(range(start+step-1, start-1, -1), color)
        for k in range(len(rings)-1):
            a = start + k*step
            b = a + step
            for i in range(step):
                j = (i+1) % step
                self.face((a+i, a+j, b+j, b+i), color)
        if caps:
            end = start+(len(rings)-1)*step
            self.face(range(end, end+step), color)

    def prism(self, profile, lo, hi, color, axis="y", shift=(0, 0, 0)):
        x, y, z = shift
        if axis == "z":
            rings = [[(x+a, y+b, z+t) for a,b in profile] for t in (lo,hi)]
        elif axis == "x":
            rings = [[(x+t, y+a, z+b) for a,b in profile] for t in (lo,hi)]
        else:
            rings = [[(x+a, y+t, z+b) for a,b in profile] for t in (lo,hi)]
        self.rings(rings, color)

    def box(self, x, y, z, w, d, h, color, corner=0):
        self.prism(chamfer(w/2,d/2,corner), z,z+h, color,"z",(x,y,0))

    def disc(self, x, y, z, r, h, color, sides=10):
        self.prism(circle(r,sides=sides),z,z+h,color,"z",(x,y,0))

    def taper(self, x, y, rings, color, sides=8):
        self.rings([[(x+u,y+v,z) for u,v in circle(r,sides=sides)]
                    for z,r in rings],color)

    def rod(self, start, end, radius, color, sides=6):
        a, b = Vector(start), Vector(end)
        axis = (b-a).normalized()
        u = axis.cross(Vector((0,0,1)) if abs(axis.z)<.8 else Vector((0,1,0))).normalized()
        v = axis.cross(u).normalized()
        self.rings([[tuple(center+x*u+y*v) for x,y in circle(radius,sides=sides)]
                    for center in (a,b)],color)

    def ribbon(self, outer, inner, lo, hi, color, axis="y"):
        # One closed strip along a matching inner/outer profile.
        points = list(outer) + list(reversed(inner))
        self.prism(points, lo, hi, color, axis)

    def add(self, other, offset=(0,0,0), mirror=False, replace=None):
        dx,dy,dz = offset
        start = len(self.verts)
        self.verts.extend((dx+(-x if mirror else x),dy+y,dz+z) for x,y,z in other.verts)
        for face,color in zip(other.faces,other.colors):
            self.face((start+i for i in (reversed(face) if mirror else face)),
                      replace.get(color,color) if replace else color)

    def object(self, name, collection):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], self.faces)
        if mesh.validate():
            raise RuntimeError("Invalid input mesh: "+name)
        mesh.update()
        slots = {color:i for i,color in enumerate(dict.fromkeys(self.colors))}
        for key in slots:
            mesh.materials.append(material(key))
        for face,color in zip(mesh.polygons,self.colors):
            face.material_index = slots[color]
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bad = sum(not edge.is_manifold for edge in bm.edges)
        loose = sum(not vert.link_edges for vert in bm.verts)
        degenerate = sum(face.calc_area() < 1e-8 for face in bm.faces)
        if bad or loose or degenerate:
            raise RuntimeError(f"{name}: bad edges {bad}, loose vertices {loose}, tiny faces {degenerate}")
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        self.uvs(mesh)
        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        return obj

    @staticmethod
    def uvs(mesh):
        # Packed, unique planar face islands for future painting. Current palette uses no textures.
        n = ceil(sqrt(len(mesh.polygons)))
        width = 1/n
        uv = mesh.uv_layers.new(name="UVMap")
        for p in mesh.polygons:
            axis = max(range(3),key=lambda i: abs(p.normal[i]))
            axes = [i for i in range(3) if i != axis]
            coords = [tuple(mesh.vertices[i].co[j] for j in axes) for i in p.vertices]
            left,bottom = min(x for x,_ in coords),min(y for _,y in coords)
            w,h = max(x for x,_ in coords)-left,max(y for _,y in coords)-bottom
            scale = .84*width/max(w,h,1e-8)
            u = (p.index % n)*width + (width-w*scale)*.5
            v = (p.index // n)*width + (width-h*scale)*.5
            for loop,(x,y) in zip(p.loop_indices,coords):
                uv.data[loop].uv = (u+(x-left)*scale,v+(y-bottom)*scale)


def part(primitives):
    g=Geometry()
    for spec in primitives:
        g.box(*spec)
    return g


def pilaster(h=2.75):
    g = part([(0,0,0,.42,.37,.24,"Plum",.045),(0,0,.24,.43,.38,.04,"Brass",.04),
              (0,0,.28,.32,.28,h-.46,"Ivory",.025),
              (0,0,h-.18,.39,.34,.055,"PaleGold",.03),(0,0,h-.125,.46,.4,.125,"Terra",.045)])
    for x in (-.103,-.035,.035,.103):
        g.box(x,-.141,.30,.025,.019,h-.52,"Stone",.006)
    return g


def bay(return_wall=True):
    g = part([(0,0,-.20,BAY,DEPTH,.20,"Ivory",.045),
              (0,DEPTH/2-.095,0,BAY,.19,2.72,"Plaster"),
              (0,DEPTH/2-.199,0,BAY,.045,.78,"Plum"),
              (0,DEPTH/2-.228,.78,BAY,.036,.045,"Stone"),
              (0,0,2.69,BAY,DEPTH,.11,"Ivory",.022)])
    if return_wall:
        g.box(BAY/2-.09,.06,0,.18,DEPTH-.14,2.7,"Stone",.025)
    return g


def full_floor(lobby=False):
    g=Geometry()
    for side in (-1,1):
        x=side*3.68
        g.add(bay(),(x,0,0),mirror=side<0)
        g.box(x,-1.25,2.74,4.05,.25,.245,"Terra",.044)
        g.box(x,-1.265,2.70,4.04,.16,.045,"PaleGold")
        if lobby:
            g.box(x,-.01,-.455,4.08,2.60,.255,"Plum",.06)
        g.add(pilaster(2.76),(side*5.67,-1.17,0))
        g.box(side*1.65,-1.145,0,.20,.30,2.72,"Ivory",.025)
    g.box(0,1.16,-.19,3.35,.22,2.92,"Rail")
    g.box(0,-1.13,-.05,.20,.31,3.05,"Stone",.015)
    return g


def cap():
    g=part([(0,.03,0,11.75,2.70,.18,"Terra",.07),
            (0,.05,.18,11.50,2.58,.10,"PaleGold",.05),
            (0,.05,1.16,11.64,2.63,.12,"Wine",.05),
            (0,.05,1.28,11.97,2.84,.17,"Terra",.07),
            (0,.05,1.45,11.70,2.63,.09,"Plum",.07),
            (0,1.10,.28,11.35,.22,.88,"Stone",.03)])
    for x in (-5.38,-3.0,-.92,.95,2.78,4.60,5.40):
        g.box(x,-.94,.24,.29,.33,.91,"Ivory",.025)
        g.box(x,-.95,1.08,.37,.39,.105,"Brass",.025)
    for x,w in [(-1.96,1.68),(.02,1.56),(1.85,1.52),(3.70,1.55),(4.99,.56)]:
        g.box(x,-.71,.28,w,.16,.83,"Plum",.018)
        g.box(x,-.81,.31,.04,.045,.73,"Brass")
    return g


def shaft():
    g=Geometry()
    for x in (-TRACK,TRACK):
        g.box(x,.63,0,1.34,.16,PITCH,"Rail")
        for side in (-1,1):
            rail=x+side*.45
            g.box(rail,.521,0,.105,.12,PITCH,"Steel",.016)
            g.box(rail,.437,0,.044,.076,PITCH,"Rail")
            for z in (.45,2.37):
                g.box(rail,.402,z,.14,.07,.13,"Stone",.01)
    return g


def arched_frame(g, x, y, w, base, spring, rise, edge, color):
    outer=arc(w,rise,spring,10,x)
    inner=arc(w-edge,rise-edge,spring,10,x)
    g.ribbon(outer,inner,y-.06,y+.06,color)
    for side in (-1,1):
        g.box(x+side*(w-edge/2),y,base,edge,.12,spring-base,color,.012)


def window():
    g=Geometry()
    g.prism(scallop(.61,.07,1.36,.51,10),.015,.11,"Wood")
    g.prism(scallop(.505,.145,1.35,.397,10),-.065,.019,"Glass")
    arched_frame(g,0,-.041,.61,.10,1.35,.51,.087,"Brass")
    g.box(0,-.078,.145,.042,.042,1.58,"PaleGold")
    g.box(0,0,0,1.40,.34,.105,"Ivory",.03)
    return g


def fan(g,y,base,w,h,colors):
    n=len(colors)
    for i,key in enumerate(colors):
        a=pi*i/n
        b=pi*(i+1)/n
        shape=[(0,base),(w*cos(a),base+h*sin(a)),
               (w*cos((a+b)/2),base+h*sin((a+b)/2)),(w*cos(b),base+h*sin(b))]
        g.prism(shape,y-.025,y+.025,key)


def door(style):
    g=Geometry()
    w = {"guest":1.19,"ground":1.86,"roof":1.23}[style]
    height = {"guest":2.23,"ground":2.34,"roof":2.22}[style]
    frame = "Wood" if style=="ground" else "Ivory"
    leaf = {"guest":"Wood","ground":"Orange","roof":"Navy"}[style]
    for j in (-1,1):
        x=j*(w/2-.055)
        g.box(x,0,0,.11,.27,height,frame,.024)
        g.box(x,-.144,0,.145,.11,.27,"Plum",.021)
        g.box(x,-.16,height-.18,.132,.083,.075,"Brass",.016)
    g.box(0,0,height-.10,w+.07,.28,.13,frame,.026)
    g.box(0,-.014,height+.025,w+.19,.32,.11,"Terra",.025)
    if style=="guest":
        fan(g,-.152,height-.075,w*.39,.23,["Plum","Brass","Wine","Brass","Plum"])
    if style=="ground":
        g.box(0,-.025,height+.13,w*.77,.25,.09,"Brass",.024)
    width=w-.24
    leaf_spans=[(-width/4,width/2-.012),(width/4,width/2-.012)] if style=="ground" else [(0,width)]
    leaves=[]
    for index,(x,sw) in enumerate(leaf_spans):
        l=Geometry()
        l.box(x,0,0,sw,.105,height-.13,leaf,.034)
        if style=="roof":
            l.box(x,-.064,1.54,.37,.035,.46,"Brass",.023)
            l.box(x,-.087,1.59,.29,.022,.36,"Frost",.012)
            l.box(x,-.109,.94,.67,.073,.054,"Brass",.018)
            l.box(x,-.062,.17,.56,.026,.12,"Blue",.018)
        else:
            rz=.15 if style=="ground" else .18
            arched_frame(l,x,-.041,sw*.40,.28,height-.65,rz,.019,"PaleGold")
            hx=(x*.36 if style=="ground" else .30)
            l.box(hx,-.086,.91,.043,.086,.34 if style=="ground" else .15,"Brass",.012)
        hinge = (x+(sw/2 if index or style!="ground" else -sw/2),0,0)
        leaves.append((f"Leaf_{index+1}",l,hinge))
    return g, leaves


def rescue_cab():
    g=part([(0,.014,-.18,1.50,1.18,.18,"Brass",.085),
            (0,.02,-.145,1.52,1.20,.055,"PaleGold",.08),
            (0,.015,0,1.32,1.05,.055,"Stone",.045),
            (0,.54,.055,1.33,.13,2.04,"Wine",.035),
            (0,.664,.45,.63,.25,1.34,"Navy",.065),
            (0,.016,1.97,1.41,1.07,.135,"Ivory",.05)])
    for side in (-1,1):
        x=side*.63
        g.box(x,.009,.03,.105,1.020,2.0,"Navy",.025)
        g.box(x,-.532,.025,.147,.103,1.995,"Brass",.018)
        g.box(x,-.594,.58,.085,.031,1.42,"Ivory",.012)
        for yy in (-.40,-.255,-.11):
            g.box(x+side*.059,yy,.53,.024,.095,1.455,"Ivory",.01)
        g.prism(scallop(.086,.027,.483,.097,5),-.615,-.579,"PaleGold",shift=(x,0,0))
        g.prism(scallop(.066,.042,.466,.086,5),-.636,-.610,"Blue",shift=(x,0,0))
        for yy in (-.38,-.20,-.02):
            lo, hi = (.664,.705) if side>0 else (-.705,-.664)
            g.prism(scallop(.088,.03,.43,.09,5),lo,hi,"Blue","x",shift=(0,yy,0))
    g.prism(scallop(.704,1.975,2.014,.54,12),-.565,.566,"Navy")
    g.prism(scallop(.647,1.984,2.00,.458,12),-.599,-.568,"Frost")
    g.ribbon(arc(.755,.556,1.999,12),arc(.658,.466,1.999,12),-.642,-.595,"Brass")
    g.box(0,-.609,1.964,1.405,.10,.073,"Brass",.017)
    g.box(0,-.610,1.999,.043,.043,.445,"Brass")
    for x in (-.39,-.26,-.13,.13,.26,.39):
        h=.37*(1-.45*(x/.39)**2)
        g.box(x,-.604,2.01,.016,.022,h,"Steel")
    g.box(0,-.04,1.936,.62,.28,.036,"Bulb",.035)
    g.box(0,.465,.16,1.189,.043,.52,"Blue",.027)
    g.box(0,.432,.657,1.198,.041,.060,"Brass",.021)
    for x in (-.42,0,.42):
        g.box(x,.429,.05,.034,.028,1.90,"Brass")
    return g


def lift_leaves():
    parts=[]
    for side in (-1,1):
        x=side*.276
        g=part([(x,0,.025,.544,.075,1.894,"Brass",.014),
                (x,-.044,.67,.437,.025,1.165,"Frost",.027),
                (x,-.047,.066,.463,.031,.58,"Wood",.026)])
        g.prism(scallop(.166,.105,.416,.10,7),-.075,-.058,"Plum",shift=(x,0,0))
        parts.append(("Left" if side<0 else "Right",g,(x,0,0)))
    return parts


def reception():
    g=Geometry()
    outer=[(-1.12,.36),(-1.12,-.04),(-.95,-.39),(-.53,-.56),(0,-.61),(.53,-.56),
           (.95,-.39),(1.12,-.04),(1.12,.36)]
    inner=[(x*.86,.28+y*.8) for x,y in outer]
    profile=outer+list(reversed(inner))
    for z,h,c,key in [(0,.085,1.00,"Brass"),(.085,.93,.98,"Plum"),(1.015,.11,1.04,"Ivory")]:
        g.prism([(x*c,y*c) for x,y in profile],z,z+h,key,"z")
    for x,y in [(-.95,-.39),(-.70,-.49),(-.43,-.565),(-.15,-.598),
                (.15,-.598),(.43,-.565),(.70,-.49),(.95,-.39)]:
        g.box(x,y-.035,.09,.065,.05,.91,"Wine",.012)
    return g


def sunburst():
    g=Geometry()
    g.prism(scallop(1.12,0,0,.87,12),-.06,.04,"Ivory")
    fan(g,-.08,.065,1.014,.738,["Wine","Plum","Brass","Wine","PaleGold","Wine","Brass","Plum","Wine"])
    g.prism(scallop(.28,.055,.06,.23,10),-.122,-.106,"Brass")
    g.prism(scallop(.226,.065,.07,.158,10),-.143,-.124,"Terra")
    return g


def bed():
    g=part([(0,0,0,1.78,2.0,.31,"Wine",.09),
            (0,-.01,.31,1.74,1.96,.115,"Stone",.08),
            (0,-.023,.425,1.66,1.90,.205,"Cream",.08),
            (0,-.254,.616,1.68,1.43,.077,"Rose",.055),
            (0,-.902,.64,1.68,.15,.068,"Plum",.035)])
    for x,w,top in [(-.68,.19,1.13),(-.405,.235,1.40),(0,.25,1.51),(.405,.235,1.40),(.68,.19,1.13)]:
        profile=scallop(w,.28,top-.19,.21,6)
        g.prism(profile,.853,.970,"Brass",shift=(x,0,0))
        g.prism(scallop(w-.025,.313,top-.19,.183,6),.823,.853,"Plum",shift=(x,0,0))
    for x in (-.399,.399):
        g.box(x,.594,.627,.705,.40,.133,"Cream",.090)
        g.box(x,.60,.748,.58,.32,.035,"Ivory",.066)
    return g


def nightstand():
    return part([(0,0,0,.52,.43,.065,"Wine",.036),(0,0,.065,.47,.40,.49,"Plum",.023),
                 (0,0,.555,.55,.45,.07,"Wine",.034),(0,0,.538,.535,.452,.025,"Brass",.024),
                 (0,-.21,.135,.371,.055,.155,"Wine",.011),
                 (0,-.21,.322,.371,.055,.155,"Wine",.011),
                 (0,-.255,.196,.191,.034,.032,"Brass",.008),
                 (0,-.255,.383,.191,.034,.032,"Brass",.008)])


def lamp(tall):
    g=Geometry()
    height=1.62 if tall else .55
    r=.205 if tall else .112
    g.taper(0,0,[(0,r*.86),(.025,r),(.063,r*.92)],"Wine")
    g.disc(0,0,.062,r*.74,.022,"Brass")
    g.rod((0,0,.082),(0,0,height*.80),.021 if tall else .017,"Brass",8)
    g.taper(0,0,[(height*.73,r*1.16),(height*.76,r*1.22),(height*.97,r*.69),(height,r*.62)],"Bulb")
    g.disc(0,0,height,r*.39,.019,"Brass")
    return g


def chair():
    g=part([(0,0,.08,.82,.73,.16,"Wine",.058),
            (0,.015,.243,.61,.66,.232,"Rose",.066),
            (0,-.018,.453,.579,.59,.082,"Rose",.055)])
    for side in (-1,1):
        for y in (-.26,.24):
            g.rod((side*.30,y,0),(side*.29,y,.11),.028,"Wood",5)
        g.box(side*.355,-.025,.263,.15,.62,.362,"Plum",.042)
        g.box(side*.354,-.023,.597,.17,.613,.075,"Rose",.032)
    for x,w,h in [(-.245,.147,.88),(0,.171,1.02),(.245,.147,.88)]:
        g.prism(scallop(w,.39,h-.109,.112,6),.244,.377,"Rose",shift=(x,0,0))
    return g


def table():
    g=Geometry()
    g.taper(0,0,[(0,.235),(.035,.261),(.066,.245),(.091,.175)],"Brass")
    g.taper(0,0,[(.09,.103),(.125,.078),(.48,.062),(.52,.137)],"Wine")
    g.disc(0,0,.52,.296,.049,"Brass",12)
    g.disc(0,0,.567,.281,.023,"Wood",12)
    return g


def sconce():
    g=Geometry()
    outer=scallop(.123,0,.305,.140,8)
    g.prism(outer,-.035,.03,"Wine")
    g.prism(scallop(.101,.028,.302,.113,8),-.079,-.035,"Brass")
    g.prism(scallop(.074,.073,.294,.086,8),-.108,-.079,"Bulb")
    for x in (-.04,-.014,.014,.04):
        g.box(x,-.112,.090,.010,.018,.216,"Cream")
    g.box(0,-.12,.024,.16,.047,.071,"Orange",.019)
    return g


def ceiling_light():
    return part([(0,0,-.063,.78,.34,.063,"Plum",.055),
                 (0,0,-.086,.71,.285,.025,"Brass",.045),
                 (0,0,-.100,.628,.232,.018,"Bulb",.037)])


def cart(luggage=False):
    g=Geometry()
    w,d = (1.12,.58) if luggage else (.77,.43)
    g.box(0,0,.10,w,d,.073,"Brass" if luggage else "Steel",.057)
    g.box(0,0,.174,w-.066,d-.043,.036,"Plum",.031)
    for x in (-w*.35,w*.35):
        for y in (-d*.31,d*.31):
            g.prism(circle(.067,sides=8),x-.028,x+.028,"Rim","x",(0,y,.069))
    if luggage:
        for y in (-d*.34,d*.34):
            for x in (-w*.407,w*.407):
                g.rod((x,y,.198),(x,y,1.07),.035,"Brass")
                g.box(x,y,.204,.10,.086,.198,"Brass",.018)
            g.ribbon(arc(w*.438,.388,1.069,10),arc(w*.373,.319,1.069,10),
                     y-.027,y+.027,"Brass")
        g.box(0,0,1.405,.076,d*.70,.062,"Brass",.01)
    else:
        for x in (-w*.45,w*.45):
            for y in (-d*.42,d*.42):
                g.rod((x,y,.173),(x,y,1.27),.032,"Steel",5)
            g.rod((x,-d*.42,1.27),(x,d*.42,1.27),.039,"Wood",5)
        for h in (.52,.91):
            g.box(0,0,h,w-.032,d-.02,.045,"Ivory",.025)
            g.box(0,-d*.495,h-.022,w-.035,.031,.062,"Plum")
            g.box(0,-d*.518,h-.021,w-.054,.016,.016,"Brass")
    return g


def suitcase():
    g=part([(0,0,.057,.43,.235,.505,"Plum",.049),
            (0,-.12,.099,.322,.036,.398,"Wine",.045),
            (0,0,.077,.424,.247,.105,"Orange",.046),
            (0,.086,.826,.239,.051,.051,"Wood",.018)])
    for x in (-.131,.131):
        g.prism(circle(.038,sides=8),x-.022,x+.022,"Rim","x",(0,.073,.039))
    for x in (-.090,.09):
        g.rod((x,.086,.51),(x,.086,.84),.013,"Steel")
    fan(g,-.147,.145,.119,.252,["Wood","Brass","Wine","Brass","Wood"])
    return g


def planter():
    g=Geometry()
    g.taper(0,0,[(0,.15),(.053,.182),(.36,.213),(.39,.23)],"Ivory",8)
    g.taper(0,0,[(.37,.223),(.402,.231),(.439,.228)],"Brass",8)
    g.disc(0,0,.437,.198,.012,"Wood",8)
    for i,(r,z) in enumerate([(.34,.75),(.43,.68),(.41,.81),(.36,.90),(.42,.70),(.20,1.06)]):
        a=2*pi*i/6
        u=Vector((cos(a),sin(a),0))
        v=Vector((-sin(a),cos(a),0))
        root=Vector((0,0,.44))
        mid=u*r*.56+Vector((0,0,z+.075))
        tip=u*r+Vector((0,0,z))
        w=.083+.015*(i%3)
        top=[root,mid-v*w,tip,mid+v*w]
        bottom=[root-Vector((0,0,.009)),mid-v*w-Vector((0,0,.035)),
                tip-Vector((0,0,.011)),mid+v*w-Vector((0,0,.035))]
        g.rings([list(map(tuple,bottom)),list(map(tuple,top))],"Leaf" if i%2 else "Lime")
    return g


def curtain():
    g=Geometry()
    g.rod((-.81,0,1.83),(.81,0,1.83),.035,"Brass",8)
    for side in (-1,1):
        for i in range(4):
            x=side*(.42+.105*i)
            y=-.058 if i%2 else -.012
            g.rings([[(x+u+(side*.031 if z==0 else 0),y+v,z)
                      for u,v in chamfer(w,.041,.015)]
                     for z,w in [(0,.063),(.20,.061),(1.77,.056)]],"Plum" if i%2 else "Rose")
            g.box(x+side*.026,y,.016,.113,.101,.060,"Brass",.014)
    return g


def terminal():
    g=part([(0,0,0,.235,.181,.057,"Wine",.022),
            (0,.029,.057,.075,.078,.14,"Brass",.014),
            (0,0,.175,.42,.103,.268,"Plum",.032),
            (0,-.064,.192,.380,.026,.228,"Brass",.020),
            (0,-.081,.210,.347,.021,.194,"Screen",.014)])
    return g


def linen():
    g=Geometry()
    for i in range(3):
        color="Cream" if i != 1 else "Ivory"
        g.box(0,0,i*.063,.283-i*.008,.218,.060,color,.043)
        g.box(0,-.108,i*.063+.025,.225,.014,.014,"Stone",.006)
    return g


def vase():
    g=Geometry()
    g.taper(0,0,[(0,.087),(.021,.10),(.149,.069),(.172,.046),(.204,.053)],"Brass",7)
    g.disc(0,0,.201,.042,.012,"Wine",7)
    for x,y,z in [(-.085,0,.38),(.077,-.034,.414),(.009,.064,.485)]:
        g.rod((0,0,.205),(x,y,z),.008,"Leaf",5)
        g.disc(x,y,z,.044,.025,"Cream",6)
        g.disc(x,y,z+.022,.017,.012,"PaleGold",6)
    return g


def extinguisher():
    g=Geometry()
    g.taper(0,0,[(0,.104),(.025,.108),(.393,.108),(.452,.082),(.477,.04)],"Red",10)
    g.disc(0,0,0,.112,.042,"Wine")
    g.disc(0,0,.467,.044,.05,"Brass",8)
    g.box(.042,0,.513,.142,.042,.025,"Rail",.009)
    g.box(0,-.106,.136,.129,.023,.151,"Cream",.014)
    path=[(-.025,0,.500),(-.108,-.008,.467),(-.153,-.032,.401),(-.155,-.044,.288),(-.176,-.048,.248)]
    for a,b in zip(path,path[1:]):
        g.rod(a,b,.019,"Rail",6)
    g.rod(path[-2],(-.185,-.051,.229),.025,"Wine",6)
    return g


def debris():
    g=Geometry()
    for i,(x,y,z,w,d,h) in enumerate([(-.32,.045,0,.43,.37,.23),
                                         (.24,-.11,0,.50,.36,.26),
                                         (.135,.28,.015,.58,.33,.36)]):
        lo=chamfer(w/2,d/2,.09)
        g.rings([[(x+a,y+b,z) for a,b in lo],
                 [(x+.045+a*.80,y+.032+b*.78,z+h*(.8+.13*j%4)) for j,(a,b) in enumerate(lo)]],
                "Stone" if i==2 else "Ivory")
    g.rod((-.36,-.12,.14),(-.13,-.09,.34),.05,"Terra",5)
    g.rod((-.14,-.09,.34),(.22,.03,.32),.049,"Terra",5)
    g.rod((.10,.23,.23),(.32,.27,.36),.027,"Rail",5)
    return g


def wall(damage=0):
    g=part([(0,0,0,2.0,.22,2.55,"Plaster",.025),
            (0,-.125,0,2.0,.036,.71,"Plum",.015),
            (0,-.15,.69,2.0,.041,.044,"Brass",.008),
            (0,-.15,0,2.0,.051,.056,"Stone",.010)])
    if not damage:
        return g
    paths=[
        [(.64,2.52),(.40,2.19),(.44,1.98),(.16,1.82),(.05,1.57),(-.21,1.39)],
        [(.38,2.18),(.07,2.11),(-.10,1.92),(-.43,1.88)],
        [(.16,1.82),(.43,1.58),(.42,1.29),(.65,1.16)],
        [(.05,1.57),(-.23,1.60),(-.43,1.48),(-.657,1.53)],
    ]
    for path in paths if damage==2 else paths[:2]:
        for i,((x,z),(xx,zz)) in enumerate(zip(path,path[1:])):
            v=Vector((zz-z,x-xx)).normalized()
            t = (.024 if damage==2 else .011)*(1-.16*i)
            points=[(x+v.x*t,z+v.y*t),(x-v.x*t,z-v.y*t),
                    (xx-v.x*t*.55,zz-v.y*t*.55),(xx+v.x*t*.55,zz+v.y*t*.55)]
            g.prism(points,-.119,-.108,"Wine")
    if damage==2:
        chip=[(-.28,1.37),(-.13,1.59),(.22,1.75),(.42,1.89),
              (.69,1.86),(.63,1.57),(.49,1.46),(.18,1.30),(-.12,1.29)]
        g.prism(chip,-.128,-.108,"Chip")
        for x,z,w in [(-.02,1.40,.24),(.23,1.53,.39),(.402,1.71,.27)]:
            g.box(x,-.133,z,w,.02,.080,"Stone",.016)
    return g


def barrier():
    g=Geometry()
    for side in (-1,1):
        x=side*.54
        for k in (-1,1):
            g.rod((x,k*.265,0),(x,0,.89),.049,"Wine",5)
            g.box(x,k*.265,0,.145,.14,.06,"Brass",.019)
        g.box(x,0,.43,.095,.38,.063,"Plum",.01)
    g.box(0,0,.46,1.22,.105,.26,"Rail",.029)
    for x in (-.47,-.115,.24):
        g.prism([(x,.482),(x+.18,.482),(x+.34,.698),(x+.16,.698)],-.060,-.051,"Brass")
    g.box(0,0,.79,1.18,.115,.086,"Terra",.029)
    return g


def indicator():
    g=part([(0,0,0,.56,.13,.26,"Ivory",.035),
            (0,-.071,.039,.474,.028,.182,"Exit",.021),
            (0,-.072,.019,.499,.031,.018,"Brass",.01)])
    arrow=[(-.147,.101),(.025,.101),(.025,.063),(.151,.13),(.025,.196),(.025,.158),(-.147,.158)]
    g.prism(arrow,-.095,-.08,"Cream")
    return g


def cornice():
    g=part([(0,0,0,4.04,.245,.062,"Ivory",.019),
            (0,0,.061,4.12,.27,.16,"Plum",.027),
            (0,0,.216,4.165,.31,.111,"Terra",.027),
            (0,-.147,.068,4.03,.024,.033,"Brass",.01)])
    fan(g,-.138,.097,.21,.123,["Plum","Brass","PaleGold","Brass","Plum"])
    return g


def collection(scene, name):
    col = bpy.data.collections.new("COL_"+name)
    scene.collection.children.link(col)
    return col


def asset_spec():
    guest, guest_leaves = door("guest")
    ground, ground_leaves = door("ground")
    roof, roof_leaves = door("roof")
    blue=rescue_cab()
    orange=Geometry()
    orange.add(blue,replace={"Navy":"Wine","Blue":"Orange"})
    return [
        (1,"Lobby_Shell",full_floor(lobby=True),[],900),
        (2,"Repeatable_Guest_Floor",full_floor(),[],900),
        (3,"Roof_Cap",cap(),[],700),
        (4,"Fluted_Pilaster",pilaster(),[],350),
        (5,"Twin_Track",shaft(),[],450),
        (6,"Guest_Window",window(),[],500),
        (7,"Guest_Door",guest,guest_leaves,700),
        (8,"Ground_Exit",ground,ground_leaves,800),
        (9,"Roof_Exit",roof,roof_leaves,600),
        (10,"Rescue_Lift_Blue",blue,[],1300),
        (11,"Rescue_Lift_Orange",orange,[],1300),
        (12,"Reception_Counter",reception(),[],450),
        (13,"Reception_Sunburst",sunburst(),[],450),
        (14,"Hotel_Bed",bed(),[],600),
        (15,"Nightstand",nightstand(),[],450),
        (16,"Bedside_Lamp",lamp(False),[],450),
        (17,"Lounge_Chair",chair(),[],450),
        (18,"Round_Side_Table",table(),[],450),
        (19,"Floor_Lamp",lamp(True),[],450),
        (20,"Wall_Sconce",sconce(),[],450),
        (21,"Ceiling_Light",ceiling_light(),[],350),
        (23,"Linen_Cart",cart(),[],550),
        (24,"Bellhop_Trolley",cart(True),[],600),
        (25,"Suitcase",suitcase(),[],450),
        (26,"Planter",planter(),[],450),
        (27,"Extinguisher",extinguisher(),[],450),
        (28,"Ceiling_Debris",debris(),[],450),
        (31,"Wall_Early_Crack",wall(1),[],450),
        (32,"Corridor_Barricade",barrier(),[],450),
        (33,"Exit_Indicator",indicator(),[],300),
        (34,"Guest_Curtain",curtain(),[],700),
        (35,"Floor_Cornice",cornice(),[],400),
        (36,"Reception_Terminal",terminal(),[],350),
        (37,"Room_Bay",bay(False),[],350),
        (38,"Wall_Intact",wall(),[],350),
        (39,"Lift_Door_Leaves",None,lift_leaves(),450),
        (40,"Folded_Linen",linen(),[],350),
        (41,"Flower_Vase",vase(),[],450),
        (42,"Wall_Severe_Damage",wall(2),[],450),
    ]


def set_scene(scene):
    scene.unit_settings.system="METRIC"
    scene.unit_settings.scale_length=1.0
    scene.render.engine="CYCLES"
    scene.cycles.device="CPU"
    scene.cycles.samples=18
    scene.cycles.use_denoising=True
    scene.render.image_settings.file_format="PNG"
    scene.render.resolution_percentage=100
    scene.render.threads_mode="FIXED"
    scene.render.threads=8
    scene.view_settings.view_transform="AgX"
    scene.world=bpy.data.worlds.new(scene.name+" World")
    scene.world.use_nodes=True
    background=scene.world.node_tree.nodes.get("Background")
    background.inputs["Color"].default_value=(.55,.52,.48,1)
    background.inputs["Strength"].default_value=.45
    nodes=scene.world.node_tree.nodes
    links=scene.world.node_tree.links
    camera_back=nodes.new("ShaderNodeBackground")
    camera_back.inputs["Color"].default_value=(.78,.685,.59,1)
    camera_back.inputs["Strength"].default_value=.95
    mix=nodes.new("ShaderNodeMixShader")
    links.new(nodes.new("ShaderNodeLightPath").outputs["Is Camera Ray"],mix.inputs[0])
    links.new(background.outputs[0],mix.inputs[1])
    links.new(camera_back.outputs[0],mix.inputs[2])
    links.new(mix.outputs[0],nodes.get("World Output").inputs["Surface"])


def aim(obj,point):
    obj.rotation_euler=(Vector(point)-obj.location).to_track_quat("-Z","Y").to_euler()


def camera(scene,col,name,position,target,scale):
    data=bpy.data.cameras.new(name)
    data.type="ORTHO"
    data.ortho_scale=scale
    data.clip_end=300
    obj=bpy.data.objects.new(name,data)
    col.objects.link(obj)
    obj.location=position
    aim(obj,target)
    scene.camera=obj
    return obj


def area(col,name,position,target,power,diameter,color):
    data=bpy.data.lights.new("LIGHT_"+name,"AREA")
    data.energy=power
    data.shape="DISK"
    data.size=diameter
    data.color=color
    obj=bpy.data.objects.new(data.name,data)
    col.objects.link(obj)
    obj.location=position
    aim(obj,target)


def lights(col, spread=1):
    area(col,"Key",(-7*spread,-9*spread,17*spread),(0,0,5*spread),3900*spread**2,9*spread,(1,.88,.74))
    area(col,"Fill",(8*spread,-6*spread,10*spread),(0,0,4*spread),2400*spread**2,11*spread,(.81,.9,1))
    area(col,"Rim",(4*spread,4*spread,16*spread),(0,0,6*spread),2800*spread**2,8*spread,(1,.86,.69))


def make_asset(n,name,g,parts,budget,library,export_path):
    group = ("Architecture" if n<=11 or n in (35,37,38,39) else
             "Hazards" if n in (27,28,31,32,33,42) else "Props")
    col=collection(library,f"Hotel_{n:02d}_{name}")
    stem=f"SM_Hotel_{n:02d}_{name}"
    root=bpy.data.objects.new(stem,None)
    root.empty_display_size=.12
    col.objects.link(root)
    components=[("Body", g,(0,0,0))] if g is not None else []
    components.extend(parts)
    for tag,model,pivot in components:
        local=Geometry()
        local.add(model,tuple(-value for value in pivot))
        obj=local.object(stem+"_"+tag,col)
        obj.parent=root
        obj.location=pivot
    bpy.context.view_layer.update()
    total=0
    palette=set()
    vertices=0
    for obj in root.children:
        obj.data.calc_loop_triangles()
        total+=len(obj.data.loop_triangles)
        vertices+=len(obj.data.vertices)
        palette.update(mat.name for mat in obj.data.materials)
    if not 0<total<=budget:
        raise RuntimeError(f"{stem}: {total} triangles, budget {budget}")
    root["Reference ID"]=n
    root["Triangle count"]=total
    root["Forward"]="-Y"
    col.asset_mark()
    col.asset_data.description=f"Art Deco hotel, ref {n:02d}; {total} triangles; floor-centered, meters."
    col.asset_data.tags.new("Hotel")
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    for obj in [root,*root.children]:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=str(export_path/f"{n:02d}_{name}.fbx"),use_selection=True,
                             object_types={"EMPTY","MESH"},axis_forward="-Z",axis_up="Y",
                             apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
                             mesh_smooth_type="FACE",add_leaf_bones=False,bake_anim=False)
    ROWS.append((n,name,group,len(root.children),vertices,total,budget,len(palette)))
    ASSETS[n]=(root,col)


def instance(n,collection,position=(0,0,0),rotation=0,scale=1,key=""):
    original=ASSETS[n][0]
    root=bpy.data.objects.new(original.name.removeprefix("SM_")+key,None)
    root.empty_display_size=.10
    collection.objects.link(root)
    root.location=position
    root.rotation_euler.z=radians(rotation)
    root.scale=(scale,)*3
    for obj in original.children:
        child=obj.copy()
        collection.objects.link(child)
        child.parent=root
    return root


def stage_floor(col,z):
    instance(2,col,(0,0,z))
    for side in (-1,1):
        x=3.7*side
        instance(21,col,(x,-.17,z+2.68))
    instance(5,col,(0,0,z))


def stage_bed(col,x,z):
    instance(14,col,(x,.10,z))
    for side in (-1,1):
        instance(15,col,(x+side*1.22,.67,z))
        instance(16,col,(x+side*1.22,.67,z+.626))


def stage_lounge(col,x,z):
    instance(17,col,(x-.55,.22,z),-13)
    instance(18,col,(x+.21,-.21,z))
    instance(19,col,(x+.84,.50,z))
    instance(26,col,(x+1.46,.35,z),13)


def stage_linen(col,x,z):
    instance(23,col,(x,.48,z),-9)
    for shelf in (.22,.567,.957):
        for dx in (-.155,.155):
            instance(40,col,(x+dx,.47,z+shelf))


def assemble():
    scene=bpy.data.scenes.new("Hotel | Four Floors")
    set_scene(scene)
    stage=collection(scene,"Hotel_Assembly")
    studio=collection(scene,"Studio")
    instance(1,stage)
    for z in (3.0,6.0,9.0):
        stage_floor(stage,z)
    instance(5,stage)
    instance(3,stage,(0,0,11.99))
    instance(8,stage,(4.27,.93,0))
    instance(9,stage,(-4.30,.91,9))
    instance(33,stage,(4.28,.685,2.49))
    instance(33,stage,(-4.29,.689,11.44))
    for x in (3.10,5.41):
        instance(20,stage,(x,.906,1.34))
    instance(12,stage,(-3.83,.00,0))
    instance(13,stage,(-3.84,.963,1.20))
    instance(36,stage,(-3.62,-.28,1.124))
    instance(41,stage,(-4.58,-.21,1.122))
    instance(24,stage,(2.84,-.34,0),-9)
    instance(25,stage,(2.85,-.35,.211),-9)
    stage_linen(stage,-3.89,3)
    instance(28,stage,(-2.56,-.69,3))
    instance(27,stage,(-5.14,.53,3))
    stage_lounge(stage,3.65,3)
    stage_bed(stage,3.87,6)
    instance(6,stage,(4.01,.97,6.68))
    instance(34,stage,(4.01,.83,6.67))
    instance(32,stage,(-3.42,-.71,6))
    instance(42,stage,(-3.66,.939,6))
    instance(7,stage,(3.63,.95,9))
    instance(26,stage,(5.07,.48,9),20)
    instance(10,stage,(-TRACK,-.40,5.46))
    instance(11,stage,(TRACK,-.40,2.28))
    deck=Geometry()
    deck.box(0,-.20,-.61,14.25,4.17,.155,"Stone",.108)
    deck.object("DISPLAY_Platform",studio)
    lights(studio)
    front=camera(scene,studio,"CAM_Hotel_Front",(0,-27,7.23),(0,0,6.54),15.45)
    hero=camera(scene,studio,"CAM_Hotel_ThreeQuarter",(7.0,-28,12.8),(0,0,6.36),16.95)
    scene.camera=front
    scene.render.resolution_x=1240
    scene.render.resolution_y=1370
    return scene,front,hero


def catalog(library):
    # Gallery spacing leaves the authored assets at 1:1 on a grid.
    spans={"Architecture":[],"Props":[],"Hazards":[]}
    for n,name,group,*_ in ROWS:
        spans[group].append(n)
    for group, z in (("Architecture",0),("Props",10),("Hazards",20)):
        for i,n in enumerate(spans[group]):
            root, model_collection=ASSETS[n]
            root.location=(i%5*13-26,i//5*5,z)
            model_collection.instance_offset=root.location
    studio=collection(library,"Catalog_Studio")
    camera(library,studio,"CAM_Asset_Library",(25,-44,35),(0,5,10),76)
    lights(studio,2)


def packshots():
    scene=bpy.data.scenes.new("Hotel | Prop Preview")
    set_scene(scene)
    col=collection(scene,"Prop_Review")
    studio=collection(scene,"Prop_Studio")
    # Linked preview objects are resized for comparable framing; export scale remains 1:1.
    chosen=(4,6,10,11,12,13,14,17,18,19,23,24,25,26,27,28,31,32,33,42)
    for i,n in enumerate(chosen):
        source=ASSETS[n][0]
        bounds=[(obj.matrix_local@Vector(vertex)) for obj in source.children for vertex in obj.bound_box]
        size=[max(p[j] for p in bounds)-min(p[j] for p in bounds) for j in range(3)]
        scale=1.60/max(size)
        x=i%5*2.5-5
        y=(3-i//5)*2.52
        instance(n,col,(x,y,.04-min(p.z for p in bounds)*scale),-10,scale)
    plane=Geometry()
    plane.box(0,3.6,-.20,22,21,.23,"Ivory")
    plane.object("DISPLAY_Prop_Backdrop",studio)
    area(studio,"Gallery_Key",(-4,-2,11),(0,3,0),2200,9,(1,.90,.77))
    area(studio,"Gallery_Fill",(6,3,9),(0,3,0),1400,8,(.83,.90,1))
    camera(scene,studio,"CAM_Selected_Props",(0,-9.8,17.0),(0,3.77,.56),13.0)
    scene.render.resolution_x=1520
    scene.render.resolution_y=1140
    return scene


def render(scene,name):
    scene.render.filepath=str(OUT/name)
    bpy.ops.render.render(write_still=True,scene=scene.name)


def set_view(scene, camera_obj):
    bpy.context.window.scene=scene
    scene.camera=camera_obj
    for screen in bpy.data.screens:
        for a in screen.areas:
            if a.type=="VIEW_3D":
                space=a.spaces.active
                space.region_3d.view_perspective="CAMERA"
                space.shading.type="SOLID"
                space.shading.color_type="MATERIAL"
                space.overlay.show_overlays=False


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    library=bpy.context.scene
    library.name="Hotel | Model Library"
    set_scene(library)
    export_path=OUT/"FBX"
    export_path.mkdir(exist_ok=True)
    for specification in asset_spec():
        make_asset(*specification,library,export_path)
    assert len(ROWS)==39
    assert not {22,29,30}&set(ASSETS)
    with (OUT/"Mesh Audit.csv").open("w",newline="") as report:
        writer=csv.writer(report)
        writer.writerow(("Ref ID","Asset","Group","Mesh parts","Vertices","Triangles","Triangle budget","Material slots"))
        writer.writerows(ROWS)
    assembly,front,hero=assemble()
    gallery=packshots()
    catalog(library)
    set_view(assembly,front)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"Hotel - Art Deco Modular Kit.blend"))
    if "--no-render" not in sys.argv:
        render(assembly,"Hotel - Front.png")
        assembly.camera=hero
        render(assembly,"Hotel - Three Quarter.png")
        render(gallery,"Hotel - Selected Assets.png")
    print(f"Validated {len(ROWS)} references, {sum(r[5] for r in ROWS)} triangles, {len(MATERIALS)} shared materials")


if __name__=="__main__":
    main()
