# First-person gun-only pistol (art direction C, docs/studio/wave4/ART_BIBLE_C.md 2.5 / 3.3). Exports Art/FP_Gun.fbx.
# Our own geometry from primitives (clean licence: no downloaded or traced models). A generic polymer-frame,
# steel-slide compact service pistol, no real make or markings.
# Consumer: characters.json firstPerson.gun (CharacterRig.FpGun, default "FP_Gun") -> WeaponFeel.BuildArtPistol, which
# spawns it at the rigged right hand's grip transform (FirstPersonArms.Grip) at firstPerson.gunScale (default 1).
# Unlike FP_Pistol (v1 chunky proportions, hands and sleeves baked in, shown at 1.25x) this is REAL scale with no hands.
# Children (names are what WeaponFeel finds with SnowArt.Find):
#   Body   frame, grip, trigger guard, trigger, controls (static)
#   Slide  slide, sights, barrel crown (moves back along the barrel on fire; pivot on the bore axis)
#   Mag    magazine with its baseplate and top round (hidden and cloned as the dropped mag; pivot at its centre)
#   Muzzle empty at the bore face (flash, tracers)
#   Sight  empty at the top-centre of the rear-sight notch (the ADS eye line; FirstPersonArms pins it on screen)
#   Eject  empty just outside the ejection port (shells)
# Pivot: the model origin is the centre of the grip (half-way down it, on its axis): the palm, so firstPerson.gripPos
# is "hand bone to palm". Front is Blender -Y (Unity +Z), up +Z; the model's right side (ejection port) is Blender -X,
# so no mirror_x_all() is needed (FP_Pistol was designed on +X and mirrored).
# snowkit's cyl(axis="X") lies along Blender Y (the barrel axis): its axis names the rotation, not the result.
# Materials (art bible C 2.5; metal is 0 or 1, 3.1): 4 in total so the Mixamo arms keep room under the 6-material cap.
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import snowkit as sk
import bpy
from mathutils import Vector

NAME = "FP_Gun"
BUDGET = 5000          # gun only; the FP class cap (18,000) also covers hands and sleeves
RAKE = 18.0            # grip angle back from vertical, degrees

# ---- dimensions (metres). Built with the bore axis at z = 0, slide centred on y = 0; shifted to the pivot at the end.
SL, SW, SH = 0.180, 0.026, 0.029      # slide length, width, height
SZ = 0.002                            # slide centre height (bore axis sits a little below it)
STOP, SBOT = SZ + SH / 2, SZ - SH / 2
FRONT, REAR = -SL / 2, SL / 2
FW = 0.027                            # frame width under the slide
FBOT = SBOT - 0.011                   # frame (dust cover) underside
GW, GD, GL = 0.030, 0.050, 0.090      # grip width, depth (front to back), length along its axis
GRIP_TOP = (0.0, 0.034, FBOT + 0.004) # top centre of the grip, inside the frame
SIGHT_H = 0.006                       # sights stand this tall, 0.0005 sunk into the slide top
ST = STOP + SIGHT_H - 0.0005          # top of both sights: front post top level with the rear notch top
FS_Y, RS_Y = FRONT + 0.009, REAR - 0.012
FP_W, FN_W, RP_W = 0.0035, 0.0056, 0.0072   # front post, rear notch (daylight either side), each rear post
PORT_Y = 0.012                        # ejection port centre along the slide


def rake(top, down):
    """The point `down` metres along the grip axis (raked RAKE degrees back, toward +Y) from `top`."""
    a = math.radians(RAKE)
    return (top[0], top[1] + math.sin(a) * down, top[2] - math.cos(a) * down)


def flat(o):
    """Flat shading for tiny unbevelled parts (a smooth-shaded sharp box shades as a blob)."""
    for p in o.data.polygons: p.use_smooth = False
    return o


def build():
    reset()   # wipes bpy data, so the materials are made after it
    STEEL = mat("#3c3f44", metal=1.0, smooth=0.5)   # slide, barrel, mag tube, small steel parts
    POLY = mat("#26282c")                            # polymer frame, sights, baseplate, bore, port walls (smooth 0.35)
    DOT = mat("#e8e8e8", smooth=0.4)                 # white sight dots, not emissive
    BRASS = mat("#c9a24a", metal=1.0, smooth=0.6)    # top round (the bible says 0.65; names hold tenths)
    root = empty(NAME)

    # ---- Body: polymer frame ----
    body = []
    body.append(box("frame", (FW, 0.172, SBOT + 0.001 - FBOT), (0, 0.0, (SBOT + 0.001 + FBOT) / 2), POLY, bevel=0.003, segs=2))
    body.append(box("rail", (0.020, 0.040, 0.006), (0, -0.062, FBOT - 0.002), POLY, bevel=0.0015, segs=1))
    body.append(box("grip", (GW, GD, GL), rake(GRIP_TOP, GL / 2), POLY, bevel=0.008, segs=3, rot=(RAKE, 0, 0)))
    body.append(box("tang", (0.022, 0.028, 0.008), (0, 0.072, FBOT + 0.003), POLY, bevel=0.003, segs=2))
    # square-fronted trigger guard: bottom bar (runs back into the grip's front strap) + front post
    body.append(box("guardbar", (0.012, 0.072, 0.007), (0, -0.012, -0.048), POLY, bevel=0.0025, segs=2))
    body.append(box("guardfront", (0.012, 0.008, 0.030), (0, -0.045, -0.036), POLY, bevel=0.0025, segs=2))
    body.append(box("trigger", (0.006, 0.0055, 0.021), (0, -0.014, -0.032), STEEL, bevel=0.002, segs=1, rot=(-12, 0, 0)))
    # controls on the left side (+X): mag release behind the guard, slide stop above the grip; takedown both sides
    body.append(box("magrelease", (0.003, 0.009, 0.007), (GW / 2 + 0.0005, 0.021, -0.029), POLY, bevel=0.001, segs=1))
    body.append(box("slidestop", (0.002, 0.018, 0.0035), (FW / 2 + 0.0008, 0.020, FBOT + 0.007), STEEL, bevel=0.0008, segs=1))
    for side in (-1, 1):
        body.append(box("takedown", (0.0015, 0.004, 0.006), (side * (FW / 2 + 0.0005), -0.038, FBOT + 0.006), STEEL, bevel=0.0006, segs=1))
    B = join(body, "Body"); B.parent = root

    # ---- Slide: steel, with a real port recess, sights and the barrel crown ----
    sl = []
    slide = box("slide", (SW, SL, SH), (0, 0, SZ), STEEL, bevel=0.003, segs=3)
    # ejection port on the right (-X) top corner, cut 0.008 into the side and 0.008 down from the top; its walls take
    # the cutter's dark polymer so the recess reads at a glance (as FP_Pistol does)
    cutter = box("portcut", (0.014, 0.034, 0.016), (-SW / 2 + 0.001, PORT_Y, STOP), POLY, bevel=0)
    cutter.hide_render = True; cutter.display_type = "WIRE"
    for md in list(slide.modifiers):
        if md.type == "WEIGHTED_NORMAL": slide.modifiers.remove(md)
    bo = slide.modifiers.new("port", "BOOLEAN"); bo.operation = "DIFFERENCE"; bo.object = cutter; bo.solver = "EXACT"
    bo.material_mode = "TRANSFER"
    wn = slide.modifiers.new("wnormal", "WEIGHTED_NORMAL"); wn.mode = "FACE_AREA"; wn.weight = 50
    sl.append(slide)
    sl.append(box("hood", (0.016, 0.032, 0.006), (0, PORT_Y, STOP - 0.0045), STEEL, bevel=0.001, segs=1))  # barrel chamber seen in the port
    # serrations: dark strips 0.0003 proud of the flank read as cut grooves (12 tris each); 6 rear, 4 front, both sides
    for side in (-1, 1):
        for i in range(6):
            sl.append(flat(box("serr", (0.0008, 0.0018, 0.020), (side * (SW / 2 + 0.0001), REAR - 0.006 - i * 0.0045, SZ - 0.001), POLY, bevel=0)))
        for i in range(4):
            sl.append(flat(box("serrf", (0.0008, 0.0018, 0.016), (side * (SW / 2 + 0.0001), FRONT + 0.016 + i * 0.0045, SZ - 0.002), POLY, bevel=0)))
    # three-dot sights; dots face the shooter (+Y)
    sz = STOP + SIGHT_H / 2 - 0.0005; dot_z = ST - 0.0022
    sl.append(box("fsight", (FP_W, 0.007, SIGHT_H), (0, FS_Y, sz), POLY, bevel=0.0008, segs=1))
    sl.append(flat(cyl("fdot", 0.0013, 0.0008, (0, FS_Y + 0.0035 + 0.0003, dot_z), DOT, axis="X", verts=12, bevel=0)))
    for side in (-1, 1):
        px = side * (FN_W / 2 + RP_W / 2)
        sl.append(box("rsight", (RP_W, 0.008, SIGHT_H), (px, RS_Y, sz), POLY, bevel=0.0008, segs=1))
        sl.append(flat(cyl("rdot", 0.0013, 0.0008, (px, RS_Y + 0.004 + 0.0003, dot_z), DOT, axis="X", verts=12, bevel=0)))
    # barrel crown 0.0015 proud of the slide face, the bore a dark disc on it, the recoil-spring hole below
    sl.append(cyl("crown", 0.0068, 0.004, (0, FRONT - 0.0005, 0), STEEL, axis="X", verts=20, bevel=0.0008, segs=1))
    sl.append(flat(cyl("bore", 0.0045, 0.0006, (0, FRONT - 0.0025, 0), POLY, axis="X", verts=16, bevel=0)))
    sl.append(flat(cyl("guide", 0.0026, 0.0006, (0, FRONT - 0.0001, -0.0098), POLY, axis="X", verts=12, bevel=0)))
    S = join(sl, "Slide"); recenter(S, (0, 0, SZ)); S.parent = root
    bpy.data.objects.remove(cutter)

    # ---- Mag: steel tube inside the grip, polymer baseplate below it, a round on top ----
    ML = GL + 0.006
    mag_top = rake(GRIP_TOP, -0.006)
    mag_c = rake(GRIP_TOP, -0.006 + ML / 2)
    mg = [box("magbody", (0.021, 0.031, ML), mag_c, STEEL, bevel=0.002, segs=1, rot=(RAKE, 0, 0)),
          box("magplate", (0.031, 0.052, 0.008), rake(GRIP_TOP, GL + 0.004), POLY, bevel=0.002, segs=2, rot=(RAKE, 0, 0))]
    rc = (0, mag_top[1] - 0.003, mag_top[2] + 0.0045)
    mg.append(cyl("case", 0.0045, 0.019, rc, BRASS, axis="X", verts=12, bevel=0.0006, segs=1))
    mg.append(cyl("bullet", 0.0045, 0.006, (0, rc[1] - 0.0125, rc[2]), BRASS, axis="X", verts=12, bevel=0.0006, segs=1, r2=0.0022))
    M = join(mg, "Mag"); recenter(M, mag_c); M.parent = root

    # ---- markers ----
    empty("Muzzle", (0, FRONT - 0.0028, 0), root)                      # bore face
    empty("Sight", (0, RS_Y, ST), root)                                 # top-centre of the rear notch: the ADS eye line
    empty("Eject", (-(SW / 2) - 0.004, PORT_Y, STOP - 0.004), root)     # just outside the port, model's right

    # ---- pivot: the grip centre becomes the origin ----
    piv = Vector(rake(GRIP_TOP, GL / 2))
    for o in root.children: o.location -= piv
    return root, piv


if __name__ == "__main__":
    if not wanted(NAME):
        print("skip %s (not in SNOW_ONLY)" % NAME); sys.exit(0)
    root, piv = build()
    if "--render" in sys.argv or os.environ.get("SNOW_RENDER"):
        prev = os.path.join(sk.ROOT, "Tools", "Blender", "previews"); os.makedirs(prev, exist_ok=True)
        P = lambda x, y, z: tuple(Vector((x, y, z)) - piv)
        # right side (port side, Blender -X)
        render(os.path.join(prev, "fp_gun_side.png"), P(-0.42, -0.02, 0.0), P(0, -0.005, -0.035), lens=50)
        # hip view: eye 0.12 left of, 0.11 above and 0.35 behind the sight (characters.json firstPerson.hipSight)
        eye = (0.12, RS_Y + 0.35, ST + 0.11)
        render(os.path.join(prev, "fp_gun_fp.png"), P(*eye), P(eye[0], eye[1] - 1.0, eye[2] - 0.12), lens=24)
        # ADS: from the eye line behind the rear notch, straight down the barrel
        render(os.path.join(prev, "fp_gun_ads.png"), P(0, RS_Y + 0.25, ST), P(0, FS_Y - 1.0, ST), lens=50)
    export(NAME, budget=BUDGET, cls="fp")
    write_meta(NAME)
