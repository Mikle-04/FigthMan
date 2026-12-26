"""
Путь мастера — сборка манекена (этап 7А).

Запуск (без окна):
  blender --background --factory-startup --python ArtSource/Blender/build_mannequin.py -- \
      <out.blend> <out.fbx> [<папка для превью>]

Что делает:
  1. Скелет Rigify «Human» с пальцами (без лица), рост 1,8 м, сгенерированный риг с IK/FK.
  2. DEF-кости переподчиняются DEF-родителям — непрерывная иерархия для Unity Humanoid.
  3. Сегментированный манекен: каждая часть тела жёстко (вес 1) привязана к своей DEF-кости.
  4. Посох — отдельный меш на DEF-hand.R (этап 9Б).
  5. Анимации (ключи на FK-контроллерах Rigify): Idle, Jab, FrontKick, парные броски, посох.
  6. Сохраняет .blend (риг с контроллерами — для ручной анимации) и FBX (только DEF-кости, анимации запечены).

Система координат Blender: персонаж смотрит в -Y, вверх +Z, его левая сторона (.L) — +X.
"""

import math
import os
import sys

import addon_utils
import bmesh
import bpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_BLEND = ARGS[0] if len(ARGS) > 0 else None
OUT_FBX = ARGS[1] if len(ARGS) > 1 else None
PREVIEW_DIR = ARGS[2] if len(ARGS) > 2 else None

TARGET_HEIGHT = 1.8
FPS = 60

FORWARD = Vector((0, -1, 0))
UP = Vector((0, 0, 1))
LEFT = Vector((1, 0, 0))


def v(x, y, z):
    """Направление в пространстве персонажа: x — к его левому боку, y — вперёд, z — вверх."""
    return (LEFT * x + FORWARD * y + UP * z).normalized()


# ---------------------------------------------------------------- сцена и риг

def clear_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0


def build_metarig():
    try:
        addon_utils.enable("rigify", default_set=True)
    except Exception as exc:  # в фоне Rigify ругается на настройки, но работает
        print("rigify enable warning:", exc)

    bpy.ops.object.armature_human_metarig_add()
    meta = bpy.context.active_object

    bpy.ops.object.mode_set(mode='EDIT')
    edit_bones = meta.data.edit_bones
    for name in ("face", "breast.L", "breast.R"):
        bone = edit_bones.get(name)
        if bone is None:
            continue
        for child in list(bone.children_recursive):
            edit_bones.remove(child)
        edit_bones.remove(bone)
    straighten_arms_to_t_pose(edit_bones)
    bpy.ops.object.mode_set(mode='OBJECT')

    height = max(max(b.head_local.z, b.tail_local.z) for b in meta.data.bones)
    k = TARGET_HEIGHT / height
    meta.scale = (k, k, k)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return meta


def straighten_arms_to_t_pose(edit_bones):
    """
    Unity Humanoid считает позу покоя эталонной Т-позой, а анимации Mixamo сделаны под Т-позу.
    Выпрямляем руки горизонтально (ладони вниз), оставляя едва заметный изгиб локтя назад —
    иначе IK Rigify не поймёт, куда сгибать руку.
    """
    def rotate_subtree(bone, rotation, pivot):
        transform = Matrix.Translation(pivot) @ rotation.to_4x4() @ Matrix.Translation(-pivot)
        for b in [bone] + list(bone.children_recursive):
            b.matrix = transform @ b.matrix

    def align(name, direction):
        bone = edit_bones[name]
        current = (bone.tail - bone.head).normalized()
        rotate_subtree(bone, current.rotation_difference(direction.normalized()).to_matrix(), bone.head.copy())

    for side, sx in (("L", 1), ("R", -1)):
        align(f"upper_arm.{side}", Vector((sx, 0.015, 0)))
        align(f"forearm.{side}", Vector((sx, -0.015, 0)))
        align(f"hand.{side}", Vector((sx, 0, 0)))


def generate_rig(meta):
    bpy.ops.object.select_all(action='DESELECT')
    meta.select_set(True)
    bpy.context.view_layer.objects.active = meta
    bpy.ops.pose.rigify_generate()
    rig = bpy.data.objects["rig"]
    rig.name = "Mannequin_Rig"
    rig.data.name = "Mannequin_Rig"
    meta.hide_set(True)
    meta.hide_render = True
    return rig


# Кости скручивания Rigify и тазовые «крылья»: в Blender работают, в экспорт не идут.
# Unity Humanoid промежуточные кости не анимирует — их сегменты привязаны к основной кости.
def twist_bones():
    names = []
    for s in ("L", "R"):
        names += [f"DEF-upper_arm.{s}.001", f"DEF-forearm.{s}.001", f"DEF-thigh.{s}.001", f"DEF-shin.{s}.001",
                  f"DEF-pelvis.{s}"]
    return names


def weight_bone(name):
    """Какой экспортируемой кости принадлежит сегмент кости name."""
    return name[:-4] if name.endswith(".001") and name in twist_bones() else name


def fix_def_hierarchy(rig):
    """
    Стандарт скелета «Путь мастера»: сплошная DEF-иерархия, совпадающая с Unity Humanoid
    (без костей скручивания). Rigify цепляет часть DEF-костей к ORG — переподчиняем.
    DEF-кости повторяют контроллеры в мировых координатах, поэтому смена родителя движение не меняет.
    """
    parents = {}
    for s in ("L", "R"):
        parents.update({
            f"DEF-thigh.{s}": "DEF-spine",
            f"DEF-shin.{s}": f"DEF-thigh.{s}",
            f"DEF-foot.{s}": f"DEF-shin.{s}",
            f"DEF-shoulder.{s}": "DEF-spine.003",
            f"DEF-upper_arm.{s}": f"DEF-shoulder.{s}",
            f"DEF-forearm.{s}": f"DEF-upper_arm.{s}",
            f"DEF-hand.{s}": f"DEF-forearm.{s}",
            f"DEF-palm.01.{s}": f"DEF-hand.{s}",
            f"DEF-palm.02.{s}": f"DEF-hand.{s}",
            f"DEF-palm.03.{s}": f"DEF-hand.{s}",
            f"DEF-palm.04.{s}": f"DEF-hand.{s}",
            f"DEF-thumb.01.{s}": f"DEF-palm.01.{s}",
            f"DEF-f_index.01.{s}": f"DEF-palm.01.{s}",
            f"DEF-f_middle.01.{s}": f"DEF-palm.02.{s}",
            f"DEF-f_ring.01.{s}": f"DEF-palm.03.{s}",
            f"DEF-f_pinky.01.{s}": f"DEF-palm.04.{s}",
        })

    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    edit_bones = rig.data.edit_bones
    for child, parent in parents.items():
        if child in edit_bones and parent in edit_bones:
            edit_bones[child].use_connect = False
            edit_bones[child].parent = edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')

    for name in twist_bones():
        if name in rig.data.bones:
            rig.data.bones[name].use_deform = False

    broken = [b.name for b in rig.data.bones
              if b.use_deform and b.name != "DEF-spine" and (b.parent is None or not b.parent.use_deform)]
    print("DEF bones without DEF parent:", broken)
    return broken


# ---------------------------------------------------------------- манекен

# (кость, радиус в начале по X, по Z, радиус в конце по X, по Z, доля длины от, до)
PARTS = [
    ("DEF-spine", 0.16, 0.11, 0.15, 0.10, -0.05, 1.0),
    ("DEF-spine.001", 0.15, 0.10, 0.155, 0.10, 0.0, 1.0),
    ("DEF-spine.002", 0.155, 0.10, 0.17, 0.11, 0.0, 1.0),
    ("DEF-spine.003", 0.17, 0.11, 0.15, 0.10, 0.0, 1.0),
    ("DEF-spine.004", 0.055, 0.055, 0.05, 0.05, 0.0, 1.0),
    ("DEF-spine.005", 0.05, 0.05, 0.05, 0.05, 0.0, 1.0),
]
for _s in ("L", "R"):
    PARTS += [
        (f"DEF-shoulder.{_s}", 0.04, 0.04, 0.045, 0.045, 0.1, 1.0),
        (f"DEF-upper_arm.{_s}", 0.055, 0.055, 0.05, 0.05, 0.0, 1.0),
        (f"DEF-upper_arm.{_s}.001", 0.05, 0.05, 0.045, 0.045, 0.0, 1.0),
        (f"DEF-forearm.{_s}", 0.045, 0.045, 0.04, 0.04, 0.0, 1.0),
        (f"DEF-forearm.{_s}.001", 0.04, 0.04, 0.032, 0.032, 0.0, 1.0),
        (f"DEF-hand.{_s}", 0.03, 0.03, 0.035, 0.03, 0.0, 1.0),
        (f"DEF-thigh.{_s}", 0.085, 0.085, 0.075, 0.075, 0.0, 1.0),
        (f"DEF-thigh.{_s}.001", 0.075, 0.075, 0.062, 0.062, 0.0, 1.0),
        (f"DEF-shin.{_s}", 0.06, 0.06, 0.052, 0.052, 0.0, 1.0),
        (f"DEF-shin.{_s}.001", 0.052, 0.052, 0.04, 0.04, 0.0, 1.0),
        (f"DEF-foot.{_s}", 0.042, 0.035, 0.045, 0.025, -0.1, 1.0),
        (f"DEF-toe.{_s}", 0.042, 0.022, 0.035, 0.016, 0.0, 1.0),
    ]
    for _p in ("01", "02", "03", "04"):
        PARTS.append((f"DEF-palm.{_p}.{_s}", 0.016, 0.012, 0.016, 0.012, 0.0, 1.0))
    for _f in ("thumb", "f_index", "f_middle", "f_ring", "f_pinky"):
        for _i, _r in (("01", 0.012), ("02", 0.011), ("03", 0.0095)):
            PARTS.append((f"DEF-{_f}.{_i}.{_s}", _r, _r, _r * 0.9, _r * 0.9, 0.0, 1.0))

# Сферы: (кость-владелец, точка вдоль кости 0..1 от начала, радиус). Голова — тоже сфера.
JOINTS = [("DEF-spine.006", 0.45, 0.105)]
for _s in ("L", "R"):
    JOINTS += [
        (f"DEF-upper_arm.{_s}", 0.0, 0.06),
        (f"DEF-forearm.{_s}", 0.0, 0.05),
        (f"DEF-hand.{_s}", 0.0, 0.035),
        (f"DEF-thigh.{_s}", 0.0, 0.085),
        (f"DEF-shin.{_s}", 0.0, 0.065),
        (f"DEF-foot.{_s}", 0.0, 0.045),
    ]


def add_prism(bm, deform, group_index, matrix, length, part, segments=10):
    _, rx0, rz0, rx1, rz1, f0, f1 = part
    rings = []
    for y, rx, rz in ((length * f0, rx0, rz0), (length * f1, rx1, rz1)):
        ring = []
        for i in range(segments):
            a = 2 * math.pi * i / segments
            vert = bm.verts.new(matrix @ Vector((rx * math.cos(a), y, rz * math.sin(a))))
            vert[deform][group_index] = 1.0
            ring.append(vert)
        rings.append(ring)
    for i in range(segments):
        j = (i + 1) % segments
        bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[1])


def add_sphere(bm, deform, group_index, center, radius):
    result = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=radius, matrix=Matrix.Translation(center))
    for vert in result["verts"]:
        vert[deform][group_index] = 1.0


def build_mannequin(rig):
    mesh = bpy.data.meshes.new("Mannequin_Mesh")
    obj = bpy.data.objects.new("Mannequin_Mesh", mesh)
    bpy.context.scene.collection.objects.link(obj)

    bm = bmesh.new()
    deform = bm.verts.layers.deform.verify()
    groups = {}

    def group(name):
        if name not in groups:
            groups[name] = obj.vertex_groups.new(name=name).index
        return groups[name]

    bones = rig.data.bones
    for part in PARTS:
        bone = bones.get(part[0])
        if bone is None:
            print("missing bone for part:", part[0])
            continue
        add_prism(bm, deform, group(weight_bone(bone.name)), bone.matrix_local, bone.length, part)

    for name, along, radius in JOINTS:
        bone = bones.get(name)
        if bone is not None:
            add_sphere(bm, deform, group(weight_bone(name)), bone.head_local.lerp(bone.tail_local, along), radius)

    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    material = bpy.data.materials.new("M_Mannequin")
    material.diffuse_color = (0.8, 0.8, 0.78, 1.0)
    mesh.materials.append(material)

    obj.parent = rig
    modifier = obj.modifiers.new("Armature", 'ARMATURE')
    modifier.object = rig
    return obj


# ---------------------------------------------------------------- позы и анимации

ARM_FK = ("upper_arm_fk", "forearm_fk", "hand_fk")
LEG_FK = ("thigh_fk", "shin_fk", "foot_fk")
FINGERS = ("thumb", "f_index", "f_middle", "f_ring", "f_pinky")


def controls(rig):
    names = ["torso", "hips", "chest", "neck", "head"]
    for s in ("L", "R"):
        names += [f"{n}.{s}" for n in ARM_FK + LEG_FK]
        for f in FINGERS:
            names += [f"{f}.0{i}.{s}" for i in (1, 2, 3)]
    return [rig.pose.bones[n] for n in names if n in rig.pose.bones]


def use_fk(rig):
    for s in ("L", "R"):
        for name in (f"upper_arm_parent.{s}", f"thigh_parent.{s}"):
            bone = rig.pose.bones.get(name)
            if bone is not None and "IK_FK" in bone.keys():
                bone["IK_FK"] = 1.0
            else:
                print("IK_FK property not found on", name)


def reset_pose(rig):
    for bone in rig.pose.bones:
        bone.location = (0, 0, 0)
        bone.rotation_quaternion = (1, 0, 0, 0)
        bone.rotation_euler = (0, 0, 0)
        bone.scale = (1, 1, 1)
    bpy.context.view_layer.update()


def aim(rig, name, direction):
    """Повернуть кость так, чтобы её ось Y смотрела в direction (пространство арматуры), минимальным поворотом."""
    bone = rig.pose.bones[name]
    bpy.context.view_layer.update()
    m = bone.matrix.copy()
    current = (m.to_3x3() @ Vector((0, 1, 0))).normalized()
    rotation = current.rotation_difference(direction).to_matrix()
    new = (rotation @ m.to_3x3()).to_4x4()
    new.translation = m.translation
    bone.matrix = new
    bpy.context.view_layer.update()


def turn(rig, name, axis, degrees):
    """Повернуть кость вокруг оси в пространстве арматуры (вокруг её начала)."""
    bone = rig.pose.bones[name]
    bpy.context.view_layer.update()
    m = bone.matrix.copy()
    rotation = Matrix.Rotation(math.radians(degrees), 3, axis)
    new = (rotation @ m.to_3x3()).to_4x4()
    new.translation = m.translation
    bone.matrix = new
    bpy.context.view_layer.update()


def shift(rig, name, offset):
    bone = rig.pose.bones[name]
    bpy.context.view_layer.update()
    m = bone.matrix.copy()
    m.translation = m.translation + offset
    bone.matrix = m
    bpy.context.view_layer.update()


def fists(rig, curl=75.0):
    for s in ("L", "R"):
        for f in FINGERS:
            for i in (1, 2, 3):
                bone = rig.pose.bones.get(f"{f}.0{i}.{s}")
                if bone is None:
                    continue
                bone.rotation_mode = 'XYZ'
                amount = curl * (0.5 if f == "thumb" else 1.0)
                bone.rotation_euler = (math.radians(amount), 0, 0)
    bpy.context.view_layer.update()


def stance(rig, bob=0.0, breathe=0.0):
    """Боевая стойка: левая нога и левая рука впереди, вес посередине, кулаки у подбородка."""
    shift(rig, "torso", Vector((0, 0, -0.07 + bob)))
    turn(rig, "torso", UP, -20)
    turn(rig, "chest", LEFT, 4 + breathe)
    # ноги
    aim(rig, "thigh_fk.L", v(0.10, 0.30, -1))
    aim(rig, "shin_fk.L", v(0.06, -0.10, -1))
    aim(rig, "foot_fk.L", v(0.15, 1, -0.45))
    aim(rig, "thigh_fk.R", v(-0.12, -0.28, -1))
    aim(rig, "shin_fk.R", v(-0.06, -0.55, -1))
    aim(rig, "foot_fk.R", v(-0.45, 1, -0.4))
    # руки
    guard(rig, "L", lead=True)
    guard(rig, "R", lead=False)
    fists(rig)


def guard(rig, side, lead):
    sx = 1 if side == "L" else -1
    if lead:
        aim(rig, f"upper_arm_fk.{side}", v(0.25 * sx, 0.55, -0.75))
        aim(rig, f"forearm_fk.{side}", v(-0.15 * sx, 0.55, 0.85))
    else:
        aim(rig, f"upper_arm_fk.{side}", v(0.30 * sx, 0.25, -0.9))
        aim(rig, f"forearm_fk.{side}", v(-0.35 * sx, 0.45, 0.9))
    aim(rig, f"hand_fk.{side}", v(-0.1 * sx, 0.6, 0.8))


def jab_extended(rig):
    stance(rig)
    turn(rig, "chest", UP, -12)
    aim(rig, "upper_arm_fk.L", v(-0.05, 1, 0.05))
    aim(rig, "forearm_fk.L", v(-0.05, 1, 0.05))
    aim(rig, "hand_fk.L", v(-0.05, 1, 0.0))


def kick_chamber(rig):
    stance(rig)
    turn(rig, "torso", UP, 15)
    aim(rig, "thigh_fk.L", v(0.06, 0.05, -1))
    aim(rig, "shin_fk.L", v(0.05, 0.05, -1))
    aim(rig, "thigh_fk.R", v(-0.05, 1, 0.05))
    aim(rig, "shin_fk.R", v(-0.05, 0.1, -1))
    aim(rig, "foot_fk.R", v(0, 0.6, -0.8))


def kick_extended(rig):
    stance(rig)
    turn(rig, "torso", UP, 15)
    turn(rig, "torso", LEFT, -12)
    aim(rig, "thigh_fk.L", v(0.06, 0.12, -1))
    aim(rig, "shin_fk.L", v(0.05, 0.08, -1))
    aim(rig, "thigh_fk.R", v(-0.04, 1, 0.12))
    aim(rig, "shin_fk.R", v(-0.04, 1, 0.18))
    aim(rig, "foot_fk.R", v(0, 0.25, 1))


# ---------------------------------------------------------------- парные броски (этап 8Б)
# Тайминг совпадает с ThrowData в Unity: клип бросающего = throwFrames + attackerRecoveryFrames,
# клип брошенного = releaseFrame. Перемещение обоих задают кривые броска в Unity — здесь только позы.

def _legs(rig, left, left_shin, right, right_shin):
    aim(rig, "thigh_fk.L", left)
    aim(rig, "shin_fk.L", left_shin)
    aim(rig, "thigh_fk.R", right)
    aim(rig, "shin_fk.R", right_shin)


def _arms(rig, upper, fore, hand=None):
    """upper/fore/hand — функции стороны sx → направление."""
    for s, sx in (("L", 1), ("R", -1)):
        aim(rig, f"upper_arm_fk.{s}", upper(sx))
        aim(rig, f"forearm_fk.{s}", fore(sx))
        if hand:
            aim(rig, f"hand_fk.{s}", hand(sx))


# ---------------------------------------------------------------- посох (этап 9Б)
# Посох — отдельный меш, жёстко привязанный к DEF-hand.R: в Unity он лежит в руке так же, как здесь.
# Правая рука держит посох, левая берётся за него (аналитический IK к точке хвата).

STAFF_TIP = 1.15    # от кулака до рабочего конца (в сторону большого пальца), м
STAFF_BUTT = 0.75   # от кулака до заднего конца, м
STAFF_GRIP = 0.45   # левая рука — дальше по посоху к рабочему концу, м
STAFF_RADIUS = 0.025
STAFF = {}


def _fist(rig, side):
    bone = rig.data.bones[f"DEF-hand.{side}"]
    return bone.head_local.lerp(bone.tail_local, 0.7) + Vector((0, 0, -0.025))


def build_staff(rig):
    """В Т-позе ладони вниз, большие пальцы вперёд: посох проходит сквозь кулак вдоль «вперёд»."""
    axis = FORWARD.copy()
    hand = rig.data.bones["DEF-hand.R"]
    fist = _fist(rig, "R")
    STAFF["fist_local"] = hand.matrix_local.inverted() @ fist
    STAFF["axis_local"] = (hand.matrix_local.to_3x3().inverted() @ axis).normalized()
    left = rig.data.bones["DEF-hand.L"]
    STAFF["wrist_to_fist_L"] = (_fist(rig, "L") - left.head_local).length
    for s in ("L", "R"):
        fk = rig.data.bones[f"hand_fk.{s}"]
        STAFF[f"fk_axis_{s}"] = (fk.matrix_local.to_3x3().inverted() @ axis).normalized()

    mesh = bpy.data.meshes.new("Staff_Mesh")
    obj = bpy.data.objects.new("Staff_Mesh", mesh)
    bpy.context.scene.collection.objects.link(obj)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=STAFF_RADIUS, radius2=STAFF_RADIUS,
                          depth=STAFF_TIP + STAFF_BUTT)
    center = fist + axis * ((STAFF_TIP - STAFF_BUTT) / 2)
    matrix = Matrix.Translation(center) @ Vector((0, 0, 1)).rotation_difference(axis).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=matrix, verts=bm.verts)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    group = obj.vertex_groups.new(name="DEF-hand.R")
    group.add(range(len(mesh.vertices)), 1.0, 'REPLACE')
    material = bpy.data.materials.new("M_Staff")
    material.diffuse_color = (0.55, 0.38, 0.2, 1.0)
    mesh.materials.append(material)
    obj.parent = rig
    modifier = obj.modifiers.new("Armature", 'ARMATURE')
    modifier.object = rig
    return obj


def hold(rig, side, hand_dir, staff_dir):
    """Посох в кулаке — точно вдоль staff_dir; кисть (запястье → костяшки) — как можно ближе к hand_dir (сгиб в запястье)."""
    bone = rig.pose.bones[f"hand_fk.{side}"]
    bpy.context.view_layer.update()
    m = bone.matrix.copy()
    y = Vector((0, 1, 0))
    s_local = STAFF[f"fk_axis_{side}"]
    s_local = (s_local - y * s_local.dot(y)).normalized()
    sd = staff_dir.normalized()
    hd = (hand_dir - sd * hand_dir.dot(sd)).normalized()
    local = Matrix((y, s_local, y.cross(s_local))).transposed()
    world = Matrix((hd, sd, hd.cross(sd))).transposed()
    new = (world @ local.transposed()).to_4x4()
    new.translation = m.translation
    bone.matrix = new
    bpy.context.view_layer.update()


def staff_line(rig):
    """Кулак правой руки и направление посоха (к рабочему концу) в текущей позе."""
    bpy.context.view_layer.update()
    hand = rig.pose.bones["DEF-hand.R"].matrix
    return hand @ STAFF["fist_local"], (hand.to_3x3() @ STAFF["axis_local"]).normalized()


def left_grip(rig):
    """Левая рука берётся за посох: двухзвенный IK плечо → локоть → запястье, локоть наружу-вниз."""
    fist, axis = staff_line(rig)
    grip = fist + axis * STAFF_GRIP
    upper = rig.pose.bones["upper_arm_fk.L"]
    shoulder = upper.head.copy()
    l1 = upper.length
    l2 = rig.pose.bones["forearm_fk.L"].length
    to_grip = grip - shoulder
    hand_dir = (to_grip - axis * to_grip.dot(axis)).normalized()
    wrist = grip - hand_dir * STAFF["wrist_to_fist_L"]
    to = wrist - shoulder
    reach = max(abs(l1 - l2) + 1e-3, min(to.length, l1 + l2 - 1e-3))
    d = to.normalized()
    pole = Vector((1, 0, -0.6))
    pole = (pole - d * pole.dot(d)).normalized()
    cos_a = max(-1.0, min(1.0, (l1 * l1 + reach * reach - l2 * l2) / (2 * l1 * reach)))
    elbow = shoulder + d * (l1 * cos_a) + pole * (l1 * math.sqrt(1 - cos_a * cos_a))
    aim(rig, "upper_arm_fk.L", (elbow - shoulder).normalized())
    elbow = rig.pose.bones["forearm_fk.L"].head.copy()
    aim(rig, "forearm_fk.L", (wrist - elbow).normalized())
    hold(rig, "L", hand_dir, axis)


def staff_arms(rig, upper, fore, staff_dir):
    aim(rig, "upper_arm_fk.R", upper)
    aim(rig, "forearm_fk.R", fore)
    hold(rig, "R", fore, staff_dir)
    left_grip(rig)


def crouch_legs(rig):
    """Низкая стойка для подсечки: левая нога впереди, правое колено почти у пола."""
    shift(rig, "torso", UP * -0.36)
    aim(rig, "thigh_fk.L", v(0.12, 0.8, -0.6))
    aim(rig, "shin_fk.L", v(0.05, -0.15, -1))
    aim(rig, "foot_fk.L", v(0.15, 1, -0.3))
    aim(rig, "thigh_fk.R", v(-0.12, -0.15, -1))
    aim(rig, "shin_fk.R", v(-0.05, -1, -0.25))
    aim(rig, "foot_fk.R", v(-0.2, 0.3, -1))


def staff_stance(rig, bob=0.0, breathe=0.0, crouched=False):
    """Стойка с посохом: рабочий конец вперёд-вверх на соперника, левая рука впереди на посохе."""
    stance(rig, bob, breathe)
    if crouched:
        crouch_legs(rig)
    staff_arms(rig, v(-0.30, 0.05, -0.95), v(0.8, 0.5, 0.1), v(0.05, 1, 0.5 if not crouched else 0.2))


def staff_thrust(rig, phase):
    stance(rig)
    if phase == "wind":
        turn(rig, "chest", UP, -10)
        staff_arms(rig, v(-0.3, -0.4, -0.85), v(0.85, 0.3, 0.1), v(0.0, 1, 0.15))
    else:  # hit
        shift(rig, "torso", FORWARD * 0.12)
        turn(rig, "chest", UP, 8)
        staff_arms(rig, v(-0.2, 0.8, -0.5), v(0.6, 0.75, 0.0), v(0.03, 1, 0.04))


def staff_swing(rig, phase):
    stance(rig)
    if phase == "wind":
        turn(rig, "torso", UP, -25)
        staff_arms(rig, v(-0.7, -0.2, -0.6), v(-0.3, 0.6, 0.4), v(-0.5, -0.8, 0.3))
    elif phase == "hit":
        turn(rig, "torso", UP, 15)
        staff_arms(rig, v(-0.3, 0.7, -0.6), v(0.75, 0.6, 0.0), v(0.1, 1, 0.0))
    elif phase == "mid":  # промежуточный ключ: без него поворот кисти идёт через верх
        turn(rig, "torso", UP, 28)
        staff_arms(rig, v(-0.05, 0.8, -0.55), v(0.5, 0.85, 0.05), v(0.5, 0.85, -0.03))
    else:  # follow
        turn(rig, "torso", UP, 40)
        staff_arms(rig, v(0.2, 0.8, -0.5), v(0.2, 0.95, 0.1), v(0.85, 0.5, -0.05))


def staff_sweep(rig, phase):
    stance(rig)
    crouch_legs(rig)
    if phase == "wind":
        turn(rig, "torso", UP, -25)
        staff_arms(rig, v(-0.6, -0.4, -0.6), v(-0.3, 0.5, -0.3), v(-0.5, -0.7, -0.2))
    elif phase == "hit":
        turn(rig, "torso", UP, 10)
        staff_arms(rig, v(-0.2, 0.8, -0.5), v(0.75, 0.55, -0.3), v(0.0, 1, -0.52))
    elif phase == "mid":
        turn(rig, "torso", UP, 22)
        staff_arms(rig, v(0.0, 0.8, -0.55), v(0.45, 0.85, -0.3), v(0.4, 0.9, -0.45))
    else:  # follow
        turn(rig, "torso", UP, 35)
        staff_arms(rig, v(0.2, 0.8, -0.5), v(0.1, 0.95, -0.3), v(0.8, 0.6, -0.25))


def staff_block(rig, phase="hold"):
    """Блок посохом: посох почти вертикально перед корпусом, руки разведены по древку."""
    stance(rig)
    if phase == "hit":  # удар в блок: корпус и посох откидывает назад
        turn(rig, "torso", LEFT, -8)
        staff_arms(rig, v(-0.3, 0.15, -0.9), v(0.65, 0.55, 0.25), v(0.1, -0.15, 1))
    else:
        turn(rig, "chest", UP, 10)
        staff_arms(rig, v(-0.3, 0.3, -0.9), v(0.6, 0.7, 0.2), v(0.1, 0.25, 1))


def staff_parry(rig, phase):
    """Парирование посохом: рабочий конец отводит удар наружу, затем возвращается в стойку."""
    stance(rig)
    if phase == "out":
        turn(rig, "torso", UP, -15)
        staff_arms(rig, v(-0.4, 0.2, -0.85), v(0.5, 0.8, 0.2), v(-0.55, 0.55, 0.6))
    else:  # across
        turn(rig, "torso", UP, 20)
        staff_arms(rig, v(-0.1, 0.6, -0.75), v(0.75, 0.55, 0.1), v(0.65, 0.65, 0.35))


# ---------------------------------------------------------------- айкидо: перенаправление (этап 9Б)
# Мастер принимает руку соперника, уводит её по кругу и разворачивается; соперника тянет вперёд,
# он переворачивается через голову и падает за спину мастера. Кадры = TH_Hero_Redirect
# (бросок 30, отпускание 22, восстановление 12 → клип мастера 42, клип соперника 22).

def redirect(rig, phase):
    stance(rig)
    if phase == "receive":  # встречает руку: передняя рука вперёд-вверх, задняя к локтю соперника
        turn(rig, "torso", UP, 10)
        _arms(rig, lambda sx: v(0.2 * sx, 0.8, -0.2), lambda sx: v(0.0, 1, 0.3), lambda sx: v(0.0, 1, 0.1))
    elif phase == "pivot":  # разворот на опорной ноге, руки ведут по кругу
        shift(rig, "torso", UP * -0.06)
        turn(rig, "torso", UP, 70)
        _legs(rig, v(0.16, 0.2, -1), v(0.06, -0.2, -1), v(-0.16, -0.25, -1), v(-0.06, -0.45, -1))
        _arms(rig, lambda sx: v(0.6 * sx, 0.6, -0.3), lambda sx: v(0.5 * sx, 0.8, -0.1), lambda sx: v(0.5 * sx, 0.8, -0.2))
    elif phase == "cut":  # «срез» вниз: руки уходят вниз-назад, корпус наклоняется
        shift(rig, "torso", UP * -0.12)
        turn(rig, "torso", UP, 140)
        turn(rig, "chest", LEFT, 30)
        _legs(rig, v(0.2, 0.25, -1), v(0.08, -0.3, -1), v(-0.2, -0.1, -1), v(-0.08, -0.4, -1))
        _arms(rig, lambda sx: v(0.3 * sx, 0.6, -0.8), lambda sx: v(0.2 * sx, 0.5, -0.9), lambda sx: v(0.1 * sx, 0.5, -0.9))
    elif phase == "recover":
        turn(rig, "torso", UP, 40)
        turn(rig, "chest", LEFT, 10)


def redirected(rig, phase):
    """Соперник: тянут вперёд за руку, теряет равновесие, кувырок через голову вперёд на спину."""
    stance(rig)
    if phase == "pulled":
        turn(rig, "torso", LEFT, 25)
        _arms(rig, lambda sx: v(0.2 * sx, 1, 0.1) if sx > 0 else v(-0.3, 0.3, -0.9),
              lambda sx: v(0.1 * sx, 1, 0.0) if sx > 0 else v(-0.3, 0.6, 0.7))
    elif phase == "off":
        turn(rig, "torso", LEFT, 70)
        _legs(rig, v(0.12, 0.3, -1), v(0.06, -0.2, -1), v(-0.12, -0.7, -0.6), v(-0.06, -0.9, -0.2))
        _arms(rig, lambda sx: v(0.3 * sx, 0.8, -0.4), lambda sx: v(0.2 * sx, 0.7, -0.6))
    elif phase == "flip":
        turn(rig, "torso", LEFT, 125)
        _legs(rig, v(0.12, 0.2, -1), v(0.1, 0.6, -0.7), v(-0.12, 0.1, -1), v(-0.1, 0.6, -0.7))
        _arms(rig, lambda sx: v(0.6 * sx, 0.3, -0.7), lambda sx: v(0.5 * sx, 0.2, -0.8))
    elif phase == "over":  # вниз головой, ноги перелетают
        turn(rig, "torso", LEFT, 200)
        _legs(rig, v(0.12, -0.5, 0.85), v(0.1, -0.7, 0.6), v(-0.12, -0.4, 0.9), v(-0.1, -0.6, 0.7))
        _arms(rig, lambda sx: v(0.7 * sx, 0.2, -0.6), lambda sx: v(0.6 * sx, 0.1, -0.7))
    elif phase == "flat":  # +260° вперёд = на спине, как в конце броска через бедро
        turn(rig, "torso", LEFT, 260)
        _legs(rig, v(0.12, 0.3, 0.95), v(0.1, 0.6, 0.8), v(-0.12, 0.2, 1), v(-0.1, 0.5, 0.85))
        _arms(rig, lambda sx: v(0.8 * sx, -0.2, 0.5), lambda sx: v(0.7 * sx, -0.4, 0.4))


# ---------------------------------------------------------------- клинч и партер (этап 10Г, срез 2)
# Позы на нашем скелете; позиции бойцов ведёт PairSession в Unity, руки в клинче доводит IK (ThrowGrip).

def clinch_hold(rig, breathe=0.0):
    """Держит за шею: стоит в стойке, руки вперёд на уровне шеи соперника, локти внутрь."""
    stance(rig, breathe=breathe)
    turn(rig, "torso", UP, 15)
    turn(rig, "chest", LEFT, 8)
    _arms(rig, lambda sx: v(0.1 * sx, 0.75, -0.25), lambda sx: v(-0.35 * sx, 0.8, 0.35), lambda sx: v(-0.4 * sx, 0.7, 0.2))


def clinch_held(rig, bend=35.0):
    """Держат за шею: согнут вперёд, голова вниз, руки упираются в грудь соперника."""
    stance(rig)
    turn(rig, "torso", UP, 15)
    turn(rig, "chest", LEFT, bend)  # наклон — верх тела; torso повернул бы всего бойца вместе с ногами
    turn(rig, "neck", LEFT, 15)
    _arms(rig, lambda sx: v(0.25 * sx, 0.8, 0.1), lambda sx: v(0.1 * sx, 0.8, 0.45))


def clinch_knee(rig, up=True):
    """Колено в клинче: правое колено вверх-вперёд, руки тянут голову соперника вниз."""
    clinch_hold(rig)
    if up:
        turn(rig, "chest", LEFT, 10)
        aim(rig, "thigh_fk.R", v(-0.05, 0.9, 0.45))
        aim(rig, "shin_fk.R", v(-0.05, -0.3, -1))
        aim(rig, "foot_fk.R", v(0, 0.3, -1))
        _arms(rig, lambda sx: v(0.1 * sx, 0.7, -0.45), lambda sx: v(-0.35 * sx, 0.7, 0.0), lambda sx: v(-0.4 * sx, 0.6, -0.2))


def back_hold(rig):
    """Контроль со спины: прижался сзади, руки вокруг пояса соперника."""
    stance(rig)
    shift(rig, "torso", UP * -0.05)
    turn(rig, "torso", UP, 20)
    turn(rig, "chest", LEFT, 12)
    _arms(rig, lambda sx: v(0.3 * sx, 0.7, -0.6), lambda sx: v(-0.6 * sx, 0.7, -0.1), lambda sx: v(-0.8 * sx, 0.4, 0.0))


def back_held(rig):
    """Держат сзади: стоит прямо, руки чуть разведены, корпус напряжён."""
    stance(rig)
    turn(rig, "torso", UP, 15)
    _arms(rig, lambda sx: v(0.6 * sx, 0.3, -0.75), lambda sx: v(0.3 * sx, 0.6, -0.3))


def kneel_legs(rig):
    """Полуприсед на колено: левая стопа впереди на полу, правое колено на полу."""
    shift(rig, "torso", UP * -0.38)
    aim(rig, "thigh_fk.L", v(0.12, 0.75, -0.65))
    aim(rig, "shin_fk.L", v(0.05, -0.05, -1))
    aim(rig, "foot_fk.L", v(0.15, 1, -0.3))
    aim(rig, "thigh_fk.R", v(-0.12, -0.05, -1))
    aim(rig, "shin_fk.R", v(-0.05, -1, -0.08))
    aim(rig, "foot_fk.R", v(-0.1, -0.2, -1))


def ground_side_top(rig, lean=35.0):
    """Сверху сбоку: на колене над лежащим, корпус наклонён к нему, руки прижимают."""
    stance(rig)
    turn(rig, "torso", UP, 20)
    kneel_legs(rig)
    turn(rig, "chest", LEFT, lean)
    _arms(rig, lambda sx: v(0.15 * sx, 0.5, -0.85), lambda sx: v(0.0, 0.6, -0.8), lambda sx: v(0.0, 0.6, -0.8))


def ground_mount_top(rig, lean=10.0):
    """Верхом: сидит на соперника, колени широко на полу, корпус прямо."""
    stance(rig)
    shift(rig, "torso", UP * -0.55)
    _legs(rig, v(0.5, 0.65, -0.55), v(0.25, -0.9, -0.35), v(-0.5, 0.65, -0.55), v(-0.25, -0.9, -0.35))
    turn(rig, "chest", LEFT, lean)
    _arms(rig, lambda sx: v(0.3 * sx, 0.4, -0.85), lambda sx: v(-0.1 * sx, 0.7, 0.6), lambda sx: v(-0.1 * sx, 0.6, 0.6))


def ground_punch(rig, phase):
    """Удар вниз (только верх тела, ноги — поза узла): замах кулаком к плечу, удар вниз-вперёд."""
    ground_side_top(rig)
    if phase == "load":
        aim(rig, "upper_arm_fk.R", v(-0.5, -0.2, 0.3))
        aim(rig, "forearm_fk.R", v(0.1, 0.6, 0.8))
    else:
        aim(rig, "upper_arm_fk.R", v(-0.1, 0.6, -0.8))
        aim(rig, "forearm_fk.R", v(0.0, 0.6, -0.8))
        aim(rig, "hand_fk.R", v(0.0, 0.6, -0.8))


def ground_armlock(rig, pull=0.0):
    """Болевой на руку: отклонился назад, прижимает руку соперника к груди, тянет."""
    ground_side_top(rig, lean=-10.0 - 15.0 * pull)
    _arms(rig, lambda sx: v(0.1 * sx, 0.4, -0.9), lambda sx: v(-0.6 * sx, 0.5, 0.5), lambda sx: v(-0.8 * sx, 0.3, 0.3))


def ground_choke(rig, squeeze=0.0):
    """Удушающий верхом: наклонился вперёд, руки замком вокруг шеи соперника."""
    ground_mount_top(rig, lean=35.0 + 10.0 * squeeze)
    _arms(rig, lambda sx: v(0.25 * sx, 0.7, -0.6), lambda sx: v(-0.6 * sx, 0.5, -0.4), lambda sx: v(-0.7 * sx, 0.4, -0.3))


# ---------------------------------------------------------------- свои клипы передвижения и ударов (боевая система)
# Длины = кадры действий в Unity (60 к/с): рывок 18 + 8, уклон 18 + 10, удар передней ногой 18 + 5 + 22.
# Корпус в клипе остаётся на месте (смещение по арене задаёт FighterMotor) — здесь перенос веса, работа ног и наклон.

def _leg(rig, side, thigh, shin, foot=None):
    aim(rig, f"thigh_fk.{side}", thigh)
    aim(rig, f"shin_fk.{side}", shin)
    if foot is not None:
        aim(rig, f"foot_fk.{side}", foot)


def lunge(rig, phase, back=False):
    """
    Рывок-выпад. Вперёд: load — подсед и заряд задней ноги, drive — толчок: передняя нога выносится, задняя вытянута,
    land — приземление на согнутую переднюю, gather — задняя подтягивается. Назад — зеркально: толчок передней ногой.
    """
    stance(rig)
    if not back:
        if phase == "load":
            shift(rig, "torso", UP * -0.05 + FORWARD * -0.03)
            turn(rig, "torso", LEFT, 6)
            _leg(rig, "R", v(-0.12, -0.15, -1), v(-0.06, -0.8, -1))
        elif phase == "drive":
            shift(rig, "torso", UP * -0.08 + FORWARD * 0.10)
            turn(rig, "torso", LEFT, 12)
            _leg(rig, "L", v(0.10, 0.80, -1), v(0.06, 0.45, -1), v(0.1, 1, 0.1))
            _leg(rig, "R", v(-0.12, -0.70, -1), v(-0.06, -0.95, -0.9), v(-0.3, 0.5, -1))
            aim(rig, "upper_arm_fk.L", v(0.22, 0.7, -0.6))
        elif phase == "land":
            shift(rig, "torso", UP * -0.13 + FORWARD * 0.14)
            turn(rig, "torso", LEFT, 9)
            _leg(rig, "L", v(0.10, 0.9, -0.85), v(0.06, -0.2, -1), v(0.15, 1, -0.45))
            _leg(rig, "R", v(-0.12, -0.45, -1), v(-0.06, -0.9, -0.75))
        elif phase == "gather":
            shift(rig, "torso", UP * -0.03 + FORWARD * 0.04)
            turn(rig, "torso", LEFT, 3)
    else:
        if phase == "load":
            shift(rig, "torso", UP * -0.05 + FORWARD * 0.03)
            turn(rig, "torso", LEFT, -2)
            _leg(rig, "L", v(0.10, 0.35, -1), v(0.06, -0.3, -1))
        elif phase == "drive":
            shift(rig, "torso", UP * -0.07 + FORWARD * -0.10)
            turn(rig, "torso", LEFT, -5)
            _leg(rig, "R", v(-0.12, -0.85, -1), v(-0.06, -0.55, -1), v(-0.45, 1, -0.2))
            _leg(rig, "L", v(0.10, 0.7, -1), v(0.06, 0.55, -1))
        elif phase == "land":
            shift(rig, "torso", UP * -0.12 + FORWARD * -0.12)
            turn(rig, "torso", LEFT, 3)
            _leg(rig, "R", v(-0.12, -0.6, -1), v(-0.06, -0.15, -1))
            _leg(rig, "L", v(0.10, 0.55, -1), v(0.06, 0.3, -1))
        elif phase == "gather":
            shift(rig, "torso", UP * -0.03 + FORWARD * -0.03)


def dodge_back(rig, phase):
    """Уклон назад: sway — корпус уходит с линии удара, вес на заднюю ногу; hop — передняя стопа подтягивается; settle — посадка."""
    stance(rig)
    if phase == "sway":
        shift(rig, "torso", FORWARD * -0.14 + UP * -0.04)
        turn(rig, "torso", LEFT, -16)
        turn(rig, "chest", LEFT, -8)
        turn(rig, "head", LEFT, 12)  # подбородок прижат
        _leg(rig, "R", v(-0.12, -0.35, -1), v(-0.06, -0.75, -1))
        _leg(rig, "L", v(0.10, 0.55, -1), v(0.06, 0.3, -1))
        aim(rig, "forearm_fk.L", v(-0.2, 0.3, 0.95))
        aim(rig, "forearm_fk.R", v(-0.3, 0.3, 0.95))
    elif phase == "hop":
        shift(rig, "torso", FORWARD * -0.10 + UP * -0.02)
        turn(rig, "torso", LEFT, -10)
        turn(rig, "chest", LEFT, -4)
        _leg(rig, "L", v(0.10, 0.25, -1), v(0.06, -0.45, -1), v(0.15, 1, -0.7))
        _leg(rig, "R", v(-0.12, -0.3, -1), v(-0.06, -0.45, -1))
    elif phase == "settle":
        shift(rig, "torso", UP * -0.05)
        turn(rig, "torso", LEFT, -3)


def lead_kick(rig, phase):
    """
    Прямой удар передней (левой) ногой в корпус: shift — вес на заднюю ногу, chamber — колено вверх,
    extend — выхлест (стопа ~1,15 м над полом, носок на себя), plant — нога опускается вперёд.
    """
    stance(rig)
    if phase == "shift":
        shift(rig, "torso", FORWARD * -0.05)
        turn(rig, "torso", UP, 6)
        _leg(rig, "L", v(0.08, 0.3, -1), v(0.05, -0.3, -1))
        return
    if phase == "plant":
        shift(rig, "torso", FORWARD * 0.03)
        _leg(rig, "L", v(0.10, 0.5, -1), v(0.06, 0.1, -1))
        return
    # Опорная нога почти прямая, корпус отклонён назад — противовес ноге; передняя рука опускается для баланса.
    _leg(rig, "R", v(-0.08, -0.1, -1), v(-0.05, -0.18, -1))
    aim(rig, "upper_arm_fk.L", v(0.3, 0.35, -0.85))
    aim(rig, "forearm_fk.L", v(0.1, 0.7, 0.5))
    if phase == "chamber":
        shift(rig, "torso", FORWARD * -0.04 + UP * 0.03)
        turn(rig, "torso", UP, 8)
        turn(rig, "torso", LEFT, -6)
        _leg(rig, "L", v(0.05, 1, 0.25), v(0.04, 0.15, -1), v(0, 0.7, -0.7))
    elif phase == "extend":
        shift(rig, "torso", FORWARD * 0.06 + UP * 0.04)
        turn(rig, "torso", UP, 10)
        turn(rig, "torso", LEFT, -14)
        _leg(rig, "L", v(0.04, 1, 0.30), v(0.04, 1, 0.34), v(0, 0.35, 1))


def build_combat_actions(rig):
    return [
        make_action(rig, "Lunge", [
            (0, stance, {}), (4, lunge, {"phase": "load"}), (10, lunge, {"phase": "drive"}),
            (16, lunge, {"phase": "land"}), (22, lunge, {"phase": "gather"}), (26, stance, {}),
        ]),
        make_action(rig, "LungeBack", [
            (0, stance, {}), (4, lunge, {"phase": "load", "back": True}), (10, lunge, {"phase": "drive", "back": True}),
            (16, lunge, {"phase": "land", "back": True}), (22, lunge, {"phase": "gather", "back": True}), (26, stance, {}),
        ]),
        make_action(rig, "DodgeBack", [
            (0, stance, {}), (6, dodge_back, {"phase": "sway"}), (12, dodge_back, {"phase": "hop"}),
            (19, dodge_back, {"phase": "settle"}), (28, stance, {}),
        ]),
        make_action(rig, "LeadKick", [
            (0, stance, {}), (7, lead_kick, {"phase": "shift"}), (13, lead_kick, {"phase": "chamber"}),
            (18, lead_kick, {"phase": "extend"}), (23, lead_kick, {"phase": "extend"}),
            (30, lead_kick, {"phase": "chamber"}), (38, lead_kick, {"phase": "plant"}), (45, stance, {}),
        ]),
    ]


# ---------------------------------------------------------------- реалистичные броски (боевая система)
# Бросок вперёд — задняя подножка (о-сото-гари): соперник остаётся спереди и падает на спину, подъём не нужен.
# Бросок назад — через бедро (о-гоши): разворот спиной (его делает корень в Unity — ThrowData.attackerTurns),
# подсед, наклон; соперник переворачивается ВПЕРЁД через бедро и приземляется на спину за бросающим.
# Тайминг — как у ThrowData: бросающий throwFrames + attackerRecoveryFrames, брошенный — до releaseFrame.
# В конце клипа брошенный уже лежит у пола (корпус опущен) — клип лежания продолжает без скачка.

def reaper(rig, phase):
    """Бросающий, задняя подножка: grip — хват, step — шаг сбоку и выведение из равновесия, swing — мах ногой вперёд,
    reap — подбив назад с наклоном корпуса, follow — довод, recover — нога на пол."""
    stance(rig)
    if phase == "grip":
        shift(rig, "torso", FORWARD * 0.10)
        aim(rig, "upper_arm_fk.L", v(0.15, 1, 0.25))
        aim(rig, "forearm_fk.L", v(-0.1, 1, 0.35))
        aim(rig, "upper_arm_fk.R", v(-0.2, 0.9, -0.2))
        aim(rig, "forearm_fk.R", v(0.1, 1, 0.1))
        return
    if phase == "recover":
        shift(rig, "torso", FORWARD * 0.08)
        turn(rig, "torso", LEFT, 18)
        return
    # Руки: левая толкает ворот вверх-назад, правая тянет рукав вниз к себе.
    aim(rig, "upper_arm_fk.L", v(0.15, 0.9, 0.45))
    aim(rig, "forearm_fk.L", v(-0.15, 0.8, 0.6))
    aim(rig, "upper_arm_fk.R", v(-0.3, 0.3, -0.9))
    aim(rig, "forearm_fk.R", v(0.1, 0.9, -0.3))
    if phase == "step":
        shift(rig, "torso", FORWARD * 0.14 + UP * -0.04)
        turn(rig, "torso", LEFT, 8)
        _leg(rig, "L", v(0.18, 0.75, -1), v(0.08, -0.15, -1))
        _leg(rig, "R", v(-0.12, -0.55, -1), v(-0.06, -0.8, -0.9))
    elif phase == "swing":
        shift(rig, "torso", FORWARD * 0.16 + UP * -0.02)
        turn(rig, "torso", LEFT, 12)
        _leg(rig, "L", v(0.18, 0.55, -1), v(0.08, 0.05, -1))
        _leg(rig, "R", v(-0.1, 0.85, -0.45), v(-0.08, 0.5, -0.85))
    elif phase in ("reap", "follow"):
        bend = 50 if phase == "reap" else 58
        shift(rig, "torso", FORWARD * 0.18 + UP * -0.03)
        turn(rig, "torso", LEFT, bend)
        _leg(rig, "L", v(0.18, 0.45, -1), v(0.08, 0.1, -1))
        _leg(rig, "R", v(-0.1, -0.75, -0.55), v(-0.1, -0.85, -0.3), v(-0.2, -0.6, -0.8))
        aim(rig, "upper_arm_fk.L", v(0.2, 0.8, -0.5))
        aim(rig, "forearm_fk.L", v(0, 0.9, -0.45))
        aim(rig, "upper_arm_fk.R", v(-0.25, 0.6, -0.75))
        aim(rig, "forearm_fk.R", v(0.05, 0.8, -0.6))


def reaped(rig, phase):
    """Брошенный задней подножкой: held — в захвате, off — завален на пятки, swept — ноги выбиты, falling — падает, flat — на спине."""
    stance(rig)
    if phase == "held":
        turn(rig, "torso", LEFT, -4)
        _arms(rig, lambda sx: v(0.3 * sx, 0.8, 0.1), lambda sx: v(0.0, 0.8, 0.6))
    elif phase == "off":
        shift(rig, "torso", FORWARD * -0.08)
        turn(rig, "torso", LEFT, -18)
        _leg(rig, "L", v(0.1, 0.45, -1), v(0.06, 0.25, -1))
        _arms(rig, lambda sx: v(0.5 * sx, 0.4, 0.3), lambda sx: v(0.3 * sx, 0.6, 0.6))
    elif phase == "swept":
        shift(rig, "torso", FORWARD * -0.10 + UP * -0.25)
        turn(rig, "torso", LEFT, -55)
        _leg(rig, "L", v(0.12, 0.9, 0.1), v(0.1, 0.9, -0.2))
        _leg(rig, "R", v(-0.12, 0.5, -0.7), v(-0.1, 0.1, -1))
        _arms(rig, lambda sx: v(0.9 * sx, 0.1, 0.4), lambda sx: v(0.8 * sx, 0.3, 0.5))
    elif phase == "falling":
        shift(rig, "torso", FORWARD * -0.10 + UP * -0.55)
        turn(rig, "torso", LEFT, -82)
        _leg(rig, "L", v(0.12, 0.6, 0.8), v(0.1, 0.9, 0.3))
        _leg(rig, "R", v(-0.12, 0.7, 0.5), v(-0.1, 0.6, -0.5))
        _arms(rig, lambda sx: v(0.9 * sx, -0.2, 0.0), lambda sx: v(0.9 * sx, 0.2, 0.1))
    elif phase == "flat":
        shift(rig, "torso", FORWARD * -0.10 + UP * -0.80)
        turn(rig, "torso", LEFT, -92)
        turn(rig, "head", LEFT, 18)  # подбородок к груди — затылок не бьётся о пол
        _leg(rig, "L", v(0.14, 1, 0.12), v(0.12, 1, -0.1))
        _leg(rig, "R", v(-0.14, 1, 0.3), v(-0.12, 0.6, -0.6))
        _arms(rig, lambda sx: v(0.95 * sx, -0.1, -0.25), lambda sx: v(0.9 * sx, 0.3, -0.2))  # руки хлопают о пол


def hip_thrower(rig, phase):
    """Бросающий через бедро (уже развёрнут спиной — поворот делает корень): turn — подсед спиной к сопернику,
    load — соперник на пояснице, kake — ноги выпрямляются, корпус складывается, release — довод вниз, recover."""
    stance(rig)
    turn(rig, "torso", UP, 20)  # стойка — боком (−20°); в броске бёдра ровно
    if phase == "grip":
        shift(rig, "torso", FORWARD * 0.12)
        _arms(rig, lambda sx: v(0.15 * sx, 1, 0.2), lambda sx: v(-0.1 * sx, 1, 0.3), lambda sx: v(-0.1 * sx, 1, 0.1))
        return
    if phase == "recover":
        shift(rig, "torso", UP * -0.04)
        turn(rig, "torso", LEFT, 20)
        return
    parallel = lambda bent: _legs(rig, v(0.2, 0.25 if bent else 0.08, -1), v(0.08, -0.45 if bent else -0.15, -1),
                                  v(-0.2, 0.25 if bent else 0.08, -1), v(-0.08, -0.45 if bent else -0.15, -1))
    if phase == "turn":
        shift(rig, "torso", FORWARD * -0.12 + UP * -0.20)
        turn(rig, "torso", LEFT, 10)
        parallel(True)
        aim(rig, "upper_arm_fk.R", v(-0.6, -0.5, -0.3))   # правая — назад, вокруг пояса соперника
        aim(rig, "forearm_fk.R", v(0.3, -0.8, 0.1))
        aim(rig, "upper_arm_fk.L", v(0.4, 0.5, 0.1))      # левая тянет руку соперника через грудь
        aim(rig, "forearm_fk.L", v(-0.5, 0.5, 0.2))
    elif phase == "load":
        shift(rig, "torso", FORWARD * -0.10 + UP * -0.22)
        turn(rig, "torso", LEFT, 30)
        parallel(True)
        aim(rig, "upper_arm_fk.R", v(-0.6, -0.4, -0.4))
        aim(rig, "forearm_fk.R", v(0.3, -0.7, 0.0))
        aim(rig, "upper_arm_fk.L", v(0.4, 0.6, -0.1))
        aim(rig, "forearm_fk.L", v(-0.5, 0.6, 0.0))
    elif phase in ("kake", "release"):
        bend = 70 if phase == "kake" else 82
        shift(rig, "torso", UP * (-0.06 if phase == "kake" else -0.10))
        turn(rig, "torso", LEFT, bend)
        turn(rig, "chest", UP, 25)
        parallel(False)
        if phase == "kake":
            aim(rig, "upper_arm_fk.L", v(0.3, 0.7, -0.6))
            aim(rig, "forearm_fk.L", v(-0.2, 0.8, -0.5))
            aim(rig, "upper_arm_fk.R", v(-0.3, 0.4, -0.8))
            aim(rig, "forearm_fk.R", v(0.1, 0.9, -0.4))
        else:
            _arms(rig, lambda sx: v(0.2 * sx, 0.6, -0.8), lambda sx: v(0.0, 0.8, -0.6))


def hip_thrown(rig, phase):
    """Брошенный через бедро: переворот ВПЕРЁД (0 → 270°) с разворотом на 180° — приземление на спину за бросающим."""
    stance(rig)
    pitch, spin, drop = {"pulled": (20, 0.0, 0.0), "loaded": (60, 0.2, 0.0), "over": (125, 0.5, -0.05),
                         "inverted": (195, 0.8, -0.30), "landing": (245, 1.0, -0.58), "flat": (270, 1.0, -0.80)}[phase]
    if drop:
        shift(rig, "torso", UP * drop)
    turn(rig, "torso", LEFT, pitch)
    if spin:
        turn(rig, "torso", UP, 180 * spin)
    if phase == "pulled":
        _arms(rig, lambda sx: v(0.4 * sx, 0.6, 0.5), lambda sx: v(0.2 * sx, 0.6, 0.6))
    elif phase == "flat":
        turn(rig, "head", LEFT, 18)
    # Конечности задаются в пространстве арматуры — поворачиваем их вместе с корпусом.
    if phase in ("loaded", "over", "inverted", "landing", "flat"):
        body = Matrix.Rotation(math.radians(180 * spin), 3, 'Z') @ Matrix.Rotation(math.radians(pitch), 3, 'X')
        d = lambda x, y, z: (body @ v(x, y, z)).normalized()
        tuck = {"loaded": 0.2, "over": 0.7, "inverted": 0.9, "landing": 0.5, "flat": 0.15}[phase]
        # ноги: от прямых (0) к сгруппированным (1); локально: −z — вдоль тела вниз, y — вперёд
        aim(rig, "thigh_fk.L", d(0.12, 0.9 * tuck, -1 + 0.6 * tuck))
        aim(rig, "shin_fk.L", d(0.1, -0.5 * tuck, -1))
        aim(rig, "thigh_fk.R", d(-0.12, 0.6 * tuck, -1 + 0.4 * tuck))
        aim(rig, "shin_fk.R", d(-0.1, -0.7 * tuck, -1))
        out = 0.9 if phase in ("landing", "flat") else 0.5
        for s, sx in (("L", 1), ("R", -1)):
            aim(rig, f"upper_arm_fk.{s}", d(out * sx, 0.4, 0.3 if phase != "flat" else -0.1))
            aim(rig, f"forearm_fk.{s}", d(out * sx, 0.5, 0.4 if phase != "flat" else 0.0))


def build_throw_actions(rig):
    return [
        # Лежит на спине после броска (та же поза, что в конце клипов брошенного): ногами к сопернику.
        make_action(rig, "LyingBack", [(0, reaped, {"phase": "flat"}), (30, reaped, {"phase": "flat"})]),
        # Задняя подножка: 36 кадров броска (отпускание 28) + 12 восстановления = 48.
        make_action(rig, "HipThrow", [
            (0, stance, {}), (5, reaper, {"phase": "grip"}), (12, reaper, {"phase": "step"}),
            (18, reaper, {"phase": "swing"}), (23, reaper, {"phase": "reap"}), (28, reaper, {"phase": "follow"}),
            (38, reaper, {"phase": "recover"}), (48, stance, {}),
        ]),
        make_action(rig, "HipThrown", [
            (0, reaped, {"phase": "held"}), (10, reaped, {"phase": "off"}), (18, reaped, {"phase": "swept"}),
            (23, reaped, {"phase": "falling"}), (28, reaped, {"phase": "flat"}),
        ]),
        # Через бедро: 40 кадров броска (отпускание 32) + 12 = 52. Разворот спиной — корень (Unity), кадры 5–13.
        # Соперник отрывается от пола, когда бросающий уже подсел (кадр 17), и идёт через бедро на кадрах 18–30.
        make_action(rig, "BackThrow", [
            (0, stance, {}), (6, hip_thrower, {"phase": "grip"}), (12, hip_thrower, {"phase": "turn"}),
            (17, hip_thrower, {"phase": "load"}), (23, hip_thrower, {"phase": "kake"}), (30, hip_thrower, {"phase": "release"}),
            (42, hip_thrower, {"phase": "recover"}), (52, stance, {}),
        ]),
        make_action(rig, "BackThrown", [
            (0, hip_thrown, {"phase": "pulled"}), (12, hip_thrown, {"phase": "pulled"}), (18, hip_thrown, {"phase": "loaded"}),
            (23, hip_thrown, {"phase": "over"}), (27, hip_thrown, {"phase": "inverted"}), (30, hip_thrown, {"phase": "landing"}),
            (32, hip_thrown, {"phase": "flat"}),
        ]),
    ]


def key_pose(rig, frame):
    for bone in controls(rig):
        bone.keyframe_insert("location", frame=frame)
        if bone.rotation_mode == 'QUATERNION':
            bone.keyframe_insert("rotation_quaternion", frame=frame)
        else:
            bone.keyframe_insert("rotation_euler", frame=frame)


def make_action(rig, name, keys):
    """keys: [(кадр, функция позы, kwargs)]."""
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = action
    previous = {}
    for frame, pose, kwargs in keys:
        reset_pose(rig)
        pose(rig, **kwargs)
        # Соседние ключи — в одной полусфере кватернионов: иначе большой поворот (переворот в броске)
        # интерполируется «длинной дорогой» через обратное вращение.
        for bone in controls(rig):
            if bone.rotation_mode != 'QUATERNION':
                continue
            q = bone.rotation_quaternion.copy()
            if bone.name in previous and q.dot(previous[bone.name]) < 0:
                q.negate()
                bone.rotation_quaternion = q
            previous[bone.name] = q
        key_pose(rig, frame)
    return action


def build_actions(rig):
    use_fk(rig)
    actions = [
        # Стойка: петля 60 кадров, лёгкое покачивание и дыхание.
        make_action(rig, "Idle", [
            (0, stance, {}),
            (30, stance, {"bob": -0.012, "breathe": 1.5}),
            (60, stance, {}),
        ]),
        # Джеб: выпрямление 5 кадров, удержание до 8, возврат к 18.
        make_action(rig, "Jab", [
            (0, stance, {}),
            (5, jab_extended, {}),
            (8, jab_extended, {}),
            (18, stance, {}),
        ]),
        # Фронт-кик задней ногой: колено вверх 6, удар 9, удержание 13, возврат 29.
        make_action(rig, "FrontKick", [
            (0, stance, {}),
            (6, kick_chamber, {}),
            (9, kick_extended, {}),
            (13, kick_extended, {}),
            (21, kick_chamber, {}),
            (29, stance, {}),
        ]),
        # Броски (задняя подножка, через бедро) — build_throw_actions.
        # Посох. Длины = кадры приёмов (замах + активные + восстановление): выпад 12+4+20, размах 16+6+26, подсечка 14+5+24.
        make_action(rig, "StaffIdle", [
            (0, staff_stance, {}),
            (30, staff_stance, {"bob": -0.015, "breathe": 2.0}),
            (60, staff_stance, {}),
        ]),
        make_action(rig, "StaffThrust", [
            (0, staff_stance, {}),
            (8, staff_thrust, {"phase": "wind"}),
            (12, staff_thrust, {"phase": "hit"}),
            (16, staff_thrust, {"phase": "hit"}),
            (26, staff_thrust, {"phase": "wind"}),
            (36, staff_stance, {}),
        ]),
        make_action(rig, "StaffSwing", [
            (0, staff_stance, {}),
            (10, staff_swing, {"phase": "wind"}),
            (16, staff_swing, {"phase": "hit"}),
            (19, staff_swing, {"phase": "mid"}),
            (22, staff_swing, {"phase": "follow"}),
            (34, staff_stance, {}),
            (48, staff_stance, {}),
        ]),
        make_action(rig, "StaffSweep", [
            (0, staff_stance, {"crouched": True}),
            (8, staff_sweep, {"phase": "wind"}),
            (14, staff_sweep, {"phase": "hit"}),
            (17, staff_sweep, {"phase": "mid"}),
            (19, staff_sweep, {"phase": "follow"}),
            (30, staff_stance, {"crouched": True}),
            (43, staff_stance, {"crouched": True}),
        ]),
        # Защита посохом (этап 9Б): блок держится на последнем кадре, удар в блок, парирование = parryTotalFrames (24).
        make_action(rig, "StaffBlock", [
            (0, staff_stance, {}),
            (6, staff_block, {}),
            (12, staff_block, {}),
        ]),
        make_action(rig, "StaffBlockHit", [
            (0, staff_block, {}),
            (4, staff_block, {"phase": "hit"}),
            (12, staff_block, {}),
        ]),
        make_action(rig, "StaffParry", [
            (0, staff_stance, {}),
            (5, staff_parry, {"phase": "out"}),
            (11, staff_parry, {"phase": "across"}),
            (18, staff_stance, {}),
            (24, staff_stance, {}),
        ]),
        # Айкидо: перенаправление после парирования.
        make_action(rig, "Redirect", [
            (0, stance, {}),
            (4, redirect, {"phase": "receive"}),
            (11, redirect, {"phase": "pivot"}),
            (18, redirect, {"phase": "cut"}),
            (22, redirect, {"phase": "cut"}),
            (32, redirect, {"phase": "recover"}),
            (42, stance, {}),
        ]),
        make_action(rig, "Redirected", [
            (0, redirected, {"phase": "pulled"}),
            (7, redirected, {"phase": "off"}),
            (14, redirected, {"phase": "flip"}),
            (18, redirected, {"phase": "over"}),
            (22, redirected, {"phase": "flat"}),
        ]),
        # Клинч и партер (этап 10Г). Длины — как у навыков в CG_Hero (клип растягивается на навык / держится как поза).
        make_action(rig, "ClinchHold", [(0, clinch_hold, {}), (30, clinch_hold, {"breathe": 2.0}), (60, clinch_hold, {})]),
        make_action(rig, "ClinchHeld", [(0, clinch_held, {}), (30, clinch_held, {"bend": 40.0}), (60, clinch_held, {})]),
        make_action(rig, "ClinchKnee", [(0, clinch_knee, {"up": False}), (7, clinch_knee, {}), (12, clinch_knee, {}), (16, clinch_knee, {"up": False})]),
        make_action(rig, "ClinchKneed", [(0, clinch_held, {}), (5, clinch_held, {"bend": 60.0}), (16, clinch_held, {})]),
        make_action(rig, "BackHold", [(0, back_hold, {}), (60, back_hold, {})]),
        make_action(rig, "BackHeld", [(0, back_held, {}), (60, back_held, {})]),
        make_action(rig, "GroundSideTop", [(0, ground_side_top, {}), (30, ground_side_top, {"lean": 38.0}), (60, ground_side_top, {})]),
        make_action(rig, "GroundMountTop", [(0, ground_mount_top, {}), (30, ground_mount_top, {"lean": 13.0}), (60, ground_mount_top, {})]),
        make_action(rig, "GroundPunch", [(0, ground_punch, {"phase": "load"}), (8, ground_punch, {"phase": "hit"}), (14, ground_punch, {"phase": "load"})]),
        make_action(rig, "GroundArmlock", [(0, ground_side_top, {}), (16, ground_armlock, {}), (72, ground_armlock, {"pull": 1.0})]),
        make_action(rig, "GroundChoke", [(0, ground_mount_top, {}), (20, ground_choke, {}), (96, ground_choke, {"squeeze": 1.0})]),
    ]
    return actions


# ---------------------------------------------------------------- превью и экспорт

def render_previews(rig, folder):
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 640
    scene.render.resolution_y = 640
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'MATERIAL'

    camera_data = bpy.data.cameras.new("PreviewCam")
    camera = bpy.data.objects.new("PreviewCam", camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera

    shots = [(None, 0), ("Idle", 0), ("Jab", 5), ("FrontKick", 6), ("FrontKick", 9),
             ("HipThrow", 14), ("HipThrow", 22), ("HipThrown", 8), ("HipThrown", 16), ("HipThrown", 24),
             ("BackThrow", 26), ("BackThrown", 18),
             ("StaffIdle", 0), ("StaffThrust", 8), ("StaffThrust", 12), ("StaffSwing", 10), ("StaffSwing", 16),
             ("StaffSwing", 22), ("StaffSweep", 8), ("StaffSweep", 14), ("StaffSweep", 19),
             ("StaffBlock", 12), ("StaffBlockHit", 4), ("StaffParry", 5), ("StaffParry", 11),
             ("Redirect", 4), ("Redirect", 11), ("Redirect", 18), ("Redirected", 7), ("Redirected", 14), ("Redirected", 18), ("Redirected", 22),
             ("ClinchHold", 0), ("ClinchHeld", 0), ("ClinchKnee", 9), ("BackHold", 0), ("GroundSideTop", 0), ("GroundMountTop", 0),
             ("GroundPunch", 8), ("GroundArmlock", 60), ("GroundChoke", 80)]
    custom = os.environ.get("PM_SHOTS")
    if custom:
        shots = [(part.split(":")[0], int(f)) for part in custom.split(";") for f in part.split(":")[1].split(",")]
    views = {"side": Vector((3.4, -0.3, 1.0)), "front34": Vector((2.2, -2.6, 1.2))}
    for action_name, frame in shots:
        rig.animation_data.action = bpy.data.actions[action_name] if action_name else None
        if action_name is None:
            reset_pose(rig)
            action_name = "Rest"
        scene.frame_set(frame)
        for view_name, position in views.items():
            camera.location = position
            direction = Vector((0, -0.2, 0.9)) - position
            camera.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
            scene.render.filepath = os.path.join(folder, f"{action_name}_{frame:02d}_{view_name}.png")
            bpy.ops.render.render(write_still=True)

    bpy.data.objects.remove(camera, do_unlink=True)


def export_fbx(rig, meshes, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    rig.animation_data.action = None
    reset_pose(rig)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    for mesh in meshes:
        mesh.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        use_armature_deform_only=True,
        add_leaf_bones=False,
        armature_nodetype='NULL',
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        axis_forward='-Z',
        axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
    )
    print("FBX exported:", path)


def main():
    clear_scene()
    meta = build_metarig()
    rig = generate_rig(meta)
    broken = fix_def_hierarchy(rig)
    mannequin = build_mannequin(rig)
    staff = build_staff(rig)
    actions = build_actions(rig) + build_combat_actions(rig) + build_throw_actions(rig)
    print("ACTIONS:", [(a.name, tuple(a.frame_range)) for a in actions])
    print("RESULT deform bones:", sum(1 for b in rig.data.bones if b.use_deform), "broken:", broken)

    if PREVIEW_DIR:
        render_previews(rig, PREVIEW_DIR)
    if OUT_BLEND:
        os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
        rig.animation_data.action = bpy.data.actions["Idle"]
        bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
        print("BLEND saved:", OUT_BLEND)
    if OUT_FBX:
        export_fbx(rig, [mannequin, staff], OUT_FBX)


main()
