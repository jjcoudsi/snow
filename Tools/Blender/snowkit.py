# SNOW Blender kit: helpers for building chunky stylized models from script.
# Run any model script with:  python3 <script>.py   (needs `pip install bpy`)
# or from Blender:  blender -b -P <script>.py
# Conventions: meters, the model's front faces Blender -Y, up is +Z. FBX export
# uses Forward -Z / Up Y with transforms applied, so it lands facing +Z in Unity.
# Materials are named SN_<hex>[_m<metal>][_s<smooth>][_e] and SnowArt.cs rebuilds
# them as URP Lit materials at runtime from the name.
# Environment:
#   SNOW_OUT=<dir>        export FBX (+ .meta) there instead of Assets/SNOW/Resources/Art
#   SNOW_ONLY=A,B,...     export only the named assets; every other export() is skipped (nothing overwritten)
#   SNOW_RENDER=1         scripts also render previews to Tools/Blender/previews
# export() enforces art bible 6 tri budgets (and the 5 material caps/ranges): an asset over budget raises
# BudgetError and is NOT written.
import bpy, bmesh, math, os, sys, hashlib
from mathutils import Vector, Matrix, Euler

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART_REL = "Assets/SNOW/Resources/Art"
OUT = os.path.abspath(os.environ.get("SNOW_OUT") or os.path.join(ROOT, *ART_REL.split("/")))
ONLY = {s.strip() for s in os.environ.get("SNOW_ONLY", "").split(",") if s.strip()}

# Art bible 6: (LOD0, LOD1) per asset class.
BUDGETS = {"npc": (7000, 3000), "hat": (1200, 500), "gear": (1000, 400), "fp": (18000, None),
           "worldgun": (1200, 400), "small": (1500, 500), "body": (3000, 1000), "car": (9000, 3500),
           "building": (20000, 6000), "palm": (2500, 900), "interior": (20000, 6000),
           "landmark": (6000, 2000)}   # landmark LOD2 = 600 when LOD2 lands (TA-04)
# Class by name when export() is not told: exact names first, then prefixes.
_CLASS_BY_NAME = {"Prop_Car": "car", "Prop_Palm": "palm", "Char_Base": "npc", "Char_Big": "npc"}
_CLASS_BY_PREFIX = (("Hat_", "hat"), ("FP_", "fp"), ("Bld_", "building"), ("Int_", "interior"))

class BudgetError(RuntimeError):
    pass

def wanted(name):
    """False when SNOW_ONLY is set and name is not in it (build/export nothing for that asset)."""
    return not ONLY or name in ONLY

def asset_class(name):
    if name in _CLASS_BY_NAME: return _CLASS_BY_NAME[name]
    for p, c in _CLASS_BY_PREFIX:
        if name.startswith(p): return c
    return None

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(hexc, metal=0.0, smooth=0.35, emit=False):
    name = "SN_%s" % hexc.lstrip("#").lower()
    if metal: name += "_m%d" % round(metal * 10)
    if smooth != 0.35: name += "_s%d" % round(smooth * 10)
    if emit: name += "_e"
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True
    h = hexc.lstrip("#"); c = tuple(int(h[i:i+2], 16) / 255 for i in (0, 2, 4))
    lin = tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c)
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = lin + (1,)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = 1 - smooth
    if emit:
        b.inputs["Emission Color"].default_value = lin + (1,)
        b.inputs["Emission Strength"].default_value = 3
    m.diffuse_color = lin + (1,)
    return m

def _finish(o, m, bevel, segs, subsurf, smooth_shade=True):
    o.data.materials.append(m)
    if bevel > 0:
        md = o.modifiers.new("bevel", "BEVEL"); md.width = bevel; md.segments = segs
        md.limit_method = "ANGLE"; md.harden_normals = False
        # flat faces stay flat, bevels carry the curvature (art bible 3: harden off, smooth shading)
        wn = o.modifiers.new("wnormal", "WEIGHTED_NORMAL"); wn.mode = "FACE_AREA"; wn.weight = 50; wn.keep_sharp = False
    if subsurf:
        md = o.modifiers.new("sub", "SUBSURF"); md.levels = subsurf; md.render_levels = subsurf
    if smooth_shade:
        for p in o.data.polygons: p.use_smooth = True
    return o

def _link(o, parent):
    bpy.context.collection.objects.link(o)
    if parent: o.parent = parent
    return o

def box(name, size, loc=(0, 0, 0), m=None, bevel=0.02, segs=3, rot=(0, 0, 0), parent=None, subsurf=0, taper=None):
    """Bevelled box centred at loc. size = (x, y, z). taper scales the +Z face (x, y)."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        if taper and v.co.z > 0: v.co.x *= taper[0]; v.co.y *= taper[1]
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); o.location = loc; o.rotation_euler = Euler([math.radians(a) for a in rot])
    _link(o, parent)
    return _finish(o, m or mat("#cccccc"), min(bevel, min(size) * 0.49), segs, subsurf)

def cyl(name, r, h, loc=(0, 0, 0), m=None, axis="Z", verts=24, bevel=0.01, segs=2, parent=None, r2=None):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=r, radius2=r if r2 is None else r2, depth=h)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); o.location = loc
    o.rotation_euler = {"Z": (0, 0, 0), "X": (math.pi / 2, 0, 0), "Y": (0, math.pi / 2, 0)}[axis]
    _link(o, parent)
    return _finish(o, m or mat("#cccccc"), min(bevel, r * 0.45, h * 0.45), segs, 0)

def sphere(name, r, loc=(0, 0, 0), m=None, scale=(1, 1, 1), parent=None, segs=None, rings=None):
    """UV sphere. Default resolution follows art bible 6 by the largest scaled radius."""
    if segs is None:
        rr = r * max(scale)
        segs, rings = (24, 14) if rr >= 0.05 else (12, 8) if rr >= 0.01 else (8, 5)
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); o.location = loc; o.scale = scale
    _link(o, parent)
    return _finish(o, m or mat("#cccccc"), 0, 0, 0)

def tube(name, rings, mats, verts=24, band=None, loc=(0, 0, 0), parent=None, sharp=50, cap_start=True, cap_end=True):
    """Swept tube, written vertex by vertex (no bevel modifier: put the chamfers in the rings).
    rings: [(centre (x,y,z), radius, axis (x,y,z))]; radius 0 makes a pole (closed end).
    mats: material list; band[i] = material index of the band between ring i and i+1 (default 0); caps use the
    adjacent band. sharp: edges over this angle (deg) shade hard, the rest smooth (None = all smooth)."""
    me = bpy.data.meshes.new(name); bm = bmesh.new(); rows = []
    for c, r, ax in rings:
        c = Vector(c); a = Vector(ax).normalized(); q = a.to_track_quat("Z", "Y")
        u, v = q @ Vector((1, 0, 0)), q @ Vector((0, 1, 0))
        if r <= 0: rows.append([bm.verts.new(c)])
        else: rows.append([bm.verts.new(c + (u * math.cos(t) + v * math.sin(t)) * r)
                           for t in (k / verts * math.tau for k in range(verts))])
    band = band or [0] * (len(rings) - 1)
    for i in range(len(rows) - 1):
        A, B = rows[i], rows[i + 1]
        for j in range(verts):
            k = (j + 1) % verts
            if len(A) == 1 and len(B) == 1: continue
            if len(A) == 1: f = bm.faces.new((A[0], B[k], B[j]))
            elif len(B) == 1: f = bm.faces.new((A[j], A[k], B[0]))
            else: f = bm.faces.new((A[j], A[k], B[k], B[j]))
            f.material_index = band[i]
    if cap_start and len(rows[0]) > 1: bm.faces.new(list(reversed(rows[0]))).material_index = band[0]
    if cap_end and len(rows[-1]) > 1: bm.faces.new(rows[-1]).material_index = band[-1]
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); o.location = loc
    _link(o, parent)
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    if sharp is not None: me.set_sharp_from_angle(angle=math.radians(sharp))
    return o

def lathe(name, profile, mats, loc=(0, 0, 0), verts=24, band=None, parent=None, sharp=50, cap_start=True, cap_end=True):
    """Round part spun about local Z from profile [(radius, z), ...] listed bottom to top (radius 0 = pole)."""
    return tube(name, [((0, 0, z), r, (0, 0, 1)) for r, z in profile], mats, verts, band, loc, parent, sharp, cap_start, cap_end)

def chip(name, s, loc, m, depth, rz=0.0, cut=0.16, parent=None):
    """Low-poly rounded triangle (apex up, circumradius s) extruded depth along Y, rotated rz about Z: the Snowcap
    peak as 20 tris (the 3-vert bevelled cyl costs ~100)."""
    tri = [Vector((0, 0, s)), Vector((-0.866 * s, 0, -0.5 * s)), Vector((0.866 * s, 0, -0.5 * s))]
    pts = []
    for i, c in enumerate(tri):
        a, b = tri[i - 1], tri[(i + 1) % 3]
        pts += [c + (a - c) * cut, c + (b - c) * cut]
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    fr = [bm.verts.new(p + Vector((0, -depth / 2, 0))) for p in pts]
    bk = [bm.verts.new(p + Vector((0, depth / 2, 0))) for p in pts]
    bm.faces.new(fr); bm.faces.new(list(reversed(bk)))
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n; bm.faces.new((fr[j], fr[i], bk[i], bk[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); o.location = loc; o.rotation_euler = (0, 0, math.radians(rz))
    _link(o, parent); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(50))
    return o

def capsule(name, r, length, loc=(0, 0, 0), m=None, rot=(0, 0, 0), parent=None, scale=(1, 1, 1), segs=20, rings=14):
    """Capsule along local Z, total length = length."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    half = max(0, length / 2 - r)
    for v in bm.verts: v.co.z += half if v.co.z > 0 else -half
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); o.location = loc; o.scale = scale
    o.rotation_euler = Euler([math.radians(a) for a in rot])
    _link(o, parent)
    return _finish(o, m or mat("#cccccc"), 0, 0, 0)

def empty(name, loc=(0, 0, 0), parent=None):
    o = bpy.data.objects.new(name, None); o.location = loc
    return _link(o, parent)

def join(objs, name):
    """Apply modifiers and join meshes into one object (keeps materials)."""
    objs = [o for o in objs if o.type == "MESH"]
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    parts = []
    for o in objs:
        ev = o.evaluated_get(dg); me = bpy.data.meshes.new_from_object(ev)
        _freeze_normals(me)  # every part carries custom normals, or bmesh drops the layer for all
        me.transform(o.matrix_world); parts.append(me)
    bm = bmesh.new(); mats = []
    for me in parts:
        remap = []
        for m in me.materials:
            if m not in mats: mats.append(m)
            remap.append(mats.index(m))
        off = len(bm.faces)
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        for f in bm.faces[off:]:
            f.material_index = remap[f.material_index] if remap else 0
    out = bpy.data.meshes.new(name); bm.to_mesh(out); bm.free()
    for m in mats: out.materials.append(m)
    o = bpy.data.objects.new(name, out); bpy.context.collection.objects.link(o)
    for x in objs: bpy.data.objects.remove(x)
    return o

def _freeze_normals(me):
    """Stores the mesh's current shading as custom normals (no-op if it already has them)."""
    if not me.has_custom_normals and len(me.polygons):
        me.normals_split_custom_set([c.vector.copy() for c in me.corner_normals])

def bake(o):
    """Applies o's modifiers into its mesh data (keeps custom normals)."""
    if o.type != "MESH" or not o.modifiers: return o
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); old = o.data
    o.modifiers.clear(); o.data = me
    if old.users == 0: bpy.data.meshes.remove(old)
    return o

def _reduce(o, ratio, src=None):
    """Collapse-decimates o by ratio, then transfers custom normals from src (default: a dense copy of o)
    so the low mesh still shades like the dense one."""
    tmp = None
    if src is None:
        tmp = bpy.data.objects.new(o.name + "_src", o.data.copy()); bpy.context.collection.objects.link(tmp)
        tmp.matrix_world = o.matrix_world.copy(); src = tmp
    d = o.modifiers.new("dec", "DECIMATE"); d.ratio = max(0.01, min(1.0, ratio))
    dt = o.modifiers.new("nrm", "DATA_TRANSFER"); dt.object = src; dt.use_loop_data = True
    dt.data_types_loops = {"CUSTOM_NORMAL"}; dt.loop_mapping = "POLYINTERP_NEAREST"
    dt.use_object_transform = True
    bake(o)
    if tmp is not None:
        me = tmp.data; bpy.data.objects.remove(tmp); bpy.data.meshes.remove(me)
    return o

def budget(o, target):
    """Decimates mesh object o (normals transferred from its dense self) until it has <= target tris."""
    bake(o)
    n = tris([o])
    if n > target: _reduce(o, target / n * 0.98)
    return o

def lod1(root, ratio, suffix="_LOD1"):
    """For every mesh child of root, adds a sibling <name>_LOD1 decimated by ratio (same pivot,
    normals transferred from LOD0). SnowArt.cs builds a LODGroup from the suffix."""
    out = []
    for o in [c for c in root.children if c.type == "MESH" and not c.name.endswith(suffix)]:
        bake(o)
        lo = bpy.data.objects.new(o.name + suffix, o.data.copy()); bpy.context.collection.objects.link(lo)
        lo.parent = o.parent; lo.matrix_world = o.matrix_world.copy()
        _reduce(lo, ratio, src=o); out.append(lo)
    return out

def recenter(o, pivot):
    """Move o's origin to world point pivot without moving the mesh."""
    o.data.transform(Matrix.Translation(-Vector(pivot))); o.location = Vector(pivot)

def tris(objs=None):
    dg = bpy.context.evaluated_depsgraph_get(); n = 0
    for o in (objs or bpy.data.objects):
        if o.type != "MESH": continue
        me = o.evaluated_get(dg).to_mesh(); me.calc_loop_triangles(); n += len(me.loop_triangles)
        o.evaluated_get(dg).to_mesh_clear()
    return n

def _check_materials(name, meshes, fp):
    """Art bible 5: <= 8 materials (12 for FP), no metal in (0.05, 0.25), smooth in [0.1, 0.9]."""
    names = sorted({m.name for o in meshes for m in o.data.materials if m})
    errs = []
    cap = 12 if fp else 8
    if len(names) > cap: errs.append("%d materials (cap %d)" % (len(names), cap))
    for n in names:
        if not n.startswith("SN_"): continue
        for p in n.split("_")[2:]:
            if p.startswith("m") and p[1:].isdigit():
                v = int(p[1:]) / (10 ** (len(p) - 2) if len(p) > 2 else 10)
                if 0.05 < v < 0.25: errs.append("%s metal %.2f is in the forbidden 0.05-0.25 band" % (n, v))
            if p.startswith("s") and p[1:].isdigit():
                v = int(p[1:]) / (10 ** (len(p) - 2) if len(p) > 2 else 10)
                if v > 0.9 or v < 0.1: errs.append("%s smooth %.2f outside 0.1-0.9" % (n, v))
    return names, errs

def export(name, budget=None, lod1_budget=None, cls=None):
    """Exports every object to OUT/name.fbx. Root-level objects get _fwd/_up/_rt marker empties (0.1 m toward
    the model's front -Y, up +Z and right -X) so SnowArt.cs can fix the axis conversion and scale on import and
    detect a mirrored (wrong-handed) import.
    Budget: budget/lod1_budget, else BUDGETS[cls], else the class guessed from the name. Over budget (or over the
    material rules) raises BudgetError before anything is written. Skipped (returns None) when SNOW_ONLY excludes it."""
    if not wanted(name):
        print("skip %s (not in SNOW_ONLY)" % name); return None
    cls = cls or asset_class(name)
    if budget is None and cls: budget, b1 = BUDGETS[cls]; lod1_budget = lod1_budget if lod1_budget is not None else b1
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    lo = [o for o in meshes if o.name.endswith("_LOD1")]
    n0 = tris([o for o in meshes if o not in lo]); n1 = tris(lo) if lo else 0
    mats, errs = _check_materials(name, meshes, cls == "fp" or name.startswith("FP_"))
    for o in meshes:
        if o.matrix_world.determinant() < 0:
            errs.append("%s has a negative-scale (mirrored) transform; it would import inside out" % o.name)
    if budget is not None and n0 > budget: errs.append("LOD0 %d tris > budget %d" % (n0, budget))
    if lod1_budget is not None and lo and n1 > lod1_budget: errs.append("LOD1 %d tris > budget %d" % (n1, lod1_budget))
    print("%-24s LOD0 %6d / %s  LOD1 %5d / %s  mats %d  %s" % (name, n0, budget if budget is not None else "-", n1,
          lod1_budget if (lo and lod1_budget is not None) else "-", len(mats), "FAIL" if errs else "ok"))
    if errs:
        raise BudgetError("export %s refused: %s" % (name, "; ".join(errs)))
    os.makedirs(OUT, exist_ok=True)
    for r in [o for o in bpy.data.objects if o.parent is None and o.type in ("EMPTY", "MESH")]:
        for mk, d in (("_fwd", (0, -0.1, 0)), ("_up", (0, 0, 0.1)), ("_rt", (-0.1, 0, 0))):
            empty(mk, d, r).location = r.matrix_world.inverted() @ (r.matrix_world.translation + Vector(d))
    p = os.path.join(OUT, name + ".fbx")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=p, use_selection=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False, object_types={"MESH", "EMPTY"})
    print("exported %s" % p)
    return p

def write_meta(name):
    """Writes OUT/name.fbx.meta with a guid derived from its repo path (stable wherever SNOW_OUT points), only when
    no .meta exists yet, so Unity's own import settings in an existing .meta are kept. Skipped like export()."""
    if not wanted(name): return None
    p = os.path.join(OUT, name + ".fbx.meta")
    if os.path.exists(p): return p
    g = hashlib.md5(("snow:%s/%s.fbx" % (ART_REL, name)).encode()).hexdigest()
    with open(p, "w") as f: f.write("fileFormatVersion: 2\nguid: %s\n" % g)
    return p

def render(path, cam_loc, target=(0, 0, 0), lens=50, size=(900, 700), samples=24, bg="#9fc4e8"):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"; sc.cycles.samples = samples; sc.cycles.device = "CPU"
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = size; sc.render.film_transparent = False
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    h = bg.lstrip("#"); c = tuple((int(h[i:i+2], 16) / 255) ** 2.2 for i in (0, 2, 4))
    w.node_tree.nodes["Background"].inputs[0].default_value = c + (1,)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    cd = bpy.data.cameras.new("cam"); cd.lens = lens; cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam); cam.location = cam_loc
    d = Vector(target) - Vector(cam_loc); cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler(); sc.camera = cam
    ld = bpy.data.lights.new("sun", "SUN"); ld.energy = 4.0; ld.angle = 0.15
    lo = bpy.data.objects.new("sun", ld); sc.collection.objects.link(lo); lo.rotation_euler = (math.radians(45), math.radians(15), math.radians(-40))
    rd = bpy.data.lights.new("rim", "SUN"); rd.energy = 2.0; rd.color = (0.75, 0.85, 1.0)
    ro = bpy.data.objects.new("rim", rd); sc.collection.objects.link(ro); ro.rotation_euler = (math.radians(-60), math.radians(0), math.radians(160))
    sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Punchy"
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)
    for o in (cam, lo, ro): bpy.data.objects.remove(o)

def blob(name, elems, m, res=0.006, thresh=0.6, parent=None, keep=0.2, target_tris=None, voxel=None):
    """Organic merged shape from metaball elements -> mesh. elems: list of
    ("ball", (x,y,z), r) or  [r = surface radius] ("capsule", (x,y,z), r, length, (rx,ry,rz)) or ("ellipsoid", (x,y,z), r, (sx,sy,sz), (rx,ry,rz))."""
    mb = bpy.data.metaballs.new(name + "_mb"); mb.resolution = res; mb.render_resolution = res; mb.threshold = thresh
    for e in elems:
        el = mb.elements.new(); el.co = e[1]; el.radius = e[2] * 1.82  # surface radius -> influence radius
        if e[0] == "capsule":
            el.type = "CAPSULE"; el.size_x = e[3] / 2
            el.rotation = Euler([math.radians(a) for a in e[4]]).to_quaternion()
        elif e[0] == "ellipsoid":
            el.type = "ELLIPSOID"; el.size_x, el.size_y, el.size_z = e[3]
            el.rotation = Euler([math.radians(a) for a in e[4]]).to_quaternion()
        else:
            el.type = "BALL"
    o = bpy.data.objects.new(name + "_mbo", mb); bpy.context.collection.objects.link(o)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    bpy.data.objects.remove(o); bpy.data.metaballs.remove(mb)
    me.materials.clear(); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    out = bpy.data.objects.new(name, me); _link(out, parent)
    if keep >= 1 and target_tris is None: return out
    # Metaball output is dense and full of slivers: voxel-remesh it to even topology, decimate that to the
    # budget (target_tris, else keep x the remeshed count), then transfer the dense blob's normals so shading
    # stays smooth (art bible 6).
    dense = bpy.data.objects.new(name + "_dense", me.copy()); bpy.context.collection.objects.link(dense)
    rm = out.modifiers.new("remesh", "REMESH"); rm.mode = "VOXEL"; rm.voxel_size = voxel or res
    rm.use_smooth_shade = True
    bake(out)
    n = tris([out]); target = target_tris if target_tris else int(n * keep)
    _reduce(out, target / max(1, n), src=dense)
    for p in out.data.polygons: p.use_smooth = True
    dm = dense.data; bpy.data.objects.remove(dense); bpy.data.meshes.remove(dm)
    return out

def slot(role):
    """A recolorable material: SnowArt.cs swaps SNX_<role> for the look's colour (shirt, pants, skin, hat, hair,
    sleeve, cuff, product). The preview colour here is only for Blender renders."""
    preview = {"shirt": "#ff7f6e", "pants": "#3a4256", "skin": "#f2c49b", "hat": "#e04848", "hair": "#2a1d14", "accent": "#ffd34d",
               "sleeve": "#e0802b", "cuff": "#b85f18", "product": "#f4a259"}
    m = bpy.data.materials.get("SNX_" + role)
    if m: return m
    base = mat(preview.get(role, "#cccccc"))
    m = base.copy(); m.name = "SNX_" + role
    return m

def mirror_x_all():
    """Mirror the whole scene across X (for models designed with their right side on +X; Blender's -X is
    the model's right when it faces -Y). Each local transform T*R*S becomes M*T*R*S*M with M = scale(-1,1,1):
    location.x and the Y/Z Euler angles flip sign, mesh data is mirrored and its winding restored."""
    for o in bpy.data.objects:
        o.location.x = -o.location.x
        e = o.rotation_euler; o.rotation_euler = Euler((e.x, -e.y, -e.z), e.order)
        if o.type == "MESH":
            o.data.transform(Matrix.Scale(-1, 4, (1, 0, 0)))
            o.data.flip_normals()
