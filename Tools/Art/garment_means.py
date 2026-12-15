#!/usr/bin/env python3
"""Mean albedo of every Mixamo garment renderer -> characters.json "garmentMeans" (wave 7 look pass).

RiggedCharacters.Tint recolours a garment renderer (Ch33_Suit, Ch31_Sweater...) through the shared body atlas.
A plain multiply only works on light cloth: Joe's suit (#141b30) or Alex's sweater (#191e27) times any tint is
near-black. With the garment's mean albedo known, Tint sets _BaseColor = tint / mean per channel (capped), so the
garment's average lands on the tint and its folds and print keep their relative contrast
(CharacterCatalog.MatchedTint). This script measures the means: it reads each body FBX's meshes and UVs (binary FBX
reader from Tools/Blender/decimate_mixamo.py), samples the body's first *_Diffuse atlas at every 3rd UV corner and
averages in sRGB. Body, eye, lash, hair, beard and brow meshes are skipped. Keys are lower-case renderer names.

Usage (from the repo root): python3 Tools/Art/garment_means.py [--write]
  --write   replaces "garmentMeans" in Assets/SNOW/Resources/Data/characters.json (else prints the JSON).
Rerun after re-downloading or re-decimating a body. Needs Pillow. The Mixamo files stay git-ignored.
"""
import glob, json, os, struct, sys, zlib
from PIL import Image

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BODIES = os.path.join(REPO, "Assets", "SNOW", "ThirdParty", "Mixamo", "Characters")
JSON = os.path.join(REPO, "Assets", "SNOW", "Resources", "Data", "characters.json")
SKIP = ("body", "eye", "lash", "hair", "beard", "brow", "teeth", "tongue")

_src = open(os.path.join(REPO, "Tools", "Blender", "decimate_mixamo.py")).read()
_ns = {}
exec(_src[_src.index("import struct, zlib"):_src.index("def strip_armature_root")], _ns)   # pure-Python FBX reader


def _arr(raw):
    t = chr(raw[0]); n, enc, cl = struct.unpack("<III", raw[1:13]); b = raw[13:13 + cl]
    if enc: b = zlib.decompress(b)
    return struct.unpack("<%d%s" % (n, {"d": "d", "f": "f", "i": "i", "l": "q"}[t]), b)


def means(body):
    fbx = os.path.join(BODIES, body, body + ".fbx")
    tex = sorted(p for p in glob.glob(os.path.join(BODIES, body, "Textures", "*_Diffuse.*")) if not p.endswith(".meta"))
    if not os.path.exists(fbx) or not tex: return {}
    _, _, top = _ns["_fbx_read"](open(fbx, "rb").read())
    geos, models, conns = {}, {}, []
    for n in top:
        if n[0] == b"Objects":
            for k in n[3]:
                p = _ns["_props"](k[2]); name = p[1][1].split(b"\x00")[0].decode(errors="replace")
                if k[0] == b"Geometry":
                    uv = uvi = None
                    for c in k[3]:
                        if c[0] == b"LayerElementUV" and uv is None:
                            for e in c[3]:
                                if e[0] == b"UV": uv = _arr(e[2])
                                if e[0] == b"UVIndex": uvi = _arr(e[2])
                    geos[p[0][1]] = (uv, uvi)
                elif k[0] == b"Model":
                    models[p[0][1]] = name
        elif n[0] == b"Connections":
            for c in n[3]: conns.append([x[1] for x in _ns["_props"](c[2])])
    im = Image.open(tex[0]).convert("RGB"); W, H = im.size; px = im.load()
    out = {}
    for c in conns:
        if len(c) < 3 or c[1] not in geos or c[2] not in models: continue
        name = models[c[2]]; low = name.lower()
        if any(s in low.split("_", 1)[-1] for s in SKIP) or "_" not in low: continue   # "Ch18" (Adam) = whole body
        uv, uvi = geos[c[1]]
        if uv is None: continue
        idx = list(uvi) if uvi else list(range(len(uv) // 2))
        r = g = b = n = 0
        for i in idx[::3]:
            u = uv[2 * i] % 1.0; v = uv[2 * i + 1] % 1.0
            pr, pg, pb = px[min(W - 1, int(u * W)), min(H - 1, int((1 - v) * H))]
            r += pr; g += pg; b += pb; n += 1
        if n: out[low] = "#%02x%02x%02x" % (round(r / n), round(g / n), round(b / n))
    return out


def main():
    table = {}
    for d in sorted(os.listdir(BODIES)):
        if os.path.isdir(os.path.join(BODIES, d)): table.update(means(d))
    table = dict(sorted(table.items()))
    if "--write" in sys.argv:
        data = json.load(open(JSON))
        data["garmentMeans"] = table
        with open(JSON, "w") as f: f.write(json.dumps(data, indent=2, ensure_ascii=False) + "\n")
        print(f"wrote {len(table)} garment means -> {os.path.relpath(JSON, REPO)}")
    else:
        print(json.dumps(table, indent=2))


if __name__ == "__main__":
    main()
