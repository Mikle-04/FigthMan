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


# ---------------------------------------------------------------- листва карточками

def add_card(bm, center, size, rng, faces, outward=None):
    """
    Квадратная карточка листвы (UV 0..1 — вся текстура кластера листьев).
    С outward — смотрит наружу от центра кроны с наклоном до ~40° (реже видна с ребра), иначе — в случайную сторону.
    """
    if outward is not None and outward.length > 1e-4:
        jitter = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * 0.7
        facing = (outward.normalized() + jitter).normalized()
    else:
        facing = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))).normalized()
    q = facing.to_track_quat('Z', 'Y')
    q = q @ Matrix.Rotation(rng.uniform(0, math.tau), 3, 'Z').to_quaternion()
    h = size / 2
    corners = [Vector((-h, -h, 0)), Vector((h, -h, 0)), Vector((h, h, 0)), Vector((-h, h, 0))]
    verts = [bm.verts.new(center + q @ c) for c in corners]
    face = bm.faces.new(verts)
    uv = bm.loops.layers.uv.verify()
    for loop, coord in zip(face.loops, [(0, 0), (1, 0), (1, 1), (0, 1)]):
        loop[uv].uv = coord
    faces.append(face)
    return face


def finish_with_foliage_normals(obj, leaf_material_index, crown_center, stretch=Vector((1, 1, 1.25))):
    """
    Нормали карточек — от центра кроны: свет ложится на крону как на цельный пушистый объём.
    Цвет вершин — затенение кроны: к центру и снизу темнее (самозатенение листвы), снаружи светлее.
    """
    mesh = obj.data
    leaf_dist = [(mesh.vertices[mesh.loops[li].vertex_index].co - crown_center).length
                 for poly in mesh.polygons if poly.material_index == leaf_material_index for li in poly.loop_indices]
    radius = max(leaf_dist) if leaf_dist else 1.0
    colors = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            if poly.material_index != leaf_material_index:
                colors.data[li].color = (1, 1, 1, 1)
                continue
            v = mesh.vertices[mesh.loops[li].vertex_index].co
            f = min(1.0, (v - crown_center).length / radius)
            below = max(0.0, min(1.0, (crown_center.z - v.z) / radius))
            ao = (0.42 + 0.58 * f ** 0.9) * (1.0 - 0.35 * below)
            colors.data[li].color = (ao, ao, ao, 1)
    normals = []
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            if poly.material_index == leaf_material_index:
                v = mesh.vertices[mesh.loops[li].vertex_index].co
                d = v - crown_center
                n = Vector((d.x / stretch.x, d.y / stretch.y, d.z / stretch.z)).normalized()
                normals.append((n + Vector((0, 0, 0.25))).normalized())
            else:
                normals.append(mesh.corner_normals[li].vector.copy())
    mesh.normals_split_custom_set(normals)


def finish_clumped(obj, face_clump, crown_center, clump_radius):
    """
    Крона из «шапок»: у каждого пучка листьев свой объём — нормаль от центра шапки (с вкладом центра кроны и неба),
    затенение (цвет вершин) — к центру шапки и в глубину кроны темнее, снизу темнее.
    face_clump: индекс грани → центр её шапки; остальные грани (кора) — белые, с обычными нормалями.
    """
    mesh = obj.data
    leaf_pts = [mesh.vertices[mesh.loops[li].vertex_index].co for fi in face_clump for li in mesh.polygons[fi].loop_indices]
    crown_radius = max(((p - crown_center).length for p in leaf_pts), default=1.0)
    colors = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
    normals = []
    for poly in mesh.polygons:
        clump = face_clump.get(poly.index)
        for li in poly.loop_indices:
            v = mesh.vertices[mesh.loops[li].vertex_index].co
            if clump is None:
                normals.append(mesh.corner_normals[li].vector.copy())
                colors.data[li].color = (1, 1, 1, 1)
                continue
            to_clump, to_crown = v - clump, v - crown_center
            fc = min(1.0, to_clump.length / clump_radius)
            fcrown = min(1.0, to_crown.length / crown_radius)
            below = max(0.0, min(1.0, (clump.z - v.z) / clump_radius))
            n = (to_clump.normalized() * 0.75 + to_crown.normalized() * 0.45 + Vector((0, 0, 0.25))).normalized()
            ao = (0.5 + 0.5 * fc ** 0.8) * (0.62 + 0.38 * fcrown) * (1.0 - 0.3 * below)
            normals.append(n)
            colors.data[li].color = (ao, ao, ao, 1)
    mesh.normals_split_custom_set(normals)


# ---------------------------------------------------------------- клён

def maple(name, seed, height=3.2):
    """Японский клён: изогнутый ствол с расширением у корня, раскидистые ветви, крона из карточек листвы."""
    rng = random.Random(seed)
    bm = bmesh.new()
    bark_faces, leaf_faces = [], []
    tips, nodes = [], []

    def bent_segment(start, direction, length, r1, r2, segs, pieces=3):
        """Ветвь из нескольких кусков с изгибом — не прямая палка."""
        p, d = start, direction.normalized()
        for k in range(pieces):
            d = (d + Vector((rng.uniform(-0.25, 0.25), rng.uniform(-0.25, 0.25), rng.uniform(-0.1, 0.15)))).normalized()
            q = p + d * (length / pieces)
            ra = r1 + (r2 - r1) * k / pieces
            rb = r1 + (r2 - r1) * (k + 1) / pieces
            bark_faces.extend(segment(bm, p, q, ra, rb, segs))
            joint = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=ra * 1.02)
            bmesh.ops.translate(bm, vec=p, verts=joint["verts"])
            bark_faces.extend({f for v in joint["verts"] for f in v.link_faces})
            p = q
        return p, d

    def grow(start, direction, length, radius, depth):
        end, d = bent_segment(start, direction, length, radius, radius * 0.7, 10 if depth < 2 else 6, 3 if depth < 3 else 2)
        if depth >= 2:
            nodes.append(end)
        if depth >= 4 or length < 0.25:
            tips.append(end)
            return
        children = rng.randint(2, 3)
        for c in range(children):
            angle = rng.uniform(30, 58)
            spin = (360 / children) * c + rng.uniform(-35, 35)
            axis = d.orthogonal().normalized()
            rot = Matrix.Rotation(math.radians(spin), 3, d) @ Matrix.Rotation(math.radians(angle), 3, axis)
            child = rot @ d
            child.z = max(child.z, 0.1)  # клён раскидистый, ветви не уходят вниз
            grow(end, child, length * rng.uniform(0.64, 0.78), radius * 0.66, depth + 1)

    # Расширение у корня и наклонённый изогнутый ствол с низким ветвлением.
    flare = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.32, radius2=0.17, depth=0.35)
    bmesh.ops.translate(bm, vec=Vector((0, 0, 0.17)), verts=flare["verts"])
    bark_faces.extend({f for v in flare["verts"] for f in v.link_faces})
    lean = Vector((rng.uniform(-0.45, 0.45), rng.uniform(-0.15, 0.15), 1))
    trunk_top, trunk_dir = bent_segment(Vector((0, 0, 0.3)), lean, height * 0.32, 0.17, 0.12, 12, 4)
    grow(trunk_top, trunk_dir, height * 0.3, 0.12, 0)

    # Крона из «шапок»: на конце каждой ветви — плотный пучок карточек вокруг центра шапки (чуть выше конца ветви),
    # вдоль ветвей — редкие карточки той же шапки.
    crown = sum(tips, Vector()) / max(len(tips), 1) - Vector((0, 0, 0.25))
    clump_of = []  # центр шапки для каждой карточки (в порядке создания)
    clump_radius = 0.55
    clumps = [t + Vector((0, 0, 0.12)) for t in tips]
    for c in clumps:
        for _ in range(19):
            d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.55, 1))).normalized()
            p = c + d * rng.uniform(0.18, 0.46)
            f = add_card(bm, p, rng.uniform(0.4, 0.62), rng, leaf_faces, outward=(p - c) * 0.7 + (p - crown) * 0.3)
            clump_of.append((f, c))
    for n in nodes:
        c = min(clumps, key=lambda q: (q - n).length)
        p = n + Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.4, 0.8))) * 0.3
        f = add_card(bm, p, rng.uniform(0.4, 0.58), rng, leaf_faces, outward=p - crown)
        clump_of.append((f, c))

    tag_faces(bm, bark_faces, 0)
    tag_faces(bm, leaf_faces, 1)
    bm.faces.index_update()
    face_clump = {f.index: c for f, c in clump_of}
    obj = new_object(name, bm, [MAT["Bark"], MAT["MapleLeaves"]])
    finish_clumped(obj, face_clump, crown, clump_radius)
    return obj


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
    """Низкий куст: купол из карточек листвы, нормали — от центра купола."""
    rng = random.Random(seed)
    bm = bmesh.new()
    faces = []
    clumps = [Vector((rng.uniform(-0.45, 0.45), rng.uniform(-0.2, 0.2), rng.uniform(0.3, 0.42))) for _ in range(3)]
    clump_of = []
    for _ in range(80):
        a = rng.uniform(0, math.tau)
        r = math.sqrt(rng.random())
        p = Vector((math.cos(a) * r * 0.75, math.sin(a) * r * 0.4, 0.18 + rng.uniform(0, 0.42) * (1 - r * 0.6)))
        c = min(clumps, key=lambda q: (q - p).length)
        f = add_card(bm, p, rng.uniform(0.28, 0.44), rng, faces, outward=(p - c) * 0.7 + p * 0.3)
        clump_of.append((f, c))
    bm.faces.index_update()
    face_clump = {f.index: c for f, c in clump_of}
    obj = new_object(name, bm, [MAT["BushLeaves"]])
    finish_clumped(obj, face_clump, Vector((0, 0, 0.1)), 0.45)
    return obj


def tree_line(length=52.0):
    """Дальняя линия деревьев за крышей: купола крон из карточек, без стволов (их закрывает постройка)."""
    rng = random.Random(77)
    bm = bmesh.new()
    faces = []
    domes = []
    x = -length / 2
    while x < length / 2:
        c = Vector((x, rng.uniform(-1.2, 1.2), rng.uniform(1.0, 2.6)))
        r = rng.uniform(2.0, 3.2)
        domes.append((c, r))
        x += r * rng.uniform(1.0, 1.4)
    for c, r in domes:
        for _ in range(int(55 * r)):
            d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.3, 1))).normalized()
            add_card(bm, c + d * r * rng.uniform(0.55, 1.0), rng.uniform(0.9, 1.3), rng, faces, outward=d)
    obj = new_object("TreeLine", bm, [MAT["BushLeaves"]])
    # Нормали — от центра ближайшего купола: каждый купол освещён своим объёмом.
    mesh = obj.data
    normals = []
    colors = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            v = mesh.vertices[mesh.loops[li].vertex_index].co
            c, r = min(domes, key=lambda dr: (dr[0] - v).length / dr[1])
            normals.append(((v - c).normalized() + Vector((0, 0, 0.3))).normalized())
            ao = 0.45 + 0.55 * min(1.0, (v - c).length / r)
            colors.data[li].color = (ao, ao, ao, 1)
    mesh.normals_split_custom_set(normals)
    return obj


def grass_patch(size=2.0, clumps=70):
    """Участок газона 2 × 2 м: пучки из трёх перекрещённых карточек травинок, нормали — вверх (трава светится как газон)."""
    rng = random.Random(5)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.verify()
    for _ in range(clumps):
        c = Vector((rng.uniform(-size / 2, size / 2), rng.uniform(-size / 2, size / 2), 0))
        w, h = rng.uniform(0.3, 0.55), rng.uniform(0.12, 0.3)
        u0 = rng.choice((0.0, 0.5))  # два варианта пучка в текстуре
        for k in range(3):
            a = rng.uniform(0, math.pi) + k * math.pi / 3
            d = Vector((math.cos(a), math.sin(a), 0)) * (w / 2)
            verts = [bm.verts.new(c - d), bm.verts.new(c + d), bm.verts.new(c + d + Vector((0, 0, h))), bm.verts.new(c - d + Vector((0, 0, h)))]
            face = bm.faces.new(verts)
            for loop, coord in zip(face.loops, [(u0, 0), (u0 + 0.5, 0), (u0 + 0.5, 1), (u0, 1)]):
                loop[uv].uv = coord
    obj = new_object("GrassPatch", bm, [MAT["GrassBlades"]])
    obj.data.normals_split_custom_set([(0, 0, 1)] * len(obj.data.loops))
    return obj


def fallen_leaves(size=2.0, count=34):
    """Опавшие листья на участок 2 × 2 м: плоские карточки чуть над землёй, на каждой — один лист из атласа 4 × 4."""
    rng = random.Random(13)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.verify()
    for _ in range(count):
        c = Vector((rng.uniform(-size / 2, size / 2), rng.uniform(-size / 2, size / 2), 0.028 + rng.uniform(0, 0.008)))  # выше плит (0,01) — без мерцания
        h = rng.uniform(0.07, 0.12)
        a = rng.uniform(0, math.tau)
        dx, dy = Vector((math.cos(a), math.sin(a), 0)) * h, Vector((-math.sin(a), math.cos(a), 0)) * h
        face = bm.faces.new([bm.verts.new(c - dx - dy), bm.verts.new(c + dx - dy), bm.verts.new(c + dx + dy), bm.verts.new(c - dx + dy)])
        cell = rng.randrange(16)
        u0, v0, w = (cell % 4) / 4, (cell // 4) / 4, 0.25
        for loop, coord in zip(face.loops, [(u0, v0), (u0 + w, v0), (u0 + w, v0 + w), (u0, v0 + w)]):
            loop[uv].uv = coord
    obj = new_object("FallenLeaves", bm, [MAT["FallenLeaf"]])
    obj.data.normals_split_custom_set([(0, 0, 1)] * len(obj.data.loops))
    return obj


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
                             apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', path_mode='STRIP')
    print("FBX:", path)


clear()
MAT = {
    "Bark": material("Bark", (0.24, 0.16, 0.11)),
    "MapleLeaves": material("MapleLeaves", (0.8, 0.25, 0.1)),
    "Stone": material("Stone", (0.55, 0.54, 0.5)),
    "CarvedStone": material("CarvedStone", (0.6, 0.6, 0.58)),
    "BushLeaves": material("BushLeaves", (0.24, 0.36, 0.2)),
    "GrassBlades": material("GrassBlades", (0.3, 0.5, 0.2)),
    "FallenLeaf": material("FallenLeaf", (0.8, 0.3, 0.1)),
    "Bamboo": material("Bamboo", (0.63, 0.6, 0.38)),
    "DarkWood": material("DarkWood", (0.22, 0.16, 0.12)),
}
objs = [maple("Maple_A", 11), maple("Maple_B", 23, 2.6), lantern(), rock("Rock_A", 3, 0.45), rock("Rock_B", 5, 0.3),
        rock("Rock_C", 9, 0.6), bush("Bush_A", 4), bush("Bush_B", 8), bamboo_fence(), tree_line(), grass_patch(), fallen_leaves()]
print("OBJECTS:", [(o.name, len(o.data.vertices)) for o in objs])
if PREVIEW:
    preview(objs, PREVIEW)
if OUT_FBX:
    export(objs, OUT_FBX)
