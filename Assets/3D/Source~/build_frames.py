"""Convert the two Sketchfab picture frames into upright, normalised frames for Unity (ArtworkSetup fits them to each painting).
Run: blender -b --python build_frames.py -- <picture_frame.glb> <picture_frame2.glb> <out folder of the FBX> <out folder of the textures>
Output: PictureFrameBeaded.fbx and PictureFrameGold.fbx. Each lies in Unity's XY plane, landscape, facing +Z, centred on the
origin, 1 unit wide. Prints the opening (half width, half height) and the depth where the canvas goes: ArtworkSetup.Frames."""
import bpy, sys, os
import numpy as np
from mathutils import Matrix, Vector

beaded, gold, out, textures = (os.path.abspath(p) for p in sys.argv[sys.argv.index('--') + 1:][:4])


def load(path):
    """One object with the parent chain baked in."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.data.uv_layers]
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
        for m in list(o.modifiers): o.modifiers.remove(m)
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    for other in list(bpy.context.scene.objects):
        if other != o: bpy.data.objects.remove(other)
    return o


def save_image(suffix, index, size):
    """Texture number index of the glb (its order in the file), shrunk for the Quest."""
    img = [i for i in bpy.data.images if i.size[0] > 0][index]
    img.scale(size, size)
    img.filepath_raw = os.path.join(textures, suffix)
    img.file_format = 'PNG'
    img.save()
    print('TEXTURE', suffix, img.name)


def orient(o, normal, up):
    """Front (normal) to Blender -Y (Unity +Z), up to Blender +Z."""
    f, u = -normal.normalized(), up.normalized()
    o.data.transform(Matrix((f.cross(u), f, u)).to_4x4())


def finish(o, name, opening, canvas):
    """Centre, normalise to 1 unit wide, print the numbers ArtworkSetup needs, export."""
    p = np.array([v.co for v in o.data.vertices])
    lo, hi = p.min(0), p.max(0)
    centre, k = Vector((lo + hi) / 2), 1 / (hi[0] - lo[0])
    o.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation(-centre))
    o.name = o.data.name = name
    o.data.materials.clear()
    o.data.materials.append(bpy.data.materials.new(name))
    p = np.array([v.co for v in o.data.vertices])
    opening = tuple(x * k for x in opening)
    canvas = -(canvas - centre.y) * k
    print('FRAME', name, 'size', (p.max(0) - p.min(0)).round(4), 'opening', np.round(opening, 4), 'canvas z', round(float(canvas), 4),
          'tris', sum(len(f.vertices) - 2 for f in o.data.polygons))
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', use_tspace=False,
                             add_leaf_bones=False, bake_anim=False)


# ---- Beaded frame (hako): leans back 45 degrees, with its own painting, which is removed.
o = load(beaded)
save_image('PictureFrameBeaded_Color.png', 0, 1024)
save_image('PictureFrameBeaded_Normal.png', 1, 1024)
uv = o.data.uv_layers.active.data
# The painting is the lower right part of the texture (Blender v goes up).
canvas = [f for f in o.data.polygons if all(uv[i].uv.x > 0.335 and uv[i].uv.y < 0.46 for i in f.loop_indices)]
normal = sum((f.normal * f.area for f in canvas), Vector())
canvas_index = [f.index for f in canvas]
print('canvas faces', len(canvas), 'normal', normal.normalized())
right = Vector((1, 0, 0))
up = right.cross(-normal.normalized())
if up.z < 0: up = -up
orient(o, normal, up)
c = np.array([o.data.vertices[i].co for f in canvas_index for i in o.data.polygons[f].vertices])
opening = ((c[:, 0].max() - c[:, 0].min()) / 2, (c[:, 2].max() - c[:, 2].min()) / 2)
import bmesh
bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
bmesh.ops.delete(bm, geom=[bm.faces[i] for i in canvas_index], context='FACES')
bm.to_mesh(o.data); bm.free()
finish(o, 'PictureFrameBeaded', opening, float(c[:, 1].mean()))

# ---- Gold frame (Olivia Bultinck): stands on its short side, its front towards glTF -X (Blender -X).
o = load(gold)
save_image('PictureFrameGold_Color.png', 0, 512)
orient(o, Vector((-1, 0, 0)), Vector((0, 1, 0)))  # turned onto its long side: landscape
# Bars of the same width all around: the widest any vertex gets from the outer edges gives the opening.
p = np.array([v.co for v in o.data.vertices])
half = (p.max(0) - p.min(0)) / 2
q = half - np.abs(p - (p.min(0) + p.max(0)) / 2)
bar = np.minimum(q[:, 0], q[:, 2]).max()
finish(o, 'PictureFrameGold', (half[0] - bar, half[2] - bar), float((p[:, 1].min() + p[:, 1].max()) / 2))
