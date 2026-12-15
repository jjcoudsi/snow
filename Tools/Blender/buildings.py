# SNOW town buildings: one FBX per Town.cs BuildingDef (Bld_<id>), facing -Y, origin at ground centre.
# Footprint matches Town.MakeBuilding: w = 27.6 m, depth = 18.6 m, height = def.h (colliders still fit).
# Each FBX: root empty Bld_<id> > Body (+Body_LOD1), SignBoard (+SignBoard_LOD1, game writes text on it), Door empty.
# Church also has Roof (+Roof_LOD1: rim slab, deck, spire); garage/depot have RollDoor (+RollDoor_LOD1: slab + slats),
# so Resources/Data/town_materials.json can map them by part name (TownMaterials.For: renderer name prefix).
# Wave 6 district variants (Bld_house_a/b/c, Bld_warehouse, Bld_container, Bld_gas, Bld_strip_a/b, Bld_motel_b) and the
# facade variants of the core models (Bld_shops/diner/garage/apts _v1/_v2, FACADE: build(d, var=...)): VARIANTS below.
# Run: python3 buildings.py   or   blender -b --python buildings.py   (SNOW_RENDER=1 also renders previews to
# previews/bld_*.png and previews/dist_*.png (dist_motel_b_*, dist_facade_<core>_*: core | v1 | v2);
# SNOW_ONLY=Bld_gas,... rebuilds only those models)
import sys, os, math, random, hashlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import snowkit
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


def build(d, off=(0, 0), var=None):
    """A core building (DEFS row d). var (FACADE row, see below) makes a facade variant of it: palette, sign, awnings,
    roof props, window columns and the building's own feature change; var None builds the M1 core model unchanged."""
    bid, wall, trim, h, sbg = d
    V = var or {}
    wall, trim, sbg = V.get("wall", wall), V.get("trim", trim), V.get("sbg", sbg)
    rng = random.Random(bid + V.get("id", ""))
    M = {"wall": mat(wall, smooth=0.3), "plinth": mat(shade(wall, -40), smooth=0.3), "trim": mat(trim, smooth=0.3),
         "glass": mat("#9fd4ff", smooth=0.9), "wood": mat("#6b4a33", smooth=0.3), "white": mat("#ffffff", smooth=0.4),
         "grey": mat("#c9ccd6", metal=0.4, smooth=0.45)}
    if V: M["sign"] = mat(sbg, smooth=0.3)   # variant props in the sign colour (same material as the SignBoard)
    P = []
    PARTS = {"Roof": [], "RollDoor": [], "Deck": []}   # pieces that ship as their own child (material mapping by part name)

    def bx(size, loc, m, bevel=None, segs=3, rot=(0, 0, 0), taper=None, into=None):
        if bevel is None: bevel = max(0.05, min(0.6, min(size) * 0.3))
        o = box("p", size, loc, M[m], bevel=bevel, segs=segs, rot=rot, taper=taper); (PARTS[into] if into else P).append(o); return o

    def hb(size, loc, m, rot=(0, 0, 0)):   # hard 12-tri box, flat shaded (thin rails, balusters, slats)
        o = box("p", size, loc, M[m], bevel=0, rot=rot)
        for pl in o.data.polygons: pl.use_smooth = False
        P.append(o); return o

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
    # the roof deck: its own Deck part (town_materials maps it to M_Roof_Flat; in the plinth slot it baked to brick /
    # stucco and read as an empty lot from above)
    bx((W * TX - 1, D * TY - 1, 0.3), (0, 0, h + 0.4), "plinth", bevel=0.14, into=roof or "Deck")
    def water_tank(tx, ty):
        for a in (-1, 1):
            for c in (-1, 1): cy(0.14, 2.4, (tx + a * 0.85, ty + c * 0.85, h + 1.6), "wood", verts=12)
        cy(1.35, 2.0, (tx, ty, h + 3.6), "wood", bevel=0.3)
        cy(1.4, 0.25, (tx, ty, h + 3.1), "white", bevel=0.1)
        cy(1.55, 1.0, (tx, ty, h + 5.0), "trim", r2=0.25, bevel=0.15)

    if "roof" in V:   # facade variant: its own roof props (FACADE "roof" list, roof_props below)
        roof_props(V["roof"], h, bx, cy, sp, water_tank)
    else:
        # roof clutter: AC box + fan, vent stack, water tower (h >= 9) or dome
        bx((2.6, 2.0, 1.4), (-W / 4, 1.5, h + 1.15), "grey", bevel=0.35, rot=(0, 0, 4))
        cy(0.6, 0.3, (-W / 4, 1.5, h + 1.9), "plinth", bevel=0.1)
        bx((1.8, 1.4, 1.0), (-W / 4 + 3.4, 4.5, h + 0.95), "grey", bevel=0.3, rot=(0, 0, -7))
        cy(0.3, 1.6, (W / 2 - 3.5, 5.5, h + 1.2), "grey")
        cy(0.45, 0.35, (W / 2 - 3.5, 5.5, h + 2.0), "trim", bevel=0.12)
        if h >= 9 and bid != "church":
            water_tank(W / 4, 3.0)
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
    AWN = V.get("awn", "stripe")   # variant awnings: stripe (core), box (canvas + valance), metal (flat canopy), none

    def window(face, c, cz, gw=2.0, gh=1.6, simple=False, awning=False, arch=False, shutter=False):
        gw += rng.uniform(-0.08, 0.08); cz += rng.uniform(-0.05, 0.05); fb = 0.28
        bx(sz(face, gw + 0.1, 0.24, gh + 0.1), place(face, c, 0, 0.0, cz), "glass", bevel=0.04, segs=1)
        bx(sz(face, gw + 2 * fb + 0.5, 0.6, 0.26), place(face, c, 0, 0.14, cz - gh / 2 - 0.13), "trim", bevel=0.1, segs=2)
        if simple: return
        for s in (-1, 1):
            bx(sz(face, fb, 0.42, gh + 0.2), place(face, c, s * (gw / 2 + fb / 2), 0.06, cz), "white", bevel=0.1, segs=2)
            if shutter:   # shutter folded back beside the jamb, two rails
                hb(sz(face, 0.75, 0.14, gh + 0.1), place(face, c, s * (gw / 2 + fb + 0.42), 0.06, cz), "wood")
                for k in (-1, 1):
                    hb(sz(face, 0.6, 0.06, 0.08), place(face, c, s * (gw / 2 + fb + 0.42), 0.15, cz + k * gh / 4), "wood")
        if arch:
            o = cy(gw / 2 + fb, 0.44, place(face, c, 0, 0.06, cz + gh / 2), "trim", axis="X" if face in "FB" else "Y", bevel=0.1)
        else:
            bx(sz(face, gw + 2 * fb + 0.3, 0.5, 0.3), place(face, c, 0, 0.1, cz + gh / 2 + 0.12), "trim", bevel=0.12, segs=2)
        if gw >= 2.5: bx(sz(face, 0.16, 0.3, gh), place(face, c, 0, 0.03, cz), "white", bevel=0.06, segs=2)
        if awning and AWN in ("stripe", "box"):
            rot = {"F": (14, 0, 0), "B": (-14, 0, 0), "R": (0, 14, 0), "L": (0, -14, 0)}[face]
            bx(sz(face, gw + 0.9, 1.2, 0.16), place(face, c, 0, 0.5, cz + gh / 2 + 0.55), "trim", bevel=0.07, rot=rot)
            if AWN == "box":   # canvas valance hanging off the awning's front edge
                bx(sz(face, gw + 0.9, 0.08, 0.36), place(face, c, 0, 1.08, cz + gh / 2 + 0.25), "white", bevel=0.03, segs=1)
        elif awning and AWN == "metal":   # flat steel hood
            bx(sz(face, gw + 0.8, 0.9, 0.14), place(face, c, 0, 0.45, cz + gh / 2 + 0.4), "grey", bevel=0.05, segs=1)

    def awning(c, z, width, depth=1.9, stripes=6):
        if AWN == "none": return
        if AWN == "box":   # solid canvas awning, a valance with scallop tabs along the front
            t = math.radians(14); y0 = fy(z) + 0.15
            bx((width, depth, 0.18), (c, y0 - depth / 2 * math.cos(t), z), "trim", bevel=0.06, segs=2, rot=(14, 0, 0))
            yv = y0 - depth * math.cos(t) - 0.05; zv = z - depth / 2 * math.sin(t) - 0.2
            bx((width + 0.04, 0.08, 0.42), (c, yv, zv), "white", bevel=0.03, segs=1)
            for k in range(int(width / 0.9)):
                bx((0.5, 0.07, 0.16), (c - width / 2 + 0.45 + k * 0.9 + 0.2, yv - 0.01, zv - 0.25), "white", bevel=0.03, segs=1)
            return
        if AWN == "metal":  # flat steel canopy on two tie rods
            bx((width, depth, 0.2), (c, fy(z) - depth / 2 + 0.1, z), "grey", bevel=0.06, segs=1)
            bx((width + 0.1, 0.12, 0.42), (c, fy(z) - depth + 0.05, z), "plinth", bevel=0.04, segs=1)
            ang = math.degrees(math.atan2(1.4, depth - 0.2))
            for s in (-1, 1):
                bx((0.08, math.hypot(depth - 0.2, 1.4), 0.08), (c + s * (width / 2 - 0.4), fy(z + 0.7) - (depth - 0.2) / 2, z + 0.7),
                   "grey", bevel=0.02, segs=1, rot=(ang, 0, 0))
            return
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
        if V.get("balc_style") == "rail":   # open railing: top rail, bottom rail, balusters, side rails
            hb((3.2, 0.16, 0.14), (c, fy(cz) - 1.42, cz - 0.0), "trim")
            hb((3.2, 0.1, 0.08), (c, fy(cz) - 1.42, cz - 0.82), "trim")
            for k in range(8): hb((0.07, 0.07, 0.76), (c - 1.4 + k * 0.4, fy(cz) - 1.42, cz - 0.42), "white")
            for s in (-1, 1): hb((0.12, 1.4, 0.12), (c + s * 1.54, fy(cz) - 0.75, cz - 0.02), "trim")
            return
        bx((3.2, 0.24, 0.95), (c, fy(cz) - 1.4, cz - 0.5), "trim", bevel=0.1)

    # ---- windows layout ----
    rows = max(1, int(math.floor((h - 1.5) / 3)))
    zs = h - 1.3
    xs = V.get("cols") or [-W / 2 + 2.2 + k * 3.4 for k in range(7)]
    ground = {"diner": "wide", "garage": "roll", "laundro": "port", "arcade": "shop", "shops": "shop", "depot": "roll"}.get(bid, "std")
    gw, gh = V.get("win") or ((1.4, 2.2) if bid == "church" else (2.0, 1.6))
    arch = bid == "church"
    SIGN = V.get("sign", "std")                     # std (core), wide (long fascia board), roof (board on legs on the roof)
    shw = {"std": 4.5, "wide": 6.6}.get(SIGN)       # half width of the facade sign (None: no sign on the facade)
    BAL = V.get("balc", "even")
    for r in range(rows):
        cz = 2.4 + r * 3
        for i, x in enumerate(xs):
            front = True
            if SIGN == "std" and abs(cz - zs) < gh / 2 + 1.5 and abs(x) < shw + gw / 2 + 0.4: front = False   # under the sign
            if SIGN == "wide" and cz + gh / 2 + 0.35 > h - 1.8 and abs(x) < shw + gw / 2 + 0.4: front = False
            if r == 0 and (abs(x) < 2.8 or ground != "std"): front = False                     # door / storefront
            if bid == "church" and r == 1 and abs(x) < 2.8: front = False                      # rose window
            if bid == "motel" and r == 0 and abs(x) > 6: front = False                         # room doors
            if front:
                window("F", x, cz, gw, gh, awning=(r == 0 and bid not in ("motel", "police", "church")), arch=arch,
                       shutter=V.get("shutters") == "all" or (V.get("shutters") == "upper" and r > 0))
                if r > 0 and bid in ("apts", "apts2") and {"even": i % 2 == 0, "odd": i % 2 == 1, "all": True}.get(BAL, False):
                    balcony(x, cz)
            if bid == "arcade" and r == 0 and i in (3, 4): continue   # Lefty's annex covers the back wall here (M1-20 R3)
            if r == 0 or i % 2 == 0: window("B", x, cz, gw, gh, simple=True)
        for yy in ((-4.2, 4.2) if h >= 9 else (-5.0, 0.0, 5.0)):
            for f in ("R", "L"):
                window(f, yy, cz, gw, gh, simple=(f == "L" and r > 0), arch=arch)

    # ---- ground floor per building ----
    door(0.0, canopy=bid not in ("motel", "police", "arcade") and V.get("door_canopy", True))
    if ground == "wide":
        for x in V.get("dwin", (-10.0, -5.6, 5.6, 10.0)): window("F", x, 2.2, 3.0, 1.9, awning=True)
        bx((W - 1.4, 0.32, 0.38), (0, fy(3.85) - 0.1, 3.85), "grey", bevel=0.15)
    elif ground == "roll":
        if bid == "garage":
            for c, wd, hg in V.get("rolls", ((-7.6, 5.4, 3.6), (7.6, 5.4, 3.6))): rolldoor(c, wd, hg)
            for x in V.get("gwin", ()): window("F", x, 2.4, awning=True)
            for x in V.get("gshop", ()): shopfront(x, 5.2)
        else:
            rolldoor(-7.6, 6.4, 4.2)
            bx((8.0, 2.4, 1.1), (-7.6, fy(0) - 1.0, 0.55), "plinth", bevel=0.3)
            for s in (-1, 1): bx((0.5, 0.4, 0.6), (-7.6 + s * 2.6, fy(0) - 2.15, 0.7), "wood", bevel=0.15)
            window("F", 7.6, 2.4); window("F", 11.0, 2.4)
    elif ground == "port":
        for x in (-10.4, -6.2, 6.2, 10.4): porthole(x, 2.2)
    elif ground == "shop":
        for x, wd in V.get("shops", ((-8.6, 6.0 if bid == "shops" else 5.2), (8.6, 6.0 if bid == "shops" else 5.2))): shopfront(x, wd)
        if bid == "shops":
            for x in V.get("piers", (-4.4, 4.4)): bx((0.7, 0.7, 3.8), (x, fy(2) - 0.2, 1.9), "trim", bevel=0.25)

    if V.get("band"):   # cornice band across the front (variants whose sign is on the roof)
        bx((W - 0.8, 0.36, 0.3), (0, fy(h - 0.5) - 0.1, h - 0.5), "trim", bevel=0.1, segs=2)

    # ---- per-building character (a facade variant names its own: FACADE "char") ----
    bid0 = bid; bid = V.get("char", bid)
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

    else:
        variant_char(bid, h, bx, cy, sp, fy)
    bid = bid0

    # ---- sign: frame in the body, flat board on its own ----
    if SIGN == "std":
        bx((9.6, 0.32, 2.7), (0, fy(zs) - 0.12, zs), "trim", bevel=0.14)
        sign = box("SignBoard", (9.0, 0.2, 2.2), (0, fy(zs) - 0.32, zs), mat(sbg, smooth=0.3), bevel=0.08, segs=3)
    elif SIGN == "wide":   # long fascia board high on the wall (the game's 9 x 2.2 text sign sits in its middle)
        zw = h - 0.8
        bx((13.6, 0.32, 2.0), (0, fy(zw) - 0.12, zw), "trim", bevel=0.14)
        sign = box("SignBoard", (13.0, 0.2, 1.6), (0, fy(zw) - 0.32, zw), mat(sbg, smooth=0.3), bevel=0.08, segs=3)
    else:                  # roof sign: frame on three steel legs set back from the front edge, braced
        ys, zc = fy(h) + 1.6, h + 3.1
        for x in (-4.0, 0.0, 4.0):
            cy(0.13, 2.6, (x, ys + 0.25, h + 1.5), "grey", verts=12)
            bx((0.12, 1.6, 0.12), (x, ys + 0.9, h + 1.2), "grey", bevel=0.03, segs=1, rot=(-40, 0, 0))
        bx((9.8, 0.3, 2.9), (0, ys, zc), "trim", bevel=0.12)
        sign = box("SignBoard", (9.3, 0.2, 2.4), (0, ys - 0.2, zc), mat(sbg, smooth=0.3), bevel=0.08, segs=3)
        bx((9.8, 0.5, 0.18), (0, ys - 0.2, zc + 1.55), "grey", bevel=0.05, segs=1)                       # lamp bar

    # ---- assemble ----
    if bid == "motel":   # Room 7's doorway through the shell and the plinth (P[0], P[1]); SnowArt.BuildMotelRoom7 fits behind it
        # the plinth is a solid 0.9 m box under the whole footprint: pocket it out of Room 7 (pocket faces end inside the
        # room's 0.2 m walls and under its floor, and 0.2 m of plinth front stays), or its top shows at knee height
        cut_box(P[1], (ROOM7_X - 1.3, -D / 2 + 0.05, -0.2), (ROOM7_X + 3.9, -D / 2 + 4.42, 1.2))
        for o in (P[0], P[1]): cut_door(o, ROOM7_X, 1.6, 2.55, -D / 2 + 0.1)   # room floor sits on the 0.25 kerb: door 0.25..2.55
    root = empty(V.get("rid", "Bld_" + bid))
    body = join(P, "Body")
    extra = [join(PARTS[k], k) for k in ("Roof", "RollDoor", "Deck") if PARTS[k]]
    nx = tris(extra) if extra else 0
    print("raw tris %s %d (+%d in %s)" % (V.get("rid", bid), tris([body]), nx, ", ".join(o.name for o in extra) or "no extra parts"))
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

# ================= wave 6 district variants (docs/studio/wave6/BIGGER_TOWN.md 6, art direction C) =================
# Grounded semi-real (ART_BIBLE_C): real sizes, square walls (no taper), crisp 1-3 cm bevels; surfaces come from the
# world-space triplanar town materials (town_materials.json "models"), so nothing here needs UVs. Recolourable parts
# use SNX_<role> slots (wall / roof / paint / brand): TownDistricts.cs gives each instance its colour and, once the
# town materials are baked, swaps the slot for the textured surface in that tint.
#   Bld_house_a/b/c  8 x 9 m houses (TownDistricts.Houses: front 3 m in from the lot edge, collider = walls to the eave)
#   Bld_warehouse    27.6 x 18.6 m corrugated shed on the building footprint, RollDoor + Roof parts, loading docks
#   Bld_container    6.06 x 2.44 x 2.59 m ISO container, long axis X, SNX_paint
#   Bld_gas          kiosk + canopy + pump islands + price pylon, origin = the lot centre (TownDistricts.GasStation)
#   Bld_strip_a/b    27.6 x 18.6 m strip malls (flat parapet + cantilever canopy / clay-tile mansard + entry tower)
HOUSE_W, HOUSE_D = 8.0, 9.0
HOUSE_EAVE = {"a": 3.5, "b": 3.5, "c": 6.3}   # wall top; TownDistricts.HOUSE_H mirrors these (collider height)


def xslot(role, preview):
    """SNX_<role> recolour slot with a preview colour for the Blender renders (SnowArt swaps it at spawn)."""
    m = bpy.data.materials.get("SNX_" + role)
    if m: return m
    m = mat(preview).copy(); m.name = "SNX_" + role
    return m


def hull(name, pts, m):
    """Flat-shaded convex hull of pts (roofs, gables, hoods): a few tris, clean planar faces."""
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in pts]
    r = bmesh.ops.convex_hull(bm, input=vs)
    dead = [g for g in r["geom_interior"] + r["geom_unused"] if isinstance(g, bmesh.types.BMVert)]
    if dead: bmesh.ops.delete(bm, geom=dead, context="VERTS")
    bmesh.ops.dissolve_limit(bm, angle_limit=0.0017, verts=bm.verts, edges=bm.edges)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); me.materials.append(m)
    for p in me.polygons: p.use_smooth = False
    return o


def corrugated(name, length, height, pitch, depth, m, loc, out=-1, axis="X"):
    """Trapezoid-corrugated sheet (open, one-sided) along axis, ridges toward out (-1/+1 on the other horizontal
    axis), bottom at loc.z. 8 tris per rib."""
    n = max(1, int(round(length / pitch))); p = length / n
    prof = []
    for i in range(n):
        x0 = -length / 2 + i * p
        prof += [(x0, 0), (x0 + 0.25 * p, 0), (x0 + 0.4 * p, depth), (x0 + 0.75 * p, depth), (x0 + 0.9 * p, 0)]
    prof.append((length / 2, 0))
    vs, fs = [], []
    for a, d in prof:
        if axis == "X": vs += [(a, out * d, 0), (a, out * d, height)]
        else: vs += [(out * d, a, 0), (out * d, a, height)]
    for k in range(len(prof) - 1):
        fs.append((2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1))
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); me.update()
    # face the ridges outward: the first (flat) face's normal must point to out
    nrm = me.polygons[0].normal; comp = nrm.y if axis == "X" else nrm.x
    if comp * out < 0: me.flip_normals()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); o.location = loc; me.materials.append(m)
    for pl in me.polygons: pl.use_smooth = False
    return o


class Kit:
    """Collects the pieces of one model: P -> Body, parts[k] -> child k (material mapping by part name)."""
    def __init__(self, M, parts=("Roof", "RollDoor", "Deck")):
        self.M = M; self.P = []; self.parts = {k: [] for k in parts}

    def add(self, o, into=None):
        (self.parts[into] if into else self.P).append(o); return o

    def bx(self, size, loc, m, bevel=0.02, segs=1, rot=(0, 0, 0), into=None):
        o = box("p", size, loc, self.M[m], bevel=bevel, segs=segs, rot=rot)
        if bevel <= 0:   # bevel 0: a hard 12-tri box (flat shaded; smooth shading would round it off)
            for p in o.data.polygons: p.use_smooth = False
        return self.add(o, into)

    def cy(self, r, h, loc, m, axis="Z", verts=12, bevel=0.01, r2=None, into=None):
        return self.add(cyl("p", r, h, loc, self.M[m], axis=axis, verts=verts, bevel=bevel, segs=1, r2=r2), into)

    def hull(self, pts, m, into=None):
        return self.add(hull("p", pts, self.M[m]), into)

    def sheet(self, *a, into=None, **k):
        a = list(a); a[4] = self.M[a[4]]
        return self.add(corrugated("p", *a, **k), into)

    def finish(self, rid, sign=None, lod_budget=TRI_BUDGET):
        root = empty(rid)
        body = join(self.P, "Body")
        extra = [join(v, k) for k, v in self.parts.items() if v]
        nx = tris(extra) if extra else 0
        print("raw tris %s %d (+%d in %s)" % (rid, tris([body]), nx, ", ".join(o.name for o in extra) or "no extra parts"))
        if tris([body]) > lod_budget - nx: budget(body, lod_budget - nx)
        for o in [body] + extra + ([sign] if sign else []): o.parent = root
        for o in [x for x in bpy.data.objects if x.name.startswith("Door") and x.parent is None and x.type == "EMPTY"]: o.parent = root
        return root


class Faces:
    """Placement on the four walls of a W x D box centred on (cx, cy): face F (-Y, the front), B, R (+X), L (-X).
    a = position along the wall (x for F/B, y for R/L), n = distance out from the wall surface."""
    def __init__(self, W, D, cx=0.0, cy=0.0):
        self.W, self.D, self.cx, self.cy = W, D, cx, cy

    def at(self, f, a, n, z):
        if f == "F": return (self.cx + a, self.cy - self.D / 2 - n, z)
        if f == "B": return (self.cx + a, self.cy + self.D / 2 + n, z)
        if f == "R": return (self.cx + self.W / 2 + n, self.cy + a, z)
        return (self.cx - self.W / 2 - n, self.cy + a, z)

    @staticmethod
    def sz(f, along, normal, up):
        return (along, normal, up) if f in "FB" else (normal, along, up)


def window(K, F, f, a, zc, w, h, frame="trim", sill=True, rail=True, glass="glass", depth=0.09):
    """Residential window: glass, a frame proud of the wall, sill, head and a meeting rail (double hung)."""
    sz, at = F.sz, F.at
    K.bx(sz(f, w, 0.04, h), at(f, a, 0.0, zc), glass, bevel=0.01)
    t = 0.09
    for s in (-1, 1):
        K.bx(sz(f, t, depth, h + 2 * t), at(f, a + s * (w / 2 + t / 2), depth / 2 - 0.01, zc), frame, bevel=0.012)
    K.bx(sz(f, w + 2 * t + 0.08, depth + 0.03, 0.13), at(f, a, depth / 2, zc + h / 2 + 0.065), frame, bevel=0.015)
    if sill: K.bx(sz(f, w + 2 * t + 0.16, depth + 0.1, 0.06), at(f, a, (depth + 0.1) / 2 - 0.01, zc - h / 2 - 0.03), frame, bevel=0.012)
    if rail: K.bx(sz(f, w, 0.05, 0.05), at(f, a, 0.02, zc), frame, bevel=0.01)


def hip_roof(K, x0, x1, y0, y1, z, rise, m, t=0.18, into=None):
    """Hip roof over the rectangle (overhang already included), fascia t thick under z; ridge along the long axis."""
    w, d = x1 - x0, y1 - y0; cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    if d >= w: ridge = [(cx, y0 + w / 2, z + rise), (cx, y1 - w / 2, z + rise)]
    else: ridge = [(x0 + d / 2, cy, z + rise), (x1 - d / 2, cy, z + rise)]
    base = [(x, y, zz) for x in (x0, x1) for y in (y0, y1) for zz in (z - t, z)]
    K.hull(base + ridge, m, into)


def gable_roof(K, x0, x1, y0, y1, z, rise, m, along="Y", t=0.18, into=None):
    """Gable roof (ridge along `along`) over the rectangle (overhangs included): two t-thick slabs meeting at the
    ridge, so the gable ends stay open for gable_end's wall triangles."""
    if along == "Y":
        cx = (x0 + x1) / 2
        for xe in (x0, x1):
            K.hull([(x, y, zz) for y in (y0, y1) for (x, zz) in ((xe, z - t), (xe, z), (cx, z + rise - t), (cx, z + rise))], m, into)
    else:
        cy = (y0 + y1) / 2
        for ye in (y0, y1):
            K.hull([(x, y, zz) for x in (x0, x1) for (y, zz) in ((ye, z - t), (ye, z), (cy, z + rise - t), (cy, z + rise))], m, into)


def gable_end(K, x0, x1, y0, y1, z, rise, m, along="Y"):
    """The wall triangles under a gable roof (a prism over the wall rectangle)."""
    if along == "Y": ridge = [((x0 + x1) / 2, y, z + rise) for y in (y0, y1)]
    else: ridge = [(x, (y0 + y1) / 2, z + rise) for x in (x0, x1)]
    K.hull([(x, y, z) for x in (x0, x1) for y in (y0, y1)] + ridge, m)


# ---------------------------------------------------------------- houses
def build_house(v, off=(0, 0)):
    """Bld_house_a (one storey, hip roof, stoop with a hood), _b (one storey, street-facing gable, full-width porch),
    _c (two storeys, hip roof, entry porch, chimney). 8 x 9 m walls, front (-Y) at y = -4.5."""
    W, D = HOUSE_W, HOUSE_D; E = HOUSE_EAVE[v]; FL = 0.5    # floor / top of the foundation
    M = {"wall": xslot("wall", {"a": "#e8d6b0", "b": "#c9dde0", "c": "#e6c3b4"}[v]), "roof": xslot("roof", "#9c5a42"),
         "trim": mat("#efeae0", smooth=0.3), "found": mat("#a9a59c", smooth=0.2), "glass": mat("#9fd4ff", smooth=0.9),
         "wood": mat("#6b4a33", smooth=0.3), "grey": mat("#c9ccd6", metal=0.4, smooth=0.45), "deck": mat("#8a6a4a", smooth=0.2)}
    K = Kit(M); F = Faces(W, D)
    K.bx((W + 0.12, D + 0.12, FL), (0, 0, FL / 2), "found", bevel=0.03)
    K.bx((W, D, E - FL), (0, 0, FL + (E - FL) / 2), "wall", bevel=0.02)
    for sx in (-1, 1):
        for sy in (-1, 1): K.bx((0.16, 0.16, E - FL), (sx * (W / 2 - 0.05), sy * (D / 2 - 0.05), FL + (E - FL) / 2), "trim", bevel=0.015)
    K.bx((W + 0.08, D + 0.08, 0.24), (0, 0, E - 0.12), "trim", bevel=0.015)               # frieze board under the eave
    K.bx((W + 0.06, D + 0.06, 0.1), (0, 0, FL + 0.05), "trim", bevel=0.01)                # skirt board
    if v == "c": K.bx((W + 0.07, D + 0.07, 0.18), (0, 0, 3.45), "trim", bevel=0.015)      # belt at the second floor
    # ---- roof ----
    ov = 0.5
    if v == "b":   # gable to the street: ridge along Y, gable triangles front and back in siding, a louvre vent in front
        rise = 2.5
        gable_end(K, -W / 2, W / 2, -D / 2, D / 2, E, rise * (W / 2) / (W / 2 + ov), "wall")
        gable_roof(K, -W / 2 - ov, W / 2 + ov, -D / 2 - 0.35, D / 2 + 0.35, E + 0.05, rise, "roof", along="Y")
        K.bx((0.9, 0.08, 0.6), (0, -D / 2 - 0.03, E + 1.0), "trim", bevel=0.02)
        for k in range(3): K.bx((0.8, 0.05, 0.05), (0, -D / 2 - 0.08, E + 0.82 + k * 0.17), "grey", bevel=0.01)
        gut_faces = ("R", "L")
    else:
        rise = 2.0 if v == "a" else 2.2
        hip_roof(K, -W / 2 - ov, W / 2 + ov, -D / 2 - ov, D / 2 + ov, E + 0.05, rise, "roof")
        gut_faces = ("F", "B")
    for f in gut_faces:   # gutters along the eaves, downpipes at the corners
        L = (W if f in "FB" else D) + 2 * ov
        K.bx(F.sz(f, L, 0.14, 0.14), F.at(f, 0, ov - 0.02, E - 0.1), "grey", bevel=0.02)
        for s in (-1, 1):
            K.cy(0.045, E - 0.2, F.at(f, s * ((W if f in "FB" else D) / 2 - 0.25), 0.1, (E - 0.2) / 2), "grey", verts=8)
    # ---- front: door and windows per variant ----
    dx = {"a": 0.0, "b": -1.6, "c": 1.8}[v]
    K.bx((1.0, 0.08, 2.1), (dx, -D / 2 - 0.02, FL + 1.05), "wood", bevel=0.015)
    K.bx((0.5, 0.06, 0.6), (dx, -D / 2 - 0.06, FL + 1.55), "glass", bevel=0.01)
    for s in (-1, 1): K.bx((0.12, 0.12, 2.25), (dx + s * 0.56, -D / 2 - 0.04, FL + 1.12), "trim", bevel=0.012)
    K.bx((1.36, 0.14, 0.16), (dx, -D / 2 - 0.05, FL + 2.25), "trim", bevel=0.015)
    K.cy(0.035, 0.08, (dx + 0.38, -D / 2 - 0.1, FL + 1.0), "grey", axis="X", verts=8)
    empty("Door", (dx, -D / 2 - 0.1, FL + 1.05))
    wz = FL + 1.55
    fronts = {"a": [(-2.5, 1.5), (2.5, 1.5)], "b": [(-3.25, 0.8), (1.8, 2.2)], "c": [(-1.9, 1.7)]}[v]
    for a, w in fronts: window(K, F, "F", a, wz, w, 1.35)
    if v == "c":
        for a in (-1.9, 1.8): window(K, F, "F", a, 4.85, 1.4, 1.25)
    # sides and back (every house has a back door to the yard)
    for f in ("R", "L"):
        for a in (-2.2, 2.2): window(K, F, f, a, wz, 1.1, 1.2)
        if v == "c": window(K, F, f, 0.0, 4.85, 1.1, 1.2)
    K.bx((0.9, 0.08, 2.05), F.at("B", 1.8, 0.0, FL + 1.03), "wood", bevel=0.015)
    K.bx((1.6, 1.0, 0.22), F.at("B", 1.8, 0.5, FL - 0.11), "found", bevel=0.03)
    window(K, F, "B", -1.8, wz, 1.4, 1.2)
    if v == "c": window(K, F, "B", 0.0, 4.85, 1.4, 1.2)
    # ---- porches ----
    fy = -D / 2
    if v == "a":   # concrete stoop with two steps, a gabled hood on brackets over the door
        K.bx((2.2, 1.3, FL), (dx, fy - 0.65, FL / 2), "found", bevel=0.03)
        K.bx((1.6, 0.4, FL * 0.5), (dx, fy - 1.5, FL * 0.25), "found", bevel=0.02)
        hz = FL + 2.55
        gable_roof(K, dx - 1.0, dx + 1.0, fy - 1.0, fy, hz, 0.5, "roof", along="Y", t=0.12)
        for s in (-1, 1): K.bx((0.1, 0.7, 0.1), (dx + s * 0.85, fy - 0.38, hz - 0.18), "trim", bevel=0.01, rot=(-30, 0, 0))
    elif v == "b":   # full-width wood porch: deck, four posts, rails with balusters, a shed roof under the gable
        pd, ph = 2.0, 0.45
        K.bx((W + 0.2, pd, ph), (0, fy - pd / 2, ph / 2), "deck", bevel=0.02)
        K.bx((W + 0.2, 0.06, ph - 0.05), (0, fy - pd + 0.01, ph / 2), "trim", bevel=0.01)          # skirt
        K.bx((1.4, 0.45, ph / 2), (dx, fy - pd - 0.22, ph / 4), "deck", bevel=0.02)                 # step
        px = (-W / 2 + 0.1, dx - 0.8, dx + 0.8, W / 2 - 0.1)
        top = E - 0.55
        for x in px: K.bx((0.16, 0.16, top - ph), (x, fy - pd + 0.12, ph + (top - ph) / 2), "trim", bevel=0.015)
        K.bx((W + 0.2, 0.2, 0.22), (0, fy - pd + 0.12, top + 0.11), "trim", bevel=0.015)            # beam
        xs, y1 = (-W / 2 - 0.25, W / 2 + 0.25), fy - pd - 0.3                                         # shed roof
        K.hull([(x, fy, z) for x in xs for z in (E - 0.1, E - 0.2)] + [(x, y1, z) for x in xs for z in (top + 0.3, top + 0.2)], "roof")
        spans = [(px[0], px[1]), (px[2], px[3])]
        for x0, x1 in spans:   # rails and balusters in the two outer spans (the middle one is the entry)
            c, L = (x0 + x1) / 2, x1 - x0 - 0.16
            for zz in (ph + 0.12, ph + 0.9): K.bx((L, 0.08, 0.07), (c, fy - pd + 0.12, zz), "trim", bevel=0.01)
            n = int(L / 0.33)
            for k in range(n): K.bx((0.05, 0.05, 0.75), (x0 + 0.08 + (k + 0.5) * L / n, fy - pd + 0.12, ph + 0.5), "trim", bevel=0.008)
        for s in (-1, 1):   # side rails
            for zz in (ph + 0.12, ph + 0.9): K.bx((0.08, pd - 0.2, 0.07), (s * (W / 2 + 0.02), fy - pd / 2, zz), "trim", bevel=0.01)
    else:   # entry porch: slab, two square columns, a flat roof with a fascia
        K.bx((2.8, 1.8, FL), (dx, fy - 0.9, FL / 2), "found", bevel=0.03)
        K.bx((1.6, 0.4, FL * 0.5), (dx, fy - 2.0, FL * 0.25), "found", bevel=0.02)
        for s in (-1, 1): K.bx((0.24, 0.24, 2.55), (dx + s * 1.2, fy - 1.6, FL + 1.27), "trim", bevel=0.02)
        K.bx((3.0, 2.0, 0.26), (dx, fy - 0.95, FL + 2.68), "trim", bevel=0.03)
        K.bx((2.9, 1.9, 0.06), (dx, fy - 0.95, FL + 2.84), "roof", bevel=0.01)
        K.bx((0.9, 0.7, 2.6), (-W / 2 + 0.2, 1.5, E + 1.1), "found", bevel=0.03)                  # chimney
        K.bx((1.05, 0.85, 0.12), (-W / 2 + 0.2, 1.5, E + 2.42), "trim", bevel=0.02)
    root = K.finish("Bld_house_" + v)
    root.location = (off[0], off[1], 0)
    return root


# ---------------------------------------------------------------- warehouse
WH_EAVE, WH_RIDGE = 8.4, 9.6
WH_DOCK = (5.6, 2.4, 1.2)          # loading dock (w, out, h) in front of each roll door; TownDistricts adds its collider
WH_DOOR_X = 6.9                    # roll doors at +-6.9 (Blender x; symmetric)


def build_warehouse(off=(0, 0)):
    """Bld_warehouse: 27.6 x 18.6 m corrugated shed (walls SNX_wall, M_Metal_Corrugated in the lot's tint), low gable
    roof (Roof part), steel pilasters, two roll doors (RollDoor part) over concrete loading docks, an office door
    with a hood in the middle, clerestory windows, a sign board over the office door."""
    M = {"wall": xslot("wall", "#a9b4bd"), "conc": mat("#b5b0a6", smooth=0.2), "trim": mat("#4f5862", smooth=0.4),
         "glass": mat("#9fd4ff", smooth=0.9), "grey": mat("#c9ccd6", metal=0.4, smooth=0.45),
         "roof": mat("#a3a7aa", smooth=0.4), "rdoor": mat("#8f969c", smooth=0.4)}
    K = Kit(M); F = Faces(W, D)
    E, R = WH_EAVE, WH_RIDGE
    K.bx((W, D, E), (0, 0, E / 2), "wall", bevel=0.02)
    K.bx((W + 0.12, D + 0.12, 1.2), (0, 0, 0.6), "conc", bevel=0.03)                        # concrete dado
    gable_end(K, -W / 2, W / 2, -D / 2, D / 2, E, (R - E) * 0.97, "wall", along="X")
    gable_roof(K, -W / 2 - 0.3, W / 2 + 0.3, -D / 2 - 0.45, D / 2 + 0.45, E + 0.05, R - E, "roof", along="X", t=0.22, into="Roof")
    # roof: ridge cap, turbine vents, skylights (tilted with the slope)
    K.bx((W + 0.6, 0.5, 0.12), (0, 0, R + 0.04), "trim", bevel=0.02, into="Roof")
    pitch = math.degrees(math.atan((R - E) / (D / 2 + 0.45)))
    for x in (-9.0, 0.0, 9.0):
        K.cy(0.32, 0.5, (x, 3.0, E + 0.05 + (R - E) * (1 - 3.0 / (D / 2 + 0.45)) + 0.25), "grey", verts=12)
        K.cy(0.42, 0.45, (x, 3.0, E + 0.05 + (R - E) * (1 - 3.0 / (D / 2 + 0.45)) + 0.7), "grey", verts=12, r2=0.2)
    for x in (-11.5, -4.6, 4.6, 11.5):
        for s in (-1, 1):
            y = s * 4.5; z = E + 0.05 + (R - E) * (1 - 4.5 / (D / 2 + 0.45)) + 0.06
            K.bx((2.0, 2.6, 0.14), (x, y, z), "glass", bevel=0.02, rot=(s * pitch, 0, 0))
    # pilasters (no centre one: the office door is at x 0), corner trims
    for f in ("F", "B"):
        for a in (-13.75, -9.4, -4.4, 4.4, 9.4, 13.75): K.bx(F.sz(f, 0.3, 0.2, E - 1.2), F.at(f, a, 0.08, 1.2 + (E - 1.2) / 2), "trim", bevel=0.02)
    for f in ("R", "L"):
        for a in (-9.25, 0.0, 9.25): K.bx(F.sz(f, 0.3, 0.2, E - 1.2), F.at(f, a, 0.08, 1.2 + (E - 1.2) / 2), "trim", bevel=0.02)
    for f in ("F", "B"):   # eave gutters + downpipes
        K.bx(F.sz(f, W + 0.6, 0.22, 0.22), F.at(f, 0, 0.42, E - 0.05), "grey", bevel=0.02)
        for a in (-13.4, 13.4): K.cy(0.07, E - 0.1, F.at(f, a, 0.18, (E - 0.1) / 2), "grey", verts=8)
    # roll doors over the docks
    dw, dh, z0 = 4.2, 4.4, WH_DOCK[2]
    for sx in (-1, 1):
        x = sx * WH_DOOR_X
        K.bx((dw, 0.1, dh), (x, -D / 2 - 0.04, z0 + dh / 2), "rdoor", bevel=0.01, into="RollDoor")
        for k in range(8): K.bx((dw - 0.05, 0.05, 0.06), (x, -D / 2 - 0.1, z0 + 0.35 + k * 0.55), "rdoor", bevel=0.01, into="RollDoor")
        K.bx((dw, 0.12, 0.14), (x, -D / 2 - 0.1, z0 + 0.07), "trim", bevel=0.015, into="RollDoor")      # bottom bar
        K.bx((dw + 0.5, 0.55, 0.6), (x, -D / 2 - 0.27, z0 + dh + 0.3), "trim", bevel=0.03)              # drum hood
        for s in (-1, 1): K.bx((0.2, 0.25, dh), (x + s * (dw / 2 + 0.1), -D / 2 - 0.1, z0 + dh / 2), "trim", bevel=0.015)
        # loading dock: concrete block, steel edge, two rubber bumpers, the leveller plate
        dwk, dout, dhk = WH_DOCK
        K.bx((dwk, dout, dhk), (x, -D / 2 - dout / 2, dhk / 2), "conc", bevel=0.03)
        K.bx((dwk, 0.08, 0.08), (x, -D / 2 - dout + 0.02, dhk - 0.03), "trim", bevel=0.01)
        K.bx((dw - 0.2, 1.6, 0.04), (x, -D / 2 - 0.85, dhk + 0.01), "grey", bevel=0.01)
        for s in (-1, 1): K.bx((0.28, 0.16, 0.5), (x + s * (dw / 2 - 0.3), -D / 2 - dout - 0.06, dhk - 0.35), "trim", bevel=0.04)
        K.bx((0.5, 0.35, 0.35), (x + sx * 2.3, -D / 2 - 0.2, 6.6), "grey", bevel=0.03)                 # wall lamp
    # office door, hood, stoop, office windows
    K.bx((1.0, 0.08, 2.2), (0, -D / 2 - 0.03, 1.1 + 0.15), "trim", bevel=0.015)
    K.bx((0.2, 0.06, 0.8), (0, -D / 2 - 0.08, 1.8), "glass", bevel=0.01)
    K.bx((1.3, 0.12, 2.45), (0, -D / 2 - 0.01, 1.2), "grey", bevel=0.015)
    K.bx((2.2, 1.4, 0.15), (0, -D / 2 - 0.7, 0.075), "conc", bevel=0.02)
    K.hull([(x, y, z) for x in (-1.1, 1.1) for (y, z) in ((-D / 2, 3.0), (-D / 2, 2.85), (-D / 2 - 1.1, 2.75), (-D / 2 - 1.1, 2.6))], "trim")
    for s in (-1, 1): window(K, F, "F", s * 2.4, 2.1, 1.5, 1.1, frame="trim", rail=False)
    empty("Door", (0, -D / 2 - 0.1, 1.25))
    # clerestory strips: front bays (not the sign bay), back and sides
    for a in (-11.6, -6.9, 6.9, 11.6): window(K, F, "F", a, 7.0, 3.2, 0.7, frame="trim", rail=False)
    for a in (-11.6, -6.9, -2.2, 2.2, 6.9, 11.6): window(K, F, "B", a, 7.0, 3.2, 0.7, frame="trim", rail=False)
    for f in ("R", "L"):
        for a in (-4.6, 4.6): window(K, F, f, a, 7.0, 3.4, 0.7, frame="trim", rail=False)
    # back: one roll door (RollDoor) and a man door; side man door
    K.bx((4.0, 0.1, 4.2), (0, D / 2 + 0.04, 2.1), "rdoor", bevel=0.01, into="RollDoor")
    for k in range(7): K.bx((3.95, 0.05, 0.06), (0, D / 2 + 0.1, 0.45 + k * 0.55), "rdoor", bevel=0.01, into="RollDoor")
    K.bx((4.5, 0.5, 0.55), (0, D / 2 + 0.25, 4.5), "trim", bevel=0.03)
    K.bx((1.0, 0.08, 2.2), (6.9, D / 2 + 0.03, 1.1), "trim", bevel=0.015)
    K.bx((0.08, 1.0, 2.2), (W / 2 + 0.03, -4.6, 1.1), "trim", bevel=0.015)
    # sign: frame on two brackets, board on its own
    K.bx((9.4, 0.14, 2.5), (0, -D / 2 - 0.1, 6.9), "trim", bevel=0.03)
    sign = box("SignBoard", (9.1, 0.12, 2.25), (0, -D / 2 - 0.22, 6.9), mat("#2d3e6b", smooth=0.3), bevel=0.03, segs=1)
    root = K.finish("Bld_warehouse", sign)
    root.location = (off[0], off[1], 0)
    return root


# ---------------------------------------------------------------- container
CT_L, CT_W, CT_H = 6.06, 2.44, 2.59


def build_container(off=(0, 0)):
    """Bld_container: 20 ft ISO box, long axis X, doors at +X. Corrugated side and end sheets in SNX_paint (the yard
    gives every box its colour), frame rails and posts in paint, corner castings and lock bars dark."""
    M = {"paint": xslot("paint", "#9c4a3a"), "dark": mat("#33363b", smooth=0.35), "grey": mat("#c9ccd6", metal=0.4, smooth=0.45),
         "plate": mat("#d8d6cf", smooth=0.3)}
    K = Kit(M)
    L, Wd, H = CT_L, CT_W, CT_H
    K.bx((L - 0.24, Wd - 0.2, H - 0.24), (0, 0, H / 2), "paint", bevel=0.01)               # core (inside the sheets)
    for s in (-1, 1):
        K.sheet(L - 0.3, H - 0.3, 0.27, 0.045, "paint", (0, s * (Wd / 2 - 0.07), 0.15), out=s, axis="X")
        for zz in (0.08, H - 0.07):   # side rails
            K.bx((L, 0.14, 0.15 if zz < 1 else 0.13), (0, s * (Wd / 2 - 0.07), zz), "paint", bevel=0)
    K.sheet(Wd - 0.3, H - 0.3, 0.27, 0.04, "paint", (-L / 2 + 0.08, 0, 0.15), out=-1, axis="Y")   # front end
    for sx in (-1, 1):
        for zz in (0.08, H - 0.07): K.bx((0.14, Wd, 0.15), (sx * (L / 2 - 0.07), 0, zz), "paint", bevel=0)
        for sy in (-1, 1):
            K.bx((0.15, 0.15, H), (sx * (L / 2 - 0.075), sy * (Wd / 2 - 0.075), H / 2), "paint", bevel=0)
            for zz in (0.06, H - 0.06): K.bx((0.18, 0.17, 0.12), (sx * (L / 2 - 0.085), sy * (Wd / 2 - 0.08), zz), "dark", bevel=0)
    K.bx((L - 0.2, Wd - 0.2, 0.05), (0, 0, H - 0.02), "paint", bevel=0.01)                  # roof panel
    # doors (+X end): two leaves with three ribs each, four lock bars with cams and handles, hinges, a CSC plate
    x = L / 2 - 0.02
    for s in (-1, 1):
        y = s * (Wd / 4 - 0.04)
        K.bx((0.05, Wd / 2 - 0.12, H - 0.32), (x, y, H / 2), "paint", bevel=0)
        for zz in (0.75, 1.3, 1.85): K.bx((0.04, Wd / 2 - 0.2, 0.06), (x + 0.03, y, zz), "paint", bevel=0)
        for by in (y - 0.28, y + 0.28):
            K.cy(0.024, H - 0.3, (x + 0.08, by, H / 2), "grey", verts=8, bevel=0.005)
            K.bx((0.05, 0.05, 0.3), (x + 0.12, by + 0.07, 1.1), "grey", bevel=0)
        for zz in (0.45, 1.3, 2.15): K.bx((0.05, 0.1, 0.1), (x + 0.03, s * (Wd / 2 - 0.12), zz), "dark", bevel=0)
    K.bx((0.02, 0.22, 0.14), (x + 0.04, -Wd / 4, 0.55), "plate", bevel=0)
    root = K.finish("Bld_container")
    root.location = (off[0], off[1], 0)
    return root


# ---------------------------------------------------------------- gas station
# Laid out in TownDistricts.GasStation's lot space (Unity: x right, z toward the street, y up; origin = lot centre)
# and converted here: Blender (x, y, z) = (-x, -z, y). Keep these in step with GasStation's colliders.
GAS_KIOSK = (-4.0, -7.1, 12.0, 7.0, 4.2)        # x, z, w, d, wall height above the 0.25 lot
GAS_CANOPY = (3.0, 4.0, 14.0, 8.0, 4.6)         # x, z, w, d, underside
GAS_POSTS = [(-3.0, 0.8), (-3.0, 7.2), (9.0, 0.8), (9.0, 7.2)]
GAS_PUMPS_X = (0.5, 5.5)
GAS_PYLON = (12.0, 8.6)
GAS_CAGE = (-10.47, -9.55, 0.85, 1.75, 1.6)     # x, z, w (x), h, d (z): propane cage against the kiosk's west wall
GAS_ICE = (-10.45, -7.45, 0.8, 0.95, 1.5)       # x, z, w, h, d: ice chest beside it


def build_gas(off=(0, 0)):
    """Bld_gas: the whole Palm Strip gas station as one model (kiosk with storefront and parapet sign, canopy with a
    brand fascia and light panels, posts, pump islands with pumps, price pylon). SNX_brand takes the sign colour."""
    M = {"wall": mat("#e8e2d0", smooth=0.2), "curb": mat("#cfc8b8", smooth=0.2), "white": mat("#f4f1ea", smooth=0.45),
         "brand": xslot("brand", "#e2574c"), "glass": mat("#9fd4ff", smooth=0.9), "dark": mat("#3a3d42", smooth=0.4),
         "light": mat("#fff6dc", smooth=0.5, emit=True)}
    K = Kit(M)
    U = lambda x, y, z: (-x, -z, y)
    S = lambda sx, sy, sz: (sx, sz, sy)
    def ub(size, loc, m, **k): return K.bx(S(*size), U(*loc), m, **k)   # size / centre in lot space
    # ---- kiosk ----
    kx, kz, kw, kd, kh = GAS_KIOSK
    top = 0.25 + kh; front = kz + kd / 2
    ub((kw + 0.2, 0.45, kd + 0.2), (kx, 0.225, kz), "curb", bevel=0.03)
    ub((kw, kh - 0.2, kd), (kx, 0.45 + (kh - 0.2) / 2, kz), "wall", bevel=0.02)
    for (a, b, c, d) in ((kx, top + 0.25, kz - kd / 2 + 0.12, (kw, 0.5, 0.24)), (kx, top + 0.25, front - 0.12, (kw, 0.5, 0.24))):
        ub(d, (a, b, c), "wall", bevel=0.02)
    for sx in (-1, 1): ub((0.24, 0.5, kd), (kx + sx * (kw / 2 - 0.12), top + 0.25, kz), "wall", bevel=0.02)
    ub((kw + 0.12, 0.1, kd + 0.12), (kx, top + 0.53, kz), "dark", bevel=0.02)                     # coping
    ub((kw - 0.5, 0.06, kd - 0.5), (kx, top + 0.02, kz), "curb", bevel=0.01)                      # roof deck
    ub((kw + 0.3, 0.3, 0.6), (kx, 3.5, front + 0.3), "brand", bevel=0.03)                         # brand band
    # storefront: glass x -9.2..-3.4, double door at -2.2, small window at 0.6
    ub((5.8, 2.3, 0.06), (-6.3, 1.85, front + 0.01), "glass", bevel=0.01)
    for x in (-9.2, -7.27, -5.33, -3.4): ub((0.1, 2.5, 0.12), (x, 1.85, front + 0.04), "dark", bevel=0.01)
    for y in (0.7, 3.0): ub((5.9, 0.1, 0.12), (-6.3, y, front + 0.04), "dark", bevel=0.01)
    ub((1.8, 2.2, 0.06), (-2.2, 1.55, front + 0.01), "glass", bevel=0.01)
    for x in (-3.1, -2.2, -1.3): ub((0.08, 2.3, 0.12), (x, 1.6, front + 0.04), "dark", bevel=0.01)
    ub((1.9, 0.12, 0.12), (-2.2, 2.7, front + 0.04), "dark", bevel=0.01)
    for x in (-2.55, -1.85): ub((0.04, 0.04, 0.5), (x, 1.5, front + 0.12), "white", bevel=0.01)
    ub((1.2, 1.1, 0.06), (0.6, 1.9, front + 0.01), "glass", bevel=0.01)
    ub((1.4, 1.3, 0.1), (0.6, 1.9, front + 0.0), "dark", bevel=0.01)
    ub((1.6, 0.9, 0.8), (1.0, 0.9, front + 0.55), "white", bevel=0.05)                            # ice chest
    ub((1.5, 0.3, 0.7), (1.0, 1.4, front + 0.55), "brand", bevel=0.03)
    # back and sides: a service door, a roof AC unit, a vent
    ub((1.0, 2.1, 0.08), (kx + 3.0, 1.5, kz - kd / 2 - 0.02), "dark", bevel=0.015)
    ub((2.0, 1.1, 1.4), (kx - 2.0, top + 0.6, kz - 1.0), "white", bevel=0.05)
    K.cy(0.25, 1.2, U(kx + 3.0, top + 0.6, kz), "dark")
    # ---- back wall (it faces the north street: the Driftwood side) and the west wall: windows, a framed service
    # door, brand band and panels, meter boxes, a downspout; a propane cage and an ice chest against the west wall
    # (TownDistricts.GasStation: GAS_CAGE / GAS_ICE colliders). Lot z of the back wall face: kz - kd / 2.
    back = kz - kd / 2; west = kx - kw / 2
    ub((kw + 0.3, 0.42, 0.1), (kx, 3.55, back - 0.05), "brand", bevel=0.02)                      # brand band
    ub((kw + 0.3, 0.06, 0.12), (kx, 3.3, back - 0.06), "white", bevel=0.01)
    for wx in (-8.3, -6.0):                                                                     # office windows
        ub((1.4, 0.95, 0.05), (wx, 2.25, back - 0.02), "glass", bevel=0.01)
        for sx in (-1, 1): ub((0.08, 1.11, 0.1), (wx + sx * 0.74, 2.25, back - 0.05), "white", bevel=0.01)
        ub((1.56, 0.08, 0.1), (wx, 2.77, back - 0.05), "white", bevel=0.01)
        ub((1.66, 0.07, 0.18), (wx, 1.74, back - 0.09), "white", bevel=0.01)                     # sill
        for bx_ in (-0.45, -0.15, 0.15, 0.45): ub((0.035, 0.95, 0.035), (wx + bx_, 2.25, back - 0.11), "dark", bevel=0)  # bars
        ub((1.4, 0.035, 0.035), (wx, 2.25, back - 0.11), "dark", bevel=0)
    # a white panel with a brand border (the store's "ICE / COLD DRINKS" board, text-free)
    ub((1.9, 1.25, 0.06), (-3.45, 2.25, back - 0.03), "brand", bevel=0.01)
    ub((1.7, 1.05, 0.04), (-3.45, 2.25, back - 0.07), "white", bevel=0.01)
    for k in range(3): ub((1.2 - k * 0.25, 0.12, 0.03), (-3.45, 2.55 - k * 0.3, back - 0.1), "dark", bevel=0)
    # service door (the 1.0 x 2.1 leaf above): jambs, head, a brand hood, a lamp and a step
    dx = kx + 3.0
    for sx in (-1, 1): ub((0.12, 2.3, 0.12), (dx + sx * 0.56, 1.5, back - 0.05), "white", bevel=0.01)
    ub((1.36, 0.14, 0.12), (dx, 2.62, back - 0.05), "white", bevel=0.01)
    ub((1.5, 0.1, 0.7), (dx, 2.95, back - 0.35), "brand", bevel=0.02)
    for sx in (-1, 1): ub((0.04, 0.35, 0.04), (dx + sx * 0.6, 2.8, back - 0.55), "dark", bevel=0)
    ub((0.22, 0.14, 0.12), (dx, 3.2, back - 0.07), "light", bevel=0.01)
    ub((1.4, 0.15, 0.35), (dx, 0.33, back - 0.175), "curb", bevel=0.02)
    ub((0.06, 0.05, 0.03), (dx + 0.35, 1.35, back - 0.08), "white", bevel=0)                     # handle
    # meter boxes, conduit, downspout at the east corner
    ub((0.45, 0.6, 0.18), (0.55, 1.6, back - 0.09), "dark", bevel=0.015)
    ub((0.35, 0.45, 0.16), (1.1, 1.55, back - 0.08), "white", bevel=0.015)
    K.cy(0.03, 2.4, U(0.55, 3.1, back - 0.05), "dark", verts=6, bevel=0)
    K.cy(0.06, top + 0.5, U(1.88, (top + 0.5) / 2, back - 0.08), "white", verts=8, bevel=0)
    # west wall: brand band, a tall panel, the propane cage and the ice chest
    ub((0.1, 0.42, kd + 0.3), (west - 0.05, 3.55, kz), "brand", bevel=0.02)
    ub((0.06, 1.3, 2.4), (west - 0.03, 2.55, kz + 1.3), "brand", bevel=0.01)
    ub((0.04, 1.1, 2.2), (west - 0.07, 2.55, kz + 1.3), "white", bevel=0.01)
    cx_, cz_ = GAS_CAGE[:2]; cw_, ch_, cd_ = GAS_CAGE[2:]
    ub((cw_, 0.06, cd_), (cx_, 0.28, cz_), "dark", bevel=0)                                      # base
    ub((cw_, 0.05, cd_), (cx_, 0.25 + ch_ - 0.03, cz_), "dark", bevel=0)                         # top
    ub((cw_ - 0.04, 0.03, cd_ - 0.04), (cx_, 0.25 + ch_ * 0.52, cz_), "dark", bevel=0)           # shelf
    for sx in (-1, 1):
        for sz in (-1, 1): ub((0.05, ch_, 0.05), (cx_ + sx * (cw_ / 2 - 0.025), 0.25 + ch_ / 2, cz_ + sz * (cd_ / 2 - 0.025)), "dark", bevel=0)
    nb = 11
    for k in range(1, nb):                                                                       # mesh: bars on the open faces
        z_ = cz_ - cd_ / 2 + k * cd_ / nb
        ub((0.02, ch_ - 0.08, 0.02), (cx_ - cw_ / 2, 0.25 + ch_ / 2, z_), "dark", bevel=0)
    for k in range(1, 5):
        x_ = cx_ - cw_ / 2 + k * cw_ / 5
        for sz in (-1, 1): ub((0.02, ch_ - 0.08, 0.02), (x_, 0.25 + ch_ / 2, cz_ + sz * cd_ / 2), "dark", bevel=0)
    for y_ in (0.25 + ch_ * 0.27, 0.25 + ch_ * 0.75):
        ub((0.02, 0.02, cd_), (cx_ - cw_ / 2, y_, cz_), "dark", bevel=0)
    ub((0.04, 0.32, 1.1), (cx_ - cw_ / 2 - 0.03, 0.25 + ch_ - 0.3, cz_), "brand", bevel=0.01)    # PROPANE plate
    for lvl, y0 in enumerate((0.31, 0.25 + ch_ * 0.52 + 0.02)):
        for k in range(3):
            tz = cz_ - cd_ / 2 + (k + 0.5) * cd_ / 3
            K.cy(0.15, 0.48, U(cx_, y0 + 0.24, tz), "white", verts=12, bevel=0.03)
            K.cy(0.06, 0.08, U(cx_, y0 + 0.52, tz), "dark", verts=8, bevel=0)
    ix_, iz_ = GAS_ICE[:2]; iw_, ih_, id_ = GAS_ICE[2:]
    ub((iw_, ih_ - 0.12, id_), (ix_, 0.25 + 0.06 + (ih_ - 0.12) / 2, iz_), "white", bevel=0.04)   # merchandiser
    ub((iw_ + 0.04, 0.1, id_ + 0.04), (ix_, 0.25 + ih_ - 0.05, iz_), "dark", bevel=0.02)         # lid
    ub((iw_ - 0.2, 0.06, id_ - 0.2), (ix_, 0.25 + 0.03, iz_), "dark", bevel=0)                    # kick
    ub((0.04, 0.5, id_ - 0.2), (ix_ - iw_ / 2 - 0.01, 0.25 + ih_ * 0.55, iz_), "brand", bevel=0.01)  # ICE panel
    ub((0.03, 0.08, id_ - 0.5), (ix_ - iw_ / 2 - 0.035, 0.25 + ih_ * 0.55, iz_), "white", bevel=0)
    for sz in (-1, 1): ub((0.06, 0.05, 0.25), (ix_ - iw_ / 2 - 0.02, 0.25 + ih_ - 0.2, iz_ + sz * 0.4), "dark", bevel=0)
    # sign board on two legs over the parapet (TownDistricts puts the 7 x 1.8 text sign in front of it)
    for sx in (-1, 1): ub((0.16, 0.9, 0.16), (kx + sx * 2.8, top + 0.85, front - 0.15), "dark", bevel=0.01)
    sb = box("SignBoard", S(7.3, 2.0, 0.14), U(kx, top + 0.6 + 1.25, front - 0.08), mat("#e2574c", smooth=0.3), bevel=0.03, segs=1)
    # ---- canopy ----
    cx, cz, cw, cd, cu = GAS_CANOPY
    ub((cw, 0.25, cd), (cx, cu + 0.125, cz), "white", bevel=0.02)                                 # soffit deck
    ub((cw - 0.6, 0.5, cd - 0.6), (cx, cu + 0.5, cz), "white", bevel=0.02)
    for zz in (cz - cd / 2, cz + cd / 2): ub((cw + 0.12, 0.7, 0.14), (cx, cu + 0.45, zz), "brand", bevel=0.03)
    for xx in (cx - cw / 2, cx + cw / 2): ub((0.14, 0.7, cd + 0.12), (xx, cu + 0.45, cz), "brand", bevel=0.03)
    ub((cw + 0.16, 0.1, cd + 0.16), (cx, cu + 0.85, cz), "white", bevel=0.02)                     # top edge
    for x in (cx - 4.5, cx, cx + 4.5):
        for z in (cz - 2.2, cz + 2.2): ub((1.6, 0.04, 0.6), (x, cu - 0.01, z), "light", bevel=0.01)
    for (px, pz) in GAS_POSTS:
        ub((0.45, cu, 0.45), (px, cu / 2, pz), "white", bevel=0.03)
        ub((0.6, 0.8, 0.6), (px, 0.4, pz), "curb", bevel=0.04)
    # ---- pump islands and pumps (facing +-x, cars stop alongside) ----
    for px in GAS_PUMPS_X:
        ub((1.0, 0.55, 2.4), (px, 0.275, cz), "curb", bevel=0.04)
        ub((0.8, 1.7, 0.6), (px, 0.55 + 0.85, cz), "brand", bevel=0.03)
        ub((0.84, 0.25, 0.64), (px, 0.55 + 1.7 + 0.12, cz), "white", bevel=0.03)
        ub((0.84, 0.18, 0.64), (px, 0.55 + 0.09, cz), "dark", bevel=0.02)
        for sx in (-1, 1):
            ub((0.04, 0.35, 0.4), (px + sx * 0.41, 1.75, cz), "dark", bevel=0.01)                 # screen
            ub((0.06, 0.3, 0.12), (px + sx * 0.43, 1.25, cz - 0.15), "dark", bevel=0.01)          # nozzle holster
            K.cy(0.025, 0.9, U(px + sx * 0.46, 0.9, cz + 0.15), "dark", verts=6, bevel=0.005)     # hose
        for z in (cz - 1.4, cz + 1.4): K.cy(0.1, 1.0, U(px, 0.5, z), "brand", verts=10)          # bollards
    # ---- price pylon ----
    yx, yz = GAS_PYLON
    ub((1.4, 0.5, 0.7), (yx, 0.25, yz), "curb", bevel=0.04)
    ub((0.9, 5.6, 0.45), (yx, 3.0, yz), "dark", bevel=0.03)
    ub((1.5, 1.2, 0.55), (yx, 5.4, yz), "brand", bevel=0.04)
    ub((1.4, 2.2, 0.5), (yx, 3.6, yz), "white", bevel=0.03)
    for k in range(3):
        for s in (-1, 1): ub((0.9, 0.38, 0.04), (yx + 0.1, 2.8 + k * 0.62, yz + s * 0.26), "dark", bevel=0.01)
    root = K.finish("Bld_gas", sb)
    root.location = (off[0], off[1], 0)
    return root


# ---------------------------------------------------------------- strip malls
STRIP_H = {"a": 6.0, "b": 7.0}   # Town collider height (TownDistricts STRIP_H)


def storefront(K, x, w, fy, door=1.8, top=3.8, glass="glass", frame="frame"):
    """Aluminium storefront across w at x on the -Y wall: kick plate, glass, transom, mullions, a double glass door."""
    K.bx((w, 0.12, 0.45), (x, fy - 0.04, 0.72), frame, bevel=0.01)
    K.bx((w, 0.06, 2.45), (x, fy - 0.01, 2.17), glass, bevel=0.01)
    K.bx((w, 0.06, top - 3.55), (x, fy - 0.01, (3.55 + top) / 2), glass, bevel=0.01)
    for z in (0.5, 3.45, top): K.bx((w + 0.1, 0.14, 0.1), (x, fy - 0.05, z), frame, bevel=0.01)
    n = max(2, int(round(w / 1.6)))
    for k in range(n + 1):
        xx = x - w / 2 + k * w / n
        if abs(xx - x) < door / 2 + 0.05: continue
        K.bx((0.09, 0.14, top - 0.5), (xx, fy - 0.05, (0.5 + top) / 2), frame, bevel=0.01)
    for s in (-1, 0, 1): K.bx((0.09, 0.15, 2.95), (x + s * door / 2, fy - 0.06, 0.5 + 2.95 / 2), frame, bevel=0.01)
    for s in (-1, 1): K.bx((0.04, 0.05, 0.9), (x + s * 0.18, fy - 0.16, 1.6), "grey", bevel=0.01)


def build_strip(v, off=(0, 0)):
    """Bld_strip_a: four shops under a flat parapet with a raised centre (sign) and a cantilevered canopy with a
    fascia. Bld_strip_b: three shops, a clay-tile mansard along the front (Roof part), a centre entry tower with a
    hip tile roof (sign on the tower), stepped end parapets. Both 27.6 x 18.6 m, front -Y."""
    h = STRIP_H[v]
    if v == "a":
        M = {"wall": mat("#e6dcc6", smooth=0.2), "plinth": mat("#b8ab92", smooth=0.2), "frame": mat("#3d4148", smooth=0.45),
             "trim": mat("#2f8f83", smooth=0.3), "glass": mat("#9fd4ff", smooth=0.9), "grey": mat("#c9ccd6", metal=0.4, smooth=0.45),
             "roof": mat("#b8b4ac", smooth=0.2)}
        sbg = "#3fae8c"
    else:
        M = {"wall": mat("#ecd6c0", smooth=0.2), "plinth": mat("#a0675a", smooth=0.2), "frame": mat("#3d4148", smooth=0.45),
             "trim": mat("#8a5a44", smooth=0.3), "glass": mat("#9fd4ff", smooth=0.9), "grey": mat("#c9ccd6", metal=0.4, smooth=0.45),
             "tile": mat("#a65a3e", smooth=0.25)}
        M["roof"] = M["frame"]   # tar roof deck (keeps strip_b at 8 materials)
        sbg = "#1b1036"
    K = Kit(M); F = Faces(W, D); fy = -D / 2
    body_h = h - 0.8                              # roof deck; the parapet rises to h
    K.bx((W, D, body_h), (0, 0, body_h / 2), "wall", bevel=0.02)
    K.bx((W + 0.1, D + 0.1, 0.5), (0, 0, 0.25), "plinth", bevel=0.02)
    for f in "FBRL":   # parapet ring + coping
        L = W if f in "FB" else D
        K.bx(F.sz(f, L, 0.3, 0.8), F.at(f, 0, -0.15, body_h + 0.4), "wall", bevel=0.02)
        K.bx(F.sz(f, L + 0.2, 0.42, 0.1), F.at(f, 0, -0.12, h + 0.05), "trim" if v == "a" else "wall", bevel=0.02)
    K.bx((W - 0.6, D - 0.6, 0.06), (0, 0, body_h + 0.02), "roof", bevel=0.01)
    # roof plant: AC units, a vent stack, the roof hatch
    for x, y in ((-8.0, 2.0), (0.5, 4.0), (8.5, 1.0)):
        K.bx((1.6, 1.3, 1.0), (x, y, body_h + 0.55), "grey", bevel=0.04)
        K.cy(0.4, 0.12, (x - 0.3, y, body_h + 1.1), "frame", verts=12)
    K.cy(0.15, 1.4, (11.0, 6.0, body_h + 0.7), "grey", verts=8)
    K.bx((1.0, 1.0, 0.4), (-11.0, 5.0, body_h + 0.25), "frame", bevel=0.03)
    if v == "a":
        tenants = [(-10.2, 5.8), (-3.45, 6.0), (3.45, 6.0), (10.2, 5.8)]
        for x in (-13.5, -6.9, 0.0, 6.9, 13.5):   # pilasters between the shops
            K.bx((0.6, 0.3, body_h - 0.5), (x, fy - 0.1, 0.5 + (body_h - 0.5) / 2), "wall", bevel=0.02)
        for x, w in tenants: storefront(K, x, w, fy, top=3.75)
        # raised centre parapet carrying the sign board
        K.bx((10.4, 0.6, 2.6), (0, fy + 0.2, h + 1.2), "wall", bevel=0.02)
        K.bx((10.6, 0.7, 0.12), (0, fy + 0.2, h + 2.56), "trim", bevel=0.02)
        sz_ = (9.4, 0.14, 2.35); sloc = (0, fy - 0.17, h + 1.15)
        # cantilevered canopy: deck, fascia with tenant panels, tie rods back to the wall
        cy0, cd = fy, 2.6
        K.bx((W + 0.2, cd, 0.3), (0, cy0 - cd / 2, 4.15), "frame", bevel=0.02)
        K.bx((W + 0.3, 0.14, 0.7), (0, cy0 - cd - 0.02, 4.15), "trim", bevel=0.02)
        for x, w in tenants: K.bx((w - 1.4, 0.06, 0.5), (x, cy0 - cd - 0.1, 4.15), "wall", bevel=0.01)
        ang = math.degrees(math.atan2(1.6, cd))
        for x in (-13.2, -6.9, 0.0, 6.9, 13.2):   # tie rods from the wall down to the canopy edge
            K.bx((0.07, math.hypot(cd, 1.6), 0.07), (x, cy0 - cd / 2, 4.3 + 0.8), "grey", bevel=0.01, rot=(ang, 0, 0))
        for x, w in tenants: K.bx((0.6, 0.6, 0.04), (x, cy0 - cd / 2, 3.99), "grey", bevel=0.01)   # downlights
    else:
        tenants = [(-9.5, 7.6), (9.5, 7.6)]
        for x, w in tenants: storefront(K, x, w, fy, top=3.75)
        # centre entry tower: wider than the shops, recessed arch-like entry, sign, hip tile roof
        tw, th = 9.8, h + 2.6
        K.bx((tw, D * 0.45, th), (0, fy + D * 0.225 - 0.6, th / 2), "wall", bevel=0.02)
        K.bx((tw + 0.3, D * 0.45 + 0.3, 0.2), (0, fy + D * 0.225 - 0.6, th - 0.1), "trim", bevel=0.02)
        hip_roof(K, -tw / 2 - 0.5, tw / 2 + 0.5, fy - 1.1, fy + D * 0.45 - 0.1, th + 0.05, 2.2, "tile", into="Roof")
        storefront(K, 0, 4.4, fy - 0.6, top=3.75)
        for s in (-1, 1): K.bx((0.7, 0.5, 4.2), (s * 2.6, fy - 0.75, 2.1 + 0.25), "wall", bevel=0.03)
        K.bx((5.9, 0.62, 0.7), (0, fy - 0.75, 4.55), "wall", bevel=0.03)
        sz_ = (9.4, 0.14, 2.35); sloc = (0, fy - 0.7, h + 0.85)
        # clay-tile mansard along the front either side of the tower (Roof part), on timber brackets
        for s in (-1, 1):
            x0, x1 = s * (tw / 2), s * (W / 2 + 0.2)
            xa, xb = min(x0, x1), max(x0, x1)
            K.hull([(x, y, z) for x in (xa, xb) for (y, z) in ((fy + 0.05, body_h + 0.3), (fy + 0.05, body_h + 0.1),
                                                              (fy - 1.3, 4.25), (fy - 1.3, 4.05))], "tile", into="Roof")
            for x in [xa + 0.5 + k * (xb - xa - 1.0) / 5 for k in range(6)]:
                K.bx((0.16, 1.1, 0.24), (x, fy - 0.55, 4.0), "trim", bevel=0.02)
        for s in (-1, 1):   # stepped end parapets
            K.bx((3.0, 0.5, 1.0), (s * (W / 2 - 1.5), fy + 0.1, h + 0.5), "wall", bevel=0.02)
            K.bx((3.2, 0.6, 0.1), (s * (W / 2 - 1.5), fy + 0.1, h + 1.05), "trim", bevel=0.02)
    # back: service doors and small windows; sides: one window, downpipes
    for x in (-10.0, -3.5, 3.5, 10.0):
        K.bx((1.0, 0.08, 2.2), (x, D / 2 + 0.03, 1.1 + 0.4), "frame", bevel=0.015)
        K.bx((1.4, 0.6, 0.12), (x, D / 2 + 0.3, 2.9), "frame", bevel=0.02)
        K.bx((0.5, 0.35, 0.3), (x + 1.0, D / 2 + 0.17, 3.2), "grey", bevel=0.03)
    for f in ("R", "L"):
        window(K, F, f, -4.0, 2.2, 1.6, 1.2, frame="frame", rail=False)
        for a in (-D / 2 + 0.4, D / 2 - 0.4): K.cy(0.07, body_h, F.at(f, a, 0.12, body_h / 2), "grey", verts=8)
    for a in (-13.0, 13.0): K.cy(0.07, body_h, F.at("B", a, 0.12, body_h / 2), "grey", verts=8)
    sign = box("SignBoard", sz_, sloc, mat(sbg, smooth=0.3), bevel=0.03, segs=1)
    root = K.finish("Bld_strip_" + v, sign)
    root.location = (off[0], off[1], 0)
    return root


# ---------------------------------------------------------------- facade variants of the core models (item 7)
# build(d, var=FACADE row) re-dresses a core model for the district copies: palette (wall / trim / sign colour: each
# variant has its own v1 hexes, mapped in town_materials.json), sign (std / wide fascia / roof sign on legs), awnings
# (stripe / box canvas with valance / metal hood / none), roof props, window columns and sizes, shutters, balconies and
# the building's own feature (char). The M1 core models (var None) are untouched.
RTOP = 0.45   # roof deck (trim lip) top above h; the inner slab is at h + 0.55


def roof_props(items, h, bx, cy, sp, water_tank):
    """Roof props of a facade variant. items: ("parapet",) ring wall + coping on the roof lip; ("step", w, rise) a
    raised stepped centre on the front parapet; ("tank", x, y) water tower; ("ac", x, y, n, dx) a row of AC units;
    ("vent", x, y) vent stack; ("sky", x, y, n) skylights; ("duct", x0, x1, y) a duct run on stands; ("dish", x, y)."""
    hx, hy, t = (W * TX + 0.6) / 2 - 0.08, (D * TY + 0.6) / 2 - 0.08, 0.35     # parapet outer face, thickness
    for it in items:
        k = it[0]
        if k == "parapet":
            z0, ph = h + 0.3, 1.05; zc = z0 + ph / 2
            for s in (-1, 1):
                bx((2 * hx, t, ph), (0, s * (hy - t / 2), zc), "wall", bevel=0.06, segs=1)
                bx((t, 2 * (hy - t), ph), (s * (hx - t / 2), 0, zc), "wall", bevel=0.06, segs=1)
                bx((2 * hx + 0.16, t + 0.2, 0.14), (0, s * (hy - t / 2), z0 + ph + 0.07), "trim", bevel=0.04, segs=1)
                bx((t + 0.2, 2 * (hy - t - 0.1), 0.14), (s * (hx - t / 2), 0, z0 + ph + 0.07), "trim", bevel=0.04, segs=1)
        elif k == "step":   # stepped (mission) centre on the front parapet, proud of it by 3 cm so no face is shared
            _, w, rise = it; z0 = h + 1.0; y = -(hy - t / 2) - 0.03
            bx((w, t + 0.06, rise + 0.45), (0, y, z0 + (rise + 0.45) / 2), "wall", bevel=0.06, segs=1)
            bx((w + 0.2, t + 0.26, 0.14), (0, y, z0 + rise + 0.52), "trim", bevel=0.04, segs=1)
            bx((w * 0.45, t + 0.06, rise * 0.6), (0, y, z0 + rise + 0.59 + rise * 0.3), "wall", bevel=0.06, segs=1)
            bx((w * 0.45 + 0.2, t + 0.26, 0.14), (0, y, z0 + rise * 1.6 + 0.66), "trim", bevel=0.04, segs=1)
        elif k == "tank":
            water_tank(it[1], it[2])
        elif k == "ac":
            _, x, y, n, dx = it
            for j in range(n):
                xx = x + j * dx
                bx((2.0, 1.5, 1.1), (xx, y, h + RTOP + 0.55), "grey", bevel=0.2, segs=2)
                cy(0.5, 0.2, (xx - 0.3, y, h + RTOP + 1.15), "plinth", bevel=0.06)
                bx((2.2, 1.7, 0.16), (xx, y, h + RTOP + 0.08), "plinth", bevel=0.05, segs=1)        # curb rails
        elif k == "vent":
            _, x, y = it
            cy(0.3, 1.6, (x, y, h + 1.2), "grey")
            cy(0.45, 0.35, (x, y, h + 2.0), "trim", bevel=0.12)
        elif k == "sky":
            _, x, y, n = it
            for j in range(n):
                bx((2.2, 1.6, 0.5), (x + j * 3.2, y, h + RTOP + 0.25), "trim", bevel=0.1, segs=1)
                bx((2.0, 1.4, 0.3), (x + j * 3.2, y, h + RTOP + 0.6), "glass", bevel=0.08, segs=1, rot=(8, 0, 0))
        elif k == "duct":
            _, x0, x1, y = it
            cy(0.42, x1 - x0, ((x0 + x1) / 2, y, h + RTOP + 0.9), "grey", axis="Y", verts=16)   # axis Y = along x
            for x in [x0 + 0.6 + j * (x1 - x0 - 1.2) / 3 for j in range(4)]:
                bx((0.16, 0.7, 0.5), (x, y, h + RTOP + 0.25), "plinth", bevel=0.04, segs=1)
            bx((1.4, 1.4, 1.2), (x1 + 0.6, y, h + RTOP + 0.6), "grey", bevel=0.15, segs=2)
        elif k == "dish":
            _, x, y = it
            sp(0.7, (x, y, h + 1.4), "white", scale=(1, 0.35, 1))
            cy(0.1, 1.0, (x, y + 0.2, h + 0.8), "grey", verts=16)


def variant_char(c, h, bx, cy, sp, fy):
    """The building's own feature for a facade variant (build: FACADE "char"); core ids do nothing here."""
    if c == "taco":     # giant taco on a pedestal: two shell halves (trim) with lettuce (sign green) and tomato between
        x, y = -7.5, 1.5; zc = h + RTOP + 2.1
        bx((4.2, 1.4, 2.1), (x, y, h + RTOP + 1.05), "plinth", bevel=0.1, segs=1)           # hides the lower half
        for s in (-1, 1): cy(1.8, 0.16, (x, y + s * 0.38, zc), "trim", axis="X", verts=24, bevel=0.05)   # axis X = along y
        for k in range(7):
            a = math.radians(22 + k * 22.5)
            sp(0.42, (x + 1.62 * math.cos(a), y, zc + 1.62 * math.sin(a)), "sign", scale=(1, 0.88, 0.8), segs=12, rings=8)
        for k in range(3):
            a = math.radians(55 + k * 35)
            sp(0.3, (x + 1.45 * math.cos(a), y - 0.12, zc + 1.45 * math.sin(a)), "wood", segs=12, rings=8)
    elif c == "crab":   # giant crab on the roof, tilted to the street; rope-wrapped pilings at the front corners
        x, y, z = 6.0, 0.5, h + RTOP + 0.95
        sp(1.5, (x, y, z), "trim", scale=(1.45, 1.0, 0.5))
        for s in (-1, 1):
            cy(0.07, 0.7, (x + s * 0.6, y - 1.25, z + 0.55), "trim", verts=8)                        # eye stalks
            sp(0.2, (x + s * 0.6, y - 1.25, z + 0.95), "white", segs=12, rings=8)
            arm = cy(0.22, 2.0, (x + s * 2.25, y - 1.65, z + 0.3), "trim", axis="X", verts=10)
            arm.rotation_euler.z = math.radians(s * 45)
            sp(0.6, (x + s * 2.9, y - 2.3, z + 0.35), "trim", scale=(0.8, 1.3, 0.6), segs=14, rings=10)   # claws
            for k in range(3):
                leg = cy(0.11, 1.9, (x + s * 2.2, y + 0.1 + k * 0.6, z - 0.45), "trim", axis="Y", verts=8)   # along x
                leg.rotation_euler.y = math.radians(90 + s * 28)
        for s in (-1, 1):
            px = s * (W / 2 - 0.5)
            cy(0.32, h + 1.6, (px, fy(0) - 0.55, (h + 1.6) / 2), "wood", verts=12, bevel=0.06)
            for zz in (1.2, 1.5, h - 0.4): cy(0.36, 0.18, (px, fy(0) - 0.55, zz), "white", verts=12, bevel=0.04)
    elif c == "works":  # municipal: flagpole on the roof, striped traffic barrels and cones by the yard door
        cy(0.1, 5.0, (W / 2 - 2.0, -fy(h) - 2.0, h + 3.0), "grey", verts=16)
        bx((1.8, 0.15, 1.1), (W / 2 - 2.95, -fy(h) - 2.0, h + 4.8), "trim", bevel=0.06, rot=(0, 0, -8))
        for k, (x, yo) in enumerate(((11.6, 1.1), (12.6, 1.4), (12.1, 2.2))):
            cy(0.32, 0.9, (x, fy(0) - yo, 0.45), "trim", verts=14, bevel=0.04)
            for zz in (0.3, 0.62): cy(0.335, 0.12, (x, fy(0) - yo, zz), "white", verts=14, bevel=0.02)
        for k in range(3):
            cy(0.22, 0.7, (-12.0 + k * 0.7, fy(0) - 1.0, 0.4), "trim", r2=0.04, verts=12, bevel=0.02)
            bx((0.5, 0.5, 0.06), (-12.0 + k * 0.7, fy(0) - 1.0, 0.05), "plinth", bevel=0.02, segs=1)
    elif c == "auto":   # tyre stacks either side, oil drums, a hanging tyre sign on a bracket
        for (x, n) in ((-12.4, 4), (-11.2, 3), (12.3, 2)):
            for k in range(n): cy(0.55, 0.32, (x, fy(0) - 1.1, 0.18 + k * 0.34), "wood", bevel=0.12, verts=16)
        for x in (11.0, 11.75):
            cy(0.3, 0.9, (x, fy(0) - 1.0, 0.45), "trim", verts=14, bevel=0.03)
            cy(0.31, 0.06, (x, fy(0) - 1.0, 0.91), "grey", verts=14, bevel=0.02)
        bx((0.12, 1.4, 0.12), (-W / 2 + 1.0, fy(4.6) - 0.7, 4.6), "grey", bevel=0.03, segs=1)
        cy(0.6, 0.28, (-W / 2 + 1.0, fy(4.6) - 1.2, 3.85), "wood", axis="Y", bevel=0.1, verts=16)


# (rid, core id, knobs) -- used by TownDistricts for the district copies; the core M1 lots keep the core models
FACADE = [
    # Bld_shops: fallbacks of Palm Plaza / Kwik Stop when the strip malls are missing
    ("Bld_shops_v1", "shops", dict(wall="#f2e2c4", trim="#3f7fa8", sbg="#3f7fa8", awn="box", sign="wide",
                                   roof=[("parapet",), ("ac", -9.0, 2.5, 3, 3.0), ("vent", 9.5, 5.0)],
                                   shops=((-8.0, 7.2), (8.0, 7.2)), piers=(-3.7, 3.7))),
    ("Bld_shops_v2", "shops", dict(wall="#e9d3c3", trim="#b5554a", sbg="#b5554a", awn="metal", sign="roof", band=True,
                                   roof=[("tank", 9.0, 4.0), ("ac", -10.0, 3.5, 2, 3.2), ("sky", -2.0, 4.5, 2)],
                                   shops=((-9.0, 5.2), (9.0, 5.2)), piers=(-5.6, 5.6))),
    # Bld_diner: Taco Loco (stepped parapet, canvas awnings, giant taco) and the Crab Shack (steel hoods, crab, pilings)
    ("Bld_diner_v1", "diner", dict(wall="#f6c9a0", trim="#d9962b", sbg="#2d9c5a", awn="box", char="taco",
                                   roof=[("parapet",), ("step", 8.0, 0.9), ("ac", 6.0, 4.0, 2, 3.0), ("vent", -2.0, 5.5)],
                                   dwin=(-10.4, -6.2, 6.2, 10.4))),
    ("Bld_diner_v2", "diner", dict(wall="#dfe8ea", trim="#c8463b", sbg="#e2574c", awn="metal", sign="wide", char="crab",
                                   roof=[("ac", -8.0, 4.0, 2, 3.0), ("vent", -11.0, 0.5)],
                                   dwin=(-9.6, -5.2, 5.2, 9.6))),
    # Bld_garage: Public Works (one bay, office windows, parapet + skylights, flag) and Harbor Auto (roof sign,
    # one deep bay, a shop counter, tyres)
    ("Bld_garage_v1", "garage", dict(wall="#b9c4b0", trim="#4f6d8f", sbg="#555555", char="works", awn="metal",
                                     rolls=((-8.4, 6.0, 4.0),), gwin=(6.4, 10.4),
                                     roof=[("parapet",), ("sky", -9.6, 3.5, 3), ("duct", 2.0, 8.0, 5.5)])),
    ("Bld_garage_v2", "garage", dict(wall="#c98f6e", trim="#2f6fb5", sbg="#2f7fe0", char="auto", sign="roof", band=True,
                                     rolls=((7.0, 7.4, 4.2),), gshop=(-8.6,),
                                     roof=[("tank", -8.5, 4.0), ("ac", 7.0, 4.5, 2, 3.0)])),
    # Bld_apts: Palm Court (wide fascia sign, shutters, railed balconies on the odd bays) and the Harbor View copy (five
    # wide bays, balconies on every bay, a roof sign)
    ("Bld_apts_v1", "apts", dict(wall="#f3e1b8", trim="#a8764e", sbg="#a8764e", sign="wide", shutters="upper",
                                 balc="odd", balc_style="rail", char="none",
                                 roof=[("parapet",), ("tank", -7.0, 3.0), ("ac", 3.0, 4.5, 3, 3.0), ("vent", 11.0, -4.0)])),
    ("Bld_apts_v2", "apts", dict(wall="#cfdfe9", trim="#2f5f8f", sbg="#2f7fe0", sign="roof", balc="all", balc_style="rail",
                                 cols=[-10.6, -5.3, 0.0, 5.3, 10.6], win=(2.6, 1.6),
                                 roof=[("parapet",), ("ac", 6.0, 3.5, 2, 3.0), ("duct", -11.0, -6.0, 4.5)])),
]


# ---------------------------------------------------------------- Bld_motel_b (item 6)
# Two-storey L motel on the 27.6 x 18.6 m footprint, front -Y: a back wing across the lot and a side wing on -X (the
# office on the street), an open forecourt (parking) in the front +X corner, galleries along the court faces on both
# floors (railed upper walkway on posts), two exterior stairs, a clay-tile mansard round the roof, the sign on legs on
# the back wing's roof over the court, a vacancy pylon at the forecourt corner. TownDistricts.MotelBColliders mirrors
# the wing / stair / pylon boxes below (Unity x = -Blender x, z = -Blender y).
MB_E = 6.5                         # wall top (roof slab underside); def height 7 (collider)
MB_BACK_Y = 1.3                    # back wing: y 1.3 .. 9.3, full width
MB_SIDE_X = -5.8                   # side wing: x -13.8 .. -5.8, y -9.3 .. 1.3
MB_GAL = 1.8                       # gallery depth
MB_FL2 = 3.3                       # upper floor level
MB_STAIR1 = (8.0, 13.4, -1.65, -0.55)    # x0, x1, y0, y1 (landing + flight, along x, foot at +x)
MB_STAIR2 = (-3.95, -2.85, -5.9, -0.5)   # x0, x1, y0, y1 (landing + flight, along y, foot at -y)
MB_PYLON = (12.6, -8.6)


def build_motel_b(off=(0, 0)):
    M = {"wall": mat("#f1e3c8", smooth=0.2), "trim": mat("#2a6f8f", smooth=0.3), "conc": mat("#b5b0a6", smooth=0.2),
         "glass": mat("#9fd4ff", smooth=0.9), "wood": mat("#6b4a33", smooth=0.3), "grey": mat("#c9ccd6", metal=0.4, smooth=0.45),
         "tile": mat("#a65a3e", smooth=0.25)}
    K = Kit(M)
    E, FL, F2, G = MB_E, 0.3, MB_FL2, MB_GAL
    by, sx = MB_BACK_Y, MB_SIDE_X
    gy, gx = by - G, sx + G                      # gallery outer edges: y -0.5 (back wing), x -4.0 (side wing)
    # ---- shell (hard boxes: the wings meet on y = 1.3, no bevel grooves on the seam) ----
    K.bx((W, D / 2 - by, E), (0, (by + D / 2) / 2, E / 2), "wall", bevel=0)
    K.bx((sx + W / 2, by + D / 2, E), ((-W / 2 + sx) / 2, (by - D / 2) / 2, E / 2), "wall", bevel=0)
    # plinth skirt round the outside, concrete gallery apron (L) and the forecourt slab
    # (the long back skirt takes the corners; the others stop 5 cm short of it so no two tops overlap)
    K.bx((W + 0.1, 0.1, 0.45), (0, D / 2, 0.225), "conc", bevel=0.01)
    K.bx((0.1, D - 0.1, 0.45), (-W / 2, 0, 0.225), "conc", bevel=0.01)
    K.bx((0.1, D / 2 - by - 0.1, 0.45), (W / 2, (by + D / 2 - 0.1) / 2, 0.225), "conc", bevel=0.01)
    K.bx((sx + W / 2 - 0.05, 0.1, 0.45), ((-W / 2 + 0.05 + sx) / 2, -D / 2, 0.225), "conc", bevel=0.01)
    K.bx((W / 2 - sx, G, FL), ((W / 2 + sx) / 2, by - G / 2, FL / 2), "conc", bevel=0.02)
    K.bx((G, gy + D / 2, FL), (sx + G / 2, (gy - D / 2) / 2, FL / 2), "conc", bevel=0.02)
    K.bx((W / 2 - gx, gy + D / 2, 0.1), ((W / 2 + gx) / 2, (gy - D / 2) / 2, 0.05), "conc", bevel=0.01)
    for k in range(6):   # parking stalls facing the back wing, wheel stops
        x = gx + 1.6 + k * 2.75
        if x > W / 2 - 1.0: break
        K.bx((0.12, 5.0, 0.02), (x, gy - 1.6 - 2.5, 0.11), "grey", bevel=0)
        if k < 5: K.bx((1.6, 0.2, 0.12), (x + 1.37, gy - 2.4, 0.16), "conc", bevel=0.02)
    # ---- upper gallery slabs (L, abutting), posts, railings ----
    K.bx((W / 2 - sx, G, 0.25), ((W / 2 + sx) / 2, by - G / 2, F2 - 0.125), "conc", bevel=0.02)
    K.bx((G, gy + D / 2 - 0.3, 0.25), (sx + G / 2, (gy - D / 2 + 0.3) / 2, F2 - 0.125), "conc", bevel=0.02)
    K.bx((W / 2 - gx + 0.06, 0.08, 0.3), ((W / 2 + gx - 0.06) / 2, gy - 0.02, F2 - 0.15), "trim", bevel=0.01)  # slab edge fascias
    K.bx((0.08, gy + D / 2 - 0.36, 0.3), (gx + 0.02, (gy - 0.06 - D / 2 + 0.3) / 2, F2 - 0.15), "trim", bevel=0.01)
    posts = [(gx - 0.1, gy + 0.1)] + [(x, gy + 0.1) for x in (-0.44, 3.12, 6.68, 10.24, W / 2 - 0.15)] + \
            [(gx - 0.1, y) for y in (-4.9, -D / 2 + 0.45)]
    for (x, y) in posts: K.bx((0.2, 0.2, E - FL), (x, y, FL + (E - FL) / 2), "trim", bevel=0.015)

    def rail(a0, a1, fixed, along):
        """Upper gallery railing between a0 and a1 along x (y = fixed) or y (x = fixed): rails + pickets."""
        L = a1 - a0; c = (a0 + a1) / 2
        for zz, th in ((F2 + 1.0, 0.1), (F2 + 0.12, 0.06)):
            K.bx((L, 0.07, th) if along == "X" else (0.07, L, th), (c, fixed, zz) if along == "X" else (fixed, c, zz), "trim", bevel=0)
        n = int(L / 0.3)
        for k in range(1, n):
            a = a0 + k * L / n
            K.bx((0.04, 0.04, 0.85), (a, fixed, F2 + 0.55) if along == "X" else (fixed, a, F2 + 0.55), "trim", bevel=0)
    s1x0, s1x1, s1y0, s1y1 = MB_STAIR1
    s2x0, s2x1, s2y0, s2y1 = MB_STAIR2
    rail(gx - 0.05, s1x0, gy + 0.05, "X"); rail(s1x0 + 1.2, W / 2 - 0.25, gy + 0.05, "X")
    rail(-D / 2 + 0.55, s2y1 - 1.2, gx - 0.05, "Y")
    rail(gy + 0.1, by - 0.05, W / 2 - 0.1, "Y")                      # open ends of the two galleries
    rail(sx + 0.05, gx - 0.15, -D / 2 + 0.35, "X")

    # ---- stairs: landing at the gallery edge, 15 risers of 0.2, open treads on two stringers, a sloped handrail ----
    def stair(axis, a_top, sgn, b0, b1):
        """axis X: flight along x from a_top (top, landing side) toward a_top + sgn * run, width b0..b1 in y."""
        n, rise, run = 15, (F2 - FL) / 15, 0.28
        bw, bc = b1 - b0, (b0 + b1) / 2
        def P(a, b, z): return (a, b, z) if axis == "X" else (b, a, z)
        def S(la, lb, lz): return (la, lb, lz) if axis == "X" else (lb, la, lz)
        for k in range(n):
            a = a_top + sgn * (k + 0.5) * run; z = F2 - (k + 1) * rise + 0.02
            K.bx(S(run + 0.02, bw - 0.12, 0.05), P(a, bc, z), "conc", bevel=0)
        L = n * run; ang = math.degrees(math.atan2(F2 - FL, L))
        for b in (b0 + 0.04, b1 - 0.04):
            K.bx(S(math.hypot(L, F2 - FL) + 0.2, 0.08, 0.3), P(a_top + sgn * L / 2, b, (F2 + FL) / 2 - 0.1), "trim", bevel=0,
                 rot=(0, sgn * ang, 0) if axis == "X" else (-sgn * ang, 0, 0))
        hb = b0 + 0.02 if (axis == "X") else b1 - 0.02     # handrail on the court side
        K.bx(S(math.hypot(L, F2 - FL), 0.06, 0.06), P(a_top + sgn * L / 2, hb, (F2 + FL) / 2 + 0.95), "trim", bevel=0,
             rot=(0, sgn * ang, 0) if axis == "X" else (-sgn * ang, 0, 0))
        for a in (a_top + sgn * 0.1, a_top + sgn * (L - 0.1)):
            zt = F2 + 0.95 - (abs(a - a_top) / L) * (F2 - FL)
            K.bx((0.06, 0.06, 0.95), P(a, hb, zt - 0.47), "trim", bevel=0)
    # stair 1: landing x 8.0..9.2 on the back gallery, flight down to +x
    K.bx((1.2, s1y1 - s1y0 + 0.05, 0.25), (s1x0 + 0.6, (s1y0 + s1y1) / 2 + 0.02, F2 - 0.125), "conc", bevel=0.02)
    K.bx((0.16, 0.16, F2 - FL), (s1x0 + 0.1, s1y0 + 0.1, FL + (F2 - FL) / 2 - 0.15), "trim", bevel=0.01)
    stair("X", s1x0 + 1.2, 1, s1y0, s1y1)
    # stair 2: landing y -1.7..-0.5 by the side gallery, flight down to -y
    K.bx((s2x1 - s2x0 + 0.05, 1.2, 0.25), ((s2x0 + s2x1) / 2 - 0.02, s2y1 - 0.6, F2 - 0.125), "conc", bevel=0.02)
    K.bx((0.16, 0.16, F2 - FL), (s2x1 - 0.1, s2y1 - 1.1, FL + (F2 - FL) / 2 - 0.15), "trim", bevel=0.01)
    stair("Y", s2y1 - 1.2, -1, s2x0, s2x1)

    # ---- room fronts on the court faces: door, window, wall AC unit, room light, both floors ----
    def room(face, c, z0):
        """face 'B' = the back wing's court face (y = 1.3, facing -y); 'S' = the side wing's (x = -5.8, facing +x)."""
        def at(a, n, z): return (a, by - n, z) if face == "B" else (sx + n, a, z)
        def sz(al, nm, up): return (al, nm, up) if face == "B" else (nm, al, up)
        sd = 1 if face == "B" else -1        # door to the left of the window seen from the court
        dA, wA = c - sd * 0.75, c + sd * 0.7
        K.bx(sz(0.95, 0.06, 2.1), at(dA, 0.02, z0 + 1.05), "wood", bevel=0.01)
        for s in (-1, 1): K.bx(sz(0.1, 0.1, 2.2), at(dA + s * 0.52, 0.04, z0 + 1.1), "trim", bevel=0.01)
        K.bx(sz(1.14, 0.1, 0.12), at(dA, 0.04, z0 + 2.16), "trim", bevel=0.01)
        K.bx(sz(0.14, 0.04, 0.1), at(dA, 0.06, z0 + 1.7), "grey", bevel=0)                # room number plate
        K.bx(sz(1.3, 0.04, 1.1), at(wA, 0.05, z0 + 1.55), "glass", bevel=0.01)
        K.bx(sz(1.5, 0.08, 1.3), at(wA, 0.0, z0 + 1.55), "trim", bevel=0.01)               # frame (behind the glass face)
        K.bx(sz(1.56, 0.14, 0.07), at(wA, 0.05, z0 + 0.97), "trim", bevel=0.01)             # sill
        K.bx(sz(0.75, 0.42, 0.45), at(wA, 0.2, z0 + 0.5), "grey", bevel=0.03)               # wall AC unit
        K.bx(sz(0.2, 0.1, 0.25), at(dA + sd * 0.75, 0.06, z0 + 2.3), "grey", bevel=0.02)    # porch light
    for z0 in (FL, F2):
        for c in (-2.22, 1.34, 4.9, 8.46, 12.02): room("B", c, z0)
        room("S", -2.7, z0)
    room("S", -7.1, F2)
    # office (side wing, ground): court storefront, street door + window under a canopy, ice and vending machines
    K.bx((0.06, 3.2, 2.2), (sx + 0.01, -7.1, FL + 1.45), "glass", bevel=0.01)
    for y in (-8.7, -7.1, -5.5): K.bx((0.12, 0.1, 2.4), (sx + 0.04, y, FL + 1.45), "trim", bevel=0.01)
    for z in (FL + 0.35, FL + 2.6): K.bx((0.12, 3.3, 0.1), (sx + 0.04, -7.1, z), "trim", bevel=0.01)
    fy0 = -D / 2
    K.bx((1.8, 0.06, 2.2), (-8.0, fy0 - 0.01, FL + 1.1), "glass", bevel=0.01)
    for x in (-8.95, -8.0, -7.05): K.bx((0.1, 0.12, 2.3), (x, fy0 - 0.04, FL + 1.15), "trim", bevel=0.01)
    K.bx((2.0, 0.12, 0.12), (-8.0, fy0 - 0.04, FL + 2.3), "trim", bevel=0.01)
    empty("Door", (-8.0, fy0 - 0.1, FL + 1.1))
    K.bx((3.4, 0.06, 1.6), (-11.2, fy0 - 0.07, FL + 1.6), "glass", bevel=0.01)
    K.bx((3.6, 0.1, 1.8), (-11.2, fy0 + 0.01, FL + 1.6), "trim", bevel=0.01)
    K.bx((3.7, 0.16, 0.08), (-11.2, fy0 - 0.06, FL + 0.76), "trim", bevel=0.01)
    K.bx((6.4, 1.4, 0.18), (-9.6, fy0 - 0.7, FL + 2.75), "trim", bevel=0.02)                   # office canopy
    K.bx((6.4, 0.06, 0.32), (-9.6, fy0 - 1.38, FL + 2.6), "tile", bevel=0.01)
    K.bx((1.3, 0.9, 1.7), (gx - 0.75, gy + G - 0.55, FL + 0.85), "grey", bevel=0.04)          # ice machine (gallery corner)
    K.bx((1.0, 0.8, 1.9), (gx + 0.55 - G, -4.9, FL + 0.95), "trim", bevel=0.04)              # vending machine
    K.bx((0.04, 0.6, 1.2), (gx + 1.07 - G, -4.9, FL + 1.1), "glass", bevel=0.01)
    # ---- outer faces: small bath windows per room both floors, office upstairs windows, downpipes ----
    def small(x, y, z, face):
        sz_ = (0.7, 0.04, 0.6) if face in "FB" else (0.04, 0.7, 0.6)
        fr = (0.86, 0.08, 0.76) if face in "FB" else (0.08, 0.86, 0.76)
        n = {"F": (0, -1), "B": (0, 1), "R": (1, 0), "L": (-1, 0)}[face]
        K.bx(fr, (x + n[0] * 0.02, y + n[1] * 0.02, z), "trim", bevel=0.01)
        K.bx(sz_, (x + n[0] * 0.08, y + n[1] * 0.08, z), "glass", bevel=0.005)
    for z in (FL + 1.9, F2 + 1.9):
        for x in (-11.6, -8.0, -4.4, -0.8, 2.8, 6.4, 10.0, 12.6): small(x, D / 2, z, "B")
        for y in (-7.5, -2.5, 3.5, 7.2): small(-W / 2, y, z, "L")
        for y in (3.6, 7.0): small(W / 2, y, z, "R")
    for x in (-11.2, -8.0): small(x, fy0, F2 + 1.7, "F")
    for (x, y) in ((-W / 2 + 0.2, D / 2 + 0.12), (W / 2 - 0.2, D / 2 + 0.12), (-W / 2 - 0.12, -D / 2 + 0.3)):
        K.cy(0.07, E - 0.2, (x, y, (E - 0.2) / 2), "grey", verts=8)

    # ---- roof: concrete slab (L, overhanging the galleries), clay-tile mansard round the edge (Roof part), deck ----
    ov = 0.3
    xA0, xA1, yA0, yA1 = -W / 2 - ov, W / 2 + ov, gy - 0.4, D / 2 + ov          # back wing slab incl. gallery
    xB0, xB1, yB0 = -W / 2 - ov, gx + 0.4, -D / 2 - ov                          # side wing slab, y yB0 .. yA0
    K.bx((xA1 - xA0, yA1 - yA0, 0.3), ((xA0 + xA1) / 2, (yA0 + yA1) / 2, E + 0.15), "conc", bevel=0)
    K.bx((xB1 - xB0, yA0 - yB0, 0.3), ((xB0 + xB1) / 2, (yA0 + yB0) / 2, E + 0.15), "conc", bevel=0)
    outline = [(xA0, yA1), (xA0, yB0), (xB1, yB0), (xB1, yA0), (xA1, yA0), (xA1, yA1)]   # counter-clockwise? (checked below)
    area = sum(outline[i][0] * outline[(i + 1) % 6][1] - outline[(i + 1) % 6][0] * outline[i][1] for i in range(6))
    if area < 0: outline.reverse()
    md, z0, z1, t = 1.1, E + 0.3, E + 1.35, 0.12

    def inset(i):
        """Vertex i of the outline moved md inward (mitred): along the bisector of the two inward edge normals."""
        p0, p1, p2 = outline[i - 1], outline[i], outline[(i + 1) % 6]
        def nrm(a, b):
            dx, dy = b[0] - a[0], b[1] - a[1]; l = math.hypot(dx, dy); return (-dy / l, dx / l)   # left = inward (CCW)
        n1, n2 = nrm(p0, p1), nrm(p1, p2)
        # corner offset = md * (n1 + n2) / (1 + n1.n2)
        k = md / (1 + n1[0] * n2[0] + n1[1] * n2[1])
        return (p1[0] + k * (n1[0] + n2[0]), p1[1] + k * (n1[1] + n2[1]))
    inner = [inset(i) for i in range(6)]
    for i in range(6):
        a, b = outline[i], outline[(i + 1) % 6]; ia, ib = inner[i], inner[(i + 1) % 6]
        K.hull([(a[0], a[1], z0), (b[0], b[1], z0), (a[0], a[1], z0 + t), (b[0], b[1], z0 + t),
                (ia[0], ia[1], z1 - t), (ib[0], ib[1], z1 - t), (ia[0], ia[1], z1), (ib[0], ib[1], z1)], "tile", into="Roof")
    # flat deck inside the mansard, just under its top edge (two abutting boxes along the inner outline)
    zd = z1 - 0.06
    iA = (min(p[0] for p in inner), max(p[0] for p in inner))
    iyA0 = yA0 + md; iyA1 = yA1 - md; ixB1 = xB1 - md; iyB0 = yB0 + md
    K.bx((iA[1] - iA[0], iyA1 - iyA0, 0.08), ((iA[0] + iA[1]) / 2, (iyA0 + iyA1) / 2, zd - 0.04), "conc", bevel=0, into="Deck")
    K.bx((ixB1 - iA[0], iyA0 - iyB0, 0.08), ((iA[0] + ixB1) / 2, (iyA0 + iyB0) / 2, zd - 0.04), "conc", bevel=0, into="Deck")
    # roof plant on the deck: AC units, vent stacks
    for (x, y) in ((-9.5, 5.5), (-1.0, 6.0), (9.5, 5.0), (-10.0, -5.0)):
        K.bx((1.6, 1.3, 0.9), (x, y, zd + 0.45), "grey", bevel=0.04)
        K.cy(0.38, 0.1, (x - 0.3, y, zd + 0.95), "trim", verts=12)
    for (x, y) in ((3.0, 7.5), (-12.0, 1.0)): K.cy(0.13, 1.0, (x, y, zd + 0.5), "grey", verts=8)
    # ---- the sign on legs on the back wing's roof over the court, a lamp bar ----
    sxc, syc, szc = 4.9, yA0 + md + 0.5, zd + 2.15
    for x in (sxc - 3.6, sxc + 3.6):
        K.bx((0.18, 0.18, 2.4), (x, syc + 0.2, zd + 1.0), "grey", bevel=0.01)
        K.bx((0.12, 1.4, 0.12), (x, syc + 0.75, zd + 0.6), "grey", bevel=0, rot=(-35, 0, 0))
    K.bx((9.8, 0.2, 2.8), (sxc, syc, szc), "trim", bevel=0.02)
    K.bx((9.8, 0.4, 0.12), (sxc, syc - 0.25, szc + 1.5), "grey", bevel=0.01)
    sign = box("SignBoard", (9.4, 0.12, 2.4), (sxc, syc - 0.16, szc), mat("#ffdf6b", smooth=0.3), bevel=0.03, segs=1)
    # ---- vacancy pylon at the forecourt corner (no text; the name is on the roof sign) ----
    px, py = MB_PYLON
    K.bx((1.0, 1.0, 0.5), (px, py, 0.25), "conc", bevel=0.03)
    K.cy(0.18, 6.4, (px, py, 3.4), "grey", verts=12)
    K.bx((2.8, 0.5, 1.6), (px, py, 6.9), "trim", bevel=0.04)
    K.bx((2.5, 0.54, 1.3), (px, py, 6.9), "wall", bevel=0.02)
    K.bx((2.2, 0.36, 0.6), (px, py, 5.4), "tile", bevel=0.03)
    K.cy(0.5, 0.5, (px, py, 7.95), "tile", verts=5, r2=0.05)
    root = K.finish("Bld_motel_b", sign)
    root.location = (off[0], off[1], 0)
    return root


CORE = {d[0]: d for d in DEFS}


def facade_builder(rid, bid, knobs):
    return lambda off=(0, 0): build(CORE[bid], off, dict(knobs, id=rid[len("Bld_" + bid):], rid=rid))


# id -> builder for the district variants (the core DEFS above keep build())
VARIANTS = [
    ("Bld_house_a", lambda off=(0, 0): build_house("a", off)),
    ("Bld_house_b", lambda off=(0, 0): build_house("b", off)),
    ("Bld_house_c", lambda off=(0, 0): build_house("c", off)),
    ("Bld_warehouse", build_warehouse),
    ("Bld_container", build_container),
    ("Bld_gas", build_gas),
    ("Bld_strip_a", lambda off=(0, 0): build_strip("a", off)),
    ("Bld_strip_b", lambda off=(0, 0): build_strip("b", off)),
    ("Bld_motel_b", build_motel_b),
] + [(rid, facade_builder(rid, bid, kn)) for rid, bid, kn in FACADE]


def lod1_keep_small(root, ratio, keep=400, suffix="_LOD1"):
    """snowkit.lod1, except Deck / Roof parts of <= keep tris (hard boxes and planar hulls) are copied as they
    are: collapse-decimating a 24-tri deck or a 72-tri mansard folds it inside out (roof_check caught it)."""
    for o in [c for c in root.children if c.type == "MESH" and not c.name.endswith(suffix)]:
        bake(o)
        lo = bpy.data.objects.new(o.name + suffix, o.data.copy()); bpy.context.collection.objects.link(lo)
        lo.parent = o.parent; lo.matrix_world = o.matrix_world.copy()
        if tris([o]) > keep or o.name.split(".")[0] not in ("Deck", "Roof"): snowkit._reduce(lo, ratio, src=o)


class RoofError(Exception):
    pass


def roof_check(name, band=0.4, nx=28, ny=20):
    """Top-down check before export: rays straight down on an nx x ny grid over the model, against LOD0 and LOD1
    separately. Every first hit in the roof band (z >= band x the model's top) must be an up-facing face (geometric
    normal z > 0, i.e. front-facing to a camera above, not culled) whose shading normals also point up (dot > 0).
    LOD0: any bad hit fails. LOD1: collapse decimation can fold a few small faces (awning strips), so up to 2% of
    the hits only warn. Shading is judged on faces of 1 m2 or more. Raises RoofError listing the bad hits."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    dg = bpy.context.evaluated_depsgraph_get()
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and o.name != "ground"]
    errs = []; warn = []
    for lod in (False, True):
        bad, hits = [], 0
        sets = []
        for o in [m for m in meshes if m.name.endswith("_LOD1") == lod]:
            ev = o.evaluated_get(dg); me = ev.to_mesh(); mw = o.matrix_world; r = mw.to_3x3()
            vs = [mw @ v.co for v in me.vertices]
            if not vs: ev.to_mesh_clear(); continue
            polys = [tuple(p.vertices) for p in me.polygons]
            cn = me.corner_normals
            shade = [sum((r @ cn[li].vector for li in p.loop_indices), Vector()) for p in me.polygons]
            geo = [(r @ p.normal) for p in me.polygons]   # rotation only: export refuses mirrored transforms
            area = [p.area for p in me.polygons]           # object scale is 1 on every exported part
            sets.append((o.name, BVHTree.FromPolygons(vs, polys), geo, shade, vs, area)); ev.to_mesh_clear()
        if not sets: continue
        allv = [v for s in sets for v in s[4]]
        x0, x1 = min(v.x for v in allv), max(v.x for v in allv); y0, y1 = min(v.y for v in allv), max(v.y for v in allv)
        top = max(v.z for v in allv); zmin = band * top
        for i in range(nx):
            for j in range(ny):
                o_ = Vector((x0 + (i + 0.5) * (x1 - x0) / nx, y0 + (j + 0.5) * (y1 - y0) / ny, top + 5))
                best = None
                for nm, tree, geo, shade, _, area in sets:
                    loc, n, idx, d = tree.ray_cast(o_, Vector((0, 0, -1)))
                    if loc is not None and (best is None or d < best[0]): best = (d, nm, idx, loc, geo, shade, area)
                if best is None or best[3].z < zmin: continue
                d, nm, idx, loc, geo, shade, area = best; hits += 1
                # winding on every hit; shading on roof-sized faces (>= 1 m2: the normal transfer after decimation
                # can tip a thin rail's top sideways, harmless at that size)
                if geo[idx].z <= 0 or (area[idx] >= 1.0 and shade[idx].dot(geo[idx]) <= 0):
                    bad.append("%s face %d at (%.1f, %.1f, %.1f): normal %s" % (nm, idx, loc.x, loc.y, loc.z,
                                "down/back-facing" if geo[idx].z <= 0 else "shading not up"))
        if lod and len(bad) <= 0.02 * max(1, hits): warn += bad
        else: errs += bad
    for w in warn: print("roof check %s warning (LOD1): %s" % (name, w))
    print("roof check %-16s %s" % (name, "ok" if not errs else "FAIL (%d)" % len(errs)))
    if errs: raise RoofError("roof check %s: %s" % (name, "; ".join(errs[:8])))


def meta(path):
    if path is None: return  # skipped by SNOW_ONLY
    rel = os.path.relpath(path, ROOT).replace(os.sep, "/")
    with open(path + ".meta", "w") as f:
        f.write("fileFormatVersion: 2\nguid: %s\n" % hashlib.md5(("snow:" + rel).encode()).hexdigest())


def render_roofs(prev):
    """Roof previews (SNOW_ROOFS=1 with SNOW_RENDER): every model with a Deck part on a paver-coloured lot, straight
    down and at 45 degrees, the Deck in its in-game roof tint (town_materials: M_Roof_Flat #77736c) so the roofs read
    against the ground as they do in the town: previews/roof_<sheet>_top.png / _45.png."""
    sheets = [("core", ["core_" + d[0] for d in DEFS]),
              ("districts", ["Bld_motel_b"] + [r for r, _, _ in FACADE])]
    built = dict(VARIANTS)
    for bid in CORE: built["core_" + bid] = (lambda b: lambda off=(0, 0): build(CORE[b], off))(bid)
    for name, ids in sheets:
        if not any(wanted(i if i.startswith("Bld_") else "Bld_" + i[5:]) for i in ids): continue
        reset(); cols = 4; rows = (len(ids) + cols - 1) // cols
        box("ground", (cols * 34 + 40, rows * 28 + 40, 0.1), (0, 0, -0.05), mat("#c9b9a0", smooth=0.2), bevel=0.01)
        for k, i in enumerate(ids):
            built[i](((k % cols - (cols - 1) / 2) * 34, ((rows - 1) / 2 - k // cols) * 28))
        deck = mat("#77736c", smooth=0.2)
        for o in bpy.data.objects:
            if o.type == "MESH" and o.name.split(".")[0] == "Deck": o.data.materials.clear(); o.data.materials.append(deck)
        render(os.path.join(prev, "roof_%s_top.png" % name), (0, -0.01, 150), (0, 0, 0), lens=34, size=(1400, 950))
        render(os.path.join(prev, "roof_%s_45.png" % name), (0, -118, 112), (0, 0, 0), lens=34, size=(1400, 950))


def render_variants(prev):
    """Previews of the district variants on a ground plane: previews/dist_*.png."""
    def ground():
        box("ground", (260, 140, 0.1), (0, 10, -0.05), mat("#8f8c86", smooth=0.2), bevel=0.01)
    shots = [
        ("dist_houses", [("Bld_house_a", (0, 0)), ("Bld_house_b", (-9.8, 0)), ("Bld_house_c", (-19.6, 0))],
         [((4, -26, 8), (-9.8, 0, 3), 30), ((-30, -16, 5), (-19.6, -3, 3), 35)]),
        ("dist_docks", [("Bld_warehouse", (0, 0)), ("Bld_container", (-22, -16)), ("Bld_container", (-22, -12.5)),
                        ("Bld_container", (-29, -16))],
         [((14, -48, 14), (-6, 0, 4), 28), ((-14, -24, 3.0), (-24, -14, 1.6), 30)]),
        ("dist_strip", [("Bld_strip_a", (0, 0)), ("Bld_strip_b", (-32, 0))],
         [((8, -62, 14), (-16, 0, 4), 26), ((-24, -26, 3), (-32, -9, 4), 28)]),
        ("dist_gas", [("Bld_gas", (0, 0))], [((-24, -26, 9), (-2, 2, 2.5), 26), ((6, -16, 2.0), (-1, -4, 2.2), 28),
                                              ((4, 34, 2.4), (4, 10, 2.4), 30), ((19, 22, 3.0), (9, 9, 1.6), 30)]),
        ("dist_motel_b", [("Bld_motel_b", (0, 0))],
         [((26, -36, 13), (0, -1, 3.5), 30), ((9, -19, 3.2), (-3, 0, 3.0), 24), ((-30, 32, 16), (0, 0, 3), 30)]),
    ]
    for bid in ("shops", "diner", "garage", "apts"):   # core model (left) and its two facade variants
        shots.append(("dist_facade_" + bid, [("core_" + bid, (0, 0)), ("Bld_%s_v1" % bid, (-34, 0)), ("Bld_%s_v2" % bid, (-68, 0))],
                      [((-56, -106, 30), (-34, 0, 4), 26), ((-22, -52, 9 if bid != "apts" else 13), (-51, -2, 4.5), 26)]))
    built = dict(VARIANTS)
    for bid in CORE: built["core_" + bid] = (lambda b: lambda off=(0, 0): build(CORE[b], off))(bid)
    for name, items, cams in shots:
        if not any(wanted(i) for i, _ in items): continue
        reset(); ground()
        for vid, o in items: built[vid](o)
        if name == "dist_docks":   # second stacked box
            r = build_container((-22, -14.2)); r.location.z = CT_H
        for k, (loc, tgt, lens) in enumerate(cams):
            render(os.path.join(prev, "%s_%d.png" % (name, k + 1)), loc, tgt, lens=lens, size=(1400, 750))


if __name__ == "__main__":
    # SNOW_ONLY=Bld_house_a,... builds only the named models (the others are not rebuilt or overwritten)
    core = [d for d in DEFS if wanted("Bld_" + d[0])]
    for d in core:
        reset()
        root = build(d)
        lod1_keep_small(root, 0.3)
        roof_check("Bld_" + d[0])
        meta(export("Bld_" + d[0]))
    for vid, fn in VARIANTS:
        if not wanted(vid): continue
        reset()
        root = fn()
        lod1_keep_small(root, 0.3)
        roof_check(vid)
        export(vid); write_meta(vid)   # guid from the Resources/Art path, wherever SNOW_OUT points
    if "--render" in sys.argv or os.environ.get("SNOW_RENDER"):
        prev = os.path.join(os.path.dirname(os.path.abspath(__file__)), "previews"); os.makedirs(prev, exist_ok=True)
        if core:
            for gi, grp in enumerate((DEFS[0:4], DEFS[4:8], DEFS[8:11])):
                reset()
                for k, d in enumerate(grp): build(d, (k * 34.0, 0))
                cx = (len(grp) - 1) * 17.0
                render(os.path.join(prev, "bld_%d.png" % (gi + 1)), (cx - 22, -88 - len(grp) * 6, 26), (cx, 0, 3), lens=26, size=(1400, 750))
        render_variants(prev)
        if os.environ.get("SNOW_ROOFS"): render_roofs(prev)
