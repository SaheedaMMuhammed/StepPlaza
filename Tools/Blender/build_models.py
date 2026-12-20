"""
Builds every Step Plaza model from code and exports them to one FBX for Unity.

Run (no Blender UI needed):
    blender --background --factory-startup --python Tools/Blender/build_models.py -- <output.fbx> [preview.png]

Conventions
- Metres, Blender Z up. A model's front faces Blender -Y (Unity +Z after export).
- Each object is one mesh, named as Unity loads it. Parts that need different materials
  (for example the tinted avatar body and its dark eyes) are separate objects.
- Pivots sit on the ground (z = 0) at the model's centre, except the coin (centred).
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

TAU = math.tau


# --------------------------------------------------------------------------- helpers

def m_trs(loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    """Location / Euler rotation in degrees / scale -> matrix."""
    rx, ry, rz = (math.radians(a) for a in rot)
    r = (Matrix.Rotation(rz, 4, "Z") @ Matrix.Rotation(ry, 4, "Y") @ Matrix.Rotation(rx, 4, "X"))
    s = Matrix.Diagonal((*scale, 1.0))
    return Matrix.Translation(loc) @ r @ s


def sphere(bm, radius=1.0, matrix=Matrix(), segments=24, rings=14):
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=radius, matrix=matrix)


def ico(bm, radius=1.0, matrix=Matrix(), subdivisions=1):
    bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=radius, matrix=matrix)


def cylinder(bm, r1, r2, depth, matrix=Matrix(), segments=24):
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments,
                          radius1=r1, radius2=r2, depth=depth, matrix=matrix)


def box(bm, size=(1, 1, 1), matrix=Matrix()):
    bmesh.ops.create_cube(bm, size=1.0, matrix=matrix @ Matrix.Diagonal((*size, 1.0)))


def lathe(bm, profile, segments=40, matrix=Matrix()):
    """Revolves (radius, height) points around Z. Points with radius 0 close the shape."""
    rings = []
    for r, z in profile:
        ring = []
        for i in range(segments):
            a = TAU * i / segments
            ring.append(bm.verts.new(matrix @ Vector((math.cos(a) * r, math.sin(a) * r, z))))
        rings.append(ring)
    for lower, upper in zip(rings, rings[1:]):
        for i in range(segments):
            j = (i + 1) % segments
            bm.faces.new((lower[i], lower[j], upper[j], upper[i]))


def finish(bm, name, smooth=True, sharp_angle=40.0, color=(0.8, 0.8, 0.8, 1.0)):
    """Cleans the mesh, applies shading and links it as an object named `name`."""
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    if smooth:
        # Real hard edges where surfaces meet at a sharp angle, smooth everywhere else.
        sharp = [e for e in bm.edges
                 if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(sharp_angle)]
        if sharp:
            bmesh.ops.split_edges(bm, edges=sharp)
    for face in bm.faces:
        face.smooth = smooth

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.color = color
    bpy.context.scene.collection.objects.link(obj)
    return obj


def footprint(bm, z, flip):
    """A little raised footprint (sole + four toes) on a coin face."""
    sign = -1.0 if flip else 1.0
    depth = 0.03
    rot = (0, 0, 0)
    cylinder(bm, 1, 1, depth, m_trs((0.02, 0.05, z + sign * depth / 2), rot, (0.085, 0.13, 1)), 20)
    cylinder(bm, 1, 1, depth, m_trs((0.0, -0.06, z + sign * depth / 2), rot, (0.06, 0.06, 1)), 16)
    toes = [(-0.075, -0.15, 0.032), (-0.02, -0.175, 0.03), (0.035, -0.17, 0.027), (0.08, -0.145, 0.024)]
    for x, y, r in toes:
        cylinder(bm, r, r, depth, m_trs((x + 0.03, y + 0.02, z + sign * depth / 2)), 12)


# --------------------------------------------------------------------------- models

def build_avatar():
    # Body and head: one smooth, tintable mesh (plus little hands).
    bm = bmesh.new()
    lathe(bm, [(0.0, 0.26), (0.24, 0.27), (0.40, 0.38), (0.47, 0.62), (0.48, 0.92),
               (0.45, 1.20), (0.38, 1.42), (0.24, 1.56), (0.0, 1.60)], segments=40)
    sphere(bm, 0.42, m_trs((0, 0, 1.92)), 36, 20)
    for x in (-0.5, 0.5):
        sphere(bm, 0.13, m_trs((x, 0.02, 0.98), scale=(1, 1, 1.15)), 16, 10)
    finish(bm, "AvatarBody", smooth=True, sharp_angle=89, color=(0.95, 0.36, 0.33, 1))

    # Two glossy eyes on the front (-Y) of the head.
    bm = bmesh.new()
    for x in (-0.14, 0.14):
        sphere(bm, 1.0, m_trs((x, -0.37, 1.98), (12, 0, 0), (0.075, 0.05, 0.115)), 16, 10)
    finish(bm, "AvatarEyes", color=(0.1, 0.1, 0.14, 1))

    # One shoe; the builder places a left and a right copy.
    bm = bmesh.new()
    sphere(bm, 1.0, m_trs((0, -0.06, 0.1), scale=(0.16, 0.24, 0.11)), 20, 12)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:],
                           plane_co=(0, 0, 0.015), plane_no=(0, 0, -1), clear_outer=True)
    bmesh.ops.holes_fill(bm, edges=bm.edges, sides=0)
    finish(bm, "AvatarFoot", sharp_angle=60, color=(0.14, 0.14, 0.18, 1))


def build_coin():
    # Stands upright facing -Y. Raised rim and a footprint emblem on both faces.
    bm = bmesh.new()
    face = m_trs(rot=(90, 0, 0))
    lathe(bm, [(0.0, 0.03), (0.31, 0.03), (0.34, 0.05), (0.40, 0.045), (0.42, 0.0),
               (0.40, -0.045), (0.34, -0.05), (0.31, -0.03), (0.0, -0.03)], segments=40, matrix=face)
    emblem = bmesh.new()
    footprint(emblem, 0.03, flip=False)
    footprint(emblem, -0.03, flip=True)
    bmesh.ops.transform(emblem, matrix=face, verts=emblem.verts)
    finish_into(bm, emblem)
    finish(bm, "Coin", sharp_angle=35, color=(1.0, 0.78, 0.15, 1))


def finish_into(target, source):
    """Appends the geometry of `source` into `target`."""
    mesh = bpy.data.meshes.new("tmp")
    source.to_mesh(mesh)
    source.free()
    target.from_mesh(mesh)
    bpy.data.meshes.remove(mesh)


def build_trees():
    bm = bmesh.new()
    lathe(bm, [(0.0, 0.0), (0.42, 0.0), (0.3, 0.18), (0.22, 0.8), (0.17, 2.2), (0.12, 2.9), (0.0, 2.9)], 12)
    # A couple of short branches reaching into the canopy.
    cylinder(bm, 0.09, 0.05, 0.9, m_trs((0.32, 0, 2.3), (0, 50, 0)), 8)
    cylinder(bm, 0.08, 0.04, 0.8, m_trs((-0.25, 0.15, 2.45), (-20, -45, 0)), 8)
    finish(bm, "TreeTrunk", sharp_angle=50, color=(0.55, 0.36, 0.22, 1))

    bm = bmesh.new()
    for (x, y, z, r) in [(0, 0, 3.3, 1.35), (0.85, 0.3, 2.9, 0.95), (-0.8, -0.25, 3.0, 1.0),
                         (0.2, -0.75, 2.85, 0.9), (-0.2, 0.7, 3.05, 0.95), (0.25, 0.1, 4.1, 0.85)]:
        ico(bm, r, m_trs((x, y, z), scale=(1, 1, 0.88)), subdivisions=2)
    finish(bm, "TreeCanopy", smooth=False, color=(0.3, 0.62, 0.33, 1))

    bm = bmesh.new()
    for z, r, depth in [(1.25, 1.55, 1.7), (2.25, 1.2, 1.5), (3.15, 0.85, 1.3), (3.9, 0.5, 1.0)]:
        cylinder(bm, r, 0.0, depth, m_trs((0, 0, z)), 9)
    finish(bm, "PineCanopy", smooth=False, color=(0.2, 0.5, 0.32, 1))

    bm = bmesh.new()
    for (x, y, z, r) in [(0, 0, 0.55, 0.75), (0.55, 0.1, 0.45, 0.55), (-0.5, -0.1, 0.45, 0.6), (0.1, 0.3, 0.85, 0.5)]:
        ico(bm, r, m_trs((x, y, z), scale=(1, 1, 0.85)), subdivisions=2)
    finish(bm, "Bush", sharp_angle=50, color=(0.24, 0.52, 0.3, 1))


def build_bench():
    # Seat faces -Y; the backrest is at +Y.
    bm = bmesh.new()
    for y in (-0.2, 0.0, 0.2):
        box(bm, (2.3, 0.17, 0.06), m_trs((0, y, 0.48)))
    for z in (0.72, 0.9):
        box(bm, (2.3, 0.14, 0.06), m_trs((0, 0.33, z), (-75, 0, 0)))
    finish(bm, "BenchWood", sharp_angle=30, color=(0.6, 0.38, 0.22, 1))

    bm = bmesh.new()
    for x in (-0.95, 0.95):
        box(bm, (0.07, 0.07, 0.48), m_trs((x, -0.22, 0.24)))
        box(bm, (0.07, 0.07, 0.98), m_trs((x, 0.3, 0.49), (-15, 0, 0)))
        box(bm, (0.07, 0.62, 0.06), m_trs((x, 0.03, 0.43)))
        box(bm, (0.07, 0.5, 0.05), m_trs((x, 0.0, 0.62)))
    finish(bm, "BenchMetal", sharp_angle=30, color=(0.22, 0.24, 0.28, 1))


def build_lamp():
    bm = bmesh.new()
    lathe(bm, [(0.0, 0.0), (0.28, 0.0), (0.28, 0.12), (0.18, 0.22), (0.1, 0.4), (0.075, 0.5),
               (0.065, 3.0), (0.1, 3.05), (0.12, 3.12), (0.0, 3.12)], 16)
    lathe(bm, [(0.0, 3.62), (0.36, 3.62), (0.3, 3.7), (0.12, 3.82), (0.04, 3.95), (0.0, 4.0)], 16)
    finish(bm, "LampPost", sharp_angle=40, color=(0.22, 0.24, 0.28, 1))

    bm = bmesh.new()
    sphere(bm, 0.3, m_trs((0, 0, 3.38)), 24, 14)
    finish(bm, "LampGlobe", color=(1.0, 0.93, 0.75, 1))


def build_fountain():
    bm = bmesh.new()
    # Basin: outer wall with a rounded lip, inner floor.
    lathe(bm, [(0.0, 0.3), (2.72, 0.3), (2.72, 0.72), (2.8, 0.8), (3.08, 0.8), (3.15, 0.72),
               (3.05, 0.12), (3.12, 0.0), (0.0, 0.0)], 56)
    # Pillar and upper bowl.
    lathe(bm, [(0.0, 0.3), (0.45, 0.3), (0.32, 0.5), (0.24, 0.9), (0.22, 1.8), (0.32, 2.12),
               (0.9, 2.3), (1.18, 2.42), (1.15, 2.58), (1.02, 2.52), (0.0, 2.48)], 40)
    # Top finial.
    lathe(bm, [(0.0, 2.48), (0.14, 2.48), (0.1, 2.9), (0.16, 3.0), (0.0, 3.08)], 16)
    finish(bm, "FountainStone", sharp_angle=40, color=(0.75, 0.76, 0.8, 1))

    bm = bmesh.new()
    cylinder(bm, 2.73, 2.73, 0.02, m_trs((0, 0, 0.64)), 56)
    cylinder(bm, 1.03, 1.03, 0.02, m_trs((0, 0, 2.5)), 32)
    finish(bm, "FountainWater", smooth=False, color=(0.35, 0.72, 0.98, 1))


def build_planter():
    bm = bmesh.new()
    lathe(bm, [(1.32, 0.0), (1.6, 0.0), (1.62, 0.26), (1.5, 0.3), (1.38, 0.3), (1.32, 0.26), (1.32, 0.0)], 40)
    finish(bm, "PlanterStone", sharp_angle=40, color=(0.75, 0.76, 0.8, 1))

    bm = bmesh.new()
    lathe(bm, [(0.0, 0.0), (1.33, 0.0), (1.33, 0.22), (0.0, 0.24)], 40)
    finish(bm, "PlanterSoil", smooth=False, color=(0.4, 0.28, 0.2, 1))

    # One flower: five petals around a centre on a short stem. Builder scatters coloured copies.
    bm = bmesh.new()
    for i in range(5):
        a = TAU * i / 5
        sphere(bm, 1.0, m_trs((math.cos(a) * 0.09, math.sin(a) * 0.09, 0.5), (0, 0, math.degrees(a)),
                              (0.09, 0.055, 0.03)), 12, 8)
    finish(bm, "FlowerPetals", color=(0.98, 0.52, 0.7, 1))

    bm = bmesh.new()
    sphere(bm, 0.05, m_trs((0, 0, 0.52)), 12, 8)
    cylinder(bm, 0.015, 0.015, 0.5, m_trs((0, 0, 0.25)), 6)
    sphere(bm, 1.0, m_trs((0.06, 0, 0.22), (0, -30, 0), (0.08, 0.035, 0.015)), 10, 6)
    finish(bm, "FlowerStem", color=(0.35, 0.65, 0.3, 1))


# --------------------------------------------------------------------------- output

def export(path):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
    )


def render_preview(path):
    """Lays the models out in a row and renders a quick Workbench contact sheet."""
    x = 0.0
    for obj in sorted(bpy.data.objects, key=lambda o: o.name):
        width = obj.dimensions.x
        obj.location.x = x + width / 2
        x += width + 0.6

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "OBJECT"
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = True
    scene.render.resolution_x = 2400
    scene.render.resolution_y = 700
    scene.render.film_transparent = False

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = x + 1.0
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (x / 2, -30.0, 12.0)
    cam.rotation_euler = (math.radians(72), 0, 0)
    scene.camera = cam
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(args[0]) if args else os.path.abspath("StepPlazaModels.fbx")
    preview = os.path.abspath(args[1]) if len(args) > 1 else None

    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_avatar()
    build_coin()
    build_trees()
    build_bench()
    build_lamp()
    build_fountain()
    build_planter()

    os.makedirs(os.path.dirname(out), exist_ok=True)
    export(out)
    print(f"[StepPlaza] Exported {len(bpy.data.objects)} models to {out}")

    if preview:
        render_preview(preview)
        print(f"[StepPlaza] Preview rendered to {preview}")


main()
