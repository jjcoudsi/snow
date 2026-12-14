# SNOW town buildings: one FBX per Town.cs BuildingDef (Bld_<id>), facing -Y, origin at ground centre.
# Footprint matches Town.MakeBuilding: w = 27.6 m, depth = 18.6 m, height = def.h (colliders still fit).
# Each FBX: root empty Bld_<id> > Body (+Body_LOD1), SignBoard (+SignBoard_LOD1, game writes text on it), Door empty.
# Church also has Roof (+Roof_LOD1: rim slab, deck, spire); garage/depot have RollDoor (+RollDoor_LOD1: slab + slats),
# so Resources/Data/town_materials.json can map them by part name (TownMaterials.For: renderer name prefix).
# Run: python3 buildings.py   (SNOW_RENDER=1 also renders previews to previews/bld_*.png)
import sys, os, math, random, hashlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import bpy, bmesh

W, D = 27.6, 18.6          # Town.cs: block 37 x 31 minus inset 4.7 each side, minus 3 m on the street side
TX, TY = 0.988, 0.982      # wall taper toward the roof (slightly wonky, chunky)
TRI_BUDGET = 19500         # art bible 6: building LOD0 20k

# (id, wall, trim, height, signBg) straight from Town.cs DEFS
DEFS = [
    ("motel", "#ffb3a7", "#e2574c", 7, "#ffdf6b"),
    ("diner", "#fff0a8", "#e9a23b", 6, "#ff6b6b"),
    ("apts", "#b9eedb", "#3fae8c", 12, "#3fae8c"),
    ("garage", "#d4cfc8", "#8a8279", 6, "#555555"),
    ("laundro", "#cfe0ff", "#5b7fe0", 6, "#5b7fe0"),
    ("police", "#e3e8f2", "#2d3e6b", 9, "#2d3e6b"),
    ("apts2", "#ffd0e6", "#d0609a", 11, "#d0609a"),
    ("arcade", "#ddc6ff", "#7a4fd6", 7, "#1b1036"),
    ("shops", "#fff3d1", "#d1a640", 6, "#d1a640"),
    ("church", "#f7f1e6", "#a8764e", 9, "#a8764e"),
    ("depot", "#eaf7ff", "#2f7fe0", 8, "#2f7fe0"),
]


def shade(hexc, amt):
    h = hexc.lstrip("#")
    return "#" + "".join("%02x" % max(0, min(255, int(h[i:i + 2], 16) + amt)) for i in (0, 2, 4))


def build(d, off=(0, 0)):
    bid, wall, trim, h, sbg = d
    rng = random.Random(bid)
    M = {"wall": mat(wall, smooth=0.3), "plinth": mat(shade(wall, -40), smooth=0.3), "trim": mat(trim, smooth=0.3),
         "glass": mat("#9fd4ff", smooth=0.9), "wood": mat("#6b4a33", smooth=0.3), "white": mat("#ffffff", smooth=0.4),
         "grey": mat("#c9ccd6", metal=0.4, smooth=0.45)}
    P = []
    PARTS = {"Roof": [], "RollDoor": []}   # pieces that ship as their own child (material mapping by part name)

    def bx(size, loc, m, bevel=None, segs=3, rot=(0, 0, 0), taper=None, into=None):
        if bevel is None: bevel = max(0.05, min(0.6, min(size) * 0.3))
        o = box("p", size, loc, M[m], bevel=bevel, segs=segs, rot=rot, taper=taper); (PARTS[into] if into else P).append(o); return o

    def cy(r, hh, loc, m, axis="Z", r2=None, verts=24, bevel=0.05, into=None):
        o = cyl("p", r, hh, loc, M[m], axis=axis, verts=verts, bevel=bevel, r2=r2); (PARTS[into] if into else P).append(o); return o

    def sp(r, loc, m, scale=(1, 1, 1), segs=None, rings=None):
        o = sphere("p", r, loc, M[m], scale=scale, segs=segs, rings=rings); P.append(o); return o

    fy = lambda z: -(D / 2) * (1 - (1 - TY) * z / h)       # front (-Y) wall surface at height z
    sx = lambda z: (W / 2) * (1 - (1 - TX) * z / h)        # side wall surface

    def place(face, c, a, n, z):
        if face == "F": return (c + a, fy(z) - n, z)
        if face == "B": return (c + a, -fy(z) + n, z)
        if face == "R": return (sx(z) + n, c + a, z)
        return (-sx(z) - n, c + a, z)

    def sz(face, a, n, z): return (a, n, z) if face in "FB" else (n, a, z)

    # ---- shell, plinth, roof ----
    big = 1.2 if bid == "diner" else 0.6
    bx((W, D, h), (0, 0, h / 2), "wall", bevel=big, segs=4, taper=(TX, TY))
    bx((W + 0.3, D + 0.3, 0.9), (0, 0, 0.45), "plinth", bevel=0.3)
    roof = "Roof" if bid == "church" else None    # church: clay-tile roof (bible 9.4) needs its own renderer
    bx((W * TX + 0.6, D * TY + 0.6, 0.6), (0, 0, h + 0.15), "trim", bevel=0.28, rot=(0, 0, 0.35), into=roof)
    bx((W * TX - 1, D * TY - 1, 0.3), (0, 0, h + 0.4), "plinth", bevel=0.14, into=roof)
    # roof clutter: AC box + fan, vent stack, water tower (h >= 9) or dome
    bx((2.6, 2.0, 1.4), (-W / 4, 1.5, h + 1.15), "grey", bevel=0.35, rot=(0, 0, 4))
    cy(0.6, 0.3, (-W / 4, 1.5, h + 1.9), "plinth", bevel=0.1)
    bx((1.8, 1.4, 1.0), (-W / 4 + 3.4, 4.5, h + 0.95), "grey", bevel=0.3, rot=(0, 0, -7))
    cy(0.3, 1.6, (W / 2 - 3.5, 5.5, h + 1.2), "grey")
    cy(0.45, 0.35, (W / 2 - 3.5, 5.5, h + 2.0), "trim", bevel=0.12)
    if h >= 9 and bid != "church":
        tx, ty = W / 4, 3.0
        for a in (-1, 1):
            for c in (-1, 1): cy(0.14, 2.4, (tx + a * 0.85, ty + c * 0.85, h + 1.6), "wood", verts=12)
        cy(1.35, 2.0, (tx, ty, h + 3.6), "wood", bevel=0.3)
        cy(1.4, 0.25, (tx, ty, h + 3.1), "white", bevel=0.1)
        cy(1.55, 1.0, (tx, ty, h + 5.0), "trim", r2=0.25, bevel=0.15)
    elif bid not in ("diner", "arcade", "depot", "laundro"):
        sp(0.9, (W / 4, 2.0, h + 0.7), "white", scale=(1.8, 1.8, 1.1))
    # downpipe on the right front corner (leans with the wall), brackets, elbow
    lean = math.atan((D / 2) * (1 - TY) / h)
    pz = (h + 0.9) / 2
    p = cy(0.18, h - 0.6, (W / 2 - 1.1, fy(pz) - 0.12, pz), "grey"); p.rotation_euler.x = -lean
    for z in (1.6, h * 0.55):
        bx((0.5, 0.35, 0.2), (W / 2 - 1.1, fy(z) - 0.08, z), "grey", bevel=0.08)
    sp(0.25, (W / 2 - 1.1, fy(h) - 0.2, h + 0.1), "grey", segs=16, rings=10)
    bx((0.6, 0.45, 0.25), (W / 2 - 1.1, fy(0.4) - 0.35, 0.95), "grey", bevel=0.1)

    # ---- facade parts ----
    def window(face, c, cz, gw=2.0, gh=1.6, simple=False, awning=False, arch=False):
        gw += rng.uniform(-0.08, 0.08); cz += rng.uniform(-0.05, 0.05); fb = 0.28
        bx(sz(face, gw + 0.1, 0.24, gh + 0.1), place(face, c, 0, 0.0, cz), "glass", bevel=0.04, segs=1)
        bx(sz(face, gw + 2 * fb + 0.5, 0.6, 0.26), place(face, c, 0, 0.14, cz - gh / 2 - 0.13), "trim", bevel=0.1, segs=2)
        if simple: return
        for s in (-1, 1):
            bx(sz(face, fb, 0.42, gh + 0.2), place(face, c, s * (gw / 2 + fb / 2), 0.06, cz), "white", bevel=0.1, segs=2)
        if arch:
            o = cy(gw / 2 + fb, 0.44, place(face, c, 0, 0.06, cz + gh / 2), "trim", axis="X" if face in "FB" else "Y", bevel=0.1)
        else:
            bx(sz(face, gw + 2 * fb + 0.3, 0.5, 0.3), place(face, c, 0, 0.1, cz + gh / 2 + 0.12), "trim", bevel=0.12, segs=2)
        if gw >= 2.5: bx(sz(face, 0.16, 0.3, gh), place(face, c, 0, 0.03, cz), "white", bevel=0.06, segs=2)
        if awning:
            rot = {"F": (14, 0, 0), "B": (-14, 0, 0), "R": (0, 14, 0), "L": (0, -14, 0)}[face]
            bx(sz(face, gw + 0.9, 1.2, 0.16), place(face, c, 0, 0.5, cz + gh / 2 + 0.55), "trim", bevel=0.07, rot=rot)

    def awning(c, z, width, depth=1.9, stripes=6):
        t = math.radians(14); y0 = fy(z) + 0.15
        for k in range(stripes):
            x = c - width / 2 + (k + 0.5) * width / stripes
            bx((width / stripes + 0.01, depth, 0.18), (x, y0 - depth / 2 * math.cos(t), z), "trim" if k % 2 == 0 else "white",
               bevel=0.06, segs=2, rot=(14, 0, 0))
        cy(0.17, width + 0.1, (c, y0 - depth * math.cos(t), z - depth / 2 * math.sin(t)), "trim", axis="Y", bevel=0.06)

    def door(c=0.0, canopy=True):
        z0 = 0.4
        bx((2.1, 0.3, 2.7), (c, fy(1.7) - 0.02, z0 + 1.35), "wood", bevel=0.08)
        bx((1.1, 0.14, 0.6), (c, fy(2.5) - 0.17, z0 + 2.0), "glass", bevel=0.05, segs=2)
        bx((1.2, 0.14, 0.9), (c, fy(1.2) - 0.17, z0 + 0.8), "wood", bevel=0.06)
        cy(0.13, 0.25, (c + 0.7, fy(1.7) - 0.25, z0 + 1.3), "grey", axis="X", verts=16)
        for s in (-1, 1): bx((0.34, 0.5, 2.95), (c + s * 1.22, fy(1.7) - 0.05, z0 + 1.45), "trim", bevel=0.12)
        bx((3.1, 0.6, 0.42), (c, fy(3.3) - 0.08, z0 + 2.95), "trim", bevel=0.15)
        bx((3.8, 1.7, 0.22), (c, fy(0) - 0.85, 0.11), "plinth", bevel=0.08)
        bx((3.2, 1.0, 0.22), (c, fy(0) - 0.5, 0.31), "plinth", bevel=0.08)
        if canopy: awning(c, 3.75, 4.4)
        empty("Door", (c, fy(1.75) - 0.17, z0 + 1.35))

    def rolldoor(c, wd, hg):
        bx((wd, 0.3, hg), (c, fy(hg / 2), 0.15 + hg / 2), "grey", bevel=0.08, into="RollDoor")
        for k in range(4): bx((wd - 0.3, 0.2, 0.22), (c, fy(1) - 0.2, 0.9 + k * (hg - 1.0) / 3.5), "plinth", bevel=0.08, segs=2, into="RollDoor")
        for s in (-1, 1): bx((0.4, 0.55, hg + 0.4), (c + s * (wd / 2 + 0.15), fy(2) - 0.05, 0.2 + hg / 2), "trim", bevel=0.14)
        bx((wd + 1.1, 0.7, 0.55), (c, fy(hg) - 0.1, hg + 0.35), "trim", bevel=0.18)

    def shopfront(c, wd=5.2, hg=2.4):
        z = 1.0 + hg / 2
        bx((wd, 0.24, hg), (c, fy(z), z), "glass", bevel=0.05, segs=2)
        for s in (-1, 1): bx((0.32, 0.45, hg + 0.3), (c + s * (wd / 2 + 0.12), fy(z) - 0.06, z), "white", bevel=0.12, segs=2)
        bx((0.18, 0.3, hg), (c, fy(z) - 0.04, z), "white", bevel=0.06, segs=2)
        bx((wd + 0.8, 0.6, 0.35), (c, fy(1) - 0.12, 0.95), "trim", bevel=0.14)
        awning(c, 3.85, wd + 0.8)

    def porthole(c, cz):
        cy(1.05, 0.44, (c, fy(cz) - 0.05, cz), "white", axis="X", bevel=0.15)
        sp(0.8, (c, fy(cz) - 0.2, cz), "glass", scale=(1, 0.4, 1))
        bx((0.3, 0.3, 0.6), (c - 1.1, fy(cz) - 0.15, cz), "grey", bevel=0.1)

    def balcony(c, cz):
        bx((3.2, 1.6, 0.28), (c, fy(cz) - 0.7, cz - 1.05), "plinth", bevel=0.12)
        bx((3.2, 0.24, 0.95), (c, fy(cz) - 1.4, cz - 0.5), "trim", bevel=0.1)

    # ---- windows layout ----
    rows = max(1, int(math.floor((h - 1.5) / 3)))
    zs = h - 1.3
    xs = [-W / 2 + 2.2 + k * 3.4 for k in range(7)]
    ground = {"diner": "wide", "garage": "roll", "laundro": "port", "arcade": "shop", "shops": "shop", "depot": "roll"}.get(bid, "std")
    gw, gh = (1.4, 2.2) if bid == "church" else (2.0, 1.6)
    arch = bid == "church"
    for r in range(rows):
        cz = 2.4 + r * 3
        for i, x in enumerate(xs):
            front = True
            if abs(cz - zs) < gh / 2 + 1.5 and abs(x) < 4.5 + gw / 2 + 0.4: front = False      # under the sign
            if r == 0 and (abs(x) < 2.8 or ground != "std"): front = False                     # door / storefront
            if bid == "church" and r == 1 and abs(x) < 2.8: front = False                      # rose window
            if bid == "motel" and r == 0 and abs(x) > 6: front = False                         # room doors
            if front:
                window("F", x, cz, gw, gh, awning=(r == 0 and bid not in ("motel", "police", "church")), arch=arch)
                if r > 0 and bid in ("apts", "apts2") and i % 2 == 0: balcony(x, cz)
            if bid == "arcade" and r == 0 and i in (3, 4): continue   # Lefty's annex covers the back wall here (M1-20 R3)
            if r == 0 or i % 2 == 0: window("B", x, cz, gw, gh, simple=True)
        for yy in ((-4.2, 4.2) if h >= 9 else (-5.0, 0.0, 5.0)):
            for f in ("R", "L"):
                window(f, yy, cz, gw, gh, simple=(f == "L" and r > 0), arch=arch)

    # ---- ground floor per building ----
    door(0.0, canopy=bid not in ("motel", "police", "arcade"))
    if ground == "wide":
        for x in (-10.0, -5.6, 5.6, 10.0): window("F", x, 2.2, 3.0, 1.9, awning=True)
        bx((W - 1.4, 0.32, 0.38), (0, fy(3.85) - 0.1, 3.85), "grey", bevel=0.15)
    elif ground == "roll":
        if bid == "garage":
            rolldoor(-7.6, 5.4, 3.6); rolldoor(7.6, 5.4, 3.6)
        else:
            rolldoor(-7.6, 6.4, 4.2)
            bx((8.0, 2.4, 1.1), (-7.6, fy(0) - 1.0, 0.55), "plinth", bevel=0.3)
            for s in (-1, 1): bx((0.5, 0.4, 0.6), (-7.6 + s * 2.6, fy(0) - 2.15, 0.7), "wood", bevel=0.15)
            window("F", 7.6, 2.4); window("F", 11.0, 2.4)
    elif ground == "port":
        for x in (-10.4, -6.2, 6.2, 10.4): porthole(x, 2.2)
    elif ground == "shop":
        for x in (-8.6, 8.6): shopfront(x, 6.0 if bid == "shops" else 5.2)
        if bid == "shops":
            for x in (-4.4, 4.4): bx((0.7, 0.7, 3.8), (x, fy(2) - 0.2, 1.9), "trim", bevel=0.25)

    # ---- per-building character ----
    if bid == "motel":   # walkway canopy on posts, upper room doors
        bx((W - 3.0, 2.6, 0.3), (0, fy(3.6) - 1.2, 3.6), "trim", bevel=0.14)
        bx((W - 3.0, 0.2, 0.85), (0, fy(4.2) - 2.35, 4.2), "white", bevel=0.09)
        for x in (-12.0, -6.0, 6.0, 12.0): cy(0.18, 3.6, (x, fy(1.8) - 2.3, 1.8), "white")
        for x in (-11.5, -7.8, 7.8, 11.5):
            bx((1.6, 0.25, 2.2), (x, fy(4.9), 4.9), "wood", bevel=0.08)
            if x == ROOM7_X: continue   # Room 7: a real doorway (cut_door below), Int_MotelRoom's door fills it
            bx((1.6, 0.25, 2.2), (x, fy(1.6), 1.55), "wood", bevel=0.08)
            cy(0.12, 0.2, (x + 0.5, fy(1.6) - 0.15, 1.5), "grey", axis="X", verts=16)
        bx((1.4, 1.0, 1.6), (-4.3, fy(0) - 0.7, 1.3), "white", bevel=0.25)    # ice machine
    elif bid == "diner":  # giant coffee cup on the roof
        cy(1.3, 1.8, (3.0, 1.0, h + 1.5), "white", r2=1.55, bevel=0.2)
        cy(1.35, 0.15, (3.0, 1.0, h + 2.38), "wood", bevel=0.05)
        bx((0.35, 0.9, 1.2), (4.55, 1.0, h + 1.5), "white", bevel=0.16)
        cy(2.0, 0.25, (3.0, 1.0, h + 0.65), "white", bevel=0.1)
    elif bid == "police":  # portico, siren on the roof, flagpole
        for s in (-1, 1): cy(0.38, 3.6, (s * 2.4, fy(1.8) - 1.7, 1.8), "white")
        bx((6.2, 2.4, 0.5), (0, fy(3.8) - 1.0, 3.85), "trim", bevel=0.2)
        bx((1.6, 1.6, 0.5), (0, -2.0, h + 0.8), "trim", bevel=0.18)
        sp(0.6, (0, -2.0, h + 1.15), "glass", scale=(1, 1, 0.9))
        cy(0.1, 5.0, (-W / 2 + 2.0, fy(h) + 1.5, h + 3.0), "grey", verts=16)
        bx((1.8, 0.15, 1.1), (-W / 2 + 2.95, fy(h) + 1.5, h + 4.8), "trim", bevel=0.06, rot=(0, 0, 8))
    elif bid in ("apts", "apts2"):  # satellite dish
        sp(0.7, (-W / 4 + 3.0, -3.0, h + 1.4), "white", scale=(1, 0.35, 1))
        cy(0.1, 1.0, (-W / 4 + 3.0, -2.8, h + 0.8), "grey", verts=16)
    elif bid == "arcade":  # marquee with bulbs, giant joystick
        bx((7.4, 1.6, 0.7), (0, fy(3.7) - 0.7, 3.75), "trim", bevel=0.25)
        for k in range(5): sp(0.22, (-2.8 + k * 1.4, fy(3.7) - 1.5, 3.75), "white", segs=16, rings=10)
        bx((3.0, 3.0, 0.8), (2.5, 0, h + 0.85), "plinth", bevel=0.3)
        cy(0.22, 2.2, (2.5, 0, h + 2.2), "grey")
        sp(0.75, (2.5, 0, h + 3.5), "trim")
        cy(0.45, 0.4, (3.7, -0.8, h + 1.3), "trim", bevel=0.12)
    elif bid == "laundro":  # steam vents
        for x in (2.0, 6.0):
            cy(0.45, 1.6, (x, 2.0, h + 1.2), "grey")
            cy(0.6, 0.3, (x, 2.0, h + 2.05), "grey", bevel=0.12)
            sp(0.7, (x + 0.2, 2.0, h + 2.9), "white", scale=(1.2, 1.0, 0.8), segs=16, rings=10)
    elif bid == "church":  # bell tower + spire, rose window
        bx((4.0, 4.0, 2.6), (0, 1.0, h + 1.6), "wall", bevel=0.4)
        bx((4.5, 4.5, 0.4), (0, 1.0, h + 2.9), "trim", bevel=0.18)
        for f in (-1, 1): bx((1.4, 4.1, 1.6), (0, 1.0, h + 1.8), "wood", bevel=0.2) if f > 0 else None
        cyl_o = cy(2.9, 2.0, (0, 1.0, h + 4.1), "trim", r2=0.12, verts=4, bevel=0.15, into="Roof"); cyl_o.rotation_euler.z = math.radians(45)
        cy(1.35, 0.45, (0, fy(5.4) - 0.05, 5.4), "trim", axis="X", bevel=0.15)
        cy(1.0, 0.5, (0, fy(5.4) - 0.1, 5.4), "glass", axis="X", bevel=0.08)
        bx((0.18, 0.3, 1.9), (0, fy(5.4) - 0.3, 5.4), "white", bevel=0.06, segs=2)
        bx((1.9, 0.3, 0.18), (0, fy(5.4) - 0.3, 5.4), "white", bevel=0.06, segs=2)
    elif bid == "depot":  # giant can on the roof
        cy(1.5, 3.2, (4.0, 1.5, h + 2.1), "trim", bevel=0.3)
        cy(1.35, 0.3, (4.0, 1.5, h + 3.75), "grey", bevel=0.1)
        cy(1.52, 0.6, (4.0, 1.5, h + 2.4), "white", bevel=0.1)
        bx((0.5, 0.25, 0.6), (4.3, 1.4, h + 4.0), "grey", bevel=0.1)
    elif bid == "garage":  # tyre stack
        for k in range(3): cy(0.6, 0.35, (-12.2, fy(0) - 1.2, 0.2 + k * 0.37), "plinth", bevel=0.14)

    # ---- sign: frame in the body, flat board on its own ----
    bx((9.6, 0.32, 2.7), (0, fy(zs) - 0.12, zs), "trim", bevel=0.14)
    sign = box("SignBoard", (9.0, 0.2, 2.2), (0, fy(zs) - 0.32, zs), mat(sbg, smooth=0.3), bevel=0.08, segs=3)

    # ---- assemble ----
    if bid == "motel":   # Room 7's doorway through the shell and the plinth (P[0], P[1]); SnowArt.BuildMotelRoom7 fits behind it
        # the plinth is a solid 0.9 m box under the whole footprint: pocket it out of Room 7 (pocket faces end inside the
        # room's 0.2 m walls and under its floor, and 0.2 m of plinth front stays), or its top shows at knee height
        cut_box(P[1], (ROOM7_X - 1.3, -D / 2 + 0.05, -0.2), (ROOM7_X + 3.9, -D / 2 + 4.42, 1.2))
        for o in (P[0], P[1]): cut_door(o, ROOM7_X, 1.6, 2.55, -D / 2 + 0.1)   # room floor sits on the 0.25 kerb: door 0.25..2.55
    root = empty("Bld_" + bid)
    body = join(P, "Body")
    extra = [join(PARTS[k], k) for k in ("Roof", "RollDoor") if PARTS[k]]
    nx = tris(extra) if extra else 0
    print("raw tris %s %d (+%d in %s)" % (bid, tris([body]), nx, ", ".join(o.name for o in extra) or "no extra parts"))
    if tris([body]) > TRI_BUDGET - nx: budget(body, TRI_BUDGET - nx)
    for o in [body, sign] + extra: o.parent = root
    for o in [x for x in bpy.data.objects if x.name.startswith("Door") and x.parent is None]: o.parent = root
    root.location = (off[0], off[1], 0)
    return root


ROOM7_X = -7.8   # Blender x of Room 7's door on Bld_motel's front (Unity mirrors x: SnowArt MOTEL_ROOM7_X = +7.8)

def cut_box(o, mn, mx):
    """Boolean pocket (EXACT difference) of the axis box mn..mx out of o; pocket faces take o's first material."""
    size = tuple(mx[i] - mn[i] for i in range(3)); c = tuple((mx[i] + mn[i]) / 2 for i in range(3))
    k = box("cutter", size, c, o.data.materials[0], bevel=0)
    md = o.modifiers.new("cut", "BOOLEAN"); md.operation = "DIFFERENCE"; md.solver = "EXACT"; md.object = k
    bake(o); bpy.data.objects.remove(k)

def cut_door(o, x, w, h, y_back):
    """Opens a w x h doorway in closed box o's front (-Y) face at x: a boolean pocket back to y_back, then the
    pocket's bottom faces are deleted so the hole looks through into whatever stands behind (Int_MotelRoom)."""
    c = box("cutter", (w, 1.0, h + 0.3), (x, y_back - 0.5, (h - 0.3) / 2), o.data.materials[0], bevel=0)  # reveal faces take o's material
    md = o.modifiers.new("cut", "BOOLEAN"); md.operation = "DIFFERENCE"; md.solver = "EXACT"; md.object = c
    bake(o); bpy.data.objects.remove(c)
    bm = bmesh.new(); bm.from_mesh(o.data); mw = o.matrix_world
    dead = []
    for f in bm.faces:
        cc = mw @ f.calc_center_median()
        if abs(cc.y - y_back) < 0.01 and f.normal.y < -0.9 and abs(cc.x - x) < w / 2 and cc.z < h: dead.append(f)
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    bm.to_mesh(o.data); bm.free()
    print("cut_door %s: removed %d pocket faces" % (o.name, len(dead)))

def meta(path):
    if path is None: return  # skipped by SNOW_ONLY
    rel = os.path.relpath(path, ROOT).replace(os.sep, "/")
    with open(path + ".meta", "w") as f:
        f.write("fileFormatVersion: 2\nguid: %s\n" % hashlib.md5(("snow:" + rel).encode()).hexdigest())


if __name__ == "__main__":
    for d in DEFS:
        reset()
        root = build(d)
        lod1(root, 0.3)
        meta(export("Bld_" + d[0]))
    if "--render" in sys.argv or os.environ.get("SNOW_RENDER"):
        prev = os.path.join(os.path.dirname(os.path.abspath(__file__)), "previews"); os.makedirs(prev, exist_ok=True)
        for gi, grp in enumerate((DEFS[0:4], DEFS[4:8], DEFS[8:11])):
            reset()
            for k, d in enumerate(grp): build(d, (k * 34.0, 0))
            cx = (len(grp) - 1) * 17.0
            render(os.path.join(prev, "bld_%d.png" % (gi + 1)), (cx - 22, -88 - len(grp) * 6, 26), (cx, 0, 3), lens=26, size=(1400, 750))
