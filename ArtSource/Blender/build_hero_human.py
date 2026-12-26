"""
Путь мастера — человеческая модель героя на действующем Rigify (этап 10А).

Запуск (без окна; аддон MPFB должен быть установлен и включён, поэтому без --factory-startup):
  blender --background ArtSource/Blender/Mannequin.blend --python ArtSource/Blender/build_hero_human.py -- \
      <out Hero_Human.blend | ""> <out Hero_Human.fbx | ""> [<папка превью>] [<папка текстур>]

Что делает:
  1. Открывает Mannequin.blend: наш риг Mannequin_Rig (Rigify, DEF-иерархия, рест — Т-поза, 1,8 м) не меняется.
  2. MPFB создаёт человека (CC0): мужчина ~33 лет, восточноазиатский тип, сухое спортивное телосложение
     (макро-параметры ниже — черновик под утверждённый арт ArtSource/Reference/Hero_Approved_Concept.png).
  3. Ставит встроенную заготовку Rigify MPFB (с её CC0-весами) и надевает ассеты MakeHuman system assets (CC0):
     короткие тёмные волосы, брови, ресницы, глаза, ВРЕМЕННУЮ нейтральную одежду (одежда не утверждена).
  4. Перенос на наш скелет: веса сливаются в наши деформирующие кости (половинки .001, хелперы, лицо → основная
     кость / голова); заготовка MPFB ставится в позу, где каждая её кость совпадает с ORG-костью нашего рига
     (начало, направление, длина), — эта поза запекается в сетку. Сетка оказывается ровно в нашей рест-позе.
  5. Группы весов переименовываются в DEF-*, не более 4 влияний на вершину (Unity), меши привязаны к Mannequin_Rig.
  6. Сохраняет Hero_Human.blend и Hero_Human.fbx (только DEF-кости, без анимаций — клипы берутся из Mannequin.fbx
     через Humanoid). Mannequin.fbx и его GUID не трогаются.

Вариант противника-прототипа (тот же риг, временная вариация тела/лица/материалов, посох Staff_Mesh остаётся):
  HERO_VARIANT=enemy blender ... -- <Enemy_StaffFighter.blend> <Enemy_StaffFighter.fbx> [превью] [текстуры]
"""

import importlib
import math
import os
import re
import shutil
import sys
from collections import defaultdict

import bpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_BLEND = ARGS[0] if len(ARGS) > 0 and ARGS[0] else None
OUT_FBX = ARGS[1] if len(ARGS) > 1 and ARGS[1] else None
PREVIEW_DIR = ARGS[2] if len(ARGS) > 2 and ARGS[2] else None
TEXTURE_DIR = ARGS[3] if len(ARGS) > 3 and ARGS[3] else None

import addon_utils

addon_utils.enable("rigify", default_set=True)  # заготовка MPFB «rigify.human» требует Rigify
mpfb = importlib.import_module("bl_ext.blender_org.mpfb.services")
HumanService, LocationService = mpfb.HumanService, mpfb.LocationService

RIG_NAME = "Mannequin_Rig"
VARIANT = os.environ.get("HERO_VARIANT", "hero")
PREFIX = "Hero_" if VARIANT == "hero" else "Enemy_"
TARGET_TOP = 1.80 if VARIANT == "hero" else 1.77   # макушка, м

# Черновик внешности (утверждает владелец). Значения MPFB 0..1; возраст 0.5 = 25 лет, 1.0 = 90.
MACROS = {
    "gender": 1.0,
    "age": 0.57,          # ≈ 34 года
    "muscle": 0.8,        # сухое спортивное
    "weight": 0.35,       # без лишнего веса
    "proportions": 0.75,  # естественные «идеальные» пропорции
    "height": 0.5,        # подбирается под 1,8 м
    "cupsize": 0.5,
    "firmness": 0.5,
    "race": {"asian": 1.0, "caucasian": 0.0, "african": 0.0},
}

# Черновик лица и корпуса под арт (утверждает владелец): высокие скулы, худые щёки, чёткая челюсть,
# продолговатая голова; торс клином. Значения — веса морфов MPFB (0..1).
SHAPE = {
    "l-cheek-bones-incr": 0.55, "r-cheek-bones-incr": 0.55,
    "l-cheek-volume-decr": 1.0, "r-cheek-volume-decr": 1.0,
    "head-fat-decr": 1.0, "head-oval": 0.6, "head-scale-horiz-decr": 0.35,
    "chin-prominent-incr": 0.4, "chin-width-decr": 0.15, "chin-bones-incr": 0.3,
    "mouth-scale-horiz-decr": 0.2, "mouth-lowerlip-volume-decr": 0.4, "mouth-upperlip-volume-decr": 0.3,
    "l-eye-scale-incr": 0.2, "r-eye-scale-incr": 0.2,
    "neck-double-decr": 0.6,
    "torso-vshape-incr": 0.45, "measure-waist-circ-decr": 0.3,
}

USER_DATA = LocationService.get_user_data()
ASSETS = {  # (тип MPFB, файл относительно данных MPFB)
    "Hair": ("Hair", "hair/short04/short04.mhclo"),
    "Eyebrows": ("Eyebrows", "eyebrows/eyebrow001/eyebrow001.mhclo"),
    "Eyelashes": ("Eyelashes", "eyelashes/eyelashes01/eyelashes01.mhclo"),
    "Eyes": ("Eyes", "eyes/high-poly/high-poly.mhclo"),
    "Clothes": ("Clothes", "clothes/male_casualsuit06/male_casualsuit06.mhclo"),  # ВРЕМЕННО
}
SKIN = "skins/young_asian_male/young_asian_male.mhmat"
CLOTHES_COLOR = (0.16, 0.16, 0.17, 1)  # нейтральный тёмно-серый (одежда не утверждена)

if VARIANT == "enemy":
    # Противник-прототип: старше, тяжелее и коренастее героя — силуэт различим. Временно, до утверждения лица героя.
    MACROS.update({"age": 0.66, "muscle": 0.7, "weight": 0.6, "proportions": 0.55})
    MACROS["race"] = {"asian": 0.5, "caucasian": 0.5, "african": 0.0}
    SHAPE = {
        "head-square": 0.5, "chin-width-incr": 0.4, "chin-bones-incr": 0.4,
        "l-cheek-bones-incr": 0.2, "r-cheek-bones-incr": 0.2, "nose-scale-horiz-incr": 0.3,
        "torso-scale-horiz-incr": 0.3, "measure-shoulder-dist-incr": 0.3,
    }
    ASSETS["Hair"] = ("Hair", "hair/short01/short01.mhclo")
    ASSETS["Eyebrows"] = ("Eyebrows", "eyebrows/eyebrow007/eyebrow007.mhclo")
    ASSETS["Clothes"] = ("Clothes", "clothes/male_casualsuit02/male_casualsuit02.mhclo")  # ВРЕМЕННО
    SKIN = "skins/middleage_asian_male/middleage_asian_male.mhmat"
    CLOTHES_COLOR = (0.12, 0.15, 0.24, 1)  # тёмно-синий, как прежний цвет бойца с посохом

# Вспомогательные кости весов MPFB → наша кость.
HELPERS = {"elbow": "forearm", "knee": "shin", "pelvis": "thigh", "shoulder": "upper_arm"}


def log(*args):
    print("HERO:", *args)


def ctx(obj):
    return bpy.context.temp_override(object=obj, active_object=obj, selected_objects=[obj], selected_editable_objects=[obj])


# ---------------------------------------------------------------- человек MPFB

def body_top(basemesh):
    deps = bpy.context.evaluated_depsgraph_get()
    ev = basemesh.evaluated_get(deps)
    mesh = ev.to_mesh()
    top = max((ev.matrix_world @ v.co).z for v in mesh.vertices)
    ev.to_mesh_clear()
    return top


def create_human(height):
    macros = dict(MACROS)
    macros["height"] = height
    return HumanService.create_human(macro_detail_dict=macros)


def make_human():
    """Подбор макро «рост», чтобы макушка была на 1,8 м — тогда перенос на наш скелет почти не растягивает тело."""
    h0, h1 = 0.5, 0.7
    a = create_human(h0)
    t0 = body_top(a)
    bpy.data.objects.remove(a, do_unlink=True)
    b = create_human(h1)
    t1 = body_top(b)
    bpy.data.objects.remove(b, do_unlink=True)
    h = max(0.0, min(1.0, h0 + (TARGET_TOP - t0) * (h1 - h0) / (t1 - t0)))
    human = create_human(h)
    TargetService = mpfb.TargetService
    for target, weight in SHAPE.items():
        TargetService.load_target(human, TargetService.target_full_path(target), weight=weight)
    log(f"рост: макро {h:.3f} → макушка {body_top(human):.3f} м (0.5 → {t0:.3f}, 0.7 → {t1:.3f})")
    return human


# ---------------------------------------------------------------- перенос на наш скелет

def our_base(name, meta, ours):
    """Имя нашей деформирующей кости (без DEF-) для группы весов MPFB, или None."""
    n = name[4:] if name.startswith("DEF-") else name
    m = re.match(r"^(elbow|knee|pelvis|shoulder)-helper(?:\.front)?\.([LR])$", n)
    if m:
        n = f"{HELPERS[m.group(1)]}.{m.group(2)}"
    if n.startswith("eye_master"):
        n = "spine.006"
    if "DEF-" + n in ours:
        return n
    stripped = re.sub(r"\.00\d$", "", n)  # половинки DEF-upper_arm.L.001 и т. п.
    if stripped != n and "DEF-" + stripped in ours:
        return stripped
    bone = meta.data.bones.get(n) or meta.data.bones.get(stripped)
    while bone is not None:  # лицо, грудь, пятка… → ближайший предок, который у нас деформирует
        if "DEF-" + bone.name in ours:
            return bone.name
        bone = bone.parent
    return None


def remap_weights(obj, fn, prefix=""):
    """Слить группы по fn(имя) → новое имя; ≤ 4 влияний, нормализация."""
    per_vertex = defaultdict(lambda: defaultdict(float))
    names = {g.index: g.name for g in obj.vertex_groups}
    lost = 0
    for v in obj.data.vertices:
        for ge in v.groups:
            target = fn(names[ge.group])
            if target is not None and ge.weight > 0.0:
                per_vertex[v.index][target] += ge.weight
    for g in list(obj.vertex_groups):
        obj.vertex_groups.remove(g)
    groups = {}
    for vi, ws in per_vertex.items():
        top = sorted(ws.items(), key=lambda kv: kv[1], reverse=True)[:4]
        total = sum(w for _, w in top)
        if total <= 1e-6:
            lost += 1
            continue
        for name, w in top:
            gname = prefix + name
            if gname not in groups:
                groups[gname] = obj.vertex_groups.new(name=gname)
            groups[gname].add([vi], w / total, 'REPLACE')
    unweighted = len(obj.data.vertices) - len(per_vertex)
    return unweighted + lost


def bake_modifiers(obj, keep_armature=True):
    """Запечь форму (shape keys) и все модификаторы, кроме арматуры."""
    if obj.data.shape_keys is not None:
        with ctx(obj):
            bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    for mod in list(obj.modifiers):
        if keep_armature and mod.type == 'ARMATURE':
            continue
        with ctx(obj):
            bpy.ops.object.modifier_apply(modifier=mod.name)


def transfer_matrices(meta, rig):
    """
    Для каждой кости заготовки MPFB с парой ORG-кость в нашем риге — матрица переноса D = M · Rest⁻¹:
    начало кости → начало нашей, ось → ось нашей (минимальный поворот, крен заготовки сохраняется),
    длина → длина нашей (растяжение только вдоль кости). Без позы и иерархии: иначе неравномерный масштаб
    родителя даёт сдвиг (shear) у детей.
    """
    org = rig.data.bones
    result = {}
    for bone in meta.data.bones:
        target = org.get("ORG-" + bone.name)
        if target is None:
            continue
        rest = bone.matrix_local
        src_y = (rest.to_3x3() @ Vector((0, 1, 0))).normalized()
        dst_y = (target.tail_local - target.head_local).normalized()
        rot = src_y.rotation_difference(dst_y).to_matrix()
        scale = Matrix.Diagonal((1.0, target.length / max(bone.length, 1e-6), 1.0))
        m = (rot @ rest.to_3x3() @ scale).to_4x4()
        m.translation = target.head_local
        result[bone.name] = meta.matrix_world @ m @ rest.inverted() @ meta.matrix_world.inverted()
    return result


def skin_to_our_rest(obj, matrices):
    """Сдвинуть вершины по весам (linear blend skinning) матрицами переноса; арматуру MPFB снять."""
    names = {g.index: g.name for g in obj.vertex_groups}
    world = obj.matrix_world.copy()
    inverse = world.inverted()
    missing = set()
    for v in obj.data.vertices:
        p = world @ v.co
        acc = Vector((0.0, 0.0, 0.0))
        total = 0.0
        for ge in v.groups:
            d = matrices.get(names[ge.group])
            if d is None:
                missing.add(names[ge.group])
                continue
            acc += (d @ p) * ge.weight
            total += ge.weight
        if total > 1e-6:
            v.co = inverse @ (acc / total)
    for mod in list(obj.modifiers):
        if mod.type == 'ARMATURE':
            obj.modifiers.remove(mod)
    obj.data.update()
    return missing


# ---------------------------------------------------------------- материалы

def texture_material(name, image_path, color=(0.8, 0.8, 0.8, 1.0), alpha=False, roughness=0.6):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Roughness"].default_value = roughness
    if image_path and os.path.isfile(image_path):
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(image_path, check_existing=True)
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        if alpha:
            mat.node_tree.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
            mat.blend_method = 'HASHED' if hasattr(mat, "blend_method") else None
    return mat


def mhmat_texture(mhmat, key="diffuseTexture"):
    folder = os.path.dirname(mhmat)
    for line in open(mhmat, encoding="utf-8", errors="replace"):
        parts = line.split()
        if len(parts) >= 2 and parts[0] == key:
            path = os.path.join(folder, parts[1])
            return path if os.path.isfile(path) else None
    return None


def set_materials(objects):
    """Раздельные материалы: кожа, глаза, волосы, брови, ресницы, одежда (временная, нейтральная)."""
    skin_tex = mhmat_texture(os.path.join(USER_DATA, SKIN))
    eyes_tex = os.path.join(USER_DATA, "eyes/materials/brown_eye.png")
    textures = {
        "Body": (skin_tex, (0.8, 0.62, 0.5, 1), False, 0.55),
        "Eyes": (eyes_tex if os.path.isfile(eyes_tex) else None, (0.25, 0.16, 0.1, 1), True, 0.2),  # роговица — прозрачные пиксели
        "Hair": (mhmat_texture(os.path.join(USER_DATA, ASSETS["Hair"][1].replace(".mhclo", ".mhmat"))), (0.05, 0.045, 0.04, 1), True, 0.5),
        "Eyebrows": (mhmat_texture(os.path.join(USER_DATA, ASSETS["Eyebrows"][1].replace(".mhclo", ".mhmat"))), (0.05, 0.04, 0.035, 1), True, 0.6),
        "Eyelashes": (mhmat_texture(os.path.join(USER_DATA, ASSETS["Eyelashes"][1].replace(".mhclo", ".mhmat"))), (0.03, 0.03, 0.03, 1), True, 0.6),
        "Clothes": (None, CLOTHES_COLOR, False, 0.85),  # одежда не утверждена
    }
    used = {}
    for obj in objects:
        tex, color, alpha, rough = textures[obj.name[len(PREFIX):]]
        mat = texture_material("M_" + obj.name, tex, color, alpha, rough)
        obj.data.materials.clear()
        obj.data.materials.append(mat)
        used[obj.name] = tex
    if TEXTURE_DIR:
        os.makedirs(TEXTURE_DIR, exist_ok=True)
        for obj_name, tex in used.items():
            if tex:
                shutil.copyfile(tex, os.path.join(TEXTURE_DIR, f"T_{obj_name}{os.path.splitext(tex)[1]}"))
    return used


# ---------------------------------------------------------------- сборка

def build():
    rig = bpy.data.objects[RIG_NAME]
    ours = {b.name for b in rig.data.bones if b.use_deform}
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    removed = ("Mannequin_Mesh", "Staff_Mesh") if VARIANT == "hero" else ("Mannequin_Mesh",)  # противник держит посох
    for name in removed:
        if name in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)

    human = make_human()
    meta = HumanService.add_builtin_rig(human, "rigify.human", import_weights=True)
    skin_path = os.path.join(USER_DATA, SKIN)
    HumanService.set_character_skin(skin_path, human, skin_type="GAMEENGINE")

    parts = {PREFIX + "Body": human}
    for key, (atype, rel) in ASSETS.items():
        path = os.path.join(USER_DATA, rel)
        if not os.path.isfile(path):
            raise SystemExit(f"нет ассета {path}")
        obj = HumanService.add_mhclo_asset(path, human, asset_type=atype, subdiv_levels=0, material_type="MAKESKIN")
        parts[PREFIX + key] = obj

    for name, obj in parts.items():
        bake_modifiers(obj)
        unweighted = remap_weights(obj, lambda g: our_base(g, meta, ours))
        log(f"{name}: вершин {len(obj.data.vertices)}, без весов {unweighted}")

    matrices = transfer_matrices(meta, rig)
    log("кости заготовки с парой в нашем скелете:", len(matrices))
    for name, obj in parts.items():
        missing = skin_to_our_rest(obj, matrices)
        if missing:
            log(f"  {name}: нет пары для групп {sorted(missing)}")
    if os.environ.get("HERO_DEBUG"):
        log("вершин тела выше 1,85 м:", sum(1 for v in human.data.vertices if (human.matrix_world @ v.co).z > 1.85))
    for name, obj in parts.items():
        mw = obj.matrix_world.copy()
        obj.parent = None
        obj.matrix_world = mw
        with ctx(obj):
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        for g in obj.vertex_groups:
            g.name = "DEF-" + g.name
        obj.name = obj.data.name = name
        obj.parent = rig
        obj.matrix_parent_inverse = rig.matrix_world.inverted()
        mod = obj.modifiers.new("Armature", 'ARMATURE')
        mod.object = rig

    bpy.data.objects.remove(meta, do_unlink=True)
    textures = set_materials(parts.values())
    log("текстуры:", {k: os.path.basename(v) if v else None for k, v in textures.items()})
    top = max((o.matrix_world @ Vector(c)).z for o in parts.values() if o.name == PREFIX + "Body" for c in o.bound_box)
    log(f"итог ({VARIANT}): макушка тела {top:.3f} м, мешей {len(parts)}")
    meshes = list(parts.values())
    if "Staff_Mesh" in bpy.data.objects:
        meshes.append(bpy.data.objects["Staff_Mesh"])
    return rig, meshes


# ---------------------------------------------------------------- превью и экспорт

def render_previews(rig, folder):
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items} else 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 720
    scene.render.resolution_y = 960
    if scene.render.engine == 'BLENDER_WORKBENCH':
        scene.display.shading.light = 'STUDIO'
        scene.display.shading.color_type = 'TEXTURE'
    world = scene.world or bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.42, 0.4, 0.4, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    sun = bpy.data.objects.new("Key", bpy.data.lights.new("Key", 'SUN'))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(-30))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
    scene.collection.objects.link(cam)
    scene.camera = cam

    def shoot(name, position, target, lens=50):
        cam.data.lens = lens
        cam.location = position
        cam.rotation_euler = (Vector(target) - Vector(position)).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(folder, name + ".png")
        bpy.ops.render.render(write_still=True)

    shots = [
        (None, 0, "rest_front", (0, -4.2, 1.0), (0, 0, 0.95), 50),
        (None, 0, "rest_side", (4.2, 0, 1.0), (0, 0, 0.95), 50),
        (None, 0, "face_front", (0.0, -0.75, 1.66), (0, 0, 1.64), 85),
        (None, 0, "face_34", (0.45, -0.6, 1.66), (0, 0, 1.64), 85),
        ("Idle", 0, "stance_34", (2.4, -3.0, 1.2), (0, 0, 0.9), 50),
        ("Jab", 6, "jab_side", (3.6, -0.6, 1.1), (0, -0.2, 0.95), 50),
        ("FrontKick", 9, "kick_side", (3.6, -0.6, 1.1), (0, -0.2, 0.95), 50),
    ]
    for action, frame, name, pos, target, lens in shots:
        rig.animation_data.action = bpy.data.actions.get(action) if action else None
        if action is None:
            for pb in rig.pose.bones:
                pb.matrix_basis = Matrix.Identity(4)
        scene.frame_set(frame)
        shoot(name, pos, target, lens)
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.objects.remove(sun, do_unlink=True)


def export_fbx(rig, meshes, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        use_armature_deform_only=True, add_leaf_bones=False, armature_nodetype='NULL',
        primary_bone_axis='Y', secondary_bone_axis='X', axis_forward='-Z', axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', path_mode='STRIP',
        bake_anim=False,
    )
    log("FBX:", path)


def main():
    rig, meshes = build()
    if PREVIEW_DIR:
        render_previews(rig, PREVIEW_DIR)
    if OUT_BLEND:
        bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, copy=True)
        log("BLEND:", OUT_BLEND)
    if OUT_FBX:
        export_fbx(rig, meshes, OUT_FBX)


main()
