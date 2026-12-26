"""
Путь мастера — ассеты арены «Сад при додзё» (этап 10Е). Всё процедурное и своё, без чужих моделей.

Запуск (без окна):
  blender --background --factory-startup --python ArtSource/Blender/build_dojo_assets.py -- \
      <out.fbx> [<папка превью>]

Объекты (каждый — отдельный меш в одном FBX, материалы по имени заменяет генератор арены в Unity):
  Maple_A, Maple_B   клён: ствол и ветви — сужающиеся цилиндры по процедурному дереву, крона — облачка листвы
  Lantern            каменный фонарь (подставка, столб, площадка, фонарь, крыша, навершие)
  Rock_A … Rock_C    камни
  Bush_A, Bush_B     низкие кусты (передний план)
  BambooFence        секция бамбуковой ограды 2,4 м
Система координат Blender: +Z вверх; в Unity — Y вверх (экспорт -Z вперёд, Y вверх).
"""

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_FBX = ARGS[0] if len(ARGS) > 0 and ARGS[0] else None
PREVIEW = ARGS[1] if len(ARGS) > 1 and ARGS[1] else None


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def material(name, color):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1.0)
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*color, 1.0)
    m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.8
    return m


def new_object(name, bm, materials):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    for m in materials:
        mesh.materials.append(m)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    for poly in mesh.polygons:
        poly.use_smooth = True
    return obj


def tag_faces(bm, faces, index):
    for f in faces:
        f.material_index = index


def segment(bm, a, b, r1, r2, segments=10):
    """Сужающийся цилиндр от a до b (ветвь)."""
    d = b - a
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=r1, radius2=r2, depth=d.length)
    m = Matrix.Translation((a + b) / 2) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
    return list({f for v in res["verts"] for f in v.link_faces})


def blob(bm, center, radius, rng, squash=0.7, subdiv=2, rough=0.18):
    """Облачко листвы / камень: икосфера с шумом."""
    res = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    for v in res["verts"]:
        n = v.co.normalized()
        v.co = n * radius * (1 + rng.uniform(-rough, rough))
        v.co.z *= squash
        v.co += center
    return list({f for v in res["verts"] for f in v.link_faces})


# ---------------------------------------------------------------- клён

def maple(name, seed, height=3.2):
    rng = random.Random(seed)
    bm = bmesh.new()
    bark_faces, leaf_faces = [], []
    tips = []
    nodes = []

    def grow(start, direction, length, radius, depth):
        end = start + direction.normalized() * length
        bark_faces.extend(segment(bm, start, end, radius, radius * 0.72, 10 if depth < 2 else 6))
        # Сустав в начале ветви: без него на стыке сегментов видна ступенька.
        joint = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=radius * 1.02)
        bmesh.ops.translate(bm, vec=start, verts=joint["verts"])
        bark_faces.extend({f for v in joint["verts"] for f in v.link_faces})
        if depth >= 2:
            nodes.append(end)  # листва и вдоль ветвей — крона ярусная, не «шапка»
        if depth >= 4 or length < 0.28:
            tips.append(end)
            return
        children = rng.randint(2, 3)
        for i in range(children):
            angle = rng.uniform(35, 62)
            spin = (360 / children) * i + rng.uniform(-30, 30)
            axis = direction.orthogonal().normalized()
            rot = Matrix.Rotation(math.radians(spin), 3, direction.normalized()) @ Matrix.Rotation(math.radians(angle), 3, axis)
            child = rot @ direction
            child.z = max(child.z, 0.08)  # клён раскидистый, но ветви не уходят вниз
            grow(end, child, length * rng.uniform(0.62, 0.76), radius * 0.68, depth + 1)

    # Низкое ветвление и наклонённый ствол — силуэт японского клёна.
    trunk_top = Vector((rng.uniform(-0.35, 0.35), rng.uniform(-0.1, 0.1), height * 0.3))
    bark_faces.extend(segment(bm, Vector((0, 0, 0)), trunk_top, 0.17, 0.12, 12))
    grow(trunk_top, Vector((rng.uniform(-0.4, 0.4), rng.uniform(-0.2, 0.2), 1)), height * 0.32, 0.12, 0)

    leaves_red, leaves_orange = [], []
    for point, radius in [(t, (0.3, 0.46)) for t in tips] + [(n, (0.24, 0.36)) for n in nodes]:
        c = point + Vector((rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2), rng.uniform(-0.05, 0.15)))
        faces = blob(bm, c, rng.uniform(*radius), rng, squash=0.6)
        (leaves_red if rng.random() < 0.6 else leaves_orange).extend(faces)

    tag_faces(bm, bark_faces, 0)
    tag_faces(bm, leaves_red, 1)
    tag_faces(bm, leaves_orange, 2)
    return new_object(name, bm, [MAT["Bark"], MAT["MapleRed"], MAT["MapleOrange"]])


# ---------------------------------------------------------------- фонарь, камни, кусты, ограда

def lantern():
    bm = bmesh.new()

    def cyl(z0, h, r1, r2, segments=6):
        res = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=r1, radius2=r2, depth=h)
        bmesh.ops.translate(bm, vec=Vector((0, 0, z0 + h / 2)), verts=res["verts"])

    cyl(0.0, 0.12, 0.36, 0.34, 12)      # основание
    cyl(0.12, 0.62, 0.11, 0.09, 12)     # столб
    cyl(0.74, 0.1, 0.32, 0.3)           # площадка
    cyl(0.84, 0.28, 0.22, 0.22)         # фонарь
    cyl(1.12, 0.06, 0.5, 0.46)          # край крыши
    cyl(1.18, 0.22, 0.46, 0.06)         # крыша
    res = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.07)
    bmesh.ops.translate(bm, vec=Vector((0, 0, 1.44)), verts=res["verts"])
    return new_object("Lantern", bm, [MAT["CarvedStone"]])


def rock(name, seed, size):
    rng = random.Random(seed)
    bm = bmesh.new()
    blob(bm, Vector((0, 0, size * 0.25)), size, rng, squash=0.55, subdiv=2, rough=0.1)
    return new_object(name, bm, [MAT["Stone"]])


def bush(name, seed):
    rng = random.Random(seed)
    bm = bmesh.new()
    for _ in range(4):
        blob(bm, Vector((rng.uniform(-0.5, 0.5), rng.uniform(-0.25, 0.25), rng.uniform(0.25, 0.4))), rng.uniform(0.3, 0.45), rng, 0.75)
    return new_object(name, bm, [MAT["Bush"]])


def bamboo_fence(width=2.4):
    bm = bmesh.new()
    rng = random.Random(7)
    stalks, ties = [], []
    x = -width / 2
    while x < width / 2:
        h = rng.uniform(1.5, 1.7)
        stalks.extend(segment(bm, Vector((x, 0, 0)), Vector((x, 0, h)), 0.034, 0.03, 8))
        x += 0.075
    for z in (0.35, 1.25):
        ties.extend(segment(bm, Vector((-width / 2, -0.05, z)), Vector((width / 2, -0.05, z)), 0.03, 0.03, 8))
    tag_faces(bm, stalks, 0)
    tag_faces(bm, ties, 1)
    return new_object("BambooFence", bm, [MAT["Bamboo"], MAT["DarkWood"]])


# ---------------------------------------------------------------- превью и экспорт

def preview(objects, folder):
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x, scene.render.resolution_y = 800, 500
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'MATERIAL'
    for i, obj in enumerate(objects):
        obj.location.x = i * 2.6
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    center = Vector(((len(objects) - 1) * 1.3, 0, 1.2))
    cam.location = center + Vector((0, -32, 4))
    cam.rotation_euler = (center - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(folder, "dojo_props.png")
    bpy.ops.render.render(write_still=True)
    for obj in objects:
        obj.location.x = 0
    bpy.data.objects.remove(cam, do_unlink=True)


def export(objects, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', path_mode='STRIP')
    print("FBX:", path)


clear()
MAT = {
    "Bark": material("Bark", (0.24, 0.16, 0.11)),
    "MapleRed": material("MapleRed", (0.72, 0.18, 0.1)),
    "MapleOrange": material("MapleOrange", (0.86, 0.42, 0.14)),
    "Stone": material("Stone", (0.55, 0.54, 0.5)),
    "CarvedStone": material("CarvedStone", (0.6, 0.6, 0.58)),
    "Bush": material("Bush", (0.24, 0.36, 0.2)),
    "Bamboo": material("Bamboo", (0.63, 0.6, 0.38)),
    "DarkWood": material("DarkWood", (0.22, 0.16, 0.12)),
}
objs = [maple("Maple_A", 11), maple("Maple_B", 23, 2.6), lantern(), rock("Rock_A", 3, 0.45), rock("Rock_B", 5, 0.3),
        rock("Rock_C", 9, 0.6), bush("Bush_A", 4), bush("Bush_B", 8), bamboo_fence()]
print("OBJECTS:", [(o.name, len(o.data.vertices)) for o in objs])
if PREVIEW:
    preview(objs, PREVIEW)
if OUT_FBX:
    export(objs, OUT_FBX)
