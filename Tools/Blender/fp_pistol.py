# First-person pistol with gloved hands and jacket sleeves. Exports Art/FP_Pistol.fbx.
# Children: Body (frame, grip, hands, sleeves), Slide (moves back on fire), Mag (drops on reload),
# Muzzle (empty at the barrel tip, for the flash and tracers).
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import bpy

reset()
steel = mat("#59616e", metal=0.75, smooth=0.6); dark = mat("#22252b", metal=0.4, smooth=0.4)
wood = mat("#9a5f37", smooth=0.3); brass = mat("#d9a441", metal=0.9, smooth=0.6)
glove = mat("#34363d", smooth=0.2); knuckle = mat("#4a4d56", smooth=0.25)
jacket = mat("#e0802b", smooth=0.15); cuff = mat("#b85f18", smooth=0.1); white = mat("#f4f1e6", smooth=0.5)
lime = mat("#7dff6a", emit=True)

root = empty("FP_Pistol")
body = []
# ---- frame (front is -Y) ----
body.append(box("frame", (0.036, 0.19, 0.032), (0, -0.015, 0.0), dark, bevel=0.009))
body.append(box("rail", (0.03, 0.07, 0.01), (0, -0.075, -0.018), dark, bevel=0.003))
# grip, angled back
g = box("grip", (0.038, 0.058, 0.13), (0, 0.055, -0.07), dark, bevel=0.012, rot=(-14, 0, 0)); body.append(g)
for side in (-1, 1):
    body.append(box("panel", (0.008, 0.048, 0.1), (side * 0.021, 0.056, -0.072), wood, bevel=0.004, rot=(-14, 0, 0)))
    # stippling bumps on the panels
    for i in range(5):
        for j in range(3):
            z = -0.03 - i * 0.019; y = 0.042 + j * 0.014 + (z + 0.07) * -0.25
            body.append(sphere("bump", 0.0032, (side * 0.0255, y, z), wood, segs=8, rings=5))
# trigger guard (torus squashed into an oval)
bpy.ops.mesh.primitive_torus_add(major_radius=0.028, minor_radius=0.0055, major_segments=28, minor_segments=10, location=(0, -0.012, -0.03), rotation=(0, math.pi / 2, 0))
tg = bpy.context.active_object; tg.name = "guard"; tg.scale = (1, 1.25, 1.0); tg.data.materials.append(dark)
for p in tg.data.polygons: p.use_smooth = True
body.append(tg)
body.append(box("trigger", (0.008, 0.012, 0.03), (0, -0.006, -0.026), steel, bevel=0.004, rot=(18, 0, 0)))
body.append(box("hammer", (0.014, 0.016, 0.02), (0, 0.105, 0.034), steel, bevel=0.005, rot=(-25, 0, 0)))
body.append(box("beavertail", (0.03, 0.03, 0.01), (0, 0.098, 0.012), dark, bevel=0.004, rot=(-20, 0, 0)))

# ---- gloved hands as organic blobs ----
def finger(x0, y0, z0, x1, y1, z1, r):
    """Capsule from point 0 to point 1."""
    import mathutils
    d = mathutils.Vector((x1 - x0, y1 - y0, z1 - z0)); L = d.length
    q = mathutils.Vector((1, 0, 0)).rotation_difference(d.normalized()).to_euler()
    return ("capsule", ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r, L, tuple(math.degrees(a) for a in q))
R = []
R.append(("ellipsoid", (0.03, 0.078, -0.07), 0.03, (0.6, 1.3, 1.6), (-14, 0, 0)))      # palm on the right/back of the grip
R.append(("ellipsoid", (0.0, 0.1, -0.075), 0.026, (1.2, 0.8, 1.5), (-14, 0, 0)))       # heel of the hand behind the grip
for i, z in enumerate((-0.05, -0.073, -0.096)):
    dy = (z + 0.05) * -0.25
    R.append(finger(0.03, 0.04 + dy, z, 0.0, 0.012 + dy, z - 0.002, 0.0115))            # wrap across the front
    R.append(finger(0.0, 0.012 + dy, z - 0.002, -0.026, 0.03 + dy, z + 0.002, 0.0105))   # curl round the left side
R.append(finger(0.034, 0.05, -0.105, -0.015, 0.03, -0.118, 0.0095))                    # pinky
R.append(finger(0.03, 0.045, -0.032, 0.026, -0.01, -0.03, 0.0105))                      # index, straight along the frame
R.append(finger(0.026, -0.01, -0.03, 0.006, -0.012, -0.027, 0.0095))                    # index tip on the trigger
R.append(finger(0.034, 0.06, -0.03, 0.03, 0.005, -0.008, 0.0125))                       # thumb along the slide side
R.append(finger(0.035, 0.1, -0.09, 0.05, 0.16, -0.125, 0.03))                           # wrist
body.append(blob("handR", R, glove, res=0.003))
L = []
L.append(("ellipsoid", (-0.045, 0.075, -0.09), 0.03, (0.7, 1.3, 1.4), (-14, 0, 20)))  # palm cupping from the left
for i, z in enumerate((-0.058, -0.08, -0.102, -0.122)):
    dy = (z + 0.05) * -0.25
    L.append(finger(-0.045, 0.045 + dy, z, -0.012, 0.022 + dy, z, 0.0105))
    L.append(finger(-0.012, 0.022 + dy, z, 0.012, 0.02 + dy, z - 0.004, 0.0098))       # tips over the right fingers
L.append(finger(-0.04, 0.05, -0.05, -0.024, 0.0, -0.022, 0.012))                        # thumb forward along the frame
L.append(finger(-0.05, 0.1, -0.11, -0.085, 0.16, -0.14, 0.03))                          # wrist
body.append(blob("handL", L, glove, res=0.003))
# knuckle pads for some shape on the backs of the hands
for z in (-0.05, -0.073, -0.096):
    body.append(sphere("pad", 0.006, (0.041, 0.046 + (z + 0.05) * -0.25, z), knuckle, scale=(0.6, 1, 1), segs=12, rings=8))
# sleeves running back toward the camera
for side, x, rz in ((1, 0.05, -12), (-1, -0.085, 18)):
    body.append(cyl("cuff", 0.044, 0.045, (x + side * 0.008, 0.185, -0.138), cuff, axis="Y", verts=32, bevel=0.012))
    body.append(capsule("sleeve", 0.05, 0.36, (x + side * 0.03, 0.34, -0.21), jacket, rot=(-66, 0, rz)))
    for k in range(3):
        body.append(sphere("crease", 0.052, (x + side * (0.02 + k * 0.01), 0.24 + k * 0.05, -0.165 - k * 0.022), jacket, scale=(1.02, 0.25, 1.02), segs=28, rings=10))
B = join(body, "Body"); B.parent = root

# ---- slide ----
sl = []
sl.append(box("slide", (0.04, 0.205, 0.042), (0, -0.02, 0.037), steel, bevel=0.006))
sl.append(box("slidetop", (0.03, 0.19, 0.006), (0, -0.02, 0.06), steel, bevel=0.003))
sl.append(box("port", (0.006, 0.04, 0.02), (0.0195, -0.005, 0.042), brass, bevel=0.002))
for i in range(7):
    for side in (-1, 1):
        sl.append(box("serr", (0.004, 0.005, 0.03), (side * 0.0205, 0.055 + i * 0.008, 0.037), dark, bevel=0.0015))
sl.append(box("fsight", (0.008, 0.012, 0.012), (0, -0.112, 0.066), dark, bevel=0.003))
sl.append(cyl("fdot", 0.0028, 0.003, (0, -0.118, 0.068), lime, axis="Y", verts=12, bevel=0))
sl.append(box("rsight", (0.03, 0.012, 0.013), (0, 0.072, 0.066), dark, bevel=0.003))
for side in (-1, 1):
    sl.append(cyl("rdot", 0.0026, 0.003, (side * 0.008, 0.065, 0.067), lime, axis="Y", verts=12, bevel=0))
sl.append(cyl("barrel", 0.011, 0.02, (0, -0.124, 0.037), steel, axis="Y", verts=24, bevel=0.003))
sl.append(cyl("bore", 0.006, 0.006, (0, -0.134, 0.037), mat("#050505"), axis="Y", verts=16, bevel=0))
S = join(sl, "Slide"); recenter(S, (0, 0, 0.037)); S.parent = root

# ---- magazine (base plate shows under the grip) ----
mg = [box("magbody", (0.026, 0.04, 0.11), (0, 0.06, -0.075), steel, bevel=0.004, rot=(-14, 0, 0)),
      box("magplate", (0.04, 0.064, 0.014), (0, 0.072, -0.14), dark, bevel=0.005, rot=(-14, 0, 0)),
      box("round", (0.012, 0.03, 0.008), (0, 0.045, -0.018), brass, bevel=0.004, rot=(-14, 0, 0))]
M = join(mg, "Mag"); recenter(M, (0, 0.065, -0.08)); M.parent = root

mz = empty("Muzzle", (0, -0.14, 0.037), root)
sight = empty("Sight", (0, 0.072, 0.0725), root)   # top of the rear sight: the ADS eye line
eject = empty("Eject", (0.022, -0.005, 0.05), root)  # ejection port

# designed with the right hand on +X; mirror so it is the right hand in Unity
mirror_x_all()

if "--render" in sys.argv or os.environ.get("SNOW_RENDER"):
    prev = os.path.join(ROOT, "Tools", "Blender", "previews"); os.makedirs(prev, exist_ok=True)
    render(os.path.join(prev, "fp_pistol_side.png"), (0.55, -0.15, 0.05), (0, 0.02, -0.04), lens=60)
    render(os.path.join(prev, "fp_pistol_fp.png"), (0.17, 0.42, 0.16), (0, -0.05, -0.02), lens=40)
export("FP_Pistol")
