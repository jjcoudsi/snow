# SNOW street props. Exports one FBX per prop to Art/Prop_*.fbx (+ .meta with a deterministic guid).
# Run: python3 props.py   (SNOW_RENDER=1 also renders previews to Tools/Blender/previews/prop_*.png)
# Conventions (docs/art-bible.md): metres, front faces Blender -Y, origin at ground centre, bevel every edge,
# palette hex only, budgets checked with tris() after modifiers. Sizes follow the primitive builders in Town.cs
# (Car, Palm, Lamp, Fountain, BeachHut, VendingMachine, SixPack) so the FBX can be swapped in.
# Children worth knowing:
#   Prop_Car: Body (SNX_shirt = paint, game recolours), WheelFL/FR/RL/RR (origins at hub centres; L = +X)
#   Prop_Palm: Trunk, Crown (origin at the trunk top, for wind sway)
#   Prop_Lamp: Post, Bulb (emissive SN_fff6d0_e)
#   Prop_SixPack[_StreetCut|_BeachPowder]: Carrier, Can0..Can5 (Town.cs order; only the lid face uses SN_d6dde6 =
#     swap to #ff6fa8 for specials; rims are SN_cfd8e0 so they stay silver). Product band + tabs: SNX_product on
#     Prop_SixPack, baked colours on the two variants.
# Run one asset: SNOW_ONLY=Prop_SixPack python props.py   (budgets: art bible 6, enforced by snowkit.export)
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import snowkit as sk
import bpy, bmesh
from mathutils import Vector, Matrix, Euler

PREV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "previews")
R = math.radians

# ---------------------------------------------------------------- helpers
def torus(name, rmaj, rmin, loc, m, maj=32, mnr=8, rot=(0, 0, 0)):
    """Smooth torus in the local XY plane (rims, lips)."""
    me = bpy.data.meshes.new(name); bm = bmesh.new(); v = []
    for i in range(maj):
        a = i / maj * math.tau; row = []
        for j in range(mnr):
            b = j / mnr * math.tau; rr = rmaj + rmin * math.cos(b)
            row.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), rmin * math.sin(b))))
        v.append(row)
    for i in range(maj):
        for j in range(mnr):
            bm.faces.new((v[i][j], v[(i + 1) % maj][j], v[(i + 1) % maj][(j + 1) % mnr], v[i][(j + 1) % mnr]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); o.location = loc; o.rotation_euler = Euler([R(a) for a in rot])
    sk._link(o, None)
    return sk._finish(o, m, 0, 0, 0)

def peak(name, size, loc, m, depth, rz=0.0):
    """Snowcap logo: a rounded triangular mountain, thickness along Y (rz=90 for a side face)."""
    o = cyl(name, size, depth, loc, m, axis="X", verts=3, bevel=depth * 0.45, segs=3)
    o.rotation_euler = Euler((math.pi / 2, 0, R(rz)))  # create_cone puts a vertex on +Y -> tip up
    return o

def logo(prefix, loc, s, m, depth, rz=0.0):
    """Two overlapping peaks = the Snowcap mark (white mountain). loc = centre of the big peak."""
    x, y, z = loc
    d = Vector((math.cos(R(rz)), math.sin(R(rz)), 0))  # sideways along the face
    a = peak(prefix + "_pk1", s, (x - d.x * s * 0.35, y - d.y * s * 0.35, z), m, depth, rz)
    b = peak(prefix + "_pk2", s * 0.68, (x + d.x * s * 0.55, y + d.y * s * 0.55, z - s * 0.16), m, depth * 0.9, rz)
    return [a, b]

def logo_lo(prefix, loc, s, m, depth, rz=0.0):
    """logo() made of chip()s (20 tris a peak instead of ~100): for props on a tight budget."""
    x, y, z = loc
    d = Vector((math.cos(R(rz)), math.sin(R(rz)), 0))
    return [chip(prefix + "_pk1", s, (x - d.x * s * 0.35, y - d.y * s * 0.35, z), m, depth, rz),
            chip(prefix + "_pk2", s * 0.68, (x + d.x * s * 0.55, y + d.y * s * 0.55, z - s * 0.16), m, depth * 0.9, rz)]

def part(name, objs, root, pivot=None):
    o = join(objs, name)
    if pivot is not None: recenter(o, pivot)
    o.parent = root
    return o

def rotated(o, rot):
    o.rotation_euler = Euler([R(a) for a in rot]); return o

# ---------------------------------------------------------------- props
def build_car():
    root = empty("Prop_Car")
    paint = slot("shirt"); glass = mat("#8fdcff", smooth=0.85); trim = mat("#2b2b30", smooth=0.4)
    head = mat("#fff7c2", smooth=0.6); tail = mat("#e2574c", smooth=0.5); chrome = mat("#d6dde6", metal=0.7, smooth=0.55)
    b = []
    b.append(box("c_low", (1.75, 4.1, 0.72), (0, 0, 0.68), paint, bevel=0.32, segs=4, taper=(0.94, 0.96)))
    b.append(box("c_hood", (1.5, 1.4, 0.3), (0, -1.25, 0.98), paint, bevel=0.14, segs=4, taper=(0.9, 0.85)))
    for sx in (1, -1):
        for sy in (1, -1):
            b.append(sphere("c_fender", 1.0, (sx * 0.86, sy * 1.3, 0.8), paint, scale=(0.3, 0.64, 0.32), segs=24, rings=10))
    b.append(box("c_cabin", (1.5, 2.2, 0.8), (0, 0.4, 1.36), glass, bevel=0.28, segs=4, taper=(0.85, 0.72)))
    b.append(box("c_roof", (1.36, 1.72, 0.17), (0, 0.4, 1.75), paint, bevel=0.08, segs=3, taper=(0.95, 0.94)))
    b.append(box("c_pillar", (1.54, 0.16, 0.8), (0, 0.42, 1.36), paint, bevel=0.06, segs=3, taper=(0.85, 1.0)))
    for sy in (-1, 1):
        b.append(rotated(capsule("c_bump", 0.15, 1.85, (0, sy * 2.06, 0.42), trim, segs=16, rings=10), (0, 90, 0)))
    for sx in (1, -1):
        b.append(sphere("c_headl", 0.2, (sx * 0.55, -2.0, 0.82), head, scale=(1, 0.55, 1), segs=24, rings=10))
        b.append(torus("c_headrim", 0.2, 0.035, (sx * 0.55, -2.02, 0.82), chrome, maj=24, mnr=5, rot=(90, 0, 0)))
        b.append(box("c_tail", (0.32, 0.12, 0.24), (sx * 0.58, 2.04, 0.84), tail, bevel=0.05, segs=3))
        b.append(sphere("c_mirror", 0.11, (sx * 0.86, -0.55, 1.12), paint, scale=(1.3, 0.8, 0.9), segs=16, rings=8))
    b.append(box("c_grille", (0.8, 0.12, 0.2), (0, -2.06, 0.6), trim, bevel=0.07, segs=3))
    part("Body", b, root)
    for nm, sx, sy in (("WheelFL", 1, -1), ("WheelFR", -1, -1), ("WheelRL", 1, 1), ("WheelRR", -1, 1)):
        c = (sx * 0.88, sy * 1.3, 0.42)
        w = [cyl("w_tire", 0.42, 0.32, c, trim, axis="Y", verts=28, bevel=0.1, segs=3),
             cyl("w_hub", 0.24, 0.34, c, chrome, axis="Y", verts=24, bevel=0.04, segs=1),
             sphere("w_nut", 0.08, (c[0] + sx * 0.17, c[1], c[2]), chrome, scale=(0.6, 1, 1), segs=12, rings=6)]
        part(nm, w, root, pivot=c)
    return root

def build_palm():
    root = empty("Prop_Palm")
    tA = mat("#a3744b", smooth=0.3); tB = mat("#b8875a", smooth=0.3); nut = mat("#7a4f2a", smooth=0.3)
    lA = mat("#4fbf4f", smooth=0.3); lB = mat("#3aa547", smooth=0.3)
    H, A, N = 6.7, -1.25, 8
    P = lambda t: Vector((A * t * t, 0, H * t))
    # one swept tube (art bible 6: palm 2,500): flared foot, then N rings that each taper and step out at the
    # next ring, alternating the two trunk browns
    rings = [((0, 0, 0.0), 0.46, (0, 0, 1)), ((0, 0, 0.12), 0.40, (0, 0, 1))]; band = [0]
    for k in range(N):
        t0, t1 = k / N, (k + 1) / N
        r1 = 0.31 - k * 0.016
        d0 = Vector((2 * A * t0, 0, H)).normalized(); d1 = Vector((2 * A * t1, 0, H)).normalized()
        rings.append((tuple(P(t0 + 0.012)), r1, tuple(d0))); band.append(k % 2)
        rings.append((tuple(P(t1)), r1 * 0.8, tuple(d1))); band.append(k % 2)
    band = band[:len(rings) - 1]
    tr = [tube("p_trunk", rings, [tA, tB], verts=20, band=band, sharp=None, cap_start=False)]
    part("Trunk", tr, root)
    top = P(1.0) + Vector((0, 0, 0.05))
    cr = [sphere("p_knob", 0.3, top, tA, scale=(1, 1, 0.8), segs=14, rings=7)]
    nf = 8
    for k in range(nf):
        a = k / nf * math.tau + (0.25 if k % 2 else 0); L = 2.5 + 0.35 * (k % 3) / 2
        dr = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-dr.y, dr.x, 0))
        z = lambda s: 0.5 * s - 0.36 * s * s
        el = []
        for i in range(10):
            t = i / 9; s = 0.2 + t * L; pos = top + dr * s + Vector((0, 0, z(s) * (L / 2.6)))
            slope = math.degrees(math.atan(0.5 - 0.72 * s))
            w = 1.8 * (1 - 0.7 * t) + 0.35
            el.append(("ellipsoid", tuple(pos), 0.15, (2.0, w, 0.4), (0, -slope, math.degrees(a))))
            if i in (2, 4, 6):
                for sd in (1, -1):
                    lp = pos + side * sd * 0.2 * (1.1 - t * 0.5) - dr * 0.04 + Vector((0, 0, -0.03))
                    el.append(("ellipsoid", tuple(lp), 0.14, (2.2, 0.8, 0.36), (0, -slope, math.degrees(a) + sd * 45)))
        cr.append(blob("p_frond", el, lA if k % 2 else lB, res=0.025, voxel=0.04, target_tris=150))
    for k in range(3):
        a = k * 2.1 + 0.4
        cr.append(sphere("p_coco", 0.2, top + Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, -0.32)), nut, segs=12, rings=6))
    part("Crown", cr, root, pivot=tuple(top))
    return root

def build_lamp():
    root = empty("Prop_Lamp")
    pm = mat("#55606e", metal=0.4, smooth=0.4); bulb = mat("#fff6d0", emit=True)
    p = [cyl("l_base", 0.3, 0.36, (0, 0, 0.18), pm, verts=32, bevel=0.07, segs=3, r2=0.22),
         cyl("l_pole", 0.1, 4.7, (0, 0, 2.6), pm, verts=24, bevel=0.03, segs=2),
         torus("l_ring1", 0.115, 0.045, (0, 0, 0.45), pm, maj=24, mnr=6),
         torus("l_ring2", 0.115, 0.045, (0, 0, 4.75), pm, maj=24, mnr=6),
         cyl("l_neck", 0.13, 0.2, (0, 0, 4.92), pm, verts=24, bevel=0.03, segs=2, r2=0.2),
         cyl("l_hood", 0.44, 0.24, (0, 0, 5.44), pm, verts=32, bevel=0.07, segs=3, r2=0.14),
         sphere("l_fin", 0.09, (0, 0, 5.6), pm)]
    part("Post", p, root)
    part("Bulb", [sphere("l_bulb", 0.31, (0, 0, 5.12), bulb, scale=(1, 1, 0.95))], root)
    return root

def build_fountain():
    root = empty("Prop_Fountain")
    st = mat("#d8d2c4", smooth=0.3); wa = mat("#5fd0e0", smooth=0.85)
    blue = mat("#2f7fe0", metal=0.4, smooth=0.5); top = mat("#cfd8e0", metal=0.7, smooth=0.55); wh = mat("#eaf7ff")
    o = [cyl("f_basin", 2.3, 0.62, (0, 0, 0.31), st, verts=48, bevel=0.12, segs=3),
         torus("f_rim", 2.18, 0.17, (0, 0, 0.66), st, maj=48, mnr=10),
         cyl("f_water", 2.1, 0.1, (0, 0, 0.62), wa, verts=48, bevel=0),
         cyl("f_ped", 0.35, 1.5, (0, 0, 1.35), st, verts=24, bevel=0.05, segs=2),
         torus("f_pring", 0.37, 0.07, (0, 0, 1.0), st, maj=24, mnr=6),
         cyl("f_bowl", 0.25, 0.4, (0, 0, 2.05), st, verts=32, bevel=0.06, segs=2, r2=1.0),
         torus("f_blip", 0.95, 0.08, (0, 0, 2.25), st, maj=32, mnr=6),
         cyl("f_bwater", 0.9, 0.06, (0, 0, 2.23), wa, verts=32, bevel=0),
         # giant Snowcap can on top (Town.cs: blue cylinder + silver cap)
         cyl("f_can", 0.45, 1.1, (0, 0, 2.8), blue, verts=32, bevel=0.06, segs=3),
         cyl("f_neck", 0.45, 0.1, (0, 0, 3.39), blue, verts=32, bevel=0, r2=0.38),
         cyl("f_lid", 0.38, 0.04, (0, 0, 3.44), top, verts=32, bevel=0),
         torus("f_lrim", 0.38, 0.04, (0, 0, 3.45), top, maj=32, mnr=6),
         box("f_tab", (0.16, 0.26, 0.04), (0, -0.08, 3.47), top, bevel=0.015, segs=2),
         capsule("f_jet", 0.07, 0.6, (0, 0.12, 3.72), wa),
         sphere("f_splash", 0.2, (0, 0.12, 4.0), wa, scale=(1, 1, 0.55), segs=20, rings=10)]
    for sy, rz in ((-1, 0), (1, 180)):
        o += logo("f_logo%d" % sy, (0, sy * 0.44, 2.82), 0.24, wh, 0.07, rz)
    part("Body", o, root)
    return root

def build_hut():
    root = empty("Prop_Hut")
    wall = mat("#ffe2a8", smooth=0.3); stripe = mat("#ff8a5c", smooth=0.3); wood = mat("#b8875a", smooth=0.3)
    door = mat("#6b4a33", smooth=0.3); glass = mat("#8fdcff", smooth=0.85); gold = mat("#d9b44a", metal=0.8, smooth=0.6)
    o = [box("h_plinth", (3.4, 2.8, 0.22), (0, 0, 0.11), wood, bevel=0.07, segs=3),
         box("h_body", (3.2, 2.6, 2.5), (0, 0, 1.32), wall, bevel=0.22, segs=3)]
    for sx in (-1, 1):
        o.append(box("h_strF", (0.38, 0.1, 2.3), (sx * 1.05, -1.3, 1.3), stripe, bevel=0.04, segs=3))
        o.append(box("h_strB", (0.38, 0.1, 2.3), (sx * 1.05, 1.3, 1.3), stripe, bevel=0.04, segs=3))
        for sy in (-1, 1):
            o.append(box("h_strS", (0.1, 0.38, 2.3), (sx * 1.6, sy * 0.62, 1.3), stripe, bevel=0.04, segs=3))
    o += [box("h_frame", (1.25, 0.1, 2.08), (0, -1.3, 1.16), stripe, bevel=0.05, segs=3),
          box("h_door", (1.0, 0.14, 1.9), (0, -1.32, 1.1), door, bevel=0.06, segs=3),
          cyl("h_port", 0.17, 0.08, (0, -1.4, 1.55), glass, axis="X", verts=24, bevel=0.02),
          torus("h_portr", 0.18, 0.04, (0, -1.42, 1.55), gold, maj=24, mnr=6, rot=(90, 0, 0)),
          sphere("h_knob", 0.06, (0.36, -1.42, 1.05), gold),
          cyl("h_sport", 0.22, 0.08, (1.62, 0, 1.6), glass, axis="Y", verts=24, bevel=0.02),
          torus("h_sportr", 0.23, 0.045, (1.64, 0, 1.6), gold, maj=24, mnr=6, rot=(0, 90, 0))]
    roof = cyl("h_roof", 2.5, 1.35, (0, 0, 3.18), stripe, verts=4, bevel=0.14, segs=3, r2=0.22)
    roof.data.transform(Matrix.Rotation(math.pi / 4, 4, "Z")); roof.scale = (1.08, 0.94, 1)
    o += [roof, sphere("h_ball", 0.2, (0, 0, 3.9), wall),
          cyl("h_pole", 0.035, 0.7, (0, 0, 4.3), wood, verts=12, bevel=0.01),
          box("h_flag", (0.42, 0.04, 0.26), (0.22, 0, 4.48), mat("#e9a23b", smooth=0.2), bevel=0.015, segs=3)]
    part("Body", o, root)
    return root

def build_bench():
    root = empty("Prop_Bench")
    wood = mat("#a8764e", smooth=0.3); iron = mat("#3a4256", metal=0.4, smooth=0.4)
    o = []
    for y in (-0.21, 0.0, 0.21):
        o.append(box("b_slat", (1.95, 0.17, 0.07), (0, y, 0.52), wood, bevel=0.03, segs=3))
    for z in (0.76, 0.97):
        o.append(box("b_back", (1.95, 0.07, 0.17), (0, 0.33 + (z - 0.76) * 0.21, z), wood, bevel=0.03, segs=3, rot=(-12, 0, 0)))
    for sx in (-1, 1):
        x = sx * 0.82
        o += [rotated(cyl("b_fleg", 0.05, 0.56, (x, -0.24, 0.27), iron, verts=16, bevel=0.015), (6, 0, 0)),
              rotated(cyl("b_bleg", 0.05, 1.12, (x, 0.3, 0.55), iron, verts=16, bevel=0.015), (-12, 0, 0)),
              box("b_rail", (0.1, 0.62, 0.07), (x, 0.03, 0.47), iron, bevel=0.03, segs=3),
              cyl("b_arm", 0.05, 0.6, (sx * 0.9, -0.03, 0.74), iron, axis="X", verts=16, bevel=0.015),
              cyl("b_post", 0.04, 0.26, (sx * 0.9, -0.28, 0.62), iron, verts=12, bevel=0.01),
              sphere("b_armend", 0.065, (sx * 0.9, -0.33, 0.74), iron, segs=12, rings=8)]
        for y in (-0.27, 0.2):
            o.append(cyl("b_foot", 0.08, 0.05, (x, y, 0.025), iron, verts=16, bevel=0.015))
    part("Body", o, root)
    return root

def build_trash():
    root = empty("Prop_Trash")
    g = mat("#3fae8c", metal=0.35, smooth=0.4); dark = mat("#22252b", metal=0.4, smooth=0.4); wh = mat("#eaf7ff")
    # art bible 6: small prop 1,500. Body, foot and rim are one lathe (chamfers in the profile); the domed lid
    # is a lathe too, so no hidden half-sphere inside the bin
    o = [lathe("t_body", [(0.27, 0.0), (0.31, 0.012), (0.31, 0.07), (0.322, 0.08), (0.35, 0.86), (0.385, 0.875),
                          (0.392, 0.905), (0.36, 0.93)], [dark, g], verts=28, band=[0, 0, 1, 1, 1, 1, 1]),
         lathe("t_lid", [(0.36, 0.9), (0.33, 0.99), (0.24, 1.06), (0.12, 1.09), (0, 1.1)], [g], verts=28, sharp=None),
         box("t_flap", (0.3, 0.09, 0.17), (0, -0.262, 1.008), dark, bevel=0.035, segs=2, rot=(-52, 0, 0)),
         box("t_label", (0.26, 0.06, 0.16), (0, -0.33, 0.55), wh, bevel=0.03, segs=2, rot=(-2, 0, 0))]
    for k in range(4):
        a = R(45 + k * 90)
        rb = box("t_rib", (0.08, 0.07, 0.72), (math.cos(a) * 0.33, math.sin(a) * 0.33, 0.47), g, bevel=0.03, segs=2)
        rb.rotation_euler = (0, 0, a + math.pi / 2); o.append(rb)
    part("Body", o, root)
    return root

def build_hydrant():
    root = empty("Prop_Hydrant")
    red = mat("#e2574c", metal=0.35, smooth=0.4); cap = mat("#ffd23f", metal=0.35, smooth=0.45)
    # art bible 6: small prop 1,500. Flange, barrel, collar and bonnet are one lathe; the nozzles are short
    # chamfered lathes swung onto their axes
    o = [lathe("y_main", [(0.19, 0.0), (0.21, 0.02), (0.21, 0.07), (0.19, 0.09), (0.15, 0.1), (0.135, 0.58),
                          (0.18, 0.59), (0.19, 0.61), (0.19, 0.66), (0.165, 0.68), (0.162, 0.71), (0.152, 0.74),
                          (0.135, 0.77), (0.11, 0.795), (0.078, 0.813), (0.04, 0.824), (0, 0.827)],
               [red, cap], verts=28, band=[0, 0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0]),
         cyl("y_nut", 0.055, 0.09, (0, 0, 0.84), cap, verts=6, bevel=0.012, segs=2)]
    def nozzle(nm, ctr, ax, r, rc, L):
        c, a = Vector(ctr), Vector(ax)
        return tube(nm, [(tuple(c), r, ax), (tuple(c + a * (L - 0.03)), r, ax), (tuple(c + a * (L - 0.028)), rc, ax),
                         (tuple(c + a * (L - 0.005)), rc, ax), (tuple(c + a * L), rc * 0.8, ax), (tuple(c + a * L), 0, ax)],
                    [red, cap], verts=16, band=[0, 1, 1, 1, 1], cap_start=False)
    for sx in (-1, 1):
        o.append(nozzle("y_side", (sx * 0.1, 0, 0.47), (sx, 0, 0), 0.065, 0.085, 0.2))
    o.append(nozzle("y_front", (0, -0.08, 0.44), (0, -1, 0), 0.09, 0.115, 0.22))
    part("Body", o, root)
    return root

def can(nm, base, top_m, rim_m, body_m, logo_m, face_rz, r=0.05, h=0.15, verts=20, rim=True):
    """A Snowcap can standing on base (x, y, z). Rimmed, tapered neck, pull tab, logo facing face_rz."""
    x, y, z = base
    o = [cyl(nm + "_b", r, h, (x, y, z + h / 2), body_m, verts=verts, bevel=r * 0.16, segs=2),
         cyl(nm + "_n", r, h * 0.1, (x, y, z + h * 1.03), body_m, verts=verts, bevel=0, r2=r * 0.82),
         cyl(nm + "_l", r * 0.82, h * 0.04, (x, y, z + h * 1.085), top_m, verts=verts, bevel=0)]
    if rim: o.append(torus(nm + "_r", r * 0.82, r * 0.09, (x, y, z + h * 1.105), rim_m, maj=verts, mnr=5))
    o.append(box(nm + "_t", (r * 0.42, r * 0.62, r * 0.08), (x, y - r * 0.18, z + h * 1.115), rim_m, bevel=r * 0.03, segs=2))
    d = Vector((math.sin(R(face_rz)), -math.cos(R(face_rz)), 0)) * r
    o += logo(nm + "_lg", (x + d.x, y + d.y, z + h * 0.52), r * 0.55, logo_m, r * 0.22, face_rz)
    return o

def build_vending():
    root = empty("Prop_VendingMachine")
    blue = mat("#2f7fe0", metal=0.4, smooth=0.45); dk = mat("#1d4f99", metal=0.3, smooth=0.4); wh = mat("#eaf7ff")
    glow = mat("#4aa8ff", emit=True); top = mat("#d6dde6"); black = mat("#16161a", smooth=0.4); gold = mat("#ffd34d", metal=0.8, smooth=0.6)
    o = [box("v_body", (1.3, 0.9, 2.1), (0, 0, 1.1), blue, bevel=0.11, segs=3),
         box("v_kick", (1.22, 0.84, 0.14), (0, 0, 0.07), dk, bevel=0.05, segs=2),
         box("v_head", (1.38, 0.24, 0.44), (0, -0.4, 1.9), dk, bevel=0.09, segs=3)]
    o += logo_lo("v_logo", (-0.22, -0.52, 1.92), 0.17, wh, 0.05)
    o += [box("v_bar1", (0.42, 0.05, 0.07), (0.3, -0.52, 1.98), wh, bevel=0.025, segs=2),
          box("v_bar2", (0.3, 0.05, 0.07), (0.24, -0.52, 1.84), wh, bevel=0.025, segs=2),
          box("v_frame", (0.9, 0.1, 0.94), (-0.16, -0.44, 1.2), dk, bevel=0.06, segs=2),
          box("v_glow", (0.78, 0.1, 0.82), (-0.16, -0.46, 1.2), glow, bevel=0.04, segs=2)]
    # display cans behind the glass: plain lathed cans (body, shoulder, lid), 24 sides (art bible: r > 0.05)
    for row, zc in enumerate((0.92, 1.3)):
        for k in range(3):
            o.append(lathe("v_can%d%d" % (row, k), [(0.07, 0.0), (0.07, 0.195), (0.054, 0.222), (0, 0.222)],
                           [blue, top], loc=(-0.4 + k * 0.24, -0.52, zc), verts=24, band=[0, 0, 1], cap_start=False))
    o.append(box("v_bpanel", (0.26, 0.08, 1.0), (0.45, -0.43, 1.2), dk, bevel=0.05, segs=2))
    for k in range(3):  # 3 fat buttons (bible: fewer, fatter)
        z = 1.52 - k * 0.17  # domed button: side + chamfer + face, no hidden back cap
        o.append(tube("v_btn", [((0.45, -0.45, z), 0.06, (0, -1, 0)), ((0.45, -0.495, z), 0.06, (0, -1, 0)),
                                ((0.45, -0.515, z), 0.047, (0, -1, 0)), ((0.45, -0.515, z), 0, (0, -1, 0))],
                      [wh], verts=24, cap_start=False))
    o += [box("v_coin", (0.16, 0.08, 0.22), (0.45, -0.48, 0.86), gold, bevel=0.035, segs=2),
          box("v_coinslot", (0.035, 0.04, 0.12), (0.45, -0.52, 0.87), black, bevel=0.012, segs=2),
          box("v_lip", (0.98, 0.06, 0.4), (0, -0.44, 0.42), wh, bevel=0.06, segs=2),
          box("v_slot", (0.84, 0.06, 0.26), (0, -0.46, 0.42), black, bevel=0.05, segs=2),
          box("v_flap", (0.78, 0.05, 0.11), (0, -0.49, 0.5), dk, bevel=0.025, segs=2, rot=(18, 0, 0))]
    for sx in (-1, 1):
        o += logo_lo("v_slogo%d" % sx, (sx * 0.65, 0.0, 1.35), 0.2, wh, 0.05, rz=90 * sx)
    # a cartoon snow cap sitting on the roof (the brand's "snowcap")
    el = [("ellipsoid", (0, 0, 2.15), 0.2, (3.0, 2.0, 0.5), (0, 0, 0)),
          ("ellipsoid", (-0.3, -0.25, 2.14), 0.13, (1.6, 1.4, 0.6), (0, 0, 0)),
          ("ellipsoid", (0.35, 0.2, 2.15), 0.14, (1.5, 1.4, 0.65), (0, 0, 0)),
          ("ball", (0.42, -0.34, 2.12), 0.08)]
    o.append(blob("v_snow", el, wh, res=0.02, voxel=0.02, target_tris=200))
    part("Body", o, root)
    return root

# Products (art-director wave 1, 1a): pink can tops (#ff6fa8, swapped in by Town.cs) always mean "contraband";
# the product shows on the carrier handle band and the can pull tabs. None = the SNX_product slot (code recolours).
PRODUCTS = {None: ("#1d559c", None), "StreetCut": ("#c9b38a", "#c9b38a"), "BeachPowder": ("#1d559c", "#f4a259")}

def lowcan(nm, base, body_m, rim_m, lid_m, tab_m, logo_m, face_rz):
    """Six-pack can, 16 sides (r 0.05 is not above the bible's 0.05 m line), ~150 tris. Starts inside the tray
    (no hidden bottom), shoulder + rim + lid in one lathe; only the lid face uses lid_m (Town.cs turns the
    material named d6dde6 pink), the rim has its own colour so it never turns pink (TA-06)."""
    x, y, z = base
    o = [lathe(nm + "_b", [(0.05, 0.018), (0.05, 0.128), (0.041, 0.152), (0.035, 0.149), (0, 0.149)],
               [body_m, rim_m, lid_m], loc=(x, y, z), verts=16, band=[0, 0, 1, 2], cap_start=False),
         box(nm + "_t", (0.02, 0.028, 0.004), (x, y - 0.008, z + 0.1505), tab_m, bevel=0)]
    d = Vector((math.sin(R(face_rz)), -math.cos(R(face_rz)), 0)) * 0.0485
    o.append(chip(nm + "_lg", 0.022, (x + d.x, y + d.y, z + 0.075), logo_m, 0.008, face_rz))
    return o

def build_sixpack(product=None):
    name = "Prop_SixPack" + ("_" + product if product else "")
    root = empty(name)
    carrier_hex, band_hex = PRODUCTS[product]
    card = mat(carrier_hex, smooth=0.2); wh = mat("#eaf7ff"); blue = mat("#2f7fe0", metal=0.5, smooth=0.5)
    lid = mat("#d6dde6"); rim = mat("#cfd8e0", metal=0.7, smooth=0.55)
    prod = slot("product") if band_hex is None else mat(band_hex, smooth=0.25)
    c = [box("s_tray", (0.37, 0.25, 0.07), (0, 0, 0.035), card, bevel=0.018, segs=2),
         box("s_div", (0.35, 0.018, 0.13), (0, 0, 0.125), card, bevel=0.007, segs=1)]
    for sx in (-1, 1):
        c.append(box("s_post", (0.045, 0.024, 0.13), (sx * 0.155, 0, 0.2), card, bevel=0.01, segs=1))
    c.append(box("s_handle", (0.36, 0.034, 0.05), (0, 0, 0.255), card, bevel=0.016, segs=2))
    c.append(box("s_band", (0.13, 0.042, 0.058), (0, 0, 0.255), prod, bevel=0.012, segs=1))  # product band
    for sy, rz in ((-1, 0), (1, 180)):
        c.append(chip("s_lg1_%d" % sy, 0.03, (0.03 * sy, sy * 0.124, 0.04), wh, 0.008, rz))       # big peak, viewer's left
        c.append(chip("s_lg2_%d" % sy, 0.02, (-0.012 * sy, sy * 0.124, 0.034), wh, 0.007, rz))   # small peak, right
    part("Carrier", c, root)
    for i in range(6):
        # Town.cs SixPack order, converted: Unity (x, z) -> Blender (-x, -y)
        x = 0.11 - (i % 3) * 0.11; y = 0.055 - (i // 3) * 0.11
        part("Can%d" % i, lowcan("s_c%d" % i, (x, y, 0.012), blue, rim, lid, prod, wh, 180 if y > 0 else 0), root, pivot=(x, y, 0.012))
    return root

# (name, builder, art bible 6 class or explicit LOD0 cap, build a LOD1?)
# Fountain and Hut are town landmarks (art-director ruling, M1-20 review: landmark class 6,000 / 2,000 / 600).
PROPS = [("Prop_Car", build_car, "car", True), ("Prop_Palm", build_palm, "palm", True), ("Prop_Lamp", build_lamp, "body", False),
         ("Prop_Fountain", build_fountain, "landmark", False), ("Prop_Hut", build_hut, "landmark", False), ("Prop_Bench", build_bench, "body", False),
         ("Prop_Trash", build_trash, "small", True), ("Prop_Hydrant", build_hydrant, "small", True),
         ("Prop_VendingMachine", build_vending, "body", True), ("Prop_SixPack", build_sixpack, "small", True),
         ("Prop_SixPack_StreetCut", lambda: build_sixpack("StreetCut"), "small", True),
         ("Prop_SixPack_BeachPowder", lambda: build_sixpack("BeachPowder"), "small", True)]

def fit(root, target):
    parts = [c for c in root.children if c.type == "MESH"]
    for p in parts: bake(p)
    n = tris(parts)
    if n > target:
        r = target / n * 0.97
        for p in parts: budget(p, int(tris([p]) * r))
        print("  %s decimated %d -> %d" % (root.name, n, tris(parts)))
    return tris(parts)

def main():
    report = []
    for name, fn, cls, lod in PROPS:
        if not wanted(name): continue
        cap, cap1 = (cls, None) if isinstance(cls, int) else sk.BUDGETS[cls]
        reset(); root = fn()
        raw = tris([c for c in root.children if c.type == "MESH"])
        n = fit(root, cap)
        lo = tris(lod1(root, 0.3)) if lod else 0
        nm = len({m.name for o in bpy.data.objects if o.type == "MESH" for m in o.data.materials})
        export(name, budget=cap, lod1_budget=cap1); write_meta(name)
        report.append("%-26s raw %6d  LOD0 %6d / %6d  LOD1 %5d / %s  mats %d  children %s" % (
            name, raw, n, cap, lo, cap1 if lod else "-", nm,
            ",".join(sorted(c.name for c in root.children if not c.name.startswith("_") and not c.name.endswith("_LOD1")))))
    print("\n".join(report))

def ground(size=40):
    box("ground", (size, size, 0.2), (0, 0, -0.1), mat("#f0d9a4"), bevel=0)

def built(name):
    """Builds a prop as exported (decimated to its cap), for previews."""
    for n, fn, cls, lod in PROPS:
        if n == name:
            r = fn(); fit(r, cls if isinstance(cls, int) else sk.BUDGETS[cls][0]); return r

def scene(items):
    reset(); ground()
    for name, loc, rz in items:
        r = built(name); r.location = loc; r.rotation_euler = (0, 0, R(rz))
    return r

def pink(root, n=3):
    """Preview the "special" pink lids on Can0..Can<n-1> (Town.cs swaps the d6dde6 material)."""
    for o in root.children:
        if o.name.startswith("Can") and o.name[3].isdigit() and int(o.name[3]) < n:
            for j, m in enumerate(o.data.materials):
                if m.name == "SN_d6dde6": o.data.materials[j] = mat("#ff6fa8")

def renders():
    os.makedirs(PREV, exist_ok=True)
    scene([("Prop_Palm", (-3.2, 2.5, 0), 0), ("Prop_Lamp", (3.2, 2.8, 0), 0), ("Prop_Bench", (0.2, 0.8, 0), 0),
           ("Prop_Trash", (1.7, 0.4, 0), 0), ("Prop_Hydrant", (-1.4, -0.4, 0), 25)])
    render(os.path.join(PREV, "prop_group.png"), (1.5, -10.5, 3.2), (0, 1.0, 2.7), lens=35)
    scene([("Prop_Trash", (0.45, 0, 0), 0), ("Prop_Hydrant", (-0.45, 0, 0), 25)])
    render(os.path.join(PREV, "prop_trash_hydrant.png"), (0.6, -2.6, 1.3), (0, 0, 0.55), lens=40)
    scene([("Prop_Palm", (0, 0, 0), 0)])
    render(os.path.join(PREV, "prop_palm.png"), (3.0, -11.0, 3.5), (-0.4, 0, 3.6), lens=35)
    scene([("Prop_Fountain", (-3.0, 1.5, 0), 0), ("Prop_Hut", (3.4, 2.0, 0), -20)])
    render(os.path.join(PREV, "prop_group2.png"), (0.5, -11.5, 4.2), (0, 1.2, 1.8), lens=35)
    scene([("Prop_Car", (0, 0, 0), 0)])
    render(os.path.join(PREV, "prop_car.png"), (5.2, -6.0, 2.6), (0, 0, 0.8), lens=45)
    reset(); ground()
    built("Prop_VendingMachine").location = (0.4, 0.4, 0)
    box("plinth", (0.6, 0.6, 0.9), (-0.75, -0.6, 0.45), mat("#d4cfc8"), bevel=0.05)
    sp = built("Prop_SixPack_BeachPowder"); sp.location = (-0.75, -0.6, 0.9); sp.rotation_euler = (0, 0, R(-20)); pink(sp)
    render(os.path.join(PREV, "prop_vending_sixpack.png"), (1.7, -3.9, 1.7), (-0.1, 0, 1.0), lens=38)
    # the three six-packs side by side: slot (orange preview), Street Cut (kraft), Beach Powder (orange band)
    reset(); ground()
    box("plinth", (1.5, 0.6, 0.9), (0, 0, 0.45), mat("#d4cfc8"), bevel=0.05)
    for k, (nm, sp_n) in enumerate((("Prop_SixPack", 0), ("Prop_SixPack_StreetCut", 3), ("Prop_SixPack_BeachPowder", 6))):
        sp = built(nm); sp.location = (-0.45 + k * 0.45, 0, 0.9); sp.rotation_euler = (0, 0, R(-20)); pink(sp, sp_n)
    render(os.path.join(PREV, "prop_sixpack.png"), (0.3, -1.25, 1.42), (0, 0, 1.03), lens=45)

if __name__ == "__main__":
    main()
    if "--render" in sys.argv or os.environ.get("SNOW_RENDER"):
        renders()
