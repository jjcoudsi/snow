# SNOW people: one jointed body (Char_Base) plus hats and gear, all recolourable through SNX_ slots.
# Pivots match Person.cs (Unity coords): legs at (+-0.16, 0.8, 0), arms at (+-0.42, 1.3, 0), head at (0, 1.85, 0).
# The model faces Blender -Y with up +Z, so its LEFT is +X and its right is -X: built that way directly, so
# no mirror_x_all() here (that is only for models designed right-on-+X, like the pistol).
# Budgets (art bible 6): body LOD0 <= 7000 tris, LOD1 ~3000; hat 1200 / 500; gear 1000 / 400. Every FBX
# carries <Part> and <Part>_LOD1 siblings with the same pivot; SnowArt.cs builds the LODGroup.
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import bpy, mathutils

BODY_LOD0, BODY_LOD1 = 7000, 3000
HAT_LOD0, HAT_LOD1 = 1200, 500
GEAR_LOD0, GEAR_LOD1 = 1000, 400
# per-part LOD0 share of BODY_LOD0 (head carries the face detail)
PART_BUDGET = {"Torso": 1500, "Head": 2500, "LegL": 750, "LegR": 750, "ArmL": 700, "ArmR": 700}

def surface_y(o, x, z, start=-1.0):
    """Y where a ray from the front (-Y) along +Y first hits mesh object o at (x, z)."""
    bpy.context.view_layer.update()
    hit, loc, *_ = o.ray_cast(mathutils.Vector((x, start, z)), mathutils.Vector((0, 1, 0)))
    return loc.y if hit else None

def seg(p0, p1, r):
    d = mathutils.Vector(p1) - mathutils.Vector(p0)
    q = mathutils.Vector((1, 0, 0)).rotation_difference(d.normalized()).to_euler()
    return ("capsule", tuple((mathutils.Vector(p0) + mathutils.Vector(p1)) / 2), r, d.length, tuple(math.degrees(a) for a in q))

def build_base(big=False):
    shirt, pants, skin, hair = slot("shirt"), slot("pants"), slot("skin"), slot("hair")
    shoe = mat("#2b2b30", smooth=0.3); sole = mat("#f1ece0", smooth=0.2); lace = mat("#f1ece0")
    white = mat("#ffffff", smooth=0.8); ink = mat("#16161a", smooth=0.9); lip = mat("#8a3a3a", smooth=0.4)
    belt = mat("#3a2a1e", smooth=0.4); buckle = mat("#d9b44a", metal=0.9, smooth=0.6)
    root = empty("Char_Base")
    w = 1.18 if big else 1.0   # big guys are wider
    # ---- torso (organic) ----
    T = [("ellipsoid", (0, 0, 1.12), 0.2, (1.55 * w, 1.15 * w, 1.5), (0, 0, 0)),     # chest
         ("ellipsoid", (0, -0.02 * w, 0.92), 0.2, (1.45 * w, 1.2 * w, 1.0), (0, 0, 0)),  # belly
         ("ball", (0.3 * w, 0, 1.3), 0.08), ("ball", (-0.3 * w, 0, 1.3), 0.08),          # shoulders (<= sleeve ball)
         seg((0, 0, 1.3), (0, 0, 1.5), 0.085)]                                              # neck
    torso = blob("torso_blob", T, shirt, res=0.012, parent=root, target_tris=800)
    # collar + belt + shirt buttons
    bpy.ops.mesh.primitive_torus_add(major_radius=0.1, minor_radius=0.042, major_segments=24, minor_segments=8, location=(0, 0, 1.5))
    col = bpy.context.active_object; col.name = "collar"; col.data.materials.append(shirt); col.parent = root
    for p in col.data.polygons: p.use_smooth = True
    bpy.ops.mesh.primitive_torus_add(major_radius=0.29 * w, minor_radius=0.04, major_segments=32, minor_segments=6, location=(0, -0.01, 0.8))
    bl = bpy.context.active_object; bl.name = "belt"; bl.scale = (1, 0.8, 0.9); bl.data.materials.append(belt); bl.parent = root
    for p in bl.data.polygons: p.use_smooth = True
    box("buckle", (0.1, 0.03, 0.07), (0, -0.25 * w, 0.8), buckle, bevel=0.012, parent=root)
    for k in range(3):  # 0.028 buttons sunk 0.008 into the shirt (half-depth 0.014 after the y squash)
        bz = 1.0 + k * 0.13; sy = surface_y(torso, 0, bz)
        sphere("button", 0.028, (0, (sy if sy is not None else -0.24 * w) - 0.014 + 0.008, bz), white, scale=(1, 0.5, 1), parent=root)
    body_parts = [o for o in root.children]
    tj = join([torso] + [o for o in body_parts if o is not torso], "Torso"); tj.parent = root
    # ---- legs ----
    for side, name in ((1, "LegL"), (-1, "LegR")):
        pv = (side * 0.16 * w, 0, 0.8)
        lg = []
        lg.append(blob("leg", [seg((pv[0], 0, 0.78), (pv[0] + side * 0.01, 0, 0.42), 0.12), seg((pv[0] + side * 0.01, 0, 0.42), (pv[0], 0.0, 0.16), 0.105),
                               ("ball", (pv[0], 0, 0.75), 0.14)], pants, res=0.012, target_tris=350))
        cyl("cuff", 0.115, 0.06, (pv[0], 0, 0.15), pants, verts=24, bevel=0.02)
        lg.append(bpy.data.objects["cuff"])
        # chunky sneaker
        lg.append(blob("shoe", [("ellipsoid", (pv[0], -0.06, 0.08), 0.1, (1.05, 1.9, 0.75), (0, 0, 0)),
                                 ("ellipsoid", (pv[0], 0.04, 0.12), 0.09, (1.0, 1.0, 1.0), (0, 0, 0))], shoe, res=0.01, target_tris=250))
        lg.append(box("sole", (0.2, 0.36, 0.05), (pv[0], -0.06, 0.025), sole, bevel=0.022))
        for k in range(3): lg.append(box("lace", (0.09, 0.015, 0.012), (pv[0], -0.12 + k * 0.045, 0.155 - k * 0.012), lace, bevel=0.005, rot=(-25, 0, 0)))
        L = join(lg, name); recenter(L, pv); L.parent = root
    # ---- arms (hanging down) with mitten hands ----
    for side, name in ((1, "ArmL"), (-1, "ArmR")):
        ax = side * (0.42 + (0.06 if big else 0))
        pv = (ax, 0, 1.3)
        a = []
        a.append(blob("sleeve", [("ball", (ax, 0, 1.3), 0.115), seg((ax, 0, 1.3), (ax + side * 0.03, 0, 1.0), 0.1)], shirt, res=0.012, target_tris=260))
        a.append(blob("forearm", [seg((ax + side * 0.03, 0, 1.02), (ax + side * 0.03, -0.02, 0.8), 0.085)], skin, res=0.01, target_tris=120))
        H = [("ellipsoid", (ax + side * 0.03, -0.02, 0.71), 0.095, (0.8, 1.15, 1.2), (0, 0, 0))]
        for k in range(3): H.append(seg((ax + side * 0.03, -0.06 + k * 0.035, 0.68), (ax + side * 0.015, -0.07 + k * 0.035, 0.6), 0.032))
        H.append(seg((ax + side * 0.01, -0.08, 0.72), (ax - side * 0.005, -0.1, 0.66), 0.034))   # thumb
        a.append(blob("hand", H, skin, res=0.008, target_tris=320))
        A = join(a, name); recenter(A, pv); A.parent = root
    # ---- head ----
    hp = (0, 0, 1.85)
    h = []
    h.append(blob("skull", [("ellipsoid", (0, 0, 1.86), 0.33, (1.0, 0.95, 1.0), (0, 0, 0)),
                            ("ellipsoid", (0, -0.08, 1.72), 0.26, (1.0, 0.9, 0.8), (0, 0, 0))], skin, res=0.012, target_tris=900))   # cheeks/jaw
    for sx in (-1, 1):
        h.append(sphere("ear", 0.075, (sx * 0.35, 0.02, 1.84), skin, scale=(0.5, 1, 1.25)))
        e = (sx * 0.12, -0.29, 1.9)
        h.append(sphere("eye", 0.088, e, white, scale=(1, 0.65, 1.15)))
        # pupil r 0.05 pushed 0.06 forward; its front sits at e.y - 0.085, the glint (30% of pupil) just proud of it
        h.append(sphere("pupil", 0.05, (e[0] - sx * 0.006, e[1] - 0.06, e[2] - 0.01), ink, scale=(1, 0.5, 1.15)))
        h.append(sphere("glint", 0.015, (e[0] + sx * 0.012, e[1] - 0.08, e[2] + 0.025), white))
        h.append(capsule("brow", 0.022, 0.13, (sx * 0.13, -0.272, 2.0), hair, rot=(0, 90, -sx * 12)))
    h.append(blob("nose", [("ellipsoid", (0, -0.34, 1.79), 0.06, (0.9, 0.9, 1.0), (0, 0, 0))], skin, res=0.006, target_tris=160))
    h.append(capsule("mouth", 0.03, 0.17, (0, -0.338, 1.665), lip, rot=(0, 90, 0), scale=(1, 0.8, 1)))
    for sx in (-1, 1): h.append(sphere("dimple", 0.024, (sx * 0.09, -0.325, 1.685), lip))
    H = join(h, "Head"); recenter(H, hp); H.parent = root
    for o in list(root.children): budget(o, PART_BUDGET.get(o.name, 1000))
    return root

def set_slot(role, hexc):
    """Preview-only recolour of an SNX_ slot (SnowArt.cs does the real swap at runtime)."""
    h = hexc.lstrip("#"); c = tuple(int(h[i:i+2], 16) / 255 for i in (0, 2, 4))
    lin = tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c)
    m = slot(role); m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = lin + (1,)
    m.diffuse_color = lin + (1,)

def hat(name, kind, fresh=True):
    if fresh: reset()
    r = empty(name)
    hc = slot("hat"); hair = slot("hair"); gold = mat("#ffd34d", metal=0.8, smooth=0.6); white = mat("#ffffff"); black = mat("#111114", smooth=0.9)
    parts = []
    z = 1.85
    if kind == "cap":
        parts.append(blob("dome", [("ellipsoid", (0, 0.02, z + 0.12), 0.33, (1.05, 1.05, 0.75), (0, 0, 0))], hc, res=0.012))
        parts.append(box("brim", (0.36, 0.26, 0.03), (0, -0.33, z + 0.12), hc, bevel=0.014, rot=(-8, 0, 0)))
        parts.append(sphere("button", 0.03, (0, 0.02, z + 0.38), hc))
    elif kind == "police":
        parts.append(cyl("crown", 0.36, 0.2, (0, 0.02, z + 0.3), hc, verts=40, bevel=0.03, r2=0.4))
        parts.append(cyl("band", 0.345, 0.07, (0, 0.02, z + 0.22), black, verts=40, bevel=0.01))
        parts.append(box("visor", (0.38, 0.2, 0.025), (0, -0.33, z + 0.17), black, bevel=0.012, rot=(-12, 0, 0)))
        parts.append(blob("badge", [("ellipsoid", (0, -0.36, z + 0.3), 0.055, (1, 0.3, 1.2), (0, 0, 0))], gold, res=0.005))
    elif kind == "beanie":
        parts.append(blob("dome", [("ellipsoid", (0, 0.0, z + 0.15), 0.34, (1.05, 1.05, 0.95), (0, 0, 0))], hc, res=0.012))
        bpy.ops.mesh.primitive_torus_add(major_radius=0.33, minor_radius=0.05, major_segments=40, minor_segments=10, location=(0, 0, z + 0.07))
        t = bpy.context.active_object; t.data.materials.append(hc); parts.append(t)
        parts.append(blob("pompom", [("ball", (0, 0, z + 0.5), 0.1)] + [("ball", (0.05 * math.cos(a), 0.05 * math.sin(a), z + 0.5 + 0.03 * math.sin(a * 2)), 0.06) for a in [i * 1.05 for i in range(6)]], white, res=0.008))
    elif kind == "wide":
        parts.append(cyl("brim", 0.75, 0.05, (0, 0, z + 0.2), hc, verts=48, bevel=0.022))
        parts.append(blob("crown", [("ellipsoid", (0, 0, z + 0.35), 0.3, (1.05, 1.05, 0.9), (0, 0, 0))], hc, res=0.012))
        parts.append(cyl("band", 0.31, 0.06, (0, 0, z + 0.27), mat("#5a3a22"), verts=40, bevel=0.01))
    elif kind == "bun":
        parts.append(blob("hair", [("ellipsoid", (0, 0.05, z + 0.08), 0.35, (1.06, 1.06, 0.88), (0, 0, 0)), ("ball", (0, 0.24, z + 0.32), 0.16)], hair, res=0.012))
    elif kind == "shades":
        parts.append(blob("hair", [("ellipsoid", (0, 0.04, z + 0.12), 0.35, (1.05, 1.05, 0.7), (0, 0, 0)),
                                   ("ellipsoid", (0, -0.22, z + 0.25), 0.15, (1.6, 0.8, 0.6), (0, 0, 0))], hair, res=0.012))
        for sx in (-1, 1): parts.append(box("lens", (0.19, 0.04, 0.12), (sx * 0.12, -0.36, z + 0.06), black, bevel=0.035))
        parts.append(box("bridge", (0.08, 0.03, 0.025), (0, -0.37, z + 0.09), black, bevel=0.01))
    else:  # default hair: a chunky swoop
        parts.append(blob("hair", [("ellipsoid", (0, 0.05, z + 0.13), 0.35, (1.05, 1.05, 0.72), (0, 0, 0)),
                                   ("ellipsoid", (0.08, -0.2, z + 0.27), 0.16, (1.5, 0.9, 0.6), (0, 0, 20)),
                                   ("ellipsoid", (-0.12, -0.15, z + 0.3), 0.12, (1.2, 0.9, 0.6), (0, 0, -30))], hair, res=0.012))
    j = join(parts, "Hat"); recenter(j, (0, 0, z)); j.parent = r
    budget(j, HAT_LOD0)
    return r

def gear():
    reset(); r = empty("Char_Gear")
    pack = mat("#3d5a80", smooth=0.2); strap = mat("#26384f"); zip_ = mat("#d9d9d9", metal=0.8, smooth=0.6)
    bp = [box("pack", (0.48, 0.28, 0.58), (0, 0.38, 0.95), pack, bevel=0.1, segs=4),
          box("pocket", (0.36, 0.1, 0.24), (0, 0.55, 0.82), pack, bevel=0.05, segs=4),
          box("zip", (0.3, 0.012, 0.012), (0, 0.6, 0.92), zip_, bevel=0.005)]
    for sx in (-1, 1): bp.append(capsule("strap", 0.03, 0.55, (sx * 0.16, 0.0, 1.1), strap, rot=(12, 0, 0), scale=(1.4, 1, 1)))
    B = join(bp, "Backpack"); B.parent = r; budget(B, 600)
    gun = mat("#2b2d33", metal=0.5, smooth=0.5)
    g = [box("gslide", (0.06, 0.26, 0.07), (0, -0.05, 0.05), gun, bevel=0.012), box("ggrip", (0.055, 0.08, 0.15), (0, 0.04, -0.04), gun, bevel=0.015, rot=(-14, 0, 0))]
    G = join(g, "CopGun"); recenter(G, (0, 0.04, 0)); G.parent = r; budget(G, 250)
    badge = blob("Badge", [("ellipsoid", (0, 0, 0), 0.06, (1, 0.35, 1.2), (0, 0, 0))] + [("ball", (0.055 * math.cos(a), 0, 0.055 * math.sin(a)), 0.025) for a in [i * 1.2566 + 0.31 for i in range(5)]], mat("#ffd34d", metal=0.85, smooth=0.6), res=0.004, parent=r, target_tris=150)
    return r

def add_lod1(root, lod1_total):
    """Adds <Part>_LOD1 siblings sized so all of root's LOD1 parts total ~lod1_total tris."""
    n = tris([o for o in root.children if o.type == "MESH"])
    lod1(root, min(1.0, lod1_total / max(1, n)))

POLICE = {"shirt": "#2d3e6b", "pants": "#1f2d50", "hat": "#1f2d50", "skin": "#d9a074", "hair": "#2a1d14"}
CIVILIAN = {"shirt": "#ffd34d", "pants": "#4f6d8f", "hat": "#5ec2ff", "skin": "#f2c49b", "hair": "#a86b3c"}

def preview(path, hat_kind, look, big=False):
    """Renders the body wearing a hat in one look (3/4 front) to check proportions and silhouette."""
    reset(); build_base(big); hat("Hat_preview", hat_kind, fresh=False)
    for role, hx in look.items(): set_slot(role, hx)
    render(path, (2.2, -4.4, 1.8), (0, 0, 1.1), lens=50)

if __name__ == "__main__":
    prev = os.path.join(ROOT, "Tools", "Blender", "previews"); os.makedirs(prev, exist_ok=True)
    if os.environ.get("SNOW_RENDER"):
        preview(os.path.join(prev, "char_base.png"), "police", POLICE)      # cop look: Hat_police
        preview(os.path.join(prev, "char_civilian.png"), "cap", CIVILIAN)   # civilian look: Hat_cap
    for big in (False, True):
        reset(); root = build_base(big); add_lod1(root, BODY_LOD1)
        export("Char_Big" if big else "Char_Base")
    for name, kind in (("Hat_cap", "cap"), ("Hat_police", "police"), ("Hat_beanie", "beanie"), ("Hat_wide", "wide"), ("Hat_bun", "bun"), ("Hat_shades", "shades"), ("Hat_none", "none")):
        r = hat(name, kind); add_lod1(r, HAT_LOD1); export(name)
    r = gear(); add_lod1(r, GEAR_LOD1); export("Char_Gear")
