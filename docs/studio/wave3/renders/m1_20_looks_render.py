# Preview of M1-20 part 2 looks, built from the shipped FBX files with the numbers Person.cs / SnowArt.cs use.
import bpy, sys, math, os
sys.path.insert(0, "C:/Dev/snow/Tools/Blender")
import snowkit as sk
from mathutils import Vector
A = "C:/Dev/snow/Assets/SNOW/Resources/Art/"
OUT = "C:/Dev/snow/docs/studio/wave3/renders/"
R = math.radians

def lin(h):
    h = h.lstrip("#"); c = [int(h[i:i+2], 16) / 255 for i in (0, 2, 4)]
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c) + (1,)

def flat(hexc, rough=0.7, metal=0.0, name="m"):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = lin(hexc)
    b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    return m

def imp(name):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=A + name + ".fbx")
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.name.startswith(("_fwd", "_up", "_rt")): o.hide_render = True
    return new

def grp(objs, loc, rz=0):
    g = bpy.data.objects.new("grp", None); bpy.context.collection.objects.link(g)
    for o in objs:
        if o.parent is None: o.parent = g
    g.location = loc; g.rotation_euler = (0, 0, R(rz)); return g

def recolor(objs, colors):
    for o in objs:
        if o.type != "MESH": continue
        for i, m in enumerate(o.data.materials):
            if m is None: continue
            n = m.name
            role = n.split("SNX_")[1].split(".")[0] if "SNX_" in n else ("sleeve" if "e0802b" in n else "cuff" if "b85f18" in n else None)
            if role and role in colors:
                o.data.materials[i] = flat(colors[role], 0.8 if role != "skin" else 0.7, name="slot_" + role)

def find(objs, nm):
    for o in objs:
        if o.name.split(".")[0] == nm: return o
    return None

def bbox(o):
    ws = [o.matrix_world @ Vector(c) for c in o.bound_box]
    mn = Vector([min(v[i] for v in ws) for i in range(3)]); mx = Vector([max(v[i] for v in ws) for i in range(3)])
    return mn, mx

def person(look, loc):
    """Same composition as Person.MakeArt. Blender: front -Y, Unity x = -Blender x."""
    body = "Char_Big" if look.get("big") else "Char_Base"
    hat = look.get("hat", "none")
    hair = look.get("hair") or ("#5a3a22" if hat == "bun" else "#2a1d14")
    colors = dict(shirt=look["shirt"], pants=look["pants"], skin=look["skin"], hair=hair,
                  hat=look.get("hatColor") or {"police": "#1f2d50", "wide": "#d9b56a", "beanie": "#3a7bd5"}.get(hat, "#e04848"))
    objs = imp(body); objs += imp("Hat_" + hat)
    bpy.context.view_layer.update()
    for o in objs:
        if o.name.endswith("_LOD1") or ("_LOD1." in o.name): o.hide_render = True
    torso = find(objs, "Torso")
    sh = look.get("shoulders", 1.0)
    if sh != 1.0:
        torso.scale.x *= sh
        for nm, s in (("ArmL", 1), ("ArmR", -1)):
            a = find(objs, nm); ax = 0.42 + (0.06 if look.get("big") else 0)
            a.location.x += s * ax * (sh - 1) * (1 if a.location.x > 0 else -1) * s
    bpy.context.view_layer.update()
    mn, mx = bbox(torso)
    hw = (mx.x - mn.x) / 2; hd = -mn.y; cy = (mn.z + mx.z) / 2
    if look.get("backpack") or look.get("badge"):
        gear = imp("Char_Gear"); bpy.context.view_layer.update()
        for o in gear:
            n = o.name.split(".")[0]
            if o.type != "MESH": continue
            if n == "Badge" and look.get("badge"):
                o.location = o.parent.matrix_world.inverted() @ Vector((0.17 * sh, -(0.27 + (0.04 if look.get("big") else 0)), 1.22)) if o.parent else (0.17 * sh, -(0.27 + (0.04 if look.get("big") else 0)), 1.22)
            elif n == "Backpack" and look.get("backpack"): pass
            else: o.hide_render = True
        objs += gear
    extras = []
    if look.get("holster"):
        extras.append(sk.box("holster", (0.1, 0.12, 0.2), (-(hw - 0.04), 0.04, 0.8), flat("#22252b", 0.6, 0.4), bevel=0.03, segs=2))
    if look.get("apron"):
        extras.append(sk.box("apron", (hw * 1.12, 0.07, 0.8), (0, -(hd - 0.025), 1.0), flat("#6b4a33", 0.8), bevel=0.034, segs=3))
    recolor(objs, colors)
    return grp(objs + extras, loc, look.get("rz", 0))

CAST = [
    ("Dex",    dict(shirt="#9b7bff", pants="#2b2b30", hat="cap", hatColor="#ffffff", skin="#8a5a3a", backpack=True, rz=-25)),
    ("Jo",     dict(shirt="#ffd34d", pants="#4f6d8f", hat="beanie", hatColor="#3a7bd5", skin="#d9a074")),
    ("Brenda", dict(shirt="#ff7f6e", pants="#3a4256", hat="bun", hair="#5a3a22", skin="#f2c49b")),
    ("Walt",   dict(shirt="#b7a58a", pants="#6b5a45", hat="beanie", hatColor="#8a4b2a", hair="#d9d9d9", skin="#ffe0c2")),
    ("Lefty",  dict(shirt="#ffffff", pants="#6b5a45", hat="beanie", hatColor="#e04848", skin="#5e3b26", big=True, apron=True)),
    ("Pike",   dict(shirt="#2d3e6b", pants="#1f2d50", hat="police", hatColor="#1f2d50", skin="#ffe0c2", big=True, badge=True, holster=True)),
    ("Cop",    dict(shirt="#2d3e6b", pants="#1f2d50", hat="police", hatColor="#1f2d50", skin="#f2c49b", badge=True, holster=True, shoulders=1.08, rz=25)),
]
OUTFITS = [
    ("starter_jacket", dict(shirt="#f4a259", pants="#4f6d8f", hat="none", skin="#d9a074"), ("#e0802b", "#b85f18")),
    ("beach_tee",      dict(shirt="#5ee6a0", pants="#c9b38a", hat="cap", hatColor="#ffffff", skin="#d9a074"), ("#3fae8c", "#2b8a6d")),
    ("night_hoodie",   dict(shirt="#c79bff", pants="#2b2b30", hat="beanie", hatColor="#e04848", skin="#d9a074"), ("#7a4fd6", "#5a36a8")),
]

def ground(size=40, hexc="#e9e4d8"):
    bpy.ops.mesh.primitive_plane_add(size=size); g = bpy.context.active_object; g.data.materials.append(flat(hexc, 0.9))

def cast():
    sk.reset(); ground()
    for i, (nm, lk) in enumerate(CAST): person(lk, ((i - 3) * 1.45, 0, 0))
    sk.render(OUT + "m1_20_cast.png", (0, -10.5, 2.6), (0, 0, 1.15), lens=34, size=(1400, 620), samples=32)
    sk.render(OUT + "m1_20_cast_far.png", (0, -40, 6), (0, 0, 1.1), lens=50, size=(1400, 500), samples=16)

def outfits():
    sk.reset(); ground()
    for i, (nm, lk, _) in enumerate(OUTFITS): person(lk, ((i - 1) * 1.6, 0, 0))
    sk.render(OUT + "m1_20_outfits_3p.png", (0, -6.5, 2.2), (0, 0, 1.1), lens=35, size=(900, 650), samples=32)
    sk.reset()
    for i, (nm, lk, (sl, cf)) in enumerate(OUTFITS):
        objs = imp("FP_Fists"); recolor(objs, dict(sleeve=sl, cuff=cf)); grp(objs, ((i - 1) * 0.75, 0, 0))
    sk.render(OUT + "m1_20_outfits_fp.png", (0, -1.25, 0.55), (0, 0.15, 0.0), lens=30, size=(1200, 500), samples=32)

def lefty():
    sk.reset(); ground(30, "#4a4f5e")
    wall = flat("#ddc6ff", 0.7); plinth = flat("#b7a0d9", 0.7)
    # arcade back wall face 1.5 m behind the threshold (+Y = into the building), plinth 0.15 proud, 0.9 tall
    sk.box("arcwall", (14, 2, 7), (0, 1.5 + 1, 3.5), wall, bevel=0.3)
    sk.box("plinth", (14.3, 0.3, 0.9), (0, 1.5 + 0.0, 0.45), plinth, bevel=0.1)
    for x in (-1.4, 2.0):   # two of the arcade's back windows (Blender x; Unity mirrors them)
        sk.box("win", (2.1, 0.3, 1.7), (x, 1.5 - 0.05, 2.4), flat("#9fd4ff", 0.1), bevel=0.04)
    objs = imp("Int_LeftyDoor"); bpy.context.view_layer.update()
    room = find(objs, "Room"); lamp = find(objs, "Lamp"); door = find(objs, "Door")
    # squash the room toward the threshold (Blender +Y is into the room), move the lamp, hide the door (open state)
    nook = bpy.data.objects.new("nook", None); bpy.context.collection.objects.link(nook)
    mw = room.matrix_world.copy(); room.parent = nook; room.matrix_world = mw
    nook.scale = (1, 0.3, 1)
    lamp.matrix_world.translation += Vector((0, -0.55, 0.25))
    door.hide_render = True
    c = imp("Prop_LeftyCounter"); [setattr(o, "hide_render", True) for o in c if "_LOD1" in o.name]; grp(c, (0, -0.42, 0))
    p = person(CAST[4][1], (0, 0.3, 0))
    pl = bpy.data.lights.new("lamp", "POINT"); pl.energy = 60; pl.color = (1.0, 0.95, 0.84)
    lo = bpy.data.objects.new("lamp", pl); bpy.context.collection.objects.link(lo); lo.location = (0, 0.65, 2.6)
    sk.render(OUT + "m1_20_lefty_door.png", (1.6, -5.2, 1.9), (0, 0.3, 1.4), lens=30, size=(1000, 760), samples=32)
    sk.render(OUT + "m1_20_lefty_side.png", (-6.5, -3.0, 2.6), (0, 0.2, 1.3), lens=30, size=(1000, 700), samples=24)
    door.hide_render = False; p.hide_render = True
    for o in p.children_recursive: o.hide_render = True
    sk.render(OUT + "m1_20_lefty_closed.png", (1.6, -5.2, 1.9), (0, 0.3, 1.4), lens=30, size=(1000, 760), samples=24)

def motel():
    sk.reset()
    objs = imp("Int_MotelRoom"); bpy.context.view_layer.update()
    def at(nm, spot, rz):
        s = find(objs, spot); bpy.context.view_layer.update()
        o = imp(nm); [setattr(x, "hide_render", True) for x in o if "_LOD1" in x.name]
        return grp(o, s.matrix_world.translation.copy(), rz), o
    bed, bo = at("Prop_MotelBed", "BedSpot", 0); at("Prop_Nightstand", "NightstandSpot", 0)
    at("Prop_PackBench", "BenchSpot", 0); at("Prop_Wardrobe", "WardrobeSpot", 90)
    bpy.context.view_layer.update()
    cs = find(bo, "CardSpot"); c = imp("Prop_FuneralCard"); grp(c, cs.matrix_world.translation.copy(), -20)
    pl = bpy.data.lights.new("dome", "POINT"); pl.energy = 400; pl.color = (1.0, 0.95, 0.84)
    lo = bpy.data.objects.new("dome", pl); bpy.context.collection.objects.link(lo); lo.location = (1.3, 2.0, 2.6)
    sp = find(objs, "Spawn"); bpy.context.view_layer.update(); s = sp.matrix_world.translation
    sk.render(OUT + "m1_20_room7_spawn.png", (s.x, s.y, 1.6), (s.x + 0.9, s.y + 2.0, 1.0), lens=20, size=(1000, 640), samples=32)

which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["cast", "outfits", "lefty", "motel"]
for w in which: globals()[w]()
