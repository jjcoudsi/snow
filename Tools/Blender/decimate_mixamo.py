# Decimate the Mixamo bodies' LOD0 to the npc-budget tri caps (docs/studio/wave5/npc-budget.md section 1).
# Contains no Mixamo data. The bodies stay git-ignored under Assets/SNOW/ThirdParty/Mixamo/Characters/<Name>/<Name>.fbx.
#
#   blender -b --python Tools/Blender/decimate_mixamo.py -- [options]
#     --only A,B        just these bodies (default: every body folder except SKIP)
#     --out DIR         write <Name>.fbx to DIR (default: a temp folder) and leave Assets alone
#     --install         back up the original to BACKUP/<Name>.fbx (once; never overwritten), then replace
#                       <Name>.fbx in place through a temp file + move, so the .meta/GUID stays
#     --restore         copy BACKUP/<Name>.fbx back over <Name>.fbx (no Blender work)
#     --crowd N / --cast N   tri targets (default 24000 / 29000)
#     --render DIR      also render before/after previews (front + face close-up) to DIR
# The source is always the backup when one exists, so a rerun starts from the original, never from a decimated file.
# Target per body: 29k when characters.json "sources" uses it for a cop, cast member or the player, else 24k for
# crowd-only bodies. Hair cards decimate harder than the body; eyelashes,
# eyes and teeth (small meshes) are kept; the head and hands are weighted so the face and fingers keep detail.
# Export keeps the 'mixamorig:' bone names, rest pose, cm units, Y-up, material names and the UV map, so the
# Humanoid avatar (CreateFromThisModel), the clips and the extracted Textures still apply. Blender's extra
# 'Armature' root node is stripped from the written file (strip_armature_root), and --install refuses any file
# whose node names/parents differ from the original (the .meta's HumanDescription stores that hierarchy). Unity: reimport the
# bodies (SNOW > Art > Reimport Mixamo Characters).
import bpy, sys, os, json, shutil, tempfile, math

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
CHARS = os.path.join(REPO, "Assets", "SNOW", "ThirdParty", "Mixamo", "Characters")
DATA = os.path.join(REPO, "Assets", "SNOW", "Resources", "Data", "characters.json")
BACKUP = os.path.abspath(os.path.join(REPO, "..", "snow-mixamo-originals"))
SKIP = {"YBot", "SwatGuy"}    # YBot: reference skeleton. SwatGuy: unused, and its node transforms sit 1.4 cm off its bind
                              # pose, which a Blender round trip cannot reproduce (HumanDescription would not match)
KEEP_TRIS = 1500              # meshes this small are not decimated
KEEP_NAMES = ("eye", "lash", "teeth", "tongue")   # nor are these (lashes, eyeballs, mouth), whatever their size
HAIR_FACTOR = 0.55            # hair keeps this fraction of the body's ratio
PROTECT = ("Head", "Neck", "Hand")   # bone-name fragments whose vertices decimate less (face, fingers)
PROTECT_FACTOR = 4.0          # decimate modifier vertex-group strength for the protected region


def args():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    o = {"only": None, "out": None, "install": False, "restore": False, "crowd": 24000, "cast": 29000, "render": None}
    i = 0
    while i < len(a):
        k = a[i].lstrip("-")
        if k in ("install", "restore"): o[k] = True
        elif k == "only": o[k] = set(a[i + 1].split(",")); i += 1
        elif k in ("crowd", "cast"): o[k] = int(a[i + 1]); i += 1
        else: o[k] = a[i + 1]; i += 1
        i += 1
    return o


def targets(crowd, cast):
    """Body name -> tri target from characters.json 'sources' (role key -> body)."""
    src = json.load(open(DATA)).get("sources", {})
    big = {b for role, b in src.items() if not role.startswith("civ_")}
    used = set(src.values())
    names = sorted(n for n in os.listdir(CHARS) if os.path.isdir(os.path.join(CHARS, n)) and n not in SKIP)
    return {n: (cast if n in big or n not in used else crowd) for n in names}


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def is_hair(o):
    n = (o.name + " " + " ".join(m.name for m in o.data.materials if m)).lower()
    return "hair" in n and "lash" not in n.replace("lass", "lash")


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o.type == "MESH"]


def protect_group(o):
    """Vertex group 'snow_decim': 1 = decimate freely, small = keep (head/neck/hand/finger weights)."""
    g = o.vertex_groups.new(name="snow_decim")
    prot = {vg.index for vg in o.vertex_groups if any(p in vg.name for p in PROTECT)}
    for v in o.data.vertices:
        w = sum(e.weight for e in v.groups if e.group in prot)
        g.add([v.index], 1.0 - min(1.0, w) * 0.95, "REPLACE")
    return g


def decimate(o, ratio):
    """Collapse-decimate o in place to ratio (skin weights interpolated, armature untouched)."""
    bpy.context.view_layer.objects.active = o
    g = protect_group(o)
    m = o.modifiers.new("snow_decim", "DECIMATE")
    m.decimate_type = "COLLAPSE"; m.ratio = max(0.02, min(1.0, ratio)); m.use_collapse_triangulate = True
    m.use_symmetry = True; m.symmetry_axis = "X"        # Mixamo meshes are authored X-mirrored in mesh space
    m.vertex_group = g.name; m.vertex_group_factor = PROTECT_FACTOR
    bpy.ops.object.modifier_move_to_index(modifier=m.name, index=0)
    bpy.ops.object.modifier_apply(modifier=m.name)
    o.vertex_groups.remove(o.vertex_groups["snow_decim"])


def kept(o):
    return tris(o) <= KEEP_TRIS or any(k in o.name.lower() for k in KEEP_NAMES)


def plan(meshes, target):
    """Per-mesh tri targets: small meshes kept, hair at HAIR_FACTOR x the body ratio, the rest share what is left."""
    keep = sum(tris(o) for o in meshes if kept(o))
    hair = sum(tris(o) for o in meshes if not kept(o) and is_hair(o))
    body = sum(tris(o) for o in meshes if not kept(o) and not is_hair(o))
    k = max(0.05, (target - keep) / max(1, body + HAIR_FACTOR * hair))
    out = {}
    for o in meshes:
        t = tris(o)
        out[o.name] = t if kept(o) else int(t * min(1.0, k * (HAIR_FACTOR if is_hair(o) else 1.0)))
    return out


def process(path, target):
    meshes = load(path)
    before = {o.name: tris(o) for o in meshes}
    if sum(before.values()) <= target:
        return before, before, False
    goal = plan(meshes, target)
    for o in meshes:
        if goal[o.name] >= before[o.name]: continue
        snap = o.data.copy()
        ratio = goal[o.name] / before[o.name]
        for _ in range(4):        # symmetry and the vertex group make the result miss the ratio; correct it
            decimate(o, ratio)
            got = tris(o)
            if abs(got - goal[o.name]) <= max(50, goal[o.name] * 0.02) or got == 0: break
            ratio *= goal[o.name] / max(1, got)
            o.data = snap.copy()
        bpy.data.meshes.remove(snap)
    # Smooth normals from the new topology (the imported custom normals don't survive a collapse).
    for o in meshes:
        bpy.context.view_layer.objects.active = o
        if o.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        for p in o.data.polygons: p.use_smooth = True
    return before, {o.name: tris(o) for o in meshes}, True


def rest_pose():
    """The importer applies the file's take as a pose; the exporter writes the current pose as the node transforms.
    Clear it so the written transforms are the bind (rest) pose, which is what the original nodes hold."""
    for a in bpy.data.objects:
        if a.type != "ARMATURE": continue
        a.animation_data_clear()
        for pb in a.pose.bones: pb.matrix_basis.identity()
    for act in list(bpy.data.actions): bpy.data.actions.remove(act)
    bpy.context.view_layer.update()


def export(path):
    rest_pose()
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=False, object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,                 # never bake the armature deform into the mesh
        apply_scale_options="FBX_SCALE_NONE", global_scale=1.0, apply_unit_scale=True,
        axis_forward="-Z", axis_up="Y", bake_space_transform=False,
        mesh_smooth_type="OFF", use_tspace=False, use_custom_props=False,
        add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
        use_armature_deform_only=False, armature_nodetype="NULL",
        bake_anim=False, path_mode="STRIP", embed_textures=False)
    if not strip_armature_root(path): raise RuntimeError("no Armature node found in " + path)


# ---- binary FBX post-pass: drop Blender's armature node so the hierarchy matches the Mixamo original ----------------
# Blender always writes the armature object as a Null node ("Armature") above the root bone. The Mixamo files have
# 'mixamorig:Hips' and the meshes directly under the scene root, and the body's .meta stores that hierarchy in its
# HumanDescription, so an extra node fails avatar creation ("Transform 'Armature' not found in HumanDescription").
# The node is an identity transform, so removing it and reparenting its children to the root changes no world transform.
import struct, zlib

def _fbx_read(d):
    """Lossless binary FBX tree: [name, n_props, raw_props, children, has_null_record]."""
    ver = struct.unpack("<I", d[23:27])[0]; big = ver >= 7500
    nul = 25 if big else 13
    def node(o):
        if big: end, n_props, plen = struct.unpack("<QQQ", d[o:o + 24]); o += 24
        else: end, n_props, plen = struct.unpack("<III", d[o:o + 12]); o += 12
        if end == 0: return None, o
        nl = d[o]; name = d[o + 1:o + 1 + nl]; o += 1 + nl
        raw = d[o:o + plen]; o += plen
        kids = []
        while o < end:
            if end - o == nul and d[o:end] == b"\0" * nul: break
            k, o = node(o)
            kids.append(k)
        return [name, n_props, raw, kids, end - o == nul], end
    o = 27; top = []
    while True:
        n, o2 = node(o)
        if n is None: break
        top.append(n); o = o2
    return ver, big, top

def _fbx_write(ver, big, top, head):
    out = bytearray(head)
    nul = 25 if big else 13
    def put(n):
        name, n_props, raw, kids, sentinel = n
        start = len(out)
        out.extend(b"\0" * (24 if big else 12)); out.append(len(name)); out.extend(name); out.extend(raw)
        for k in kids: put(k)
        if sentinel or kids: out.extend(b"\0" * nul)
        struct.pack_into("<QQQ" if big else "<III", out, start, len(out), n_props, len(raw))
    for n in top: put(n)
    out.extend(b"\0" * nul)                                   # end of the root's children
    # footer, as io_scene_fbx/encode_bin.py writes it
    out.extend(b"\xfa\xbc\xab\x09\xd0\xc8\xd4\x66\xb1\x76\xfb\x83\x1c\xf7\x26\x7e" + b"\0" * 4)
    pad = ((len(out) + 15) & ~15) - len(out)
    out.extend(b"\0" * (pad or 16))
    out.extend(struct.pack("<I", ver) + b"\0" * 120 + b"\xf8\x5a\x8c\x6a\xde\xf5\xd9\x7e\xec\xe9\x0c\xe3\x75\x8f\x29\x0b")
    return bytes(out)

def _props(raw):
    """Decode a property blob into a list of (type, value) (arrays left raw)."""
    o = 0; res = []
    while o < len(raw):
        t = chr(raw[o]); o += 1
        if t in "YCIFDL":
            f = {"Y": "<h", "C": "<?", "I": "<i", "F": "<f", "D": "<d", "L": "<q"}[t]; z = struct.calcsize(f)
            res.append((t, struct.unpack(f, raw[o:o + z])[0])); o += z
        elif t in "SR":
            l = struct.unpack("<I", raw[o:o + 4])[0]; o += 4; res.append((t, raw[o:o + l])); o += l
        else:
            n, enc, cl = struct.unpack("<III", raw[o:o + 12]); res.append((t, raw[o - 1:o + 12 + cl])); o += 12 + cl
    return res

def _conn(child, parent):
    return b"S" + struct.pack("<I", 2) + b"OO" + b"L" + struct.pack("<q", child) + b"L" + struct.pack("<q", parent)

def strip_armature_root(path):
    """Remove the Null 'Armature' model node, reparent its Model children to the scene root. Returns True if removed."""
    d = open(path, "rb").read()
    ver, big, top = _fbx_read(d)
    head = d[:27]
    sect = {n[0]: n for n in top}
    objs, conns = sect[b"Objects"], sect[b"Connections"]
    models = {}
    arm = None
    for n in objs[3]:
        if n[0] != b"Model": continue
        pr = _props(n[2]); uid = pr[0][1]; models[uid] = n
        if pr[1][1].split(b"\x00")[0] == b"Armature" and pr[2][1] == b"Null": arm = (uid, n)
    if arm is None: return False
    uid, an = arm
    # refuse unless the node really is an identity transform
    for p70 in [k for k in an[3] if k[0] == b"Properties70"]:
        for P in p70[3]:
            pr = _props(P[2]); key = pr[0][1]
            vals = [v for t, v in pr[4:] if t == "D"]
            if key in (b"Lcl Translation", b"Lcl Rotation", b"PreRotation", b"PostRotation") and any(abs(v) > 1e-3 for v in vals) \
               or key == b"Lcl Scaling" and any(abs(v - 1) > 1e-5 for v in vals):
                raise RuntimeError("Armature node is not identity (%s=%s); not stripping" % (key, vals))
    drop_objs = {uid}
    keep_conns = []
    for c in conns[3]:
        pr = _props(c[2])
        if c[0] != b"C" or len(pr) < 3: keep_conns.append(c); continue
        child, parent = pr[1][1], pr[2][1]
        if child == uid: continue                                   # Armature -> root
        if parent == uid:
            if child in models: c = [b"C", 3, _conn(child, 0), [], False]   # bones / meshes -> root
            else: drop_objs.add(child); continue                     # its NodeAttribute
        keep_conns.append(c)
    conns[3] = keep_conns
    removed = {}
    keep = []
    for n in objs[3]:
        u = _props(n[2])[0][1] if n[2] else None
        if u in drop_objs: removed[n[0]] = removed.get(n[0], 0) + 1; continue
        keep.append(n)
    objs[3] = keep
    # bind poses: drop PoseNodes that point at removed objects
    for n in objs[3]:
        if n[0] != b"Pose": continue
        pn = [k for k in n[3] if k[0] == b"PoseNode"]
        gone = [k for k in pn if _props([x for x in k[3] if x[0] == b"Node"][0][2])[0][1] in drop_objs]
        n[3] = [k for k in n[3] if k not in gone]
        for k in n[3]:
            if k[0] == b"NbPoseNodes": k[2] = b"I" + struct.pack("<i", _props(k[2])[0][1] - len(gone))
    # definitions: object counts
    for n in sect.get(b"Definitions", [None, 0, b"", [], False])[3]:
        if n[0] == b"Count": n[2] = b"I" + struct.pack("<i", _props(n[2])[0][1] - sum(removed.values()))
        if n[0] == b"ObjectType":
            cls = _props(n[2])[0][1]
            for k in n[3]:
                if k[0] == b"Count" and cls in removed: k[2] = b"I" + struct.pack("<i", _props(k[2])[0][1] - removed[cls])
    tmp = path + ".strip"
    open(tmp, "wb").write(_fbx_write(ver, big, top, head)); os.replace(tmp, path)
    return True


def hierarchy(path):
    """{model name: parent model name or ''} of a binary FBX, for comparing against the original."""
    ver, big, top = _fbx_read(open(path, "rb").read())
    sect = {n[0]: n for n in top}
    names = {}
    for n in sect[b"Objects"][3]:
        if n[0] == b"Model":
            pr = _props(n[2]); names[pr[0][1]] = pr[1][1].split(b"\x00")[0].decode("latin1")
    par = {}
    for c in sect[b"Connections"][3]:
        pr = _props(c[2])
        if len(pr) >= 3 and pr[0][1] == b"OO" and pr[1][1] in names and (pr[2][1] in names or pr[2][1] == 0):
            par[names[pr[1][1]]] = names.get(pr[2][1], "")
    return {v: par.get(v, "") for v in names.values()}


def render(path, out_png, tex_dir):
    """Loads path and renders front, face, three-quarter face and left-hand shots (Workbench, albedo) to out_png_*.png.
    Framing comes from the bones, so before/after shots line up."""
    import mathutils
    load(path); rest_pose()
    for img in bpy.data.images:           # the export strips texture paths (Unity finds them in <Name>/Textures)
        alt = os.path.join(tex_dir, os.path.basename(img.filepath))
        if img.filepath and not os.path.exists(bpy.path.abspath(img.filepath)) and os.path.exists(alt):
            img.filepath = alt; img.reload()
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "TEXTURE"
    sc.render.resolution_x, sc.render.resolution_y = 600, 600
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    def bone(n):
        b = next(b for b in arm.data.bones if b.name.split(":")[-1] == n)   # prefixes vary: mixamorig, mixamorig7...
        return arm.matrix_world @ b.head_local
    head, top, hand, foot = bone("Head"), bone("HeadTop_End"), bone("LeftHand"), bone("LeftFoot")
    face = (head + top) / 2
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"
    mid = mathutils.Vector((0, 0, (top.z + 0.1) / 2))
    shots = [("full", mid, mathutils.Vector((0, -4, 0)), top.z * 1.15),
             ("face", face, mathutils.Vector((0, -1.2, 0)), 0.36),
             ("face34", face, mathutils.Vector((-0.85, -0.85, 0)), 0.36),
             ("hand", hand + mathutils.Vector((0.07, 0, 0)), mathutils.Vector((0.0, -0.6, 0.8)), 0.30)]
    files = []
    for tag, aim, off, ortho in shots:
        cam.location = aim + off
        cam.rotation_euler = (-off).to_track_quat("-Z", "Y").to_euler()
        cam.data.ortho_scale = ortho
        sc.render.filepath = out_png.replace(".png", "_" + tag + ".png")
        bpy.ops.render.render(write_still=True); files.append(sc.render.filepath)
    return files


def main():
    o = args()
    tg = targets(o["crowd"], o["cast"])
    names = [n for n in tg if not o["only"] or n in o["only"]]
    out_dir = o["out"] or tempfile.mkdtemp(prefix="snow_decim_")
    os.makedirs(out_dir, exist_ok=True)
    report = []
    for n in names:
        live = os.path.join(CHARS, n, n + ".fbx")
        bak = os.path.join(BACKUP, n + ".fbx")
        if o["restore"]:
            if os.path.exists(bak):
                tmp = live + ".tmp_restore"; shutil.copy2(bak, tmp); os.replace(tmp, live); report.append((n, "restored"))
            else: report.append((n, "no backup"))
            continue
        src = bak if os.path.exists(bak) else live
        if o["render"]:
            os.makedirs(o["render"], exist_ok=True); render(src, os.path.join(o["render"], n + "_before.png"), os.path.join(CHARS, n, "Textures"))
        before, after, changed = process(src, tg[n])
        dst = os.path.join(out_dir, n + ".fbx")
        export(dst)
        if o["render"]: render(dst, os.path.join(o["render"], n + "_after.png"), os.path.join(CHARS, n, "Textures"))   # the written file, re-imported
        if o["install"]:
            h0, h1 = hierarchy(src), hierarchy(dst)
            if h0 != h1:
                diff = sorted(set(h0.items()) ^ set(h1.items()))[:6]
                report.append((n, "NOT INSTALLED: hierarchy differs from the original %s" % diff)); continue
            os.makedirs(BACKUP, exist_ok=True)
            if not os.path.exists(bak): shutil.copy2(live, bak)
            tmp = os.path.join(CHARS, n, "." + n + ".fbx.tmp")  # dot-file: Unity ignores it until the move
            shutil.copy2(dst, tmp); os.replace(tmp, live)
        report.append((n, "target %d  before %d  after %d  %s" % (tg[n], sum(before.values()), sum(after.values()),
                       " ".join("%s:%d->%d" % (k, before[k], after[k]) for k in before))))
    print("\n=== decimate_mixamo (%s) ===" % ("install" if o["install"] else "restore" if o["restore"] else "out " + out_dir))
    for n, r in report: print("%-10s %s" % (n, r))


if __name__ == "__main__":
    main()
