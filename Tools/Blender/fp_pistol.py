# First-person pistol with gloved hands and jacket sleeves. Exports Art/FP_Pistol.fbx.
# Children: Body (frame, grip, hands, sleeves), Slide (moves back on fire), Mag (drops on reload).
# Empties: Muzzle (at the bore, for the flash and tracers), Sight (top of the rear sight: the ADS eye line),
# Eject (outside the ejection port).
# Proportions and colours follow docs/art-bible.md (slide 0.05 W x 0.052 H x 0.18 L, chunky sights).
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import bpy, mathutils

reset()
steel = mat("#7a8494", metal=0.75, smooth=0.55); frame_m = mat("#2a2d35", smooth=0.4)
dark = mat("#22252b", metal=0.4, smooth=0.4)
wood = mat("#9a5f37", smooth=0.3); brass = mat("#d9a441", metal=0.9, smooth=0.6)
glove = mat("#8a5a3c", smooth=0.2)   # tan leather (the #6e4630 knuckle pads were removed per art review)
jacket = mat("#e0802b", smooth=0.15); cuff = mat("#b85f18", smooth=0.1)
lime = mat("#7dff6a", emit=True); bore_m = mat("#050505", smooth=0.35)

FW = 0.046          # frame and grip width
SW, SH, SL = 0.05, 0.052, 0.18   # slide
SZ = 0.016 + SH / 2 - 0.003  # slide centre height: its bottom sits 0.003 into the frame top (z 0.016)
SY = -0.02           # slide centre along the barrel axis (front is -Y)
STOP = SZ + SH / 2   # slide top
SIGHT_H = 0.016

root = empty("FP_Pistol")
body = []
# ---- frame (front is -Y) ----
body.append(box("frame", (FW, 0.19, 0.032), (0, -0.015, 0.0), frame_m, bevel=0.009))
body.append(box("rail", (FW - 0.008, 0.07, 0.01), (0, -0.075, -0.018), frame_m, bevel=0.003))
# grip, angled back
body.append(box("grip", (FW, 0.058, 0.13), (0, 0.055, -0.07), frame_m, bevel=0.012, rot=(-14, 0, 0)))
for side in (-1, 1):  # wood panels, sunk 0.0035 of their 0.008 thickness into the grip
    body.append(box("panel", (0.008, 0.048, 0.1), (side * (FW / 2 + 0.0005), 0.056, -0.072), wood, bevel=0.0025, rot=(-14, 0, 0)))
# trigger guard (torus squashed into an oval)
bpy.ops.mesh.primitive_torus_add(major_radius=0.028, minor_radius=0.0085, major_segments=28, minor_segments=12, location=(0, -0.012, -0.03), rotation=(0, math.pi / 2, 0))
tg = bpy.context.active_object; tg.name = "guard"; tg.scale = (1, 1.25, 1.0); tg.data.materials.append(frame_m)
for p in tg.data.polygons: p.use_smooth = True
body.append(tg)
body.append(box("trigger", (0.008, 0.012, 0.03), (0, -0.006, -0.026), steel, bevel=0.004, rot=(18, 0, 0)))
body.append(box("hammer", (0.014, 0.016, 0.02), (0, SY + SL / 2 + 0.005, 0.034), steel, bevel=0.005, rot=(-25, 0, 0)))  # half inside the slide back
body.append(box("beavertail", (FW - 0.012, 0.03, 0.01), (0, 0.088, 0.012), frame_m, bevel=0.004, rot=(-20, 0, 0)))

# ---- gloved hands as organic blobs ----
def W(x):
    """Pushes hand points out by the frame/grip widening (0.036/0.038 -> 0.046) so the grip does not poke through."""
    return x + math.copysign(0.0045, x) if abs(x) > 0.008 else x * 1.5

def finger(x0, y0, z0, x1, y1, z1, r):
    """Capsule from point 0 to point 1 (x widened by W). Gloved fingers stay >= 0.011 (art bible 2)."""
    x0, x1, r = W(x0), W(x1), max(r, 0.011)
    d = mathutils.Vector((x1 - x0, y1 - y0, z1 - z0)); L = d.length
    q = mathutils.Vector((1, 0, 0)).rotation_difference(d.normalized()).to_euler()
    return ("capsule", ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r, L, tuple(math.degrees(a) for a in q))
R = []
R.append(("ellipsoid", (W(0.03), 0.078, -0.07), 0.03, (0.6, 1.3, 1.6), (-14, 0, 0)))    # palm on the right/back of the grip
R.append(("ellipsoid", (0.0, 0.1, -0.075), 0.026, (1.2, 0.8, 1.5), (-14, 0, 0)))        # heel of the hand behind the grip
for i, z in enumerate((-0.05, -0.073, -0.096)):
    dy = (z + 0.05) * -0.25
    R.append(finger(0.03, 0.04 + dy, z, 0.0, 0.012 + dy, z - 0.002, 0.0115))            # wrap across the front
    R.append(finger(0.0, 0.012 + dy, z - 0.002, -0.026, 0.03 + dy, z + 0.002, 0.0105))   # curl round the left side
R.append(finger(0.034, 0.05, -0.105, -0.015, 0.03, -0.118, 0.0095))                    # pinky
R.append(finger(0.03, 0.045, -0.032, 0.026, -0.01, -0.03, 0.0105))                      # index, straight along the frame
R.append(finger(0.026, -0.01, -0.03, 0.006, -0.012, -0.027, 0.0095))                    # index tip on the trigger
R.append(finger(0.034, 0.06, -0.03, 0.03, 0.005, -0.008, 0.0125))                       # thumb along the frame side
R.append(finger(0.035, 0.1, -0.09, 0.05, 0.16, -0.125, 0.03))                           # wrist
body.append(blob("handR", R, glove, res=0.003, target_tris=2600))
L = []
L.append(("ellipsoid", (W(-0.045), 0.075, -0.09), 0.03, (0.7, 1.3, 1.4), (-14, 0, 20)))  # palm cupping from the left
for i, z in enumerate((-0.058, -0.08, -0.102, -0.122)):
    dy = (z + 0.05) * -0.25
    L.append(finger(-0.045, 0.045 + dy, z, -0.012, 0.022 + dy, z, 0.0105))
    L.append(finger(-0.012, 0.022 + dy, z, 0.012, 0.02 + dy, z - 0.004, 0.0098))       # tips over the right fingers
L.append(finger(-0.04, 0.05, -0.05, -0.024, 0.0, -0.022, 0.012))                        # thumb forward along the frame
L.append(finger(-0.05, 0.1, -0.11, -0.085, 0.16, -0.14, 0.03))                          # wrist
body.append(blob("handL", L, glove, res=0.003, target_tris=2600))
# sleeves running back toward the camera
for side, x, rz in ((1, 0.05, -12), (-1, -0.085, 18)):
    body.append(cyl("cuff", 0.044, 0.045, (x + side * 0.008, 0.185, -0.138), cuff, axis="Y", verts=32, bevel=0.012))
    body.append(capsule("sleeve", 0.05, 0.36, (x + side * 0.03, 0.34, -0.21), jacket, rot=(-66, 0, rz)))
    for k in range(3):
        body.append(sphere("crease", 0.052, (x + side * (0.02 + k * 0.01), 0.24 + k * 0.05, -0.165 - k * 0.022), jacket, scale=(1.02, 0.25, 1.02), segs=28, rings=10))
B = join(body, "Body"); B.parent = root

# ---- slide ----
sl = []
slide = box("slide", (SW, SL, SH), (0, SY, SZ), steel, bevel=0.008)
# ejection port (right side, +X before the mirror): a real recess cut by a dark cutter whose material lines
# the walls, with a brass round sitting inside
PORT_Y, PORT_Z, PORT_D = -0.005, SZ + 0.006, 0.006
cutter = box("portcut", (0.02, 0.036, 0.017), (SW / 2 + 0.01 - PORT_D, PORT_Y, PORT_Z), dark, bevel=0)
cutter.hide_render = True; cutter.display_type = "WIRE"
for md in list(slide.modifiers):
    if md.type == "WEIGHTED_NORMAL": slide.modifiers.remove(md)
bo = slide.modifiers.new("port", "BOOLEAN"); bo.operation = "DIFFERENCE"; bo.object = cutter; bo.solver = "EXACT"
bo.material_mode = "TRANSFER"
wn = slide.modifiers.new("wnormal", "WEIGHTED_NORMAL"); wn.mode = "FACE_AREA"; wn.weight = 50
sl.append(slide)
sl.append(cyl("round", 0.0045, 0.022, (SW / 2 - PORT_D + 0.0015, PORT_Y - 0.002, PORT_Z - 0.001), brass, axis="Y", verts=16, bevel=0.0015))
sl.append(box("slidetop", (SW - 0.012, SL - 0.012, 0.006), (0, SY, STOP - 0.0015), steel, bevel=0.0025))
# rear serrations: 4 fat ridges per side, sunk 0.002 into the slide flank
for i in range(4):
    for side in (-1, 1):
        sl.append(box("serr", (0.006, 0.007, 0.032), (side * (SW / 2 + 0.003 - 0.002), 0.035 + i * 0.011, SZ), dark, bevel=0.0025))
# sights: 0.016 tall, sunk 0.003 into the slide top; dots face the shooter (+Y).
# Classic three-dot picture: a thin front post seen through a square notch in the rear sight,
# daylight either side. The notch is FN_W = 2.5x the post wide and as deep as the post stands
# above the slide, so the post top sits exactly level with the notch top on the ADS eye line.
sz = STOP + SIGHT_H / 2 - 0.003; stop = sz + SIGHT_H / 2
FS_Y, RS_Y = SY - SL / 2 + 0.012, SY + SL / 2 - 0.012
FP_W = 0.008                 # front post width
FN_W = 2.5 * FP_W            # rear notch width
RP_W = 0.011                 # each rear post's width
DOT_Z = stop - 0.0055        # all three dots on one line
sl.append(box("fsight", (FP_W, 0.012, SIGHT_H), (0, FS_Y, sz), dark, bevel=0.002))
sl.append(cyl("fdot", 0.0028, 0.003, (0, FS_Y + 0.006, DOT_Z), lime, axis="Y", verts=16, bevel=0))
for side in (-1, 1):
    px = side * (FN_W / 2 + RP_W / 2)
    sl.append(box("rsight", (RP_W, 0.012, SIGHT_H), (px, RS_Y, sz), dark, bevel=0.002))
    sl.append(cyl("rdot", 0.0033, 0.003, (px, RS_Y + 0.006, DOT_Z), lime, axis="Y", verts=16, bevel=0))
# barrel peeks 0.012 out of the slide front; the bore sits at its face
front = SY - SL / 2
sl.append(cyl("barrel", 0.011, 0.024, (0, front, SZ), steel, axis="Y", verts=24, bevel=0.003))
sl.append(cyl("bore", 0.006, 0.004, (0, front - 0.0115, SZ), bore_m, axis="Y", verts=16, bevel=0))
S = join(sl, "Slide"); recenter(S, (0, 0, SZ)); S.parent = root
bpy.data.objects.remove(cutter)

# ---- magazine (base plate shows under the grip) ----
mg = [box("magbody", (0.026, 0.04, 0.11), (0, 0.06, -0.075), steel, bevel=0.004, rot=(-14, 0, 0)),
      box("magplate", (0.04, 0.064, 0.014), (0, 0.072, -0.14), dark, bevel=0.005, rot=(-14, 0, 0)),
      box("maground", (0.012, 0.03, 0.008), (0, 0.045, -0.018), brass, bevel=0.004, rot=(-14, 0, 0))]
M = join(mg, "Mag"); recenter(M, (0, 0.065, -0.08)); M.parent = root

mz = empty("Muzzle", (0, front - 0.0135, SZ), root)                  # bore face
sight = empty("Sight", (0, RS_Y, stop), root)                         # top-centre of the rear notch: the ADS eye line
eject = empty("Eject", (SW / 2 + 0.004, PORT_Y, PORT_Z), root)        # just outside the ejection port

# designed with the right hand on +X; mirror so it is the right hand in Unity
mirror_x_all()

if "--render" in sys.argv or os.environ.get("SNOW_RENDER"):
    prev = os.path.join(ROOT, "Tools", "Blender", "previews"); os.makedirs(prev, exist_ok=True)
    render(os.path.join(prev, "fp_pistol_side.png"), (-0.55, -0.15, 0.05), (0, 0.02, -0.04), lens=60)
    render(os.path.join(prev, "fp_pistol_fp.png"), (0.17, 0.42, 0.16), (0, -0.05, -0.02), lens=40)
    # the ADS picture: from the eye line behind the rear notch, straight down the barrel
    render(os.path.join(prev, "fp_pistol_ads.png"), (0, RS_Y + 0.22, stop), (0, FS_Y - 1.0, stop), lens=50)
export("FP_Pistol")
