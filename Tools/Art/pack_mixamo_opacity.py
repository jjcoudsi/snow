#!/usr/bin/env python3
"""Pack a Mixamo body's separate opacity maps into the alpha of the matching diffuse (wave 7 look pass).

Old-style Mixamo bodies (Remy) ship `<Set>_Diffuse.png` as RGB plus a separate `<Set>_Opacity.png`. URP Lit only
clips on the base map's alpha, so without this the hair and eyelash cards render as opaque planes.
For every `Characters/<Name>/Textures/<Set>_Opacity.*` this writes `<Set>_Diffuse.png` as RGBA, alpha = the opacity
map's red channel (resized to the diffuse size). The untouched diffuse is backed up first, outside the repo, to
`../snow-mixamo-originals/Textures/<Name>/`, and every run starts again from that backup, so it is safe to rerun.
MixamoLookImport then keeps the alpha (alphaSource FromInput) and the hair / lash materials clip on it.

Usage (from the repo root): python3 Tools/Art/pack_mixamo_opacity.py [--only Remy] [--restore]
Then in Unity: SNOW > Art > Reimport Mixamo Characters. Needs Pillow. The Mixamo files stay git-ignored.
"""
import argparse, glob, os, shutil, sys
from PIL import Image

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BODIES = os.path.join(REPO, "Assets", "SNOW", "ThirdParty", "Mixamo", "Characters")
BACKUP = os.path.join(os.path.dirname(REPO), "snow-mixamo-originals", "Textures")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="", help="comma-separated body names")
    ap.add_argument("--restore", action="store_true", help="copy the backed-up diffuse maps back")
    a = ap.parse_args()
    only = {s.strip().lower() for s in a.only.split(",") if s.strip()}
    done = 0
    for op in sorted(glob.glob(os.path.join(BODIES, "*", "Textures", "*_Opacity.*"))):
        if op.endswith(".meta"):
            continue
        tex_dir = os.path.dirname(op); body = os.path.basename(os.path.dirname(tex_dir))
        if only and body.lower() not in only:
            continue
        stem = os.path.basename(op).rsplit("_Opacity", 1)[0]
        diffuse = next((p for p in glob.glob(os.path.join(tex_dir, stem + "_Diffuse.*")) if not p.endswith(".meta")), None)
        if diffuse is None:
            print(f"skip {body}/{stem}: no diffuse"); continue
        bdir = os.path.join(BACKUP, body); os.makedirs(bdir, exist_ok=True)
        backup = os.path.join(bdir, os.path.basename(diffuse))
        if a.restore:
            if os.path.exists(backup):
                shutil.copyfile(backup, diffuse); print(f"restored {body}/{os.path.basename(diffuse)}"); done += 1
            continue
        if not os.path.exists(backup):
            shutil.copyfile(diffuse, backup)
        src = Image.open(backup).convert("RGB")
        alpha = Image.open(op).convert("RGBA").split()[0]
        if alpha.size != src.size:
            alpha = alpha.resize(src.size, Image.LANCZOS)
        out = src.copy(); out.putalpha(alpha)
        tmp = diffuse + ".tmp.png"
        out.save(tmp, "PNG", optimize=False)
        os.replace(tmp, diffuse)
        cut = sum(alpha.histogram()[:102]) / float(alpha.size[0] * alpha.size[1])
        print(f"packed {body}/{os.path.basename(diffuse)} <- {os.path.basename(op)} ({cut:.1%} below the 0.4 clip)")
        done += 1
    print(f"{done} map(s)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
