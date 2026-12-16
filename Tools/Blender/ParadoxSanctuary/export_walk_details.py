"""Export the V10.3 sanctuary's additional scenic geometry, in its survey coordinates.

Run in Blender background mode with -- /path/to/WalkDetails.fbx.
The walkable surfaces and baked meshes come from the main sanctuary model.
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon


def surface(name, vertices, faces, finish):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    mat = bpy.data.materials.get(finish) or bpy.data.materials.new(finish)
    mesh.materials.append(mat)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    # Preserve intentional winding on the single-sided glazing and the tide decals.
    if all(e.is_manifold for e in bm.edges):
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    uv = mesh.uv_layers.new(name="Surface")
    for face in mesh.polygons:
        axis = max(range(3), key=lambda i: abs(face.normal[i]))
        u, v = ((1, 2), (0, 2), (0, 1))[axis]
        for idx in face.loop_indices:
            p = mesh.vertices[mesh.loops[idx].vertex_index].co
            uv.data[idx].uv = (p[u] / 2.05, p[v] / 2.05)
    if mesh.validate():
        raise ValueError("Invalid geometry: " + name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def prism(name, outline, depth, finish):
    """Extrude a simple planar contour. Triangulate the concave arcade faces."""
    count = len(outline)
    near = list(map(Vector, outline))
    far = [p + Vector(depth) for p in near]
    caps = tessellate_polygon([near])
    faces = [tuple(reversed(t)) for t in caps] + [tuple(i + count for i in t) for t in caps]
    faces += [(i, (i + 1) % count, (i + 1) % count + count, i + count) for i in range(count)]
    return surface(name, near + far, faces, finish)


def xwall(name, x, y0, y1, z0, z1, thick, finish):
    return prism(name, [(x,y0,z0), (x,y1,z0), (x,y1,z1), (x,y0,z1)], (thick,0,0), finish)


def channel():
    # The northern run cuts across the canyon at a slight angle to the tower arch.
    def point(x, z, depth=0):
        return (x, 80.0 + x * .16 + depth, z)
    centers = [-34 + 7.45 * i for i in range(13)]
    piers = []
    for cx in centers:
        piers += [(cx-3.14,-23.4), (cx-3.14,2.46)]
        for i in range(1,17):
            angle = math.pi * (1-i/16)
            piers.append((cx+3.14*math.cos(angle), 2.46+3.14*math.sin(angle)))
        piers.append((cx+3.14,-23.4))
    left, right = centers[0]-4.45, centers[-1]+4.45
    outline = [(left,6.86),(left,-23.4)] + piers + [(right,-23.4),(right,6.86)]
    prism("Northern water arcade", [point(x,z) for x,z in outline], (0,2.45,0), "ChannelStone")
    prism("Northern channel coping", [point(x,z,-.13) for x,z in
          [(left-.14,6.86),(right+.14,6.86),(right+.14,7.20),(left-.14,7.20)]],
          (0,2.73,0), "ChannelCoping")

    # The little roof repeats the intake pavilion's profile at the far end of the view.
    cx, cy, z = 6.0, 82.18, 7.20
    for side in (-1,1):
        for end in (-1,1):
            x, y = cx+side*1.52, cy+end*1.23
            xwall(f"Intake pier {side} {end}", x-.17,y-.17,y+.17,z,z+1.42,.34,"ChannelCoping")
    for end in (-1, 1):
        y = cy + end*1.23 - .17
        arch = [(cx-1.69,y,z+2.45),(cx-1.69,y,z+1.42)]
        for j in range(17):
            angle = math.pi*(1-j/16)
            arch.append((cx+1.35*math.cos(angle),y,z+1.42+.80*math.sin(angle)))
        arch.extend([(cx+1.69,y,z+1.42),(cx+1.69,y,z+2.45)])
        prism(f"Intake arch {end}",arch,(0,.34,0),"ChannelCoping")

    def ring(name, profile, finish):
        verts, faces = [], []
        seg = 32
        for radius, height in profile:
            for j in range(seg):
                a = math.tau*j/seg
                verts.append((cx+radius*math.cos(a),cy+radius*.87*math.sin(a),z+height))
        for i in range(len(profile)-1):
            for j in range(seg):
                k = (j+1)%seg
                faces.append((i*seg+j,i*seg+k,(i+1)*seg+k,(i+1)*seg+j))
        faces += [tuple(reversed(range(seg))),tuple(range(len(verts)-seg,len(verts)))]
        return surface(name,verts,faces,finish)
    ring("Intake eaves", [(2.27,2.44),(2.39,2.57),(2.39,2.70),(2.18,2.78)], "ChannelCoping")
    ring("Intake copper dome",[(2.18,2.78),(2.13,3.12),(1.96,3.48),(1.69,3.84),
          (1.28,4.14),(.78,4.38),(.26,4.53),(.10,4.59),(.074,4.84)], "Patina")


def opera_window():
    # One six-light sash. The existing recessed backing reads as the dark glazing bars.
    for row in range(3):
        for col in range(2):
            y = -18.57 + .582 * col
            z = 1.18 + .51 * row
            xwall(f"Opera sash {row} {col}", -8.080,y,y+.548,z,z+.478,.016,
                  "LitGlass" if (row,col) in ((0,0),(1,0),(0,1)) else "ShadedGlass")


def cistern():
    # West returns and pool faces share a water datum. The projecting base finishes the lower edge.
    for i, x in enumerate((31.76,35.85,39.94)):
        w, e = x-.3168, x+.3168
        south, north = -6.907,-6.551
        outline = [(w,south),(w,north),(e,north),(e,south)]
        vs=[(a,b,z) for z in (-4.238,-3.60) for a,b in outline]
        surface(f"Cistern tide stain {i+1}", vs, [(0,4,5,1),(1,5,6,2),(2,6,7,3)], "TideDeposit")


def street_back():
    for i, (start, height) in enumerate(((-29.8,6.78),(-24.8,7.58),(-19.8,6.78))):
        stop=start+4.96
        # The narrow roof falls toward the rear court. The gables close the formerly flat facade.
        near = [(3.22,start,-.10),(7.48,start,-.10),(7.48,start,height-.95),(3.22,start,height)]
        prism(f"Street rear bay {i+1}",near,(0,stop-start,0),"RearBrick")
        roof=[(3.08,start-.10,height+.025),(7.68,start-.10,height-1.0),
              (7.68,start-.10,height-.81),(3.08,start-.10,height+.215)]
        prism(f"Street slate eave {i+1}",roof,(0,stop-start+.20,0),"RoofSlate")
        for j in range(2):
            yc=start+1.34+j*2.24
            for k, z in enumerate((1.07,3.73)):
                # Raised stone casing, a deep painted sash and a sill at each service window.
                xwall(f"Rear casing {i}{j}{k}",7.48,yc-.49,yc+.49,z-.07,z+1.50,.060,"RearTrim")
                xwall(f"Rear glass {i}{j}{k}",7.540,yc-.395,yc+.395,z+.045,z+1.38,.014,"ServiceGlass")
                xwall(f"Rear transom {i}{j}{k}",7.554,yc-.39,yc+.39,z+.99,z+1.058,.016,"RearTrim")
                xwall(f"Rear sill {i}{j}{k}",7.48,yc-.55,yc+.55,z-.15,z-.07,.19,"RearTrim")

    # The street slab runs back into the canyon bank; break the shear edge against the mist.
    rings = [(5.4,-22.5,-1.28,3.42,7.40),(5.36,-22.1,-4.25,3.25,7.05),
             (4.88,-21.8,-7.8,3.46,6.40),(4.01,-20.80,-13.7,4.21,6.24),
             (3.33,-20.22,-25.6,5.82,7.42)]
    verts, faces = [], []
    footprint=[(-.79,-.97),(.51,-1),(.88,-.89),(1,-.57),(.97,.53),(.71,.97),
               (-.59,1),(-.97,.68),(-1,-.41)]
    n=len(footprint)
    for i,(cx,cy,z,rx,ry) in enumerate(rings):
        for j,(x,y) in enumerate(footprint):
            wobble=math.sin(j*2.6+i*1.7)
            verts.append((cx+rx*x+.18*wobble,cy+ry*y+.19*wobble,z+(.04 if i==0 else .40)*wobble))
    for i in range(len(rings)-1):
        for j in range(n):
            k=(j+1)%n
            faces.append((i*n+j,i*n+k,(i+1)*n+k,(i+1)*n+j))
    faces.extend([tuple(range(n)),tuple(reversed(range(len(verts)-n,len(verts))))])
    surface("Street bedrock abutment",verts,faces,"Foundation")


def opera_arrival(source):
    """Seat the opera foyer's original vestibule in the south end of the sanctuary street."""
    cx, cy = -3.30, -29.55
    with bpy.data.libraries.load(str(source), link=False) as (available, selected):
        selected.objects = [name for name in available.objects
                            if name.startswith(("SM_01_StreetVestibule","SM_01_StreetArch"))
                            and not name.startswith(("SM_01_StreetVestibuleSpandrel","SM_01_StreetVestibuleSill"))]
    names={ob.name for ob in selected.objects}
    for part in ("StreetVestibulePulls_Brass","StreetVestibuleClosedDoors_GalleryWalnut",
                 "StreetVestibuleFanlightMullions_PatinatedTrim","StreetArch_Ivory"):
        if "SM_01_" + part not in names:
            raise ValueError("Missing opera entrance part: " + part)
    for ob in selected.objects:
        bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    for ob in selected.objects:
        # Keep the UVs, normals, local axes and original model scale. Bind the original
        # Unity materials by name without embedding a second set of the opera textures.
        ob.location += Vector((cx,cy,.028))
        for slot in ob.material_slots:
            name="Opera " + slot.material.name
            slot.material=bpy.data.materials.get(name) or bpy.data.materials.new(name)
        # The old brass bead has doubled end rings and a few metal cap UVs collapse to a line.
        # Repair only this exported copy; sound UV islands keep the reference material scale.
        mesh=ob.data
        bm=bmesh.new()
        bm.from_mesh(mesh)
        if "PanelBeads" in ob.name:
            bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
            bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.000001)
        if "PanelBevels" in ob.name or "PanelBeads" in ob.name:
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        if "PanelBevels" in ob.name:
            # The two narrow sidelights in the source have inverted closed bevel islands.
            # Use each island's signed volume after triangulation to orient it independently.
            remaining=set(bm.faces)
            while remaining:
                first=remaining.pop()
                island=[first]
                for face in island:
                    for edge in face.edges:
                        for other in edge.link_faces:
                            if other in remaining:
                                remaining.remove(other)
                                island.append(other)
                origin=first.verts[0].co.copy()
                volume=0.0
                for face in island:
                    a,b,c=(v.co-origin for v in face.verts)
                    volume+=a.dot(b.cross(c))
                if volume < 0:
                    bmesh.ops.reverse_faces(bm,faces=island)
        bm.to_mesh(mesh)
        bm.free()
        uv=mesh.uv_layers.active.data
        for face in mesh.polygons:
            a,b,c=[uv[j].uv.copy() for j in face.loop_indices]
            if abs((b-a).cross(c-a)) > 1e-10:
                continue
            axis=max(range(3),key=lambda i:abs(face.normal[i]))
            u,v=((1,2),(0,2),(0,1))[axis]
            for j in face.loop_indices:
                pt=mesh.vertices[mesh.loops[j].vertex_index].co
                uv[j].uv=(pt[u],pt[v])
        ob.name=ob.name.replace("SM_01_","Opera ",1)

    # The pilasters meet the existing brick returns at each end. The door reveal and
    # glazing are recessed into a true arched opening, with stone below the threshold.
    def elevation(name, profile, front, back, material):
        return prism("Opera " + name, [(cx+x,cy+front,z) for x,z in profile],
                     (0,back-front,0),material)
    def panel(name,x0,x1,z0,z1,front,back,material):
        return elevation(name,[(x0,z0),(x1,z0),(x1,z1),(x0,z1)],front,back,material)
    left,right=-6.24,6.80
    panel("street foundation",left,right,-12.2,.025,-.30,-4.42,"RetainingStone")
    contour=[(left,6.51),(left,-.035),(-2.12,-.035),(-2.12,2.508)]
    contour += [(2.12*math.cos(t*math.pi/40),2.508+1.0*math.sin(t*math.pi/40)) for t in range(39,-1,-1)]
    contour += [(2.12,-.035),(right,-.035),(right,6.51)]
    elevation("foyer masonry",contour,.005,-4.32,"RearBrick")
    # Close the rear of the fanlight niche behind its opaque glass.
    panel("vestibule backing",-2.16,2.16,.020,3.57,-1.77,-4.34,"JointShadow")
    for side,edge,jamb in (("west",left,-2.38),("east",right,2.38)):
        x0,x1=sorted((edge,jamb))
        panel(side+" plinth",x0-.023,x1+.023,.024,.46,.145,-.065,"RetainingStone")
        panel(side+" water table",x0-.035,x1+.035,.46,.555,.185,-.09,"RearTrim")
    for i,x in enumerate((-5.38,-2.76,2.76,5.53)):
        panel(f"pier {i+1} foot",x-.31,x+.31,.028,.65,.215,-.045,"RetainingStone")
        panel(f"pier {i+1} shaft",x-.23,x+.23,.65,4.30,.165,-.042,"RearTrim")
        panel(f"pier {i+1} capital",x-.34,x+.34,4.30,4.54,.25,-.046,"ChannelCoping")
    panel("entablature",left-.06,right+.06,4.54,4.78,.263,-.095,"RearTrim")
    panel("cornice",left-.14,right+.14,4.78,4.91,.352,-.12,"ChannelCoping")
    panel("attic course",left-.11,right+.11,6.45,6.60,.17,-4.39,"RearTrim")
    # The low pediment and bronze lyre are visible from the foot of the watercourt steps.
    elevation("pediment",[(-3.45,4.91),(3.45,4.91),(0,6.38)],.19,-.14,"RetainingStone")
    elevation("pediment drip",[(-3.56,4.92),(0,6.43),(3.56,4.92),(3.56,5.08),
                               (0,6.59),(-3.56,5.08)],.296,-.19,"ChannelCoping")
    arm=[(.03,5.05),(.30,5.11),(.47,5.30),(.47,5.53),(.35,5.71),(.34,5.80),
         (.44,5.84),(.42,5.92),(.28,5.92),(.22,5.81),(.25,5.66),(.37,5.46),
         (.35,5.31),(.22,5.23),(.03,5.21)]
    for sign in (-1,1):
        elevation(f"lyre arm {sign}",[(sign*x,z) for x,z in arm],.265,.184,"HardwareBronze")
    panel("lyre soundbox",-.205,.205,5.06,5.216,.286,.152,"HardwareBronze")
    panel("lyre crossbar",-.35,.35,5.71,5.754,.284,.163,"HardwareBronze")
    for i in range(5):
        x=(i-2)*.084
        panel(f"lyre string {i+1}",x-.008,x+.008,5.207,5.716,.251,.225,"GaugeInlay")


def turned(name, origin, axis, radial, profile, finish, sides=24, closed=False):
    """Sweep a radial profile around the shaft. A closed profile makes a hollow ring."""
    center = Vector(origin)
    normal = Vector(axis).normalized()
    u = Vector(radial).normalized()
    v = normal.cross(u)
    vertices, faces = [], []
    for distance, radius in profile:
        for i in range(sides):
            a = math.tau * i / sides
            vertices.append(center + normal * distance + radius * (u * math.cos(a) + v * math.sin(a)))
    rows = len(profile)
    for j in range(rows if closed else rows - 1):
        for i in range(sides):
            a, b = j * sides, ((j + 1) % rows) * sides
            k = (i + 1) % sides
            faces.append((a + i, a + k, b + k, b + i))
    if not closed:
        faces.extend([tuple(reversed(range(sides))), tuple(range((rows - 1) * sides, rows * sides))])
    return surface(name, vertices, faces, finish)


def north_survey_ring():
    # The centre of the load-bearing pier below the south parapet is x=47.15.
    x, y = 47.15, 31.85
    up, east = (0,0,1), (1,0,0)
    turned("Survey octagonal pier", (x,y,10.46), up, east,
           [(0,.44),(.12,.48),(.18,.41),(.94,.37),(1.00,.45),(1.10,.46),(1.15,.40)],
           "ChannelCoping", 8)
    turned("Survey bearing", (x,y,11.59), up, east,
           [(0,.285),(.065,.285),(.085,.19),(.16,.15),(.205,.19),(.245,.18)], "HardwareBronze")
    center = Vector((x,y,12.40))
    axis = Vector((.94,.34,0)).normalized()
    across = Vector((-axis.y,axis.x,0))
    turned("Survey meridian hoop", center, axis, across,
           [(-.05,.512),(-.05,.581),(-.033,.602),(.034,.602),(.054,.583),(.054,.525),(.040,.512)],
           "Patina", 56, True)
    # A canted inner limb turns the flat silhouette into a survey instrument viewed end-on.
    inner_axis = Vector((.40,-.91,-.11)).normalized()
    inner_across = Vector((-inner_axis.y,inner_axis.x,0)).normalized()
    turned("Survey brass limb", center, inner_axis, inner_across,
           [(-.028,.467),(-.028,.513),(-.017,.524),(.019,.524),(.031,.511),(.031,.467)],
           "HardwareBronze", 48, True)
    # The alidade runs between two points on the outer hoop; its counterweight sits below the pivot.
    direction = across * .80 + Vector(up) * .60
    normal = axis.cross(direction)
    outline = [center+direction*a+normal*b+axis*.056 for a,b in
               [(-.55,-.035),(-.31,-.043),(-.19,-.025),(.47,-.021),(.556,0),(.46,.025),(-.31,.046),(-.55,.035)]]
    prism("Survey alidade", outline, axis * -.037, "HardwareBronze")
    turned("Survey pivot", center, axis, across,
           [(-.065,.073),(-.04,.093),(.059,.093),(.072,.075),(.078,.038)], "HardwareBronze", 24)
    for i in range(7):
        a = math.radians(20 + 22 * i)
        r = across * math.cos(a) + Vector(up) * math.sin(a)
        tangent = axis.cross(r)
        tick = [center+axis*.058+r*d+tangent*e for d,e in
                [(.535,-.010),(.585,-.010),(.585,.010),(.535,.010)]]
        prism(f"Survey index {i+1}", tick, axis * -.011, "HardwareBronze")
    # A flush gauge strap ends at the existing longitudinal bronze inlay.
    prism("Survey transverse gauge", [(x-.065,32.01,10.492),(x+.065,32.01,10.492),
          (x+.065,34.665,10.492),(x-.065,34.665,10.492)], (0,0,.020), "GaugeInlay")


def tower_return_lamp():
    # The last two balustrades meet above the machinery well, on the inside of the roof turn.
    x,y = 7.81,32.94
    up, east = (0,0,1), (1,0,0)
    turned("Return lantern shoe", (x,y,17.278), up, east,
           [(0,.185),(.04,.195),(.073,.158),(.12,.112),(.155,.14)], "HardwareBronze", 8)
    turned("Return lantern lens", (x,y,17.416), up, east,
           [(0,.118),(.04,.133),(.282,.102),(.30,.088)], "ReturnGlass", 8)
    turned("Return lantern hood", (x,y,17.692), up, east,
           [(0,.121),(.026,.15),(.048,.148),(.104,.06),(.13,.032)], "Patina", 8)
    for i in range(4):
        a = math.tau*i/4
        start=Vector((x+.136*math.cos(a),y+.136*math.sin(a),17.415))
        end=Vector((x+.104*math.cos(a),y+.104*math.sin(a),17.715))
        line=end-start
        turned(f"Return lantern stay {i+1}", start, line, (-math.sin(a),math.cos(a),0),
               [(0,.016),(line.length,.014)], "HardwareBronze", 6)
    # Continuous mitred cap over the existing stone coping. Both legs share the corner face.
    path=[(5.72,32.94),(7.81,32.94),(7.81,38.18)]
    half_width=.067
    pairs=[(0,half_width),(-half_width,half_width),(-half_width,0)]
    verts=[]
    for (a,b),(dx,dy) in zip(path,pairs):
        verts.extend([(a+s*dx,b+s*dy,z) for z in (17.297,17.351) for s in (-1,1)])
    faces=[(0,1,3,2),(8,10,11,9)]
    for k in (0,4):
        for i,j in ((0,1),(1,3),(3,2),(2,0)):
            faces.append((k+i,k+j,k+4+j,k+4+i))
    surface("Return lantern rail cap", verts, faces, "HardwareBronze")


def court_gate_footing():
    # The north face of the opera gate stops at z=.012. Its lower terrace is at -4.50.
    # Recess the mortar bed under the dressed wall, then turn the plinth around its east end.
    def course(name, west, east, back, front_low, front_high, low, high, mat):
        side = [(west,back,low),(west,front_low,low),(west,front_high,high),(west,back,high)]
        return prism(name, side, (east-west,0,0), mat)

    course("Gate footing mortar bed", .97,8.72,-12.30,-11.47,-11.52,-4.64,.045, "JointShadow")
    course("Gate footing basalt plinth", .86,8.86,-12.38,-11.05,-11.09,-4.68,-4.05, "Foundation")
    for row in range(6):
        low = -4.09 + row * .66
        front = -11.18 - .026 * row
        cuts = [.91] + ([2.81,4.89,6.95] if row % 2 == 0 else [1.77,3.84,5.91,7.98]) + [8.79]
        for i,(a,b) in enumerate(zip(cuts,cuts[1:])):
            course(f"Gate footing ashlar {row+1}-{i+1}", a+.007,b-.007,-11.69,front,front-.020,
                   low+.008,low+.651,"RetainingStone")
    course("Gate footing water table", .88,8.81,-12.34,-11.25,-11.33,-.17,.057, "ChannelCoping")


def inspection_feed():
    # The buried feed turns into the blind west face. Both ends penetrate the measured surfaces.
    cx, cy = 21.90, 1.38
    bend, base, crown = .34, -4.027, -3.687
    rings=[(cx,-4.515,0)]
    for i in range(11):
        a=math.pi*i/20
        rings.append((cx+bend*(1-math.cos(a)),base+bend*math.sin(a),a))
    rings.append((22.655,crown,math.pi/2))
    n=24
    verts, faces=[],[]
    for x,z,a in rings:
        for j in range(n):
            t=math.tau*j/n
            verts.append((x-.176*math.cos(a)*math.sin(t),cy+.176*math.cos(t),z+.176*math.sin(a)*math.sin(t)))
    for row in range(len(rings)-1):
        for j in range(n):
            k=(j+1)%n
            faces.append((row*n+j,row*n+k,(row+1)*n+k,(row+1)*n+j))
    faces+= [tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))]
    bend_mesh = surface("Inspection cast feed bend", verts, faces, "Patina").data
    # The original collision sleeve and its two planar end caps stay unchanged.
    # Give the cast quarter bend a continuous radial normal across the UV seams.
    uv = bend_mesh.uv_layers.active.data
    # One wrap around the bore. Keep the seam against the back of the housing.
    for face in bend_mesh.polygons:
        rows = {v // n for v in face.vertices}
        face.use_smooth = len(rows) > 1
        if face.use_smooth:
            cols = [(v + n//4) % n for v in face.vertices]
            for index, v, col in zip(face.loop_indices, face.vertices, cols):
                row = v // n
                if col == 0 and n-1 in cols:
                    col = n
                x, z, a = rings[row]
                length = (base-rings[0][1]) + bend*a
                if row == 0:
                    length = 0
                if row == len(rings)-1:
                    length += x - cx - bend
                uv[index].uv = (col / n, length / (math.tau*.176))
    for edge in bend_mesh.edges:
        a, b = (v // n for v in edge.vertices)
        edge.use_edge_sharp = a == b and a in (0, len(rings)-1)
    turned("Inspection floor gland", (cx,cy,-4.52), (0,0,1), (1,0,0),
           [(0,.260),(.054,.260),(.078,.225),(.095,.182)], "HardwareBronze")
    turned("Inspection socket flange", (22.635,cy,crown), (-1,0,0), (0,1,0),
           [(0,.285),(.053,.285),(.074,.256),(.079,.206),(.105,.180)], "FeedIron", 32)
    for j in range(6):
        a=math.tau*j/6
        turned(f"Inspection flange bolt {j+1}", (22.58,cy+.228*math.cos(a),crown+.228*math.sin(a)),
               (-1,0,0),(0,1,0),[(0,.032),(.034,.032),(.040,.026)],"HardwareBronze",6)


def inspection_rill():
    # Follow the two short drops of the existing stone lip before draining under the grate.
    rows=[(23.18,1.38,-4.362,.11),(23.48,1.37,-4.365,.15),(23.74,1.38,-4.366,.20),
          (23.93,1.38,-4.367,.19),(23.955,1.38,-4.371,.18),(23.977,1.38,-4.401,.17),
          (23.996,1.38,-4.437,.17),(24.068,1.38,-4.439,.19),(24.090,1.38,-4.463,.19),
          (24.12,1.38,-4.487,.24),(24.33,1.36,-4.489,.24),(24.54,1.32,-4.489,.20),
          (24.75,1.33,-4.490,.16),(24.88,1.35,-4.490,.135),(25.06,1.35,-4.506,.10)]
    verts=[(x,y+s*w,z) for x,y,z,w in rows for s in (-1,1)]
    faces=[(2*i,2*i+2,2*i+3,2*i+1) for i in range(len(rows)-1)]
    sheet=surface("Inspection overflow rill",verts,faces,"OverflowRill")
    uv=sheet.data.uv_layers.active
    for loop in sheet.data.loops:
        j=loop.vertex_index
        uv.data[loop.index].uv=((verts[j][0]-rows[0][0])/(rows[-1][0]-rows[0][0]),j%2)


def overlook_paving():
    # The viewing fan fits inside the existing three-sided rail. The meandering course
    # passes between the two arch feet, then runs into the longitudinal bridge paving.
    def laid_stones(name, outlines, finish, height=7.513):
        vertices, faces = [], []
        for outline in outlines:
            i, n = len(vertices), len(outline)
            vertices.extend((x, y, z) for z in (7.488, height) for x, y in outline)
            faces.append(tuple(i + j for j in reversed(range(n))))
            faces.append(tuple(i + n + j for j in range(n)))
            faces.extend((i+j, i+(j+1)%n, i+n+(j+1)%n, i+n+j) for j in range(n))
        surface(name, vertices, faces, finish)

    cx, cy = 53.32, 4.14
    for index, (radius, width) in enumerate(((.83, .17), (1.47, .19))):
        voussoirs = []
        for j in range(11):
            a = math.radians(-75 + j * 150 / 11 + .55)
            b = math.radians(-75 + (j+1) * 150 / 11 - .55)
            outline = [(cx + r*math.cos(t), cy + r*math.sin(t)) for r,t in
                       ((radius-width/2,a),(radius+width/2,a),(radius+width/2,b),(radius-width/2,b))]
            voussoirs.append(outline)
        laid_stones(f"Overlook fan course {index+1}", voussoirs, "RoofSlate")
    keys = []
    for deg in (-59,-30,0,30,59):
        a = math.radians(deg)
        keys.append([(cx+r*math.cos(a)-w*math.sin(a),cy+r*math.sin(a)+w*math.cos(a))
                     for r,w in ((.94,-.028),(1.352,-.045),(1.352,.045),(.94,.028))])
    laid_stones("Overlook fan bronze keys", keys, "HardwareBronze", 7.512)

    # Lay each stone across the direction of travel. Gaps expose the original limestone.
    path = [(54.96,cy,0), (55.30,cy,0)]
    for j in range(1,10):
        a = j * math.pi/18
        path.append((55.30+2.08*math.sin(a),6.22-2.08*math.cos(a),a))
    path.append((57.38,6.58,math.pi/2))
    for j in range(1,8):
        a = (1-j/7)*math.pi/2
        path.append((58.88-1.50*math.sin(a),6.58+1.50*math.cos(a),a))
    path.extend([(59.40,8.08,0),(59.96,8.08,0),(60.54,8.08,0),(61.14,8.08,0)])
    dark,light = [],[]
    for j, (start,end) in enumerate(zip(path,path[1:])):
        def corner(p, inset, offset):
            x,y,a=p
            return (x+inset*math.cos(a)-offset*math.sin(a),y+inset*math.sin(a)+offset*math.cos(a))
        for near, far, stones in ((-.195,.086,dark),(.101,.183,light)):
            stones.append([corner(start,.012,near),corner(end,-.012,near),
                           corner(end,-.012,far),corner(start,.012,far)])
    laid_stones("Overlook turning setts",dark,"RoofSlate",7.518)
    laid_stones("Overlook turning edge",light,"ChannelCoping",7.517)


def cistern_lifting_hatch():
    # A closed double-leaf roof hatch and parked hand davit. The tackle lands
    # on the lifting eye of the near leaf; the roof edge towards the watercourt stays clear.
    cx, cy = 38.05, -2.68
    length, width = 4.72, 2.45

    def pad(name, x0, x1, y0, y1, z, dz, finish):
        prism(name, [(x0,y0,z),(x1,y0,z),(x1,y1,z),(x0,y1,z)], (0,0,dz), finish)

    def member(name, a, b, size, finish, sides=8):
        a, b = Vector(a), Vector(b)
        delta = b-a
        u = delta.cross(Vector((0,1,0))).normalized()
        turned(name, a, delta, u, [(0,size),(delta.length,size)], finish, sides)

    pad("Cistern hatch stone curb",cx-length/2-.15,cx+length/2+.15,cy-width/2-.15,cy+width/2+.15,.502,.27,"ChannelCoping")
    pad("Cistern hatch rebated frame",cx-length/2-.04,cx+length/2+.04,cy-width/2-.04,cy+width/2+.04,.763,.109,"FeedIron")
    # Slightly hipped lid ends catch light even when viewed down its long axis.
    def lid(x0, x1, side, narrow, name, finish):
        outer,inner = cy+side*width/2, cy+side*narrow
        lo,hi = .88,1.20-.32*narrow/(width/2)
        outline=[(x0,outer,lo),(x1,outer,lo),(x1-.12,inner,hi),(x0+.12,inner,hi)]
        prism(name,outline,(0,0,-.045),finish)
    for side in (-1,1):
        lid(cx-length/2,cx+length/2,side,.031,f"Cistern hatch copper leaf {side}","Patina")
        for i in range(1,4):
            x=cx-length/2+length*i/4
            member(f"Cistern hatch folded seam {side} {i}",(x,cy+side*1.20,.889),
                   (x,cy+side*.078,1.19),.028,"HardwareBronze",6)
        for i in (-1,1):
            x = cx+i*1.37
            turned(f"Cistern hatch hinge {side} {i}",(x-.18,cy+side*1.24,.901),(1,0,0),(0,1,0),
                   [(0,.048),(.36,.048)],"FeedIron",12)
    for sign in (-1,1):
        x=cx+sign*(length/2-.02)
        prism(f"Cistern hatch end flashing {sign}",
              [(x,cy-width/2,.868),(x,cy+width/2,.868),(x-sign*.12,cy,1.197)],
              (-sign*.043,0,0),"HardwareBronze")

    # The foot and wheel sit on the short end, clear of both opening leaves.
    px, py = cx+length/2+.57, cy+.52
    turned("Cistern davit foot",(px,py,.505),(0,0,1),(1,0,0),
           [(0,.43),(.13,.43),(.19,.35),(.39,.29),(.43,.24)],"ChannelCoping",16)
    turned("Cistern davit socket",(px,py,.93),(0,0,1),(1,0,0),
           [(0,.26),(.11,.26),(.14,.20),(.46,.18),(.50,.22),(.58,.22)],"HardwareBronze",16)
    turned("Cistern davit mast",(px,py,1.49),(0,0,1),(1,0,0),
           [(0,.155),(.94,.155),(1.13,.13),(1.23,.14)],"FeedIron",12)
    end=(cx+.87,py,3.00)
    member("Cistern davit jib",(px+.16,py,2.64),end,.142,"Patina")
    member("Cistern davit knee",(px-.025,py,1.85),(cx+1.17,py,2.93),.094,"FeedIron")
    wheel_z = 1.98
    turned("Cistern davit winding drum",(px,py-.20,wheel_z),(0,1,0),(1,0,0),
           [(0,.22),(.06,.22),(.07,.144),(.36,.144),(.37,.22),(.43,.22),(.44,.082),(.68,.082)],"HardwareBronze",24)
    wheel_y=py+.39
    turned("Cistern davit crank wheel",(px,wheel_y,wheel_z),(0,1,0),(1,0,0),
           [(0,.36),(.05,.36),(.05,.294),(0,.294)],"Patina",28,True)
    # Spokes and the parked lifting cable are thick enough to hold their silhouettes from the balcony.
    for i in range(3):
        a = math.tau*i/3
        end_spoke=(px+.326*math.cos(a),wheel_y+.024,wheel_z+.326*math.sin(a))
        member(f"Cistern davit wheel spoke {i+1}",(px,wheel_y+.024,wheel_z),end_spoke,.032,"HardwareBronze")
    turned("Cistern davit crank grip",(px+.32,wheel_y+.037,wheel_z),(0,1,0),(1,0,0),
           [(0,.043),(.044,.043),(.06,.055),(.205,.045),(.22,.034)],"FeedIron",12)
    hx,hy,hz=end
    member("Cistern davit running cable",(px-.14,py,2.02),(hx+.03,hy,3.12),.023,"FeedIron")
    turned("Cistern davit sheave",(hx,hy-.12,hz),(0,1,0),(1,0,0),
           [(0,.15),(.035,.15),(.045,.127),(.18,.127),(.19,.15),(.22,.15)],"HardwareBronze",20)
    member("Cistern davit lifting cable",(hx-.123,hy,2.999),(hx-.123,hy,1.325),.023,"FeedIron")
    turned("Cistern hatch lifting eye",(hx-.123,hy-.028,1.197),(0,1,0),(1,0,0),
           [(0,.143),(.056,.143),(.056,.09),(0,.09)],"HardwareBronze",18,True)


def nave_spout():
    # The original pipe ends at x=90.10. The inside of the tilted vault is x=93.14
    # on its centreline. The two mounting plates follow the local slope of the masonry.
    cy, cz = 25.19, 13.22
    axis, radial = (1,0,0), (0,1,0)
    turned("Nave spout supply sleeve",(89.97,cy,cz),axis,radial,
           [(0,.248),(.14,.27),(.23,.28),(2.85,.28),(3.28,.30)],"Patina",32)
    for i,x in enumerate((90.10,92.77),1):
        turned(f"Nave spout bell joint {i}",(x-.12,cy,cz),axis,radial,
               [(0,.283),(.04,.32),(.07,.335),(.16,.335),(.21,.312),(.23,.285)],"HardwareBronze",32)

    def saddle(name, base_x, slope, base_z, half_width, half_height, depth):
        # Clip the corners to leave the bedding joint visible around the casting.
        w,h,k=half_width,half_height,.13
        shape=[(-w+k,-h),(w-k,-h),(w,-h+k),(w,h-k),(w-k,h),(-w+k,h),(-w,h-k),(-w,-h+k)]
        prism(name,[(base_x+slope*z,cy+y,base_z+z) for y,z in shape],(depth,0,0),"FeedIron")
    saddle("Nave spout upper wall shoe",92.89,.41,cz,.61,.51,.43)
    saddle("Nave spout lower wall shoe",91.92,.84,11.79,.49,.30,.55)

    # The forked knee carries the old pipe just behind its original bronze collar.
    for i,dy in enumerate((-.20,.20),1):
        outline=[(89.06,12.97),(89.28,12.98),(90.43,12.52),(91.96,12.02),
                 (92.01,11.68),(91.80,11.70),(90.39,12.25),(89.15,12.80)]
        prism(f"Nave spout cast brace {i}",[(x,cy+dy-.036,z) for x,z in outline],
              (0,.072,0),"Patina")
    turned("Nave spout suspension band",(89.03,cy,cz),axis,radial,
           [(0,.32),(.025,.344),(.14,.344),(.165,.32)],"FeedIron",28)
    for i,(y,z) in enumerate(((-.425,-.32),(.425,-.32),(-.425,.32),(.425,.32)),1):
        x=92.89+.41*z
        turned(f"Nave spout anchor nut {i}",(x+.024,cy+y,cz+z),(-1,0,0),radial,
               [(0,.071),(.09,.071),(.112,.061)],"HardwareBronze",6)

    # A short flared rim and a recessed, dark throat give the capped source pipe depth.
    turned("Nave spout mouth rim",(86.58,cy,cz),(-1,0,0),radial,
           [(0,.261),(.065,.279),(.155,.303),(.285,.342),(.342,.342),
            (.356,.320),(.346,.264),(.286,.249),(.08,.206),(0,.205)],"HardwareBronze",36,True)
    turned("Nave spout mouth lining",(86.49,cy,cz),(-1,0,0),radial,
           [(0,.216),(.03,.213),(.17,.25),(.22,.26),(.22,.245),(.025,.185),(0,.183)],
           "FeedIron",32,True)
    turned("Nave spout throat",(86.505,cy,cz),axis,radial,[(0,.216),(.027,.216)],"JointShadow",32)


def nave_stair_guard():
    # Mount posts on the measured upper face of every fourth tread. The upper return
    # meets the existing stone balustrade; keep the middle of this 4.02 m stair clear.
    x=79.415
    ys=[28.10,29.245,30.393,31.555,32.69]
    for j,y in enumerate(ys):
        base=7.5+(1+j*4)/6
        turned(f"Nave rail foot {j+1}",(x,y,base-.012),(0,0,1),(1,0,0),
               [(0,.102),(.034,.102),(.052,.087),(.09,.075),(.111,.064)],"HardwareBronze",12)
        turned(f"Nave rail baluster {j+1}",(x,y,base+.082),(0,0,1),(1,0,0),
               [(0,.062),(.11,.058),(.14,.045),(.69,.042),(.73,.060),(.79,.060),
                (.82,.048),(.936,.048)],"FeedIron",12)
    def sweep(name,points,radius,finish):
        centers=list(map(Vector,points))
        vertices,faces=[],[]
        up=Vector((0,0,1))
        sides=12
        for i,c in enumerate(centers):
            incoming=(c-centers[i-1]).normalized() if i else (centers[1]-c).normalized()
            outgoing=(centers[i+1]-c).normalized() if i+1<len(centers) else incoming
            tangent=(incoming+outgoing).normalized()
            u=tangent.cross(up).normalized()
            v=tangent.cross(u)
            for j in range(sides):
                a=math.tau*j/sides
                vertices.append(c+radius*(u*math.cos(a)+v*math.sin(a)))
        for i in range(len(centers)-1):
            for j in range(sides):
                k=(j+1)%sides
                faces.append((i*sides+j,i*sides+k,(i+1)*sides+k,(i+1)*sides+j))
        faces.extend((tuple(reversed(range(sides))),tuple(range(len(vertices)-sides,len(vertices)))))
        return surface(name,vertices,faces,finish)
    sweep("Nave stair handrail",[(x,27.76,8.50),(x,27.78,8.56),(x,27.84,8.59),
          (x,28.02,8.62),(x,32.71,11.342),(x,32.88,11.375),(x,33.04,11.375),
          (79.39,33.12,11.375),(79.33,33.18,11.375),(79.24,33.20,11.375),
          (79.018,33.20,11.375)],.052,"HardwareBronze")
    sweep("Nave stair lower rail",[(x,28.09,8.106),(x,32.71,10.784)],.029,"FeedIron")


def service_stair_invert():
    # Continue the neighbouring cistern foundation under the stair. The landings sit
    # 90 mm above the laid floor; the existing east wall and lateral walls bed into it.
    xs=[52.25,53.91,55.52,57.18,58.05,58.39,59.98]
    ys=[-11.71,-10.18,-8.39,-6.72,-5.03,-3.39,-1.74,-.17]
    joint, top, bottom = -4.627,-4.59,-12.70
    vertices,faces=[],[]
    lookup={}
    def vert(point):
        if point not in lookup:
            lookup[point]=len(vertices)
            vertices.append(point)
        return lookup[point]
    def loop(x0,x1,y0,y1,z):
        return [vert((x0,y0,z)),vert((x1,y0,z)),vert((x1,y1,z)),vert((x0,y1,z))]
    def join(a,b):
        for j in range(4):
            k=(j+1)%4
            faces.append((a[j],a[k],b[k],b[j]))
    for i,(x0,x1) in enumerate(zip(xs,xs[1:])):
        for j,(y0,y1) in enumerate(zip(ys,ys[1:])):
            seam=loop(x0,x1,y0,y1,joint)
            field=loop(x0+.014,x1-.014,y0+.014,y1-.014,top)
            join(seam,field)
            if i==4 and j==1:
                # Sunken drain pocket with an actual floor under the open iron slots.
                throat=loop(x0+.055,x1-.055,y0+.055,y1-.055,top)
                bed=loop(x0+.055,x1-.055,y0+.055,y1-.055,-4.93)
                join(field,throat)
                join(throat,bed)
                faces.append(bed)
            else:
                faces.append(field)
            base=loop(x0,x1,y0,y1,bottom)
            faces.append(list(reversed(base)))
            for side,outer in enumerate((j==0,i==len(xs)-2,j==len(ys)-2,i==0)):
                if outer:
                    k=(side+1)%4
                    faces.append((base[side],base[k],seam[k],seam[side]))
    surface("Service stair well invert",vertices,faces,"RetainingStone")

    # A single slotted casting, seated in the rebate. Generate only the exposed faces.
    xx=[58.090,58.125,58.316,58.351]
    ya,yb=-10.133,-8.437
    yy=[ya,ya+.048]
    for j in range(1,13):
        y=ya+j*(yb-ya)/13
        yy.extend((y-.018,y+.018))
    yy.extend((yb-.048,yb))
    filled={(i,j) for i in range(3) for j in range(len(yy)-1)
            if i!=1 or j%2==0}
    vertices,faces,lookup=[],[],{}
    for i,j in sorted(filled):
        a=loop(xx[i],xx[i+1],yy[j],yy[j+1],-4.642)
        b=loop(xx[i],xx[i+1],yy[j],yy[j+1],-4.582)
        faces.extend((list(reversed(a)),b))
        for side,cell in enumerate(((i,j-1),(i+1,j),(i,j+1),(i-1,j))):
            if cell in filled:
                continue
            k=(side+1)%4
            faces.append((a[side],a[k],b[k],b[side]))
    surface("Service stair trench grate",vertices,faces,"FeedIron")


def tower_joints():
    # Back the east masonry bed; keep both original doorways and their reveals open.
    cuts = [(31.86,35.52,10.45,13.52),(28.44,33.07,16.481,19.681)]
    ys=sorted({27.16,48.01,*[y for cut in cuts for y in cut[:2]]})
    zs=sorted({5.61,19.90,*[z for cut in cuts for z in cut[2:]]})
    pts=[(12.56,y,z) for y in ys for z in zs]
    fs=[]
    for j in range(len(ys)-1):
        for k in range(len(zs)-1):
            y,z=(ys[j]+ys[j+1])/2,(zs[k]+zs[k+1])/2
            if any(a<y<b and c<z<d for a,b,c,d in cuts):
                continue
            n=j*len(zs)+k
            fs.append((n,n+len(zs),n+len(zs)+1,n+1))
    used=sorted(set(i for face in fs for i in face))
    idx={v:i for i,v in enumerate(used)}
    openings = [tuple(idx[v] for v in face) for face in fs]
    surface("Tower recessed mortar bed",[pts[i] for i in used],openings,"JointShadow")
    # Beyond the bridge, a course is only a few pixels tall. Keep those joints in the
    # mipmapped surface instead of sampling individual bevels. Leave the stone cornices proud.
    surface("Tower distant east ashlar",[(13.012,pts[i][1],pts[i][2]) for i in used],
            openings,"DistantAshlar")

    verts, faces = [], []
    for i in range(49):
        a=math.pi*i/48
        for rx,rz in ((1.069,.892),(1.429,1.243)):
            verts.append((9.60+rx*math.cos(a),47.39,18.295+rz*math.sin(a)))
        if i:
            v=2*i
            faces.append((v-2,v-1,v+1,v))
    surface("Tower archivolt mortar bed",verts,faces,"JointShadow")


def distant_stone_texture(path):
    # Filter the bed and butt joints as colour at distance. Four courses repeat
    # across a 6.12 x 2.60 m patch at the same bond as the physical tower.
    size = 512
    y,x = np.mgrid[0:size,0:size]
    v = (y+.5)*4/size
    row = v.astype(int)
    u = (x+.5)*4/size + .5*(row%2)
    stone = u.astype(int)%4
    u, v = u%1, v%1
    edge = np.minimum(np.minimum(u,1-u)*1.53, np.minimum(v,1-v)*.65)
    blend = np.clip((edge-.018)/.039,0,1)
    blend *= blend*(3-2*blend)
    values = np.array([[.79,.88,.72,.84],[.89,.76,.82,.70],
                       [.77,.85,.73,.87],[.84,.71,.87,.79]])
    # The low-frequency stone variation survives minification without sparkling.
    grain = .013*np.sin(2*math.pi*x/size*5)*np.cos(2*math.pi*y/size*3)
    value = .32 + (values[row,stone]+grain-.32)*blend
    rgb = np.stack([value,value*.987,value*.958],axis=-1)
    linear = np.where(rgb<=.04045,rgb/12.92,((rgb+.055)/1.055)**2.4)
    pixels = np.ones((size,size,4),dtype=np.float32)
    pixels[:,:,:3] = linear
    image = bpy.data.images.new("Tower distant ashlar",size,size,alpha=False,float_buffer=True)
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw = str(path)
    image.file_format = "PNG"
    image.save()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    channel()
    opera_window()
    cistern()
    street_back()
    opera_arrival(Path(__file__).resolve().parents[1] / "ch7/OperaReference/C7_OperaReference.blend")
    tower_joints()
    north_survey_ring()
    tower_return_lamp()
    court_gate_footing()
    inspection_feed()
    inspection_rill()
    overlook_paving()
    cistern_lifting_hatch()
    nave_spout()
    nave_stair_guard()
    service_stair_invert()
    path = Path(sys.argv[sys.argv.index("--")+1]).resolve()
    path.parent.mkdir(exist_ok=True, parents=True)
    distant_stone_texture(path.with_name("TowerDistantAshlar.png"))
    bpy.context.scene.unit_settings.system = "METRIC"
    assert bpy.ops.export_scene.fbx(filepath=str(path), axis_forward="-Z", axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, object_types={"MESH"},
        bake_anim=False, add_leaf_bones=False, use_triangles=True, path_mode="STRIP") == {"FINISHED"}
    print("Sanctuary scenic detail exported:", path)
