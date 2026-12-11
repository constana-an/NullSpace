"""Close-view finish for the existing Props2 stage manager's desk."""

import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0,str(Path(__file__).resolve().parent.parent/"OperaPuzzleKit"))
import c7_asset_pipeline as pipeline


WALNUT = "M_C7R_TicketCabinetWalnut"
STEEL = "M_C7R_BackstageSteel"
BRASS = "M_C7R_RoomAgedBrass"
LEATHER = "M_C7R_TicketDeskLeather"
CLOTH = "M_C7R_CallBaize"
PAPER = "M_C7R_RightWingDeskPrint"
SHADE = "M_C7R_BoxInteriorOpal"
BINDING = "M_C7R_TicketClaret"
FINISHES = (WALNUT,STEEL,BRASS,LEATHER,CLOTH,PAPER,SHADE,BINDING)


class DeskGeometry:
    def __init__(self, collection, root, materials):
        self.collection = collection
        self.root = root
        self.materials = materials
        self.parts = {}

    def part(self, name, finish):
        key = (name,finish)
        if key not in self.parts:
            self.parts[key] = bmesh.new()
        return self.parts[key]

    def box(self, name, finish, center, dims, bevel=0):
        bm = self.part(name,finish)
        verts = bmesh.ops.create_cube(bm,size=1)["verts"]
        bmesh.ops.transform(bm,verts=verts,matrix=Matrix.Translation(Vector(center)) @ Matrix.Diagonal((*dims,1)))
        if bevel:
            edges = {edge for vert in verts for edge in vert.link_edges}
            bmesh.ops.bevel(bm,geom=list(edges),offset=bevel,segments=1,affect="EDGES")

    def loft(self, name, finish, profiles, smooth=True):
        bm = self.part(name,finish)
        rings = [[bm.verts.new(co) for co in profile] for profile in profiles]
        size = len(rings[0])
        for a,b in zip(rings,rings[1:]):
            for i in range(size):
                j = (i+1)%size
                bm.faces.new((a[i],a[j],b[j],b[i])).smooth = smooth
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
        return rings

    def tube(self, name, finish, points, radius, sides=10):
        path = [Vector(p) for p in points]
        rings = []
        for i,p in enumerate(path):
            tangent = (path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
            u = tangent.cross(Vector((0,0,1) if abs(tangent.z)<.96 else (0,1,0))).normalized()
            v = tangent.cross(u)
            rings.append([p+radius*(math.cos(j*math.tau/sides)*u+math.sin(j*math.tau/sides)*v)
                          for j in range(sides)])
        self.loft(name,finish,rings)

    def turned(self, name, finish, x, y, profile, sides=20):
        self.loft(name,finish,[[(x+r*math.cos(i*math.tau/sides),y+r*math.sin(i*math.tau/sides),h)
                                for i in range(sides)] for h,r in profile])

    def print_surface(self, name, tile, center, right, up, width, height, depth=.0012):
        p,u,v = Vector(center),Vector(right).normalized(),Vector(up).normalized()
        n = u.cross(v)
        corners = ((-1,-.85),(-.85,-1),(.85,-1),(1,-.85),(1,.85),(.85,1),(-.85,1),(-1,.85))
        rings = self.loft(name,PAPER,[[p+u*(x*width/2)+v*(y*height/2)-n*k
                                      for x,y in corners] for k in (0,depth)],smooth=False)
        bm = self.part(name,PAPER)
        uv = bm.loops.layers.uv.verify()
        row,col = divmod(tile,4)
        indices = {vert:(i,j) for i,ring in enumerate(rings) for j,vert in enumerate(ring)}
        faces = {face for ring in rings for vert in ring for face in vert.link_faces}
        for face in faces:
            cap = len(face.verts)==len(corners)
            for loop in face.loops:
                i,j = indices[loop.vert]
                x,y = corners[j]
                xy = (.5+.468*x,.5+.468*y) if cap else (.05+j*.073,.035+i*.023)
                if not cap and j==0 and any(indices[vert][1]==7 for vert in face.verts):
                    xy = (.634,xy[1])
                loop[uv].uv = ((col+xy[0])/4,(row+xy[1])/4)

    def open_leaf(self, panel, tile, x, y, book_height, side):
        rings = []
        for i in range(13):
            t = i/12
            z = book_height+.010*math.exp(-((t-.17)/.225)**2)+.0065*t**5
            dx = side*(.004+t*.197)
            slope = .42
            rings.append([(x+dx,y-.081,z-.011-.081*slope),
                          (x+dx,y+.080,z-.011+.080*slope),
                          (x+dx,y+.080,z+.080*slope),
                          (x+dx,y-.081,z-.081*slope)])
        rings = self.loft(panel,PAPER,rings)
        bm = self.part(panel,PAPER)
        uv = bm.loops.layers.uv.verify()
        row,col = divmod(tile,4)
        indices = {vert:(i,j) for i,ring in enumerate(rings) for j,vert in enumerate(ring)}
        faces = {face for ring in rings for vert in ring for face in vert.link_faces}
        for face in faces:
            uv_indices = [indices[vert] for vert in face.verts]
            top = all(j>=2 for _,j in uv_indices)
            cap = len({i for i,_ in uv_indices})==1
            face.smooth = top
            for loop in face.loops:
                i,j = indices[loop.vert]
                u = i/12 if side>0 else 1-i/12
                v = float(j in (1,2))
                if cap:
                    u = .028+.027*v
                    v = .963+.022*(j>=2)
                elif not top:
                    v = .963+.018*(j>=2) if len({k in (1,2) for _,k in uv_indices})==1 else .963+.027*v
                loop[uv].uv = ((col+.027+.946*u)/4,(row+.027+.946*v)/4)

    def finish(self):
        for (name,finish),bm in self.parts.items():
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
            uv = bm.loops.layers.uv.verify()
            if finish!=PAPER:
                for face in bm.faces:
                    for loop in face.loops:
                        loop[uv].uv = surface_uv(loop.vert.co,face.normal,name)
            mesh = bpy.data.meshes.new(name+"_Mesh")
            bm.to_mesh(mesh)
            bm.free()
            mesh.update()
            mesh.materials.append(self.materials[finish])
            obj = bpy.data.objects.new(name,mesh)
            self.collection.objects.link(obj)
            obj.parent = self.root
            pipeline.lightmap(mesh)
            color = mesh.color_attributes.new(name="AO",type="BYTE_COLOR",domain="CORNER")
            for loop in color.data:
                loop.color = (1,1,1,1)


def surface_uv(point, normal, name):
    x,y,z = point
    axis = max(range(3),key=lambda i: abs(normal[i]))
    if name.startswith("StageDesk_WalnutSide"):
        return (y*1.34,z*.76) if axis==0 else (x*1.34,z*.76) if axis==1 else (x*2.06,y*.81)
    if axis==0:
        return (y*1.72,z*.79)
    if axis==1:
        return (z*2.11,x*.74)
    return (y*2.11,x*.74)


def load_finishes(library):
    missing = [name for name in FINISHES if bpy.data.materials.get(name) is None]
    with bpy.data.libraries.load(str(library),link=False) as (available,chosen):
        absent = set(missing)-set(available.materials)
        if absent:
            raise ValueError(f"Build the opera materials before the Props2 desk: {sorted(absent)}")
        chosen.materials = missing
    return {name:bpy.data.materials[name] for name in FINISHES}


def soften_turning(obj, axis):
    low = [min(v.co[i] for v in obj.data.vertices) for i in range(3)]
    high = [max(v.co[i] for v in obj.data.vertices) for i in range(3)]
    across = [i for i in range(3) if i!=axis]
    center = [(a+b)*.5 for a,b in zip(low,high)]
    radii = [(high[i]-low[i])*.5 for i in across]
    bevel = min((high[axis]-low[axis])*.19,.005)
    rings = ((low[axis],.84),(low[axis]+bevel,1),
             (high[axis]-bevel,1),(high[axis],.84))
    coords = []
    sides = 14
    for along,scale in rings:
        for i in range(sides):
            angle = math.tau*i/sides
            p = center.copy()
            p[axis] = along
            p[across[0]] += radii[0]*math.cos(angle)*scale
            p[across[1]] += radii[1]*math.sin(angle)*scale
            coords.append(p)
    faces = [tuple(reversed(range(sides))),tuple(range(3*sides,4*sides))]
    for row in range(3):
        for i in range(sides):
            j = (i+1)%sides
            faces.append((row*sides+i,row*sides+j,(row+1)*sides+j,(row+1)*sides+i))
    mesh = bpy.data.meshes.new(obj.name+"_Turned")
    mesh.from_pydata(coords,[],faces)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    for face in bm.faces:
        face.smooth = len(face.verts)==4
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    mesh.materials.append(obj.data.materials[0])
    mesh.uv_layers.new(name="UVMap")
    pipeline.lightmap(mesh)
    obj.data = mesh


def match_existing_finishes(collection, root, mats):
    inverse = root.matrix_world.inverted()
    for obj in list(collection.objects):
        if obj.type!="MESH":
            continue
        name = obj.name
        if name in {"PromptBook","BookSpine","SpringClip"}:
            bpy.data.objects.remove(obj,do_unlink=True)
            continue
        replacements = {
            "StageDesk_Walnut": WALNUT, "StageDesk_LowerShelf": WALNUT,
            "StageDesk_BurnishedControlField": STEEL, "StageDesk_EmptyLegend": BRASS,
            "StageDesk_SwitchGate": BRASS, "StageDesk_CueBezel": BRASS,
            "StageDesk_TalkbackRim": BRASS, "BlankNameplate": BRASS,
        }
        finish = next((value for prefix,value in replacements.items() if name.startswith(prefix)),None)
        if name.startswith("StageDesk_Lever_") and name.endswith("_Grip_Move"):
            soften_turning(obj,0)
            finish = BRASS
        if name.startswith("StageDesk_Bulb_"):
            soften_turning(obj,2)
            finish = SHADE
        if not finish:
            continue
        obj.data.materials[0] = mats[finish]
        uv = obj.data.uv_layers[0]
        transform = inverse@obj.matrix_world
        for poly in obj.data.polygons:
            normal = transform.to_3x3()@poly.normal
            for li in poly.loop_indices:
                co = transform@obj.data.vertices[obj.data.loops[li].vertex_index].co
                uv.data[li].uv = surface_uv(co,normal,name)


def control_labels(parts):
    for index,x in enumerate((-.390,-.130,.130,.390)):
        parts.print_surface("RightDeskLeverLabels",4+index,(x,-.233,1.1778),
                            (1,0,0),(0,1,0),.117,.040)
        for side in (-1,1):
            parts.turned("RightDeskGateScrews",BRASS,x+side*.052,-.153,
                         [(1.1895,.006),(1.193,.0065),(1.195,.004)],14)
    parts.print_surface("RightDeskMakerLabel",8,(-.309,-.2765,1.044),
                        (1,0,0),(0,0,1),.218,.037)
    for x in (-.519,.515):
        parts.tube("RightDeskCaseBead",WALNUT,
                   [(x,-.266,.967),(x,-.273,.936),(x,.284,.936)],.006,9,)


def prompt_book(parts):
    x,y,slope = -.289,.254,.42
    def rest(name,finish,width,depth,top,bottom,tapered):
        rings = []
        for dx,inset in ((-width/2,.0035),(-width/2+.0050,0),(width/2-.0050,0),(width/2,.0035)):
            a,b = -.5*depth+inset,.5*depth-inset
            near = bottom+slope*a if tapered else bottom
            far = bottom+slope*b if tapered else bottom
            rings.append([(x+dx,y+a,near),(x+dx,y+b,far),
                          (x+dx,y+b,top+slope*b-inset),(x+dx,y+a,top+slope*a-inset)])
        parts.loft(name,finish,rings,smooth=False)

    rest("RightDeskPromptRest",WALNUT,.426,.175,1.204,1.161,False)
    rest("RightDeskPromptCover",BINDING,.414,.169,1.220,1.202,True)
    for side in (-1,1):
        parts.open_leaf("RightDeskPromptLeaves",int(side>0),x,y,1.226,side)
    parts.tube("RightDeskBookGutter",BINDING,
               [(x,.172,1.192),(x,.331,1.257)],.0038,10)
    parts.tube("RightDeskPageClip",BRASS,
               [(-.461,.320,1.238),(-.460,.319,1.268),(-.431,.300,1.258),
                (-.420,.291,1.246)],.0031,10)
    parts.tube("RightDeskGreasePencil",LEATHER,
               [(-.079,.235,1.174),(.085,.266,1.174)],.0044,9)
    parts.tube("RightDeskPencilTip",BRASS,
               [(-.091,.233,1.173),(-.078,.235,1.174)],.0037,8)


def work_lamp(parts):
    x,y = .223,.258
    parts.turned("RightDeskLampFoot",BRASS,x,y,
                 [(1.164,.037),(1.174,.049),(1.185,.045),(1.195,.029),(1.217,.022)])
    parts.tube("RightDeskLampStem",BRASS,[
        (x,y,1.215),(x,y+.011,1.409),(.216,.277,1.528),(.175,.270,1.580),
        (.105,.249,1.605),(-.020,.231,1.605)],.010,13)
    body = ((-.056,1.568),(-.062,1.584),(-.056,1.609),(-.040,1.623),
            (-.014,1.632),(.015,1.631),(.039,1.620),(.058,1.599),(.057,1.572))
    parts.loft("RightDeskLampHood",STEEL,
        [[(-.116+dx,.226+offset*scale,1.565+(z-1.565)*scale) for offset,z in body]
         for dx,scale in ((-.134,.64),(-.124,.87),(-.106,1),(.109,1),(.129,.87),(.139,.64))])
    parts.box("RightDeskLampLip",BRASS,(-.114,.224,1.568),(.242,.108,.012),.004)
    parts.box("RightDeskLampLiner",SHADE,(-.114,.223,1.558),(.206,.078,.012),.004)
    parts.tube("RightDeskLampLead",STEEL,[
        (.241,.277,1.195),(.283,.312,1.174),(.312,.341,1.144),
        (.332,.361,1.095),(.347,.377,.904)],.0055,10)


def storage(parts):
    parts.box("RightDeskShallowDrawer",WALNUT,(.009,-.069,.850),(.831,.223,.123),.011)
    parts.box("RightDeskDrawerFront",WALNUT,(.009,-.190,.855),(.798,.032,.111),.008)
    for x in (-.222,.236):
        parts.box("RightDeskDrawerEscutcheon",BRASS,(x,-.208,.856),(.092,.008,.042),.003)
        parts.tube("RightDeskDrawerPull",BRASS,
                   [(x-.034,-.210,.860),(x-.028,-.230,.852),
                    (x+.027,-.230,.852),(x+.034,-.210,.860)],.0041,9)
    # The two trays use the existing lower shelf and fit between the upright feet.
    x,y,z = -.239,.044,.321
    parts.box("RightDeskStockCase",WALNUT,(x,y,z+.071),(.382,.313,.139),.012)
    parts.box("RightDeskStockLid",WALNUT,(x,y,z+.151),(.385,.317,.028),.007)
    for shift in (-.145,.145):
        parts.box("RightDeskStockStraps",STEEL,(x+shift,y,z+.168),(.033,.301,.010),.0034)
        parts.box("RightDeskStockClasps",BRASS,(x+shift,y-.158,z+.112),(.034,.014,.049),.004)
    parts.print_surface("RightDeskStockLabel",9,(x,y-.158,z+.078),(1,0,0),(0,0,1),.182,.050)

    x,y = .225,.051
    parts.box("RightDeskOpenTrayFloor",WALNUT,(x,y,z+.016),(.377,.307,.028),.007)
    for dx in (-.182,.182):
        parts.box("RightDeskOpenTrayEnds",WALNUT,(x+dx,y,z+.058),(.023,.303,.085),.007)
    for dy in (-.143,.143):
        parts.box("RightDeskOpenTrayRails",WALNUT,(x,y+dy,z+.043),(.341,.024,.060),.007)
    parts.box("RightDeskOpenTrayDivider",WALNUT,(x+.029,y,z+.046),(.020,.263,.052),.004)
    parts.print_surface("RightDeskCueCards",10,(x-.072,y-.026,z+.032),(1,0,.018),(0,1,0),.157,.149,.004)
    parts.tube("RightDeskClothRoll",CLOTH,
               [(x+.093,y-.100,z+.059),(x+.104,y+.096,z+.060)],.030,18)
    parts.tube("RightDeskClothTie",BINDING,
               [(x+.070,y+.035,z+.060),(x+.087,y+.035,z+.084),
                (x+.120,y+.035,z+.085),(x+.135,y+.035,z+.060)],.0032,9)


def refine(collection, root, library):
    mats = load_finishes(library)
    bpy.context.view_layer.update()
    match_existing_finishes(collection,root,mats)
    parts = DeskGeometry(collection,root,mats)
    control_labels(parts)
    prompt_book(parts)
    work_lamp(parts)
    storage(parts)
    parts.finish()


def export(out, library):
    key = "StageManagerDesk_Patina"
    collection = bpy.data.collections[key+"_VIS"]
    root = bpy.data.objects["ROOT_"+key]
    bpy.context.scene.frame_set(1)
    refine(collection,root,library)
    out.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(out/"C7_Props2.blend"),compress=True)
    report = pipeline.export_pack(out,{"SM_C7_"+key:(root,list(collection.objects))})
    result = report["SM_C7_"+key]
    if not result["通过"]:
        raise RuntimeError("The stage manager's desk did not survive FBX round-trip.")
    if result["输出"]["triangles"] > 6000:
        raise RuntimeError("The stage manager's desk exceeds its Props2 triangle budget.")


if __name__=="__main__":
    output, materials_blend = sys.argv[sys.argv.index("--")+1:]
    export(Path(output),Path(materials_blend))
