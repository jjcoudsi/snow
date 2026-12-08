# SNOW interiors (M1): Room 7 at the Sunrise Motel and Lefty's back door behind the Pixel Arcade.
# Run: C:/Dev/snow-bvenv/Scripts/python.exe Tools/Blender/interiors.py   (SNOW_RENDER=1 also renders previews,
# SNOW_ONLY=<names> limits the export, SNOW_OUT=<dir> redirects it; see snowkit.py).
# Decisions: GAME_PLAN 6.3 (Room 7: bed = sleep/save, packing bench + stash, wardrobe) and D28 (Lefty is a doorway
# counter, not a walk-in shop). Palette and budgets: docs/art-bible.md, art-director wave 1 (1e, assets 8-14).
# Conventions as props.py: metres, front = Blender -Y, origin on the floor.
#
# Int_MotelRoom      Room shell, 5 W x 4 D x 3 H. Origin = centre of the door threshold, on the inner face of the
#                    front wall; the room runs +Y (Unity: the room is behind the door, +Z). Children: Shell (floor,
#                    walls, ceiling, trims, window), Door (hinge pivot on its Blender -X edge = Unity +X; yaw it
#                    to open into the room), Light (emissive ceiling dome; put a point light here).
#                    Empties: Spawn (player start, facing into the room), BedSpot, NightstandSpot, BenchSpot,
#                    WardrobeSpot (suggested prop places; yaws are noted where they are made).
# Prop_MotelBed      2.0 W x 2.6 L bed for 2.2 m characters; head at +Y. Children: Body. Empty CardSpot.
# Prop_Nightstand    Children: Body, Lamp (Bulb material emissive).
# Prop_FuneralCard   Uncle Ray's card: a tent card with a dark band and a gold seal (look-at prop; text is UI).
# Prop_PackBench     Packing bench; child Stash = the Snowcap supply box on the lower shelf (take/store).
# Prop_Wardrobe      Outfit change; children Body, DoorL, DoorR (hinge pivots on the outer edges).
# Int_LeftyDoor      Staff door in the arcade's back wall + the shallow back room seen through it. Origin = centre
#                    of the threshold on the outer wall face; -Y is the alley, the room runs +Y. Children: Frame,
#                    Door (hinge pivot, opens inward), Room (walls, pegboard, guns, tarps, crate), Lamp (hanging
#                    bulb, emissive), WallLamp (over the sign). Empties: SignText (front centre of the blank STAFF
#                    plate: code draws the text), Buzzer, LeftySpot (where Lefty stands), CounterSpot.
# Prop_LeftyCounter  The counter Lefty serves over, set in the doorway (CounterSpot). Children: Body.
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import snowkit as sk
import bpy
from mathutils import Vector, Euler
from props import part, fit, ground, logo_lo

PREV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "previews")
R = math.radians

# ---------------------------------------------------------------- motel palette (motel = #ffb3a7 / #e2574c family)
def motel_mats():
    return dict(carpet=mat("#3fae8c", smooth=0.2), wall=mat("#fff3d1", smooth=0.25), trim=mat("#e2574c", smooth=0.3),
                glass=mat("#8fdcff", smooth=0.85), curtain=mat("#e9a23b", smooth=0.15), door=mat("#6b4a33", smooth=0.3),
                brass=mat("#d9b44a", metal=0.8, smooth=0.6), light=mat("#fff2d6", emit=True))

RW, RD, RH, WT = 5.0, 4.0, 3.0, 0.2        # room width, depth, height, wall thickness
DX, DW, DH = 0.0, 1.6, 2.3                 # door centre x (origin), width, height (matches Bld_motel's room doors)
X0, X1 = -1.2, RW - 1.2                    # room spans x in [X0, X1]: the door sits near the left of the front wall
WX, WW, WZ0, WZ1 = 2.2, 1.8, 0.95, 2.25    # front window centre x, width, sill and head heights

def wall_box(name, x0, x1, y0, y1, z0, z1, m):
    return box(name, (x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), m, bevel=0.03, segs=2)

def build_motel_room():
    M = motel_mats()
    root = empty("Int_MotelRoom")
    s = [wall_box("floor", X0 - WT, X1 + WT, -WT, RD + WT, -0.1, 0.0, M["carpet"]),
         wall_box("ceiling", X0 - WT, X1 + WT, -WT, RD + WT, RH, RH + 0.1, M["wall"])]
    # back and side walls
    s += [wall_box("wall_b", X0 - WT, X1 + WT, RD, RD + WT, 0, RH, M["wall"]),
          wall_box("wall_l", X0 - WT, X0, -WT, RD + WT, 0, RH, M["wall"]),
          wall_box("wall_r", X1, X1 + WT, -WT, RD + WT, 0, RH, M["wall"])]
    # front wall around the door and window openings
    s += [wall_box("wf_a", X0, DX - DW / 2, -WT, 0, 0, RH, M["wall"]),
          wall_box("wf_b", DX - DW / 2, DX + DW / 2, -WT, 0, DH, RH, M["wall"]),
          wall_box("wf_c", DX + DW / 2, WX - WW / 2, -WT, 0, 0, RH, M["wall"]),
          wall_box("wf_d", WX - WW / 2, WX + WW / 2, -WT, 0, 0, WZ0, M["wall"]),
          wall_box("wf_e", WX - WW / 2, WX + WW / 2, -WT, 0, WZ1, RH, M["wall"]),
          wall_box("wf_f", WX + WW / 2, X1, -WT, 0, 0, RH, M["wall"])]
    # coral baseboard and chair rail on the three solid walls, door and window trims
    for nm, a, b, c, d in (("bb_b", X0, X1, RD - 0.04, RD), ("bb_l", X0, X0 + 0.04, 0, RD), ("bb_r", X1 - 0.04, X1, 0, RD)):
        s.append(wall_box(nm, a, b, c, d, 0, 0.14, M["trim"]))
        s.append(wall_box(nm + "r", a, b, c, d, 1.0, 1.08, M["trim"]))
    for x0, x1 in ((X0, DX - DW / 2 - 0.12), (DX + DW / 2 + 0.12, X1)):
        s.append(wall_box("bb_f", x0, x1, 0, 0.04, 0, 0.14, M["trim"]))
    for sx in (-1, 1):  # door casing
        s.append(wall_box("dcase", DX + sx * DW / 2 - 0.12 * (sx < 0), DX + sx * DW / 2 + 0.12 * (sx > 0), -0.02, 0.06, 0, DH + 0.08, M["trim"]))  # ends inside the head (no coplanar top)
    s.append(wall_box("dhead", DX - DW / 2 - 0.12, DX + DW / 2 + 0.12, -0.02, 0.06, DH, DH + 0.12, M["trim"]))
    # window: frame, glass, sill, a mullion, curtains (cloth = blob) and the rod
    s += [wall_box("glass", WX - WW / 2, WX + WW / 2, -0.12, -0.08, WZ0, WZ1, M["glass"]),
          wall_box("mull", WX - 0.04, WX + 0.04, -0.13, -0.06, WZ0, WZ1, M["wall"]),
          wall_box("sill", WX - WW / 2 - 0.12, WX + WW / 2 + 0.12, -0.05, 0.12, WZ0 - 0.06, WZ0 + 0.02, M["trim"]),
          wall_box("whead", WX - WW / 2 - 0.12, WX + WW / 2 + 0.12, -0.02, 0.06, WZ1, WZ1 + 0.1, M["trim"])]
    for sx in (-1, 1):
        s.append(wall_box("wcase", WX + sx * (WW / 2 + 0.06) - 0.06, WX + sx * (WW / 2 + 0.06) + 0.06, -0.02, 0.06, WZ0, WZ1, M["trim"]))
    s.append(cyl("rod", 0.025, WW + 0.9, (WX, 0.14, WZ1 + 0.22), M["brass"], axis="Y", verts=12, bevel=0.008))
    for sx in (-1, 1):
        cx = WX + sx * (WW / 2 + 0.1)
        # 4 rounded vertical folds, spaced wider than they are thick so each one reads (bible: <= 5 repeats)
        el = [("ellipsoid", (cx + k * 0.14 - 0.21, 0.15 + 0.06 * (k % 2), 1.55), 0.1, (0.75, 0.6, 7.7), (0, 0, 0)) for k in range(4)]
        s.append(blob("curtain", el, M["curtain"], res=0.03, voxel=0.035, target_tris=500))
    part("Shell", s, root)
    # ceiling light: flush dome
    part("Light", [lathe("dome", [(0.32, RH - 0.06), (0.3, RH - 0.1), (0.2, RH - 0.15), (0, RH - 0.17)], [M["light"]],
                         loc=(1.3, 2.0, 0), verts=24, cap_start=False),
                   cyl("domering", 0.36, 0.05, (1.3, 2.0, RH - 0.03), M["brass"], verts=24, bevel=0.015, segs=2)], root)
    # door: slab, brass knob both sides, "7" plate outside, peephole; hinge pivot on the left edge (seen from inside)
    hx = DX - DW / 2 + 0.03
    d = [box("slab", (DW - 0.06, 0.09, DH - 0.03), (DX, -0.1, (DH - 0.03) / 2 + 0.01), M["door"], bevel=0.03, segs=3),
         box("panel1", (DW - 0.5, 0.05, 0.8), (DX, -0.03, 1.55), M["door"], bevel=0.025, segs=2),
         box("panel2", (DW - 0.5, 0.05, 0.8), (DX, -0.03, 0.6), M["door"], bevel=0.025, segs=2)]
    for ry, ky in ((-0.045, 0.0), (-0.155, -0.2)):   # inside and outside: rose on the face, knob on the rose
        d.append(sphere("knob", 0.06, (DX + DW / 2 - 0.2, ky, 1.05), M["brass"], segs=16, rings=10))
        d.append(cyl("rose", 0.07, 0.03, (DX + DW / 2 - 0.2, ry, 1.05), M["brass"], axis="X", verts=16, bevel=0.01))
    # the room number "7" on a brass plate, outside and inside (readable from the bed), as two chunky strokes
    # (geometry, no text). The viewer's right is +X outside and -X inside, so the inside 7 is mirrored in X.
    for py, ny, sx in ((-0.16, -0.185, 1), (0.01, 0.035, -1)):
        d += [box("plate", (0.45, 0.04, 0.54), (DX, py, 1.85), M["brass"], bevel=0.025, segs=2),
              box("n7a", (0.3, 0.03, 0.075), (DX, ny, 2.03), M["door"], bevel=0.015, segs=2),
              box("n7b", (0.075, 0.03, 0.39), (DX + sx * 0.045, ny, 1.83), M["door"], bevel=0.015, segs=2, rot=(0, sx * 22, 0))]
    d.append(cyl("peep", 0.025, 0.2, (DX, -0.1, 1.5), M["brass"], axis="X", verts=12, bevel=0.006))
    part("Door", d, root, pivot=(hx, -0.1, 0))
    empty("Spawn", (0.0, 1.2, 0), root)            # just inside the door; face +Y (into the room)
    empty("BedSpot", (2.55, 2.6, 0), root)         # Prop_MotelBed, head to the back wall (yaw 0)
    empty("NightstandSpot", (1.15, 3.6, 0), root)  # left of the bed head
    empty("BenchSpot", (-0.1, 3.55, 0), root)      # Prop_PackBench against the back wall (yaw 0: front to the room)
    empty("WardrobeSpot", (-0.88, 1.6, 0), root)   # Prop_Wardrobe against the left wall (Blender yaw +90: front to +X)
    return root

def build_bed():
    M = motel_mats(); wood = mat("#a8764e", smooth=0.3); sheet = mat("#f7f1e6", smooth=0.2)
    blanket = mat("#ff7f6e", smooth=0.15); pil = mat("#eaf7ff", smooth=0.2)
    root = empty("Prop_MotelBed")
    W, L = 2.0, 2.6
    b = [box("frame", (W + 0.1, L, 0.3), (0, 0, 0.27), wood, bevel=0.08, segs=3),
         box("mattress", (W, L - 0.1, 0.3), (0, -0.02, 0.55), sheet, bevel=0.12, segs=3),
         box("head", (W + 0.3, 0.16, 1.3), (0, L / 2 + 0.02, 0.65), wood, bevel=0.07, segs=3),
         box("headcap", (W + 0.42, 0.26, 0.14), (0, L / 2 + 0.02, 1.33), wood, bevel=0.06, segs=3),
         box("foot", (W + 0.3, 0.14, 0.62), (0, -L / 2 - 0.02, 0.33), wood, bevel=0.06, segs=3)]
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.append(box("leg", (0.14, 0.14, 0.14), (sx * (W / 2 - 0.05), sy * (L / 2 - 0.1), 0.07), wood, bevel=0.04, segs=2))
    # blanket over the foot 70% (cloth = blob): a flat slab, rolled hem at the head end, drapes over the sides
    # overlapping flat rows merge into a softly quilted slab; fat capsules along its edges wrap the mattress
    # edges (a single flat ellipsoid thins out at its rim and lets the mattress corners poke through)
    el = [("ellipsoid", (0, -1.15 + k * 0.2, 0.7), 0.1, (9.5, 1.5, 0.9), (0, 0, 0)) for k in range(9)]
    el.append(("capsule", (0, 0.58, 0.76), 0.085, W - 0.02, (0, 0, 0)))                    # turned-down hem
    for sx in (-1, 1):
        el.append(("capsule", (sx * 0.97, -0.37, 0.66), 0.09, 1.75, (0, 0, 90)))           # top edge
        el.append(("capsule", (sx * 1.04, -0.42, 0.52), 0.06, 1.65, (0, 0, 90)))           # drape
    el.append(("capsule", (0, -1.24, 0.66), 0.09, W - 0.12, (0, 0, 0)))
    el.append(("capsule", (0, -1.3, 0.52), 0.06, W - 0.15, (0, 0, 0)))
    b.append(blob("blanket", el, blanket, res=0.03, voxel=0.035, target_tris=900))
    for sx in (-1, 1):
        b.append(blob("pillow", [("ellipsoid", (sx * 0.47, 0.98, 0.8), 0.2, (2.1, 1.25, 0.55), (0, 0, 0))], pil,
                      res=0.015, voxel=0.02, target_tris=220))
    part("Body", b, root)
    empty("CardSpot", (0.35, 0.25, 0.79), root)   # Prop_FuneralCard on the blanket
    return root

def build_nightstand():
    wood = mat("#a8764e", smooth=0.3); dk = mat("#6b4a33", smooth=0.3); brass = mat("#d9b44a", metal=0.8, smooth=0.6)
    lampm = mat("#e9a23b", smooth=0.45); shade = mat("#fff0a8", smooth=0.2); bulb = mat("#fff2d6", emit=True)
    root = empty("Prop_Nightstand")
    part("Body", [box("case", (0.66, 0.52, 0.66), (0, 0, 0.36), wood, bevel=0.06, segs=3),
                  box("drawer", (0.54, 0.06, 0.22), (0, -0.25, 0.5), dk, bevel=0.03, segs=2),
                  box("shelf", (0.54, 0.06, 0.2), (0, -0.24, 0.2), dk, bevel=0.03, segs=2),
                  sphere("pull", 0.04, (0, -0.29, 0.5), brass, segs=12, rings=8)] +
         [box("foot", (0.1, 0.1, 0.06), (sx * 0.26, sy * 0.19, 0.03), dk, bevel=0.025, segs=2) for sx in (-1, 1) for sy in (-1, 1)], root)
    part("Lamp", [lathe("base", [(0.0, 0.69), (0.13, 0.69), (0.14, 0.71), (0.11, 0.78), (0.15, 0.9), (0.11, 1.0),
                                 (0.04, 1.03), (0.03, 1.1), (0, 1.1)], [lampm], verts=24),
                  lathe("shade", [(0.26, 1.02), (0.27, 1.04), (0.17, 1.32), (0.15, 1.33), (0.15, 1.31), (0.245, 1.03)],
                        [shade], verts=24, cap_start=False, cap_end=False),
                  sphere("bulb", 0.07, (0, 0, 1.15), bulb, segs=16, rings=10)], root)
    return root

def build_card():
    paper = mat("#f7f1e6", smooth=0.2); band = mat("#2a2d35", smooth=0.2); seal = mat("#d9b44a", metal=0.8, smooth=0.6)  # band: charcoal, navy is police-only
    root = empty("Prop_FuneralCard")
    c = []
    def on_leaf(y, ang, dz):
        """World (y, z) of a point dz above the centre of a leaf at y tilted ang degrees about X."""
        return y - dz * math.sin(R(ang)), 0.082 + dz * math.cos(R(ang))
    for sy, ang in ((-1, -25), (1, 25)):   # tent card, 1.4x real size so it reads on the bed; tops meet
        y = sy * 0.036
        c.append(box("leaf", (0.24, 0.012, 0.17), (0, y, 0.082), paper, bevel=0.004, segs=2, rot=(ang, 0, 0)))
        by, bz = on_leaf(y, ang, 0.053)
        c.append(box("band", (0.244, 0.014, 0.035), (0, by, bz), band, bevel=0.004, segs=2, rot=(ang, 0, 0)))
    sy_, sz_ = on_leaf(-0.036, -25, -0.012)
    n = Vector((0, -math.cos(R(25)), math.sin(R(25))))    # front leaf's outward normal
    sc = Vector((0, sy_, sz_)) + n * 0.0075
    seal_o = cyl("seal", 0.03, 0.01, tuple(sc), seal, axis="X", verts=16, bevel=0.003)
    seal_o.rotation_euler = (math.pi / 2 - R(25), 0, 0); c.append(seal_o)
    em = chip("emblem", 0.018, tuple(sc + n * 0.005), paper, 0.006); em.rotation_euler = (-R(25), 0, 0); c.append(em)
    part("Body", c, root)
    return root

def build_packbench():
    wood = mat("#a8764e", smooth=0.3); top = mat("#e9e4d8", smooth=0.3); dk = mat("#6b4a33", smooth=0.3)
    kraft = mat("#c9b38a", smooth=0.2); tape = mat("#e9e4d8", smooth=0.3); blue = mat("#2f7fe0", smooth=0.4)
    root = empty("Prop_PackBench")
    b = [box("top", (1.6, 0.8, 0.08), (0, 0, 0.91), top, bevel=0.035, segs=3),
         box("apron", (1.5, 0.7, 0.14), (0, 0, 0.8), wood, bevel=0.04, segs=2),
         box("shelf", (1.44, 0.66, 0.05), (0, 0, 0.22), wood, bevel=0.02, segs=2),
         box("lip", (1.6, 0.06, 0.06), (0, 0.37, 0.98), wood, bevel=0.025, segs=2)]
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.append(box("leg", (0.09, 0.09, 0.84), (sx * 0.72, sy * 0.32, 0.42), wood, bevel=0.03, segs=2))
    for k in range(3):  # a stack of empty carriers waiting to be filled (props read: "packing happens here")
        b.append(box("tray", (0.37, 0.25, 0.07), (-0.45, -0.05, 0.99 + k * 0.075), mat("#1d559c", smooth=0.2), bevel=0.018, segs=2))
    part("Body", b, root)
    # Stash: the Snowcap supply box on the lower shelf (art-director asset 6)
    st = [box("box", (0.5, 0.35, 0.3), (0.35, 0.0, 0.4), kraft, bevel=0.03, segs=2),
          box("tape", (0.12, 0.36, 0.304), (0.35, 0.0, 0.4), tape, bevel=0.03, segs=2)]
    st += logo_lo("stamp", (0.2, -0.176, 0.4), 0.07, blue, 0.012)
    part("Stash", st, root, pivot=(0.35, 0, 0.25))
    return root

def build_wardrobe():
    wood = mat("#a8764e", smooth=0.3); dk = mat("#6b4a33", smooth=0.3); brass = mat("#d9b44a", metal=0.8, smooth=0.6)
    root = empty("Prop_Wardrobe")
    part("Body", [box("case", (1.2, 0.6, 2.0), (0, 0, 1.08), wood, bevel=0.07, segs=3),
                  box("crown", (1.34, 0.7, 0.14), (0, 0, 2.12), wood, bevel=0.06, segs=3),
                  box("plinth", (1.24, 0.62, 0.12), (0, 0, 0.06), dk, bevel=0.04, segs=2)], root)
    for nm, sx in (("DoorL", 1), ("DoorR", -1)):   # Blender +X = the model's left
        hx = sx * 0.57
        d = [box("door", (0.55, 0.06, 1.8), (sx * 0.29, -0.31, 1.1), dk, bevel=0.035, segs=3),
             box("inset", (0.4, 0.04, 0.7), (sx * 0.29, -0.34, 1.5), wood, bevel=0.025, segs=2),
             box("inset2", (0.4, 0.04, 0.7), (sx * 0.29, -0.34, 0.66), wood, bevel=0.025, segs=2),
             cyl("handle", 0.022, 0.3, (sx * 0.07, -0.37, 1.1), brass, verts=12, bevel=0.008)]
        part(nm, d, root, pivot=(hx, -0.31, 0))
    return root

# ---------------------------------------------------------------- Lefty (art-director 1e: plain, dim back room)
def lefty_mats():
    return dict(steel=mat("#8a8279", metal=0.4, smooth=0.4), wall=mat("#d4cfc8", smooth=0.25), floor=mat("#4a4f5e", smooth=0.3),
                plate=mat("#e9e4d8", smooth=0.3), dark=mat("#2a2d35", smooth=0.4), bulb=mat("#fff2d6", emit=True),
                tarp=mat("#6b5a45", smooth=0.15), wood=mat("#a8764e", smooth=0.3))

LDW, LDH, LRW, LRD, LRH = 2.1, 2.7, 3.2, 2.6, 3.0   # door (bible 2), nook width/depth/height

def build_lefty_door():
    M = lefty_mats()
    root = empty("Int_LeftyDoor")
    # frame: chunky steel casing + head + step, sunk into the arcade's back wall (outer face at y = 0)
    f = [box("jambL", (0.24, 0.4, LDH + 0.16), (-LDW / 2 - 0.12, 0.0, (LDH + 0.16) / 2), M["steel"], bevel=0.06, segs=3),
         box("jambR", (0.24, 0.4, LDH + 0.16), (LDW / 2 + 0.12, 0.0, (LDH + 0.16) / 2), M["steel"], bevel=0.06, segs=3),
         box("head", (LDW + 0.48, 0.42, 0.24), (0, 0.0, LDH + 0.12), M["steel"], bevel=0.06, segs=3),
         box("step", (LDW + 0.7, 0.7, 0.16), (0, -0.2, 0.08), M["floor"], bevel=0.05, segs=3),
         # STAFF sign: a blank plate (code draws the text at SignText) with a dark border
         box("signback", (1.5, 0.08, 0.46), (0, -0.25, LDH + 0.58), M["dark"], bevel=0.04, segs=2),
         box("sign", (1.36, 0.06, 0.34), (0, -0.28, LDH + 0.58), M["plate"], bevel=0.03, segs=2),
         # buzzer: dark box, pale button
         box("buzz", (0.16, 0.08, 0.24), (LDW / 2 + 0.42, -0.04, 1.35), M["dark"], bevel=0.03, segs=2),
         cyl("button", 0.045, 0.04, (LDW / 2 + 0.42, -0.085, 1.32), M["plate"], axis="X", verts=16, bevel=0.012)]
    part("Frame", f, root)
    # wall lamp over the sign: caged bulb
    part("WallLamp", [box("arm", (0.06, 0.34, 0.06), (0, -0.2, LDH + 1.02), M["dark"], bevel=0.02, segs=2),
                      lathe("hood", [(0.0, LDH + 1.07), (0.06, LDH + 1.07), (0.2, LDH + 0.95), (0.19, LDH + 0.93)], [M["dark"]],
                            loc=(0, -0.38, 0), verts=24, cap_end=False),
                      sphere("wbulb", 0.08, (0, -0.38, LDH + 0.9), M["bulb"], segs=16, rings=10)], root)
    # door: painted steel slab, kick plate, closed peep slot, push bar on the inside; hinge on the left (alley view)
    d = [box("slab", (LDW - 0.08, 0.1, LDH - 0.04), (0, 0.06, (LDH - 0.04) / 2 + 0.02), M["steel"], bevel=0.04, segs=3),
         box("kick", (LDW - 0.3, 0.04, 0.4), (0, 0.0, 0.3), M["dark"], bevel=0.02, segs=2),
         box("slot", (0.5, 0.04, 0.14), (0, 0.0, 1.75), M["dark"], bevel=0.02, segs=2),
         box("handle", (0.08, 0.1, 0.34), (LDW / 2 - 0.25, -0.02, 1.2), M["dark"], bevel=0.03, segs=2),
         box("bar", (1.4, 0.08, 0.1), (0, 0.15, 1.1), M["dark"], bevel=0.03, segs=2)]
    part("Door", d, root, pivot=(-LDW / 2 + 0.04, 0.06, 0))
    # the back room behind the door (only its inside faces matter)
    y0, y1 = 0.21, 0.21 + LRD
    rm = [box("rfloor", (LRW, LRD, 0.1), (0, (y0 + y1) / 2, -0.05), M["floor"], bevel=0.03, segs=2),
          box("rceil", (LRW, LRD, 0.1), (0, (y0 + y1) / 2, LRH + 0.05), M["wall"], bevel=0.03, segs=2),
          box("rback", (LRW + 0.2, 0.2, LRH), (0, y1 + 0.1, LRH / 2), M["wall"], bevel=0.03, segs=2),
          box("rleft", (0.2, LRD, LRH), (-LRW / 2 - 0.1, (y0 + y1) / 2, LRH / 2), M["wall"], bevel=0.03, segs=2),
          box("rright", (0.2, LRD, LRH), (LRW / 2 + 0.1, (y0 + y1) / 2, LRH / 2), M["wall"], bevel=0.03, segs=2),
          ]
    for sx in (-1, 1):
        w = (LRW - LDW) / 2
        rm.append(box("rfront", (w + 0.1, 0.2, LRH), (sx * (LDW / 2 + w / 2 + 0.05), y0 - 0.1, LRH / 2), M["wall"], bevel=0.03, segs=2))
    rm.append(box("rlintel", (LDW, 0.2, LRH - LDH), (0, y0 - 0.1, (LRH + LDH) / 2), M["wall"], bevel=0.03, segs=2))
    # pegboard with the M1 pistol (lit, centre) and two tarp-covered shapes for later guns
    pz, py = 1.75, y1 - 0.06
    rm.append(box("peg", (2.4, 0.08, 1.6), (0, py, pz), M["wood"], bevel=0.04, segs=3))
    for k in range(5):  # few, fat pegs (bible: max 5 repeats)
        rm.append(cyl("pegpin", 0.025, 0.12, (-0.9 + k * 0.45, py - 0.08, pz + 0.62), M["dark"], axis="X", verts=12, bevel=0.008))
    # pistol silhouette at 1.4x (world-gun class), facing left
    rm += [box("gslide", (0.42, 0.06, 0.12), (0.0, py - 0.08, pz + 0.12), M["steel"], bevel=0.025, segs=2),
           box("gframe", (0.38, 0.055, 0.08), (0.0, py - 0.08, pz + 0.03), M["dark"], bevel=0.02, segs=2),
           box("ggrip", (0.12, 0.06, 0.26), (0.13, py - 0.08, pz - 0.1), M["dark"], bevel=0.03, segs=2, rot=(0, -14, 0))]
    for sx in (-1, 1):  # two tarp lumps (cloth = blob)
        cx = sx * 0.8
        rm.append(blob("tarp", [("ellipsoid", (cx, py - 0.12, pz + 0.05), 0.2, (1.6, 0.5, 2.6), (0, 0, 0)),
                                ("ellipsoid", (cx + 0.05 * sx, py - 0.16, pz - 0.35), 0.16, (1.9, 0.45, 1.0), (0, 0, 0))],
                       M["tarp"], res=0.02, voxel=0.03, target_tris=260))
    # ammo crate on the floor by the right wall
    rm += [box("crate", (0.8, 0.5, 0.45), (LRW / 2 - 0.55, y1 - 0.45, 0.225), M["wood"], bevel=0.04, segs=3),
           box("crateband", (0.84, 0.54, 0.08), (LRW / 2 - 0.55, y1 - 0.45, 0.3), M["dark"], bevel=0.03, segs=2)]
    part("Room", rm, root)
    # hanging lamp (the one warm light; art-director 1e)
    lz = LRH - 0.75
    part("Lamp", [cyl("cord", 0.012, 0.6, (0, 1.2, LRH - 0.3), M["dark"], verts=8, bevel=0.0),
                  lathe("shade", [(0.04, lz + 0.42), (0.06, lz + 0.42), (0.07, lz + 0.36), (0.26, lz + 0.18), (0.27, lz + 0.15),
                                  (0.25, lz + 0.15)], [M["dark"]], loc=(0, 1.2, 0), verts=24, cap_start=False, cap_end=False),
                  sphere("bulb", 0.09, (0, 1.2, lz + 0.17), M["bulb"], segs=16, rings=10)], root)
    empty("SignText", (0, -0.315, LDH + 0.58), root)
    empty("Buzzer", (LDW / 2 + 0.42, -0.11, 1.32), root)
    empty("CounterSpot", (0, 0.6, 0), root)   # Prop_LeftyCounter, front at the threshold
    empty("LeftySpot", (0, 1.35, 0), root)    # Lefty stands here, facing -Y (out to the alley)
    return root

def build_lefty_counter():
    M = lefty_mats()
    root = empty("Prop_LeftyCounter")
    # 1.7 wide so the inward-opening door clears it (door 2.1, opens along the room's left wall)
    b = [box("top", (1.7, 0.66, 0.08), (0, 0, 1.01), M["floor"], bevel=0.03, segs=3),
         box("front", (1.6, 0.12, 0.92), (0, -0.25, 0.48), M["steel"], bevel=0.04, segs=3),
         box("sideL", (0.12, 0.6, 0.92), (0.76, 0.0, 0.48), M["steel"], bevel=0.04, segs=3),
         box("sideR", (0.12, 0.6, 0.92), (-0.76, 0.0, 0.48), M["steel"], bevel=0.04, segs=3),
         box("kick", (1.56, 0.1, 0.12), (0, -0.22, 0.06), M["dark"], bevel=0.03, segs=2),
         box("shelf", (1.5, 0.5, 0.05), (0, 0.05, 0.45), M["wood"], bevel=0.02, segs=2),
         # a cash tray and a bell on the counter
         box("tray", (0.4, 0.28, 0.06), (0.4, 0.05, 1.07), M["dark"], bevel=0.02, segs=2),
         lathe("bell", [(0.09, 1.05), (0.1, 1.06), (0.09, 1.09), (0.06, 1.13), (0.02, 1.15), (0.02, 1.18), (0, 1.19)],
               [M["steel"]], loc=(-0.45, -0.1, 0), verts=24)]
    part("Body", b, root)
    return root

# (name, builder, LOD0 cap, LOD1 cap or None). Shell caps from the art-director's M1 list (8,000 per room).
ASSETS = [("Int_MotelRoom", build_motel_room, 8000, None), ("Prop_MotelBed", build_bed, 3000, 1000),
          ("Prop_Nightstand", build_nightstand, 3000, 1000), ("Prop_FuneralCard", build_card, 1500, None),
          ("Prop_PackBench", build_packbench, 3000, 1000), ("Prop_Wardrobe", build_wardrobe, 2000, 700),
          ("Int_LeftyDoor", build_lefty_door, 8000, None), ("Prop_LeftyCounter", build_lefty_counter, 2000, 700)]

def main():
    report = []
    for name, fn, cap, cap1 in ASSETS:
        if not wanted(name): continue
        reset(); root = fn()
        raw = tris([c for c in root.children if c.type == "MESH"])
        n = fit(root, cap)
        lo = tris(lod1(root, 0.3)) if cap1 else 0
        nm = len({m.name for o in bpy.data.objects if o.type == "MESH" for m in o.data.materials})
        export(name, budget=cap, lod1_budget=cap1); write_meta(name)
        report.append("%-20s raw %6d  LOD0 %6d / %6d  LOD1 %5d / %s  mats %d  children %s" % (
            name, raw, n, cap, lo, cap1 or "-", nm,
            ",".join(sorted(c.name for c in root.children if not c.name.startswith("_") and not c.name.endswith("_LOD1")))))
    print("\n".join(report))

def built(name):
    for n, fn, cap, cap1 in ASSETS:
        if n == name:
            r = fn(); fit(r, cap); return r

def renders():
    os.makedirs(PREV, exist_ok=True)
    # Room 7 furnished, seen from the door; a hole in the ceiling is not needed (camera inside)
    reset()
    room = built("Int_MotelRoom")
    for nm, loc, rz in (("Prop_MotelBed", (2.55, 2.6, 0), 0), ("Prop_Nightstand", (1.15, 3.6, 0), 0),
                        ("Prop_PackBench", (-0.1, 3.55, 0), 0), ("Prop_Wardrobe", (-0.88, 1.6, 0), 90),
                        ("Prop_FuneralCard", (2.9, 2.85, 0.79), -20)):
        r = built(nm); r.location = loc; r.rotation_euler = (0, 0, R(rz))
    sun = bpy.data.lights.new("roomlight", "POINT"); sun.energy = 400; sun.color = (1.0, 0.95, 0.84)
    lo = bpy.data.objects.new("roomlight", sun); bpy.context.collection.objects.link(lo); lo.location = (1.3, 2.0, 2.6)
    render(os.path.join(PREV, "int_motel_room.png"), (0.1, 0.25, 1.75), (2.0, 3.0, 0.8), lens=18)
    render(os.path.join(PREV, "int_motel_room2.png"), (3.3, 0.45, 1.9), (0.0, 2.6, 0.9), lens=18)
    # from the bed (about 3 m) toward the door: the inside "7" plate must read
    render(os.path.join(PREV, "int_motel_door.png"), (2.2, 2.9, 1.6), (0.0, 0.0, 1.5), lens=24)
    # the motel props on their own, outside, for silhouette and bevel checks
    reset(); ground()
    for nm, loc, rz in (("Prop_MotelBed", (0, 0.6, 0), -15), ("Prop_Nightstand", (-1.75, 1.4, 0), 0),
                        ("Prop_PackBench", (-2.4, -0.8, 0), 20), ("Prop_Wardrobe", (2.3, 1.2, 0), -25)):
        r = built(nm); r.location = loc; r.rotation_euler = (0, 0, R(rz))
    render(os.path.join(PREV, "int_motel_props.png"), (0.3, -6.2, 2.8), (0, 0.3, 0.8), lens=30)
    reset(); ground(4)
    built("Prop_FuneralCard").rotation_euler = (0, 0, R(-25))
    render(os.path.join(PREV, "int_funeral_card.png"), (0.25, -0.5, 0.3), (0, 0, 0.08), lens=50)
    # Lefty's door from the alley, open, counter in the doorway
    reset(); ground()
    wl = mat("#ddc6ff")   # stand-in for Bld_arcade's back wall, with the door hole
    for sx in (-1, 1): box("arcadewall", (2.95, 0.4, 5.5), (sx * (LDW / 2 + 0.24 + 1.475 - 0.1), 0.2, 2.75), wl, bevel=0.05)
    box("arcadewall", (LDW + 0.4, 0.4, 5.5 - LDH - 0.2), (0, 0.2, (5.5 + LDH + 0.2) / 2), wl, bevel=0.05)
    r = built("Int_LeftyDoor")
    c = built("Prop_LeftyCounter"); c.location = (0, 0.6, 0)
    render(os.path.join(PREV, "int_lefty_closed.png"), (2.2, -5.5, 2.0), (0, 0.5, 1.6), lens=30)
    bpy.data.objects["Door"].rotation_euler = (0, 0, R(95))   # opens inward
    render(os.path.join(PREV, "int_lefty_open.png"), (0.9, -4.2, 1.75), (0, 1.5, 1.4), lens=30)

if __name__ == "__main__":
    main()
    if "--render" in sys.argv or os.environ.get("SNOW_RENDER"):
        renders()
