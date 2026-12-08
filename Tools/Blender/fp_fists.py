# First-person fists: the starting weapon. Exports Art/FP_Fists.fbx.
# Spawn at the origin of the "fists" group in SnowGame.Play.cs (camera-local (0, -0.2, 0.4)); the hands sit at Unity
# (0.15, 0.07, 0.02) and (-0.17, 0.05, 0) from it (the primitive spheres were at (0.16, 0, 0) / (-0.18, -0.02, 0)).
# Children: HandR, HandL (glove + cuff + sleeve; origin at the fist centre, so code can punch by moving the hand
# along +Z in Unity). Empties: KnuckleR, KnuckleL (front centre of the knuckle row: hit point / impact puff).
# Materials: glove SN_8a5a3c (as FP_Pistol), sleeve SNX_sleeve and cuff SNX_cuff slots so outfits recolour
# (art-director 1d: starter jacket #e0802b / #b85f18 is the preview colour).
# Pose: guard, knuckles forward and tipped up 30 deg (the camera sees the back of each fist), fists turned in 15 deg, palms rolled in toward each other.
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from snowkit import *
import snowkit as sk
import bpy
from mathutils import Vector, Euler, Matrix

R = math.radians
NAME = "FP_Fists"
BUDGET = 9000   # art-director M1 spec (the FP class cap is 18,000)

def capsule_el(p0, p1, r):
    """Metaball capsule from p0 to p1 (surface radius r)."""
    p0, p1 = Vector(p0), Vector(p1); d = p1 - p0
    q = Vector((1, 0, 0)).rotation_difference(d.normalized()).to_euler()
    return ("capsule", tuple((p0 + p1) / 2), r, d.length, tuple(math.degrees(a) for a in q))

K = 1.3   # cartoon scale: hands always read larger than real (art bible 2); the primitive fists were 0.15 across

def fist_elems(s):
    """Clenched gloved fist in hand space: knuckles toward -Y, up +Z, palm toward -X*s (s=1: right hand at +X).
    About 0.13 wide x 0.13 tall x 0.14 deep (K x a real fist)."""
    X = lambda x: x * s
    e = [("ellipsoid", (X(0.008), 0.024, 0.0), 0.04, (0.9, 1.0, 1.12), (0, 0, 0)),           # back of the hand
         ("ellipsoid", (X(-0.018), 0.02, -0.004), 0.034, (0.9, 1.0, 1.1), (0, 0, 0))]        # palm, under the fingers
    # the four curled fingers: the knuckle row is the front face; each finger rolls back into the palm. Spaced
    # wider than their diameter so the blend keeps a groove between them, with a knuckle bump on the back side
    for i, (z, r) in enumerate(((0.034, 0.0125), (0.011, 0.013), (-0.012, 0.0125), (-0.032, 0.0115))):
        y = -0.036 + (0.004 if i == 3 else 0)
        e.append(capsule_el((X(0.022), y + 0.006, z), (X(-0.022), y, z), r))                  # first joint row
        e.append(capsule_el((X(-0.022), y, z), (X(-0.03), y + 0.03, z - 0.002), r * 0.95))   # tucked under
        e.append(("ball", (X(0.029), y + 0.012, z), r * 1.4))                                 # knuckle (big: reads in FP)
    # thumb: from the palm heel, forward across the index and middle fingers on the palm side
    e.append(capsule_el((X(-0.036), 0.03, -0.012), (X(-0.04), -0.008, 0.008), 0.015))
    e.append(capsule_el((X(-0.04), -0.008, 0.008), (X(-0.016), -0.042, 0.016), 0.013))
    # plug the curled-index tunnel on top (it read as a dark socket from the camera): the thumb's last joint
    # wraps over the index tip, and a filler closes the gap behind it
    e.append(capsule_el((X(-0.016), -0.042, 0.016), (X(0.006), -0.034, 0.036), 0.012))
    e.append(("ellipsoid", (X(-0.012), -0.018, 0.034), 0.017, (1.3, 1.4, 0.9), (0, 0, 0)))
    e.append(capsule_el((X(0.0), 0.04, -0.004), (X(0.004), 0.075, -0.01), 0.032))             # wrist
    out = []
    for el in e:   # scale every element by K about the fist centre
        el = list(el); el[1] = tuple(c * K for c in el[1]); el[2] *= K
        if el[0] == "capsule": el[3] *= K
        out.append(tuple(el))
    return out

def hand(side, pivot, rot, glove, sleeve, cuff):
    """One fist with its cuff and sleeve, joined, origin at pivot. side 1 = right (designed on +X)."""
    M = Matrix.Translation(Vector(pivot)) @ Euler([R(a) for a in rot]).to_matrix().to_4x4()
    # built unparented at the origin (its normal transfer compares it with an unparented dense copy), then posed
    g = blob("glove", fist_elems(side), glove, res=0.003, target_tris=2600)
    g.matrix_world = M
    parts = [g]
    wrist = M @ (Vector((side * 0.003, 0.07, -0.009)) * K)
    # forearm drops steeply (the camera sees the back of the fist) and runs well past the elbow, so a 0.25 m punch
    # never shows the sleeve's end in a 78 deg view
    elbow = Vector((side * 0.19, 0.3, -0.5))
    d = (elbow - wrist).normalized()
    eu = Vector((0, 0, 1)).rotation_difference(d).to_euler()
    c = cyl("cuff", 0.062, 0.07, tuple(wrist + d * 0.03), cuff, verts=32, bevel=0.012, segs=3)
    c.rotation_euler = eu; parts.append(c)
    L = (elbow - wrist).length + 0.3
    sv = capsule("sleeve", 0.058, L, tuple(wrist + d * (L / 2 - 0.03)), sleeve, segs=24, rings=12)  # dome hidden in the cuff
    sv.rotation_euler = eu; parts.append(sv)
    for k in range(2):  # two soft fabric folds (art bible: few, fat details)
        cr = sphere("crease", 0.063, tuple(wrist + d * (0.1 + k * 0.07)), sleeve, scale=(1.0, 1.0, 0.24), segs=24, rings=8)
        cr.rotation_euler = eu; parts.append(cr)
    knuckle = M @ (Vector((0.0, -0.05, 0.002)) * K)
    o = join(parts, "HandR" if side > 0 else "HandL")
    recenter(o, pivot)
    return o, knuckle

def build():
    reset()
    glove = mat("#8a5a3c", smooth=0.2); sleeve = slot("sleeve"); cuff = slot("cuff")
    root = empty(NAME)
    # Unity (x, y, z) -> Blender (-x, -z, y) once mirrored; designed with the right hand on +X, so here (x, -z, y)
    # pivots: Unity (0.15, 0.07, 0.02) and (-0.17, 0.05, 0) from the root, a little higher than the primitive fists so
    # they sit in the lower third of a 78 deg view instead of on its bottom edge
    hr, kr = hand(1, (0.15, -0.02, 0.07), (-30, -25, -15), glove, sleeve, cuff)
    hl, kl = hand(-1, (-0.17, 0.0, 0.05), (-30, 25, 15), glove, sleeve, cuff)
    for h in (hr, hl): h.parent = root
    empty("KnuckleR", tuple(kr - Vector(hr.location)), hr)
    empty("KnuckleL", tuple(kl - Vector(hl.location)), hl)
    mirror_x_all()   # right hand to Blender -X = Unity +X
    return root

if __name__ == "__main__":
    if not wanted(NAME):
        print("skip %s (not in SNOW_ONLY)" % NAME); sys.exit(0)
    root = build()
    if "--render" in sys.argv or os.environ.get("SNOW_RENDER"):
        prev = os.path.join(sk.ROOT, "Tools", "Blender", "previews"); os.makedirs(prev, exist_ok=True)
        # the in-game view: camera at Unity (0, 0.2, -0.4) from the fists group = Blender (0, 0.4, 0.2)
        render(os.path.join(prev, "fp_fists_fp.png"), (0, 0.4, 0.2), (0, -0.6, 0.2), lens=17)
        render(os.path.join(prev, "fp_fists_side.png"), (-0.75, -0.25, 0.12), (-0.02, 0.08, -0.05), lens=45)
        # mid-punch: the right fist 0.25 m forward (Play.cs moves fistR along +Z)
        hr = bpy.data.objects["HandR"]; y0 = hr.location.y; hr.location.y -= 0.25
        render(os.path.join(prev, "fp_fists_punch.png"), (0, 0.4, 0.2), (0, -0.6, 0.2), lens=17)
        hr.location.y = y0
    export(NAME, budget=BUDGET, cls="fp")
    write_meta(NAME)
