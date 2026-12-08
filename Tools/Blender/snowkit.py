# SNOW Blender kit: helpers for building chunky stylized models from script.
# Run any model script with:  python3 <script>.py   (needs `pip install bpy`)
# or from Blender:  blender -b -P <script>.py
# Conventions: meters, the model's front faces Blender -Y, up is +Z. FBX export
# uses Forward -Z / Up Y with transforms applied, so it lands facing +Z in Unity.
# Materials are named SN_<hex>[_m<metal>][_s<smooth>][_e] and SnowArt.cs rebuilds
# them as URP Lit materials at runtime from the name.
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix, Euler

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "SNOW", "Resources", "Art")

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

def sphere(name, r, loc=(0, 0, 0), m=None, scale=(1, 1, 1), parent=None, segs=24, rings=14):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); o.location = loc; o.scale = scale
    _link(o, parent)
    return _finish(o, m or mat("#cccccc"), 0, 0, 0)

def capsule(name, r, length, loc=(0, 0, 0), m=None, rot=(0, 0, 0), parent=None, scale=(1, 1, 1)):
    """Capsule along local Z, total length = length."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=14, radius=r)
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
    dg = bpy.context.evaluated_depsgraph_get()
    parts = []
    for o in objs:
        ev = o.evaluated_get(dg); me = bpy.data.meshes.new_from_object(ev)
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

def export(name):
    """Exports every object. Root-level objects get _fwd/_up marker empties so SnowArt.cs can
    verify and fix the axis conversion and scale on import."""
    os.makedirs(OUT, exist_ok=True)
    for r in [o for o in bpy.data.objects if o.parent is None and o.type in ("EMPTY", "MESH")]:
        empty("_fwd", (0, -0.1, 0), r).location = r.matrix_world.inverted() @ (r.matrix_world.translation + Vector((0, -0.1, 0)))
        empty("_up", (0, 0, 0.1), r).location = r.matrix_world.inverted() @ (r.matrix_world.translation + Vector((0, 0, 0.1)))
    p = os.path.join(OUT, name + ".fbx")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=p, use_selection=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False, object_types={"MESH", "EMPTY"})
    print("exported", p, "tris", tris())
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

def blob(name, elems, m, res=0.006, thresh=0.6, parent=None, keep=0.2):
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
    bpy.data.objects.remove(o)
    out = bpy.data.objects.new(name, me); _link(out, parent)
    me.materials.clear(); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    if keep < 1:  # metaballs are very dense; collapse to a game budget, shading stays smooth
        md = out.modifiers.new("dec", "DECIMATE"); md.ratio = keep
    return out

def slot(role):
    """A recolorable material: SnowArt.cs swaps SNX_<role> for the look's colour (shirt, pants, skin, hat, hair)."""
    preview = {"shirt": "#ff7f6e", "pants": "#3a4256", "skin": "#f2c49b", "hat": "#e04848", "hair": "#2a1d14", "accent": "#ffd34d"}
    m = bpy.data.materials.get("SNX_" + role)
    if m: return m
    base = mat(preview.get(role, "#cccccc"))
    m = base.copy(); m.name = "SNX_" + role
    return m

def mirror_x_all():
    """Mirror the whole scene across X. Blender's -X is the model's right (front faces -Y)."""
    for o in bpy.data.objects:
        if o.parent is None:
            o.location.x = -o.location.x
        else:
            o.location.x = -o.location.x
        if o.type == "MESH":
            o.data.transform(Matrix.Scale(-1, 4, (1, 0, 0)))
            o.data.flip_normals()
