"""Convert the first pedestal of the Sketchfab pack for Unity, without its brass plaque (ArtworkSetup fits it to each sculpture).
Run: blender -b --python build_pedestal.py -- <museum_pedestals.glb> <out folder>
Output: MuseumPedestal.fbx, 1 unit wide, standing on y = 0, and MuseumPedestal_Color.png. Prints its height."""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Matrix, Vector

source, out = (os.path.abspath(p) for p in sys.argv[sys.argv.index('--') + 1:][:2])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=source)


def points(o):
    return np.array([o.matrix_world @ v.co for v in o.data.vertices])


parts = [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.data.materials[0].name.startswith('MuseumPlinthe01')]
plaque = [o for o in parts if min(np.ptp(points(o), axis=0)[:2]) < 0.05]  # a thin upright plate on one side
assert len(parts) == 3 and len(plaque) == 1
colour = next(n for n in parts[0].data.materials[0].node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node
while colour.type != 'TEX_IMAGE': colour = next(i for i in colour.inputs if i.is_linked).links[0].from_node
image = colour.image
image.filepath_raw, image.file_format = os.path.join(out, 'MuseumPedestal_Color.png'), 'PNG'
image.save()

kept = [o for o in parts if o not in plaque]
towards_plaque = points(plaque[0]).mean(0) - points(max(parts, key=lambda o: len(o.data.polygons))).mean(0)
bpy.ops.object.select_all(action='DESELECT')
for o in kept:
    matrix = o.matrix_world.copy()
    o.parent = None
    o.matrix_world = matrix
    while len(o.data.uv_layers) > 1: o.data.uv_layers.remove(o.data.uv_layers[-1])
    o.select_set(True)
bpy.context.view_layer.objects.active = kept[0]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
p = points(o)
lo, hi = p.min(0), p.max(0)
k = 1 / (hi[0] - lo[0])
o.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation(-Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]))))


# The body has a hole behind the plaque: that panel is replaced by a copy of the one on the opposite side.
front = Vector(tuple(round(x) for x in Vector((towards_plaque[0], towards_plaque[1], 0)).normalized()))
across = front.cross(Vector((0, 0, 1)))


def keep_faces(mesh, wanted):
    bm = bmesh.new()
    bm.from_mesh(mesh)
    removed = [f for f in bm.faces if not wanted(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=removed, context='FACES')
    bm.to_mesh(mesh)
    bm.free()
    return len(removed)


def panel(c, direction):
    return c @ direction > 0.36 and abs(c @ across) < 0.385 and 0.2 < c.z < 0.96


panel_copy = o.copy()
panel_copy.data = o.data.copy()
bpy.context.collection.objects.link(panel_copy)
keep_faces(panel_copy.data, lambda c: panel(c, -front))
panel_copy.rotation_mode = 'XYZ'
panel_copy.rotation_euler = (0, 0, math.pi)
print('PANEL faces removed', keep_faces(o.data, lambda c: not panel(c, front)), 'added', len(panel_copy.data.polygons))
bpy.ops.object.select_all(action='DESELECT')
panel_copy.select_set(True)
o.select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
o.name = o.data.name = 'MuseumPedestal'
o.data.materials.clear()
o.data.materials.append(bpy.data.materials.new('MuseumPedestal'))
p = points(o)
print('PEDESTAL size', np.ptp(p, axis=0).round(4), 'tris', sum(len(f.vertices) - 2 for f in o.data.polygons),
      'heights', sorted(set(p[:, 2].round(3))))
bpy.ops.object.select_all(action='DESELECT')
o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(out, 'MuseumPedestal.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', use_tspace=False,
                         add_leaf_bones=False, bake_anim=False)
