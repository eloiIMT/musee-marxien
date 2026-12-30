"""Animated octopus on its planet ("Octonaut") for Unity, from octonaut.blend (Eloi Garnier, see octonaut_CREDITS.txt).
Run: blender -b --python build_octonaut.py -- <octonaut.blend> <octonaut-texture.png> <out_dir> [<preview_dir>]

Writes <out_dir>/Octonaut.fbx and <out_dir>/OctonautAtlas.png (plus a few renders in <preview_dir>). The FBX holds:
  - Octonaut_Rig > Octonaut_Poulpe: the whole octopus as ONE skinned mesh. Every original piece is rigid (weight 1 on
    one bone); the rig is flat (no hierarchy, no IK): the world matrix of each piece is baked frame by frame from the
    action "shoot" (frames 0-48, 24 fps, 48 loops onto 0). Flashes and lasers are hidden by a tiny bone scale.
    Material slots: Octonaut_Corps (atlas), Octonaut_Eau, Octonaut_Verre, Octonaut_Laser;
  - Octonaut_Planete: UV sphere, origin at its centre, poles on X: Unity spins it around its local X.
Metres, scene origin at the planet's centre, the octopus faces Blender -Y = Unity +Z. Every node comes out with an
identity rotation and scale 1: the data is turned Y-up here and the objects carry the inverse, which the export axes cancel.

Atlas (1024): the original texture in the lower 15/16, flat swatches in the top strip (head, guns, and the plain
colours of the suit: a piece of one colour points at its swatch, so it can be simplified without breaking its UVs).
Triangles: rings and buttons of the legs are rebuilt coarser, guns are welded and decimated, faces never seen from
outside in any sampled frame are dropped.
"""
import bpy, bmesh, math, os, sys
from collections import Counter
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index('--') + 1:]
BLEND, TEXTURE, OUT = argv[:3]
PREVIEW = argv[3] if len(argv) > 3 else None
os.makedirs(OUT, exist_ok=True)

FRAMES = range(0, 49)
SCALE = 0.0207                    # metres per source unit
RADIUS, TOP = 25.0, 0.11          # planet, source units
HIDDEN = 0.001                    # bone scale of an invisible flash or laser
FLIGHT = 22.0                     # how far from the muzzle a laser goes, source units
VISIBLE = {'flash gauche': (24, 28), 'flash droite': (37, 41), 'laser gauche': (24, 34), 'laser droite': (37, 47)}
GUN_RATIO = 0.65                  # decimation of the welded guns
SLIVER = 0.08                     # a face is dropped when less than this share of the rays leaving it gets out
SLOTS = ['Octonaut_Corps', 'Octonaut_Eau', 'Octonaut_Verre', 'Octonaut_Laser']
BONES = {'Circle.012': 'Corps', 'Circle.001': 'Tete', 'Circle': 'Yeux', 'Circle.002': 'Scaphandre', 'eau': 'Eau',
         'flash gauche': 'Flash_Gauche', 'flash droite': 'Flash_Droite',
         'laser gauche': 'Laser_Gauche', 'laser droite': 'Laser_Droite'}
GUNS = ('Pistolet gauche', 'Pistolet droite')
# atlas swatches, sRGB: website colours (tete, mat*), then the plain colours of the texture
SWATCHES = {'tete': 15139082, 'mat8': 16072496, 'mat3': 8511467, 'mat4': 49108, 'mat1': 10364849, 'mat12': 16771896,
            'mat21': 16777215, 'white': 0xFFFFFF, 'orange': 0xFF7903, 'light': 0xDCDDE0, 'dark': 0x69696B, 'black': 0,
            'blue': 0x0004FF}
ATLAS, STRIP = 1024, 64           # the strip is the top 1/16

# source world (faces +X, Z up) -> final world (faces -Y, metres, planet centre at the origin)
PLACE = (Matrix.Scale(SCALE, 4) @ Matrix.Rotation(-math.pi / 2, 4, 'Z')
         @ Matrix.Translation((0, 0, RADIUS - TOP)))
YUP = Matrix.Rotation(-math.pi / 2, 4, 'X')   # final world -> the data stored in the objects (see docstring)


# ---------------------------------------------------------------- atlas

def swatch_uv(name):
    return Vector(((list(SWATCHES).index(name) + 0.5) * STRIP / ATLAS, 1 - STRIP / 2 / ATLAS))


def resample(a, n):
    """Box filter of a along its first axis, down to n rows."""
    size = a.shape[0]
    edges = np.linspace(0, size, n + 1)
    total = np.concatenate([np.zeros((1,) + a.shape[1:]), np.cumsum(a, axis=0)])
    low = np.minimum(edges.astype(int), size - 1)
    at = total[low] + a[low] * (edges - low).reshape(-1, *[1] * (a.ndim - 1))
    return (at[1:] - at[:-1]) / (size / n)


def build_atlas():
    img = bpy.data.images.load(TEXTURE)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[:, :, :3].astype(np.float64)
    out = np.ones((ATLAS, ATLAS, 4))
    out[:ATLAS - STRIP, :, :3] = resample(resample(px, ATLAS - STRIP).swapaxes(0, 1), ATLAS).swapaxes(0, 1)
    for i, c in enumerate(SWATCHES.values()):
        out[ATLAS - STRIP:, i * STRIP:(i + 1) * STRIP, :3] = [(c >> 16 & 255) / 255, (c >> 8 & 255) / 255, (c & 255) / 255]
    atlas = bpy.data.images.new('OctonautAtlas', ATLAS, ATLAS, alpha=False)
    atlas.pixels.foreach_set(out.astype(np.float32).ravel())
    atlas.filepath_raw = os.path.join(OUT, 'OctonautAtlas.png')
    atlas.file_format = 'PNG'
    atlas.save()


# ---------------------------------------------------------------- geometry of the pieces

def loose_parts(bm):
    seen, parts = set(), []
    for v in bm.verts:
        if v in seen: continue
        stack, comp = [v], []
        seen.add(v)
        while stack:
            x = stack.pop(); comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y not in seen: seen.add(y); stack.append(y)
        parts.append(comp)
    return parts


def straight_loop(v, e):
    """Closed edge loop through v along e in an all-quad torus: [(vertex, edge)]."""
    out, start = [], v
    while True:
        out.append((v, e))
        v = e.other_vert(v)
        if v == start: return out
        faces = set(e.link_faces)
        e = next(x for x in v.link_edges if not faces & set(x.link_faces))


def thin_torus(bm, verts, keep):
    """Keeps one out of 'keep' of the loops that run around a quad torus."""
    v = verts[0]
    first = v.link_edges[0]
    side = next(x for x in v.link_edges if x != first and set(x.link_faces) & set(first.link_faces))
    around, tube = straight_loop(v, first), straight_loop(v, side)
    length = lambda loop: sum(e.calc_length() for _, e in loop)
    if length(around) < length(tube): tube = around
    centre = sum((x.co for x in verts), Vector()) / len(verts)
    doomed = set()
    # loops running around the ring, stacked along the tube: keep the outermost one (silhouette)
    lines = []
    for x, e in tube:
        faces = set(e.link_faces)
        across = next(y for y in x.link_edges if y != e and set(y.link_faces) & faces)
        lines.append(straight_loop(x, across))
    reach = [max((x.co - centre).length for x, _ in l) for l in lines]
    top = reach.index(max(reach))
    for i, l in enumerate(lines):
        if (i - top) % keep: doomed.update(e for _, e in l)
    bmesh.ops.dissolve_edges(bm, edges=list(doomed), use_verts=True)


def paint(verts, uv, name):
    p = swatch_uv(name)
    for f in {f for v in verts for f in v.link_faces}:
        for l in f.loops: l[uv].uv = p


def add_faces(bm, uv, name, faces):
    for corners in faces:
        for l in bm.faces.new(corners).loops: l[uv].uv = swatch_uv(name)


def disc_axis(verts):
    """Centre and axis (thinnest direction) of a flat round part."""
    centre = sum((v.co for v in verts), Vector()) / len(verts)
    return centre, Vector(np.linalg.svd(np.array([v.co - centre for v in verts]))[2][2])


def coarse_ring(bm, verts, uv, around):
    """Replaces an orange torus (16 x 8 quads) by its outer edge only, two slopes that sink into the tube it goes around."""
    centre, axis = disc_axis(verts)
    flat = lambda p: p - axis * p.dot(axis)
    x = max((flat(v.co - centre) for v in verts), key=lambda p: p.length)      # a corner of the outer edge
    r, w = x.length, max(abs((v.co - centre).dot(axis)) for v in verts)
    x.normalize(); y = axis.cross(x)
    assert w < 0.3 * r, 'not a thin ring'
    bmesh.ops.delete(bm, geom=verts, context='VERTS')
    grid = []
    for i in range(around):
        a = 2 * math.pi * i / around
        out = x * math.cos(a) + y * math.sin(a)
        grid.append([bm.verts.new(centre + axis * h + out * d) for h, d in ((-1.15 * w, r - 1.9 * w), (0, r), (1.15 * w, r - 1.9 * w))])
    add_faces(bm, uv, 'orange', [[grid[i - 1][k], grid[i][k], grid[i][k + 1], grid[i - 1][k + 1]] for i in range(around) for k in (0, 1)])


def coarse_button(bm, verts, uv, tube_centre):
    """Replaces a blue button (4 loops of 10, inside out in the source) by a cap and its rim."""
    centre, axis = disc_axis(verts)
    if axis.dot(centre - tube_centre) < 0: axis = -axis
    x = axis.orthogonal().normalized(); y = axis.cross(x)
    sides = sorted((v.co.copy() for v in verts), key=lambda p: (p - centre).dot(axis))
    loops = []
    for side in (sides[:20], sides[20:]):
        outer = sorted(side, key=lambda p: (p - centre - axis * (p - centre).dot(axis)).length)[10:]
        outer.sort(key=lambda p: math.atan2((p - centre).dot(y), (p - centre).dot(x)))
        loops.append([bm.verts.new(p) for p in outer])
    bmesh.ops.delete(bm, geom=verts, context='VERTS')
    foot, cap = loops
    # the two loops may start one corner apart
    shift = min(range(10), key=lambda s: sum((foot[(i + s) % 10].co - cap[i].co).length for i in range(10)))
    foot = foot[shift:] + foot[:shift]
    add_faces(bm, uv, 'blue', [cap] + [[foot[i - 1], foot[i], cap[i], cap[i - 1]] for i in range(10)])


def simplify(name, me):
    """bmesh of one source object (its local space): UVs on the atlas, simplified; hidden faces are dropped later."""
    bm = bmesh.new(); bm.from_mesh(me)
    uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new('UVMap')
    if name in GUNS:
        names = [m.name for m in me.materials]
        for f in bm.faces:
            for l in f.loops: l[uv].uv = swatch_uv(names[f.material_index])
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    else:
        # original texture squeezed into the lower 15/16 of the atlas
        for f in bm.faces:
            for l in f.loops:
                u, v = l[uv].uv
                l[uv].uv = (min(max(u, 0), 1), min(max(v, 0), 1) * (1 - STRIP / ATLAS))
    if name == 'Circle.001':
        paint(bm.verts, uv, 'tete')
    elif name == 'Circle.012':
        for part in loose_parts(bm):
            paint(part, uv, {63: 'orange', 56: 'light', 576: 'dark', 42: 'white'}[len(part)])
            if len(part) == 576: thin_torus(bm, part, 2)
    elif name.startswith(('Sphere', 'Torus')):
        parts = loose_parts(bm)
        tube = next(p for p in parts if len(p) == 20)
        tube_centre = sum((v.co for v in tube), Vector()) / 20
        for part in parts:
            n = len(part)
            if n == 30:       # grey joint ring, level with the tube it is in: a sub-millimetre line, it would shimmer
                bmesh.ops.delete(bm, geom=part, context='VERTS')
            elif n == 128: coarse_ring(bm, part, uv, 10)
            elif n == 40: coarse_button(bm, part, uv, tube_centre)
            else: paint(part, uv, {20: 'white', 42: 'white', 25: 'black'}[n])
    return bm


def decimate(bm, ratio):
    me = bpy.data.meshes.new('tmp'); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new('tmp', me); bpy.context.scene.collection.objects.link(o)
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = ratio
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    bm = bmesh.new(); bm.from_mesh(ev.to_mesh())
    ev.to_mesh_clear(); bpy.data.objects.remove(o)
    return bm


def triangles(bm):
    return sum(len(f.verts) - 2 for f in bm.faces)


def drop_hidden(pieces, matrices):
    """Deletes the faces from which no ray leaves the octopus, in any of a few frames. Water and glass hide nothing."""
    dirs = []
    for i in range(48):                                   # even directions on the sphere
        z = 1 - (2 * i + 1) / 48; a = i * math.pi * (3 - math.sqrt(5)); r = math.sqrt(1 - z * z)
        dirs.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    solid = {n: b for n, b in pieces.items() if n not in VISIBLE and n not in ('eau', 'Circle.002')}
    hidden = {}
    for n, bm in solid.items():
        bm.faces.ensure_lookup_table(); bm.verts.ensure_lookup_table(); bm.verts.index_update()
        hidden[n] = set(range(len(bm.faces)))
    for frame in FRAMES[::4]:
        verts, faces = [], []
        for n, bm in solid.items():
            base, m = len(verts), matrices[n][frame]
            verts += [m @ v.co for v in bm.verts]
            faces += [[base + v.index for v in f.verts] for f in bm.faces]
        tree = BVHTree.FromPolygons(verts, faces)
        offset = 0
        for n, bm in solid.items():
            for i in list(hidden[n]):
                corners = [verts[k] for k in faces[offset + i]]
                centre = sum(corners, Vector()) / len(corners)
                normal = sum(((corners[k - 1] - centre).cross(corners[k] - centre) for k in range(len(corners))), Vector())
                if normal.length < 1e-9: continue
                normal.normalize()
                spots = [centre] + [centre.lerp(c, 0.85) for c in corners]
                free = sum(d.dot(normal) > 0.08 and tree.ray_cast(p + normal * 2e-3, d)[0] is None for p in spots for d in dirs)
                if free > SLIVER * len(spots) * len(dirs) / 2: hidden[n].discard(i)
            offset += len(bm.faces)
    for n, bm in solid.items():
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in hidden[n]], context='FACES')


# ---------------------------------------------------------------- read the source

bpy.ops.wm.open_mainfile(filepath=BLEND)
scene = bpy.context.scene
action = bpy.data.actions['shoot']
for slot in action.slots:       # a hidden object is not evaluated: its matrix would be stale
    bag = action.layers[0].strips[0].channelbag(slot)
    for fc in [c for c in bag.fcurves if c.data_path.startswith('hide_')] if bag else []: bag.fcurves.remove(fc)
sources = [o for o in scene.objects if o.type == 'MESH']
for o in sources: o.hide_viewport = o.hide_render = False

world = {o.name: [] for o in sources}
for frame in FRAMES:
    scene.frame_set(frame)
    for o in sources: world[o.name].append(o.matrix_world.copy())

gun_parent = {n: bpy.data.objects[n].parent.name for n in GUNS}
for n, p in gun_parent.items():  # the guns are rigid on their leg: no bone of their own
    ref = world[p][0].inverted() @ world[n][0]
    drift = max(max((a - b).length for a, b in zip(ref.col, (world[p][f].inverted() @ world[n][f]).col)) for f in FRAMES)
    print('gun', n, 'on', p, 'drift', round(drift, 6)); assert drift < 1e-3

# lasers: a straight line along the bolt from where it first shows, even speed, instead of 65 units away
for side in ('gauche', 'droite'):
    n, (a, b) = 'laser ' + side, VISIBLE['laser ' + side]
    start = world[n][a]
    centre = lambda f: world[n][f].translation
    co = [start.to_3x3() @ v.co for v in bpy.data.objects[n].data.vertices]
    p, q = max(((p, q) for p in co for q in co), key=lambda t: (t[0] - t[1]).length)
    long_axis = max((start.to_3x3().col[i].normalized() for i in range(3)), key=lambda d: abs(d.dot(p - q)))
    flight = (centre(b) - centre(a)).normalized()
    if long_axis.dot(flight) < 0: long_axis = -long_axis
    muzzle = world['flash ' + side][a].translation
    half = max(abs(c.dot(long_axis)) for c in co)
    travel = (muzzle - start.translation).dot(long_axis) + FLIGHT - half
    print('laser', side, 'bolt/source flight angle', round(math.degrees(long_axis.angle(flight)), 1), 'muzzle off line',
          round(((muzzle - start.translation) - long_axis * (muzzle - start.translation).dot(long_axis)).length, 2),
          'travel', round(travel, 2))
    for f in FRAMES:
        world[n][f] = Matrix.Translation(long_axis * travel * min(max((f - a) / (b - a), 0), 1)) @ start

pieces, smooth = {}, {}
for o in sources:
    smooth[o.name] = o.name in ('Circle.002', 'eau')     # everything else is flat shaded in the source
    pieces[o.name] = simplify(o.name, o.data)
for n in GUNS: pieces[n] = decimate(pieces[n], GUN_RATIO)
before = {n: triangles(b) for n, b in pieces.items()}
drop_hidden(pieces, world)
groups = Counter()
for n, b in pieces.items():
    groups['legs' if n.startswith(('Sphere', 'Torus')) else n] += triangles(b)
print('TRIS before hidden faces', sum(before.values()), 'after', dict(groups))

# one flat mesh, in the final world at the rest pose, faces sorted by material slot
rest = {n: VISIBLE[n][0] if n in VISIBLE else 0 for n in pieces}
slot_of = lambda n: 1 if n == 'eau' else 2 if n == 'Circle.002' else 3 if n in VISIBLE else 0
bone_of = lambda n: BONES.get(gun_parent.get(n, n)) or gun_parent.get(n, n).replace('.', '_')
verts, faces, uvs, mats, soft, weights = [], [], [], [], [], {}
for n in sorted(pieces, key=slot_of):
    bm, m, base = pieces[n], PLACE @ world[n][rest[n]], len(verts)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.verts.index_update()
    uv = bm.loops.layers.uv.active
    verts += [m @ v.co for v in bm.verts]
    weights.setdefault(bone_of(n), []).extend(range(base, len(verts)))
    for f in bm.faces:
        faces.append([base + v.index for v in f.verts])
        uvs += [tuple(l[uv].uv) for l in f.loops]
        mats.append(slot_of(n)); soft.append(smooth[n])
bone_world = {bone_of(n): (rest[n], [PLACE @ m for m in world[n]], VISIBLE.get(n)) for n in pieces if n not in GUNS}

# ---------------------------------------------------------------- build the clean scene

bpy.ops.wm.read_factory_settings(use_empty=True)
build_atlas()
scene = bpy.context.scene
scene.name = 'shoot'                                # the exporter names the take after the scene
scene.render.fps, scene.frame_start, scene.frame_end = 24, FRAMES[0], FRAMES[-1]
UPRIGHT = YUP.inverted()                            # object matrix that puts the Y-up data back in place
materials = [bpy.data.materials.new(n) for n in SLOTS]


def mesh_object(name, verts, faces, uvs, mats, soft, materials):
    me = bpy.data.meshes.new(name)
    me.from_pydata([YUP @ v for v in verts], [], faces)
    me.uv_layers.new(name='UVMap').data.foreach_set('uv', [c for p in uvs for c in p])
    for m in materials: me.materials.append(m)
    me.polygons.foreach_set('material_index', mats)
    me.polygons.foreach_set('use_smooth', soft)
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o)
    return o


octopus = mesh_object('Octonaut_Poulpe', verts, faces, uvs, mats, soft, materials)
me = octopus.data

arm = bpy.data.armatures.new('Octonaut_Rig')
rig = bpy.data.objects.new('Octonaut_Rig', arm); scene.collection.objects.link(rig)
rig.matrix_world = UPRIGHT
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
for name, (frame, track, _) in bone_world.items():
    loc, rot, _ = (YUP @ track[frame]).decompose()
    b = arm.edit_bones.new(name)
    b.tail = (0, 0.02, 0)
    b.matrix = Matrix.Translation(loc) @ rot.to_matrix().to_4x4()
bpy.ops.object.mode_set(mode='OBJECT')

worst = 0
for name, (frame, track, shown) in bone_world.items():
    pb, still = rig.pose.bones[name], arm.bones[name].matrix_local
    pb.rotation_mode = 'QUATERNION'
    bind = (YUP @ track[frame]).inverted() @ still
    previous = None
    for f in FRAMES:
        m = still.inverted() @ YUP @ track[f] @ bind
        loc, rot, size = m.decompose()
        worst = max(worst, max((a - b).length for a, b in zip(m.col, Matrix.LocRotScale(loc, rot, size).col)))
        if previous and previous.dot(rot) < 0: rot.negate()
        previous = rot
        if shown and not shown[0] <= f <= shown[1]: size = Vector((HIDDEN,) * 3)
        pb.location, pb.rotation_quaternion, pb.scale = loc, rot, size
        for path in ('location', 'rotation_quaternion', 'scale'): pb.keyframe_insert(path, frame=f)
print('BONES', len(arm.bones), 'shear lost by the bones', worst)
assert worst < 1e-3
rig.animation_data.action.name = 'shoot'

for name, indices in weights.items(): octopus.vertex_groups.new(name=name).add(indices, 1.0, 'REPLACE')
octopus.parent = rig                                # same data space: identity under the rig
octopus.modifiers.new('Armature', 'ARMATURE').object = rig

# planet: rows run from pole to pole along X, u goes 4 times around, v twice from pole to pole
SEG, RINGS = 48, 24
pv, pf, pu = [Vector((-1, 0, 0))], [], []
ring = lambda r, s: 1 + (r - 1) * SEG + s % SEG
for r in range(1, RINGS):
    t = math.pi * r / RINGS
    pv += [Vector((-math.cos(t), math.sin(t) * math.cos(2 * math.pi * s / SEG), math.sin(t) * math.sin(2 * math.pi * s / SEG)))
           for s in range(SEG)]
pv.append(Vector((1, 0, 0)))
at = lambda r, s: (4 * s / SEG, 2 * r / RINGS)
for s in range(SEG):
    pf.append([0, ring(1, s + 1), ring(1, s)]); pu += [at(0, s + .5), at(1, s + 1), at(1, s)]
    for r in range(1, RINGS - 1):
        pf.append([ring(r, s), ring(r, s + 1), ring(r + 1, s + 1), ring(r + 1, s)])
        pu += [at(r, s), at(r, s + 1), at(r + 1, s + 1), at(r + 1, s)]
    pf.append([ring(RINGS - 1, s), ring(RINGS - 1, s + 1), len(pv) - 1])
    pu += [at(RINGS - 1, s), at(RINGS - 1, s + 1), at(RINGS, s + .5)]
planet = mesh_object('Octonaut_Planete', [v * RADIUS * SCALE for v in pv], pf, pu, [0] * len(pf), [True] * len(pf),
                     [bpy.data.materials.new('Octonaut_Planete')])
planet.matrix_world = UPRIGHT
inward = sum(p.normal.dot(p.center) < 0 for p in planet.data.polygons)
print('PLANET faces turned inwards', inward); assert not inward

scene.frame_set(0)                                  # the nodes are written at the current pose: lasers hidden
for o in (octopus, planet):
    o.data.calc_loop_triangles(); print('TRIANGLES', o.name, len(o.data.loop_triangles))
print('PER SLOT', Counter(SLOTS[t.material_index] for t in me.loop_triangles))
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Octonaut.fbx'), object_types={'ARMATURE', 'MESH'},
                         axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE',
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=False,
                         bake_anim_use_nla_strips=False, bake_anim_use_all_bones=True,
                         bake_anim_force_startend_keying=False, bake_anim_simplify_factor=0.0001)  # not 0: 0 also keys what never moves (planet)
print('EXPORTED')

# ---------------------------------------------------------------- previews

if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    looks = {'Octonaut_Eau': (.2, .6, .8, .4), 'Octonaut_Verre': (.8, .9, 1, .15), 'Octonaut_Laser': (0, 1, .07, 1),
             'Octonaut_Planete': (.25, .2, .18, 1)}
    for m in bpy.data.materials:
        if m.name in looks: m.diffuse_color = looks[m.name]
        else:
            m.use_nodes = True
            tex = m.node_tree.nodes.new('ShaderNodeTexImage')
            tex.image = bpy.data.images['OctonautAtlas']; m.node_tree.nodes.active = tex
    scene.render.engine = 'BLENDER_WORKBENCH'
    shading = scene.display.shading
    shading.light, shading.color_type, shading.show_backface_culling = 'STUDIO', 'TEXTURE', True   # like Unity
    scene.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.type, cam.data.ortho_scale = 'ORTHO', 1.5
    scene.render.resolution_x = scene.render.resolution_y = 800
    target = Vector((0, -0.1, 0.12))
    for view, direction in (('front', (0, -1, .1)), ('side', (-1, 0, .1)), ('three_quarter', (-.8, -1, .3))):
        cam.location = target + Vector(direction).normalized() * 3
        cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
        for f in (0, 24, 30, 40):
            scene.frame_set(f)
            scene.render.filepath = os.path.join(PREVIEW, f'octonaut_{view}_{f:02d}.png')
            bpy.ops.render.render(write_still=True)
