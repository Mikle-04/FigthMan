"""
Путь мастера — здание додзё для арены «Сад при додзё» (этап 10Е). Всё процедурное и своё.

Запуск (без окна):
  blender --background --factory-startup --python ArtSource/Blender/build_dojo_hall.py -- <out.fbx> [<превью.png>]

Объекты:
  DojoHall    главный зал 13 × 9 м: каменный цоколь со ступенями, тёмный каркас (столбы, балки в два яруса,
              кронштейны под свесом), фасад из сёдзи с открытым центральным пролётом, белая штукатурка над ними,
              вальмовая крыша с вогнутым профилем, поднятыми углами, рядами черепицы в геометрии, коньком и рёбрами.
  GardenWall  секция стены сада 4 м: каменное основание, белая стена, тёмный пояс, черепичный гребень.
Фасад смотрит в −Y Blender (в Unity — к камере). Материалы по имени заменяет генератор арены в Unity.
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_FBX = ARGS[0] if len(ARGS) > 0 and ARGS[0] else None
PREVIEW = ARGS[1] if len(ARGS) > 1 and ARGS[1] else None

COLORS = {
    "Foundation": (0.5, 0.5, 0.5), "DarkWood": (0.2, 0.14, 0.1), "DeckWood": (0.5, 0.36, 0.24),
    "Plaster": (0.92, 0.9, 0.86), "ShojiPaper": (0.96, 0.94, 0.88), "RoofKawara": (0.3, 0.33, 0.38),
    "Interior": (0.1, 0.08, 0.06),
}
ORDER = list(COLORS)


class Builder:
    """Меш с гранями по материалам (индекс = порядок в COLORS)."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.verify()
        self.open = set()  # открытые поверхности (скаты, подшивка): ориентацию задаёт grid, пересчёт её не трогает

    def tag(self, faces, mat):
        for f in faces:
            f.material_index = ORDER.index(mat)

    def box(self, mat, center, size):
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        bmesh.ops.scale(self.bm, vec=Vector(size), verts=res["verts"])
        bmesh.ops.translate(self.bm, vec=Vector(center), verts=res["verts"])
        self.tag({f for v in res["verts"] for f in v.link_faces}, mat)

    def span(self, mat, x0, x1, y0, y1, z0, z1):
        self.box(mat, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)))

    def tube(self, mat, points, radius, segments=8):
        for a, b in zip(points, points[1:]):
            d = b - a
            res = bmesh.ops.create_cone(self.bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=d.length)
            rot = Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
            bmesh.ops.transform(self.bm, matrix=rot, verts=res["verts"])
            bmesh.ops.translate(self.bm, vec=(a + b) / 2, verts=res["verts"])
            self.tag({f for v in res["verts"] for f in v.link_faces}, mat)

    def grid(self, mat, nu, nv, point, flip=False):
        """Поверхность по функции point(i/nu, j/nv) → Vector; UV — в метрах по сетке."""
        rows = [[self.bm.verts.new(point(i / nu, j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]
        faces = []
        for j in range(nv):
            for i in range(nu):
                quad = [rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]]
                faces.append(self.bm.faces.new(quad[::-1] if flip else quad))
        self.tag(faces, mat)
        self.open.update(faces)
        return rows

    def finish(self, name):
        mesh = bpy.data.meshes.new(name)
        bmesh.ops.recalc_face_normals(self.bm, faces=[f for f in self.bm.faces if f not in self.open])
        self.bm.normal_update()
        self.bm.to_mesh(mesh)
        self.bm.free()
        for m in ORDER:
            mat = bpy.data.materials.get(m) or bpy.data.materials.new(m)
            mat.diffuse_color = (*COLORS[m], 1)
            mesh.materials.append(mat)
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        for p in mesh.polygons:
            p.use_smooth = p.material_index == ORDER.index("RoofKawara")
        return obj


# ---------------------------------------------------------------- крыша

def hip_roof(b, xe, ye, yc, ze, zr, xr, upturn, thickness=0.3):
    """
    Вальмовая крыша с вогнутым профилем (пологая у свеса, крутая у конька) и поднятыми углами.
    Черепица — в геометрии: желобки поперёк ската и ступеньки рядов вдоль. Снизу — дощатая подшивка, по краю — доска свеса.
    """
    def height(v, edge):
        return ze + (zr - ze) * v ** 1.7 + upturn * edge ** 3 * (1 - v) ** 2

    def tiles(across, along, edge=0.0):
        channel = abs(math.sin(math.pi * across / 0.3)) * 0.1        # полукруглые черепицы
        row = (along / 0.32) % 1.0 * 0.06                              # нахлёст рядов
        fade = max(0.0, min(1.0, (1.0 - edge) / 0.04))                 # к ребру вальмы — на нет: скаты сходятся без щели
        return (channel + row) * fade

    def front(sign):
        def p(s, t):
            u = s * 2 - 1
            hx = xe + (xr - xe) * t
            y = yc + sign * (ye + (0.18 - ye) * t)
            return Vector((u * hx, y, height(t, abs(u)) + tiles(u * hx, t * ye, abs(u))))
        return p

    def side(sign):
        def p(s, t):
            w = s * 2 - 1
            hy = ye + (0.18 - ye) * t
            x = sign * (xe + (xr - xe) * t)
            return Vector((x, yc + w * hy, height(t, abs(w)) + tiles(w * hy, t * (xe - xr), abs(w))))
        return p

    for sign in (-1, 1):
        b.grid("RoofKawara", 180, 46, front(sign), flip=sign > 0)
        b.grid("RoofKawara", 120, 46, side(sign), flip=sign < 0)

    # Подшивка снизу (видна с низкой боевой камеры) и доска свеса по периметру.
    def under(fn):
        def p(s, t):
            v = fn(s, t)
            return Vector((v.x, v.y, v.z - thickness - tiles(0, 0) * 0 - 0.06))
        return p

    def plain_front(sign):
        def p(s, t):
            u = s * 2 - 1
            hx = xe + (xr - xe) * t
            return Vector((u * hx, yc + sign * (ye + (0.18 - ye) * t), height(t, abs(u))))
        return p

    def plain_side(sign):
        def p(s, t):
            w = s * 2 - 1
            hy = ye + (0.18 - ye) * t
            return Vector((sign * (xe + (xr - xe) * t), yc + w * hy, height(t, abs(w))))
        return p

    for sign in (-1, 1):
        b.grid("DarkWood", 60, 12, under(plain_front(sign)), flip=sign < 0)
        b.grid("DarkWood", 40, 12, under(plain_side(sign)), flip=sign > 0)
        # доска свеса — лента по нижнему краю ската
        # доска свеса смотрит наружу (по формулам: без разворота фронтальная лента смотрит в +Y, боковая — в −X)
        b.grid("DarkWood", 180, 1, lambda s, t, sg=sign: front(sg)(s, 0) * (1 - t) + (plain_front(sg)(s, 0) - Vector((0, 0, thickness + 0.06))) * t, flip=sign < 0)
        b.grid("DarkWood", 120, 1, lambda s, t, sg=sign: side(sg)(s, 0) * (1 - t) + (plain_side(sg)(s, 0) - Vector((0, 0, thickness + 0.06))) * t, flip=sign > 0)

    def soffit(x, y):
        """Высота подшивки (низа крыши) над точкой (x, y)."""
        dx, dy = abs(x), abs(y - yc)
        tf = max(0.0, min(1.0, (ye - dy) / (ye - 0.18)))
        hx = xe + (xr - xe) * tf
        if dx <= hx:
            z = height(tf, dx / hx)
        else:
            ts = max(0.0, min(1.0, (xe - dx) / (xe - xr)))
            hy = ye + (0.18 - ye) * ts
            z = height(ts, min(1.0, dy / hy))
        return z - thickness - 0.06

    # Торцы черепицы по краю свеса: круглый торец на каждом желобке — толщина и «зубчатый» край крыши.
    def caps(edge_point, count_len, sign_dir):
        n = int(count_len / 0.3)
        for k in range(n):
            s0 = (k + 0.5) / n
            p = edge_point(s0, 0.0)
            if abs(s0 * 2 - 1) > 0.95:
                continue  # у рёбер вальм черепица сходит на нет
            q = edge_point(s0, 0.035)
            d = (q - p).normalized()  # вверх по скату
            base = p + Vector((0, 0, 0.05))
            b.tube("RoofKawara", [base + d * 0.3, base - d * 0.07], 0.085, segments=10)

    for sign in (-1, 1):
        caps(front(sign), 2 * xe, sign)
        caps(side(sign), 2 * ye, sign)

    # Конёк с торцевыми «они-гавара» и рёбра по вальмам.
    b.span("RoofKawara", -xr - 0.35, xr + 0.35, yc - 0.32, yc + 0.32, zr - 0.05, zr + 0.42)
    b.span("RoofKawara", -xr - 0.45, xr + 0.45, yc - 0.22, yc + 0.22, zr + 0.42, zr + 0.52)
    for sx in (-1, 1):
        b.span("RoofKawara", sx * (xr + 0.35) - 0.16, sx * (xr + 0.35) + 0.16, yc - 0.4, yc + 0.4, zr - 0.1, zr + 0.75)
        for sy in (-1, 1):
            pts = [Vector((sx * (xe + (xr - xe) * t), yc + sy * (ye + (0.18 - ye) * t), height(t, 1) + 0.12)) for t in [k / 12 for k in range(13)]]
            b.tube("RoofKawara", pts, 0.14)
    return soffit


# ---------------------------------------------------------------- зал

def dojo_hall():
    b = Builder()
    # Цоколь из каменной кладки и ступени по центру фасада.
    b.span("Foundation", -6.8, 6.8, -4.6, 4.6, 0.0, 0.7)
    for k in range(3):
        b.span("Foundation", -1.7, 1.7, -4.6 - 0.36 * (k + 1), -4.6, 0.0, 0.7 - 0.233 * (k + 1) + 0.233)
    # Пол зала и веранды.
    b.span("DeckWood", -6.4, 6.4, -4.35, 4.3, 0.7, 0.8)

    floor, top = 0.8, 4.0
    xs = [-5.6 + i * 2.24 for i in range(6)]
    front_y, porch_y, back_y = -3.0, -4.15, 3.4

    # Столбы: веранда, фасад, тыл, бока.
    for x in xs:
        for y in (porch_y, front_y, back_y):
            b.span("DarkWood", x - 0.15, x + 0.15, y - 0.15, y + 0.15, floor, top)
    for y in (-1.2, 1.2):
        for x in (-5.6, 5.6):
            b.span("DarkWood", x - 0.15, x + 0.15, y - 0.15, y + 0.15, floor, top)

    # Балки в два яруса по периметру и над верандой.
    for z0, z1 in ((2.7, 2.86), (3.55, 3.8), (3.88, 4.1)):
        for y in (front_y, back_y):
            b.span("DarkWood", -5.75, 5.75, y - 0.17, y + 0.17, z0, z1)
        for x in (-5.6, 5.6):
            b.span("DarkWood", x - 0.17, x + 0.17, front_y, back_y, z0, z1)
    b.span("DarkWood", -5.75, 5.75, porch_y - 0.17, porch_y + 0.17, 3.55, 4.1)

    # Кронштейны: блоки над столбами веранды и консоли под свес.
    for x in xs:
        b.span("DarkWood", x - 0.22, x + 0.22, porch_y - 0.22, porch_y + 0.22, 4.1, 4.26)
        b.span("DarkWood", x - 0.1, x + 0.1, porch_y - 1.3, front_y + 0.1, 4.26, 4.44)
        b.span("DarkWood", x - 0.16, x + 0.16, porch_y - 1.32, porch_y - 1.0, 4.2, 4.5)

    # Фасад: сёдзи между столбами, центральный пролёт открыт в тёмный зал, над ними — штукатурка.
    for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
        if i == 2:
            continue  # центральный пролёт открыт — внутри настоящий зал
        a, c = x0 + 0.15, x1 - 0.15
        b.span("ShojiPaper", a, c, front_y - 0.02, front_y + 0.02, floor + 0.3, 2.7)
        b.span("DarkWood", a, c, front_y - 0.06, front_y + 0.06, floor, floor + 0.3)  # нижняя доска
        for k in range(1, 4):
            xk = a + (c - a) * k / 4
            b.span("DarkWood", xk - 0.022, xk + 0.022, front_y - 0.05, front_y - 0.02, floor + 0.3, 2.7)
        for k in range(1, 4):
            zk = floor + 0.3 + (2.7 - floor - 0.3) * k / 4
            b.span("DarkWood", a, c, front_y - 0.05, front_y - 0.02, zk - 0.022, zk + 0.022)
    for x0, x1 in zip(xs, xs[1:]):
        b.span("Plaster", x0 + 0.15, x1 - 0.15, front_y - 0.04, front_y + 0.04, 2.86, 3.55)

    # Интерьер зала: дощатый потолок с тёмными рейками (закрывает изнанку крыши),
    # полка-камидана с малым святилищем и свиток на задней стене.
    b.span("DeckWood", -5.6, 5.6, front_y, back_y, 3.47, 3.52)
    k = -5.6 + 0.9
    while k < 5.6:
        b.span("DarkWood", k - 0.04, k + 0.04, front_y, back_y, 3.42, 3.47)
        k += 0.9
    for yb in (front_y + 2.1, front_y + 4.2):
        b.span("DarkWood", -5.6, 5.6, yb - 0.04, yb + 0.04, 3.42, 3.47)
    wall = back_y - 0.06
    b.span("DarkWood", -1.0, 1.0, wall - 0.36, wall, 2.2, 2.28)                   # полка
    b.span("DarkWood", -0.9, -0.84, wall - 0.3, wall, 2.0, 2.2)                   # кронштейны полки
    b.span("DarkWood", 0.84, 0.9, wall - 0.3, wall, 2.0, 2.2)
    b.span("DeckWood", -0.32, 0.32, wall - 0.3, wall - 0.05, 2.28, 2.62)          # святилище
    b.span("DarkWood", -0.4, 0.4, wall - 0.34, wall - 0.02, 2.62, 2.68)           # его крыша
    b.span("ShojiPaper", -2.75, -2.15, wall - 0.03, wall - 0.01, 0.95, 2.15)      # свиток
    for zr in (0.92, 2.18):
        b.span("DarkWood", -2.8, -2.1, wall - 0.05, wall - 0.01, zr - 0.025, zr + 0.025)
    # Бока и тыл — штукатурка с тёмной нижней панелью.
    for x in (-5.6, 5.6):
        b.span("Plaster", x - 0.06, x + 0.06, front_y, back_y, floor + 0.9, 3.55)
        b.span("DarkWood", x - 0.07, x + 0.07, front_y, back_y, floor, floor + 0.9)
    b.span("Plaster", -5.6, 5.6, back_y - 0.06, back_y + 0.06, floor, 3.55)

    xe, ye, yc = 7.7, 5.9, -0.3
    soffit = hip_roof(b, xe=xe, ye=ye, yc=yc, ze=4.35, zr=7.6, xr=3.4, upturn=0.5)

    # Стена над верхней балкой до самой крыши (без просвета под вогнутым скатом): белые панели по периметру зала.
    step = 0.25
    for y in (front_y, back_y):
        x = -5.75
        while x < 5.75 - 1e-6:
            x1 = min(x + step, 5.75)
            b.span("Plaster", x, x1, y - 0.07, y + 0.07, 4.05, soffit((x + x1) / 2, y) + 0.03)
            x = x1
    for xw in (-5.75, 5.75):
        y = front_y
        while y < back_y - 1e-6:
            y1 = min(y + step, back_y)
            b.span("Plaster", xw - 0.07, xw + 0.07, y, y1, 4.05, soffit(xw, (y + y1) / 2) + 0.03)
            y = y1

    # Стропила (тáруки) под свесом: частый ряд тёмных брусьев от стены к краю свеса, по изгибу подшивки.
    def rafter(points):
        b.tube("DarkWood", [Vector((p.x, p.y, soffit(p.x, p.y) - 0.07)) for p in points], 0.06, segments=4)

    x = -5.6
    while x <= 5.6 + 1e-6:
        for y0, y1 in ((front_y, yc - ye + 0.12), (back_y, yc + ye - 0.12)):
            rafter([Vector((x, y0 + (y1 - y0) * k / 8, 0)) for k in range(9)])
        x += 0.42
    y = front_y + 0.2
    while y <= back_y - 0.2:
        for x0, x1 in ((-5.75, -xe + 0.12), (5.75, xe - 0.12)):
            rafter([Vector((x0 + (x1 - x0) * k / 6, y, 0)) for k in range(7)])
        y += 0.42
    return b.finish("DojoHall")


def garden_wall(length=4.0):
    b = Builder()
    h = length / 2
    b.span("Foundation", -h, h, -0.34, 0.34, 0.0, 0.5)
    b.span("Plaster", -h, h, -0.24, 0.24, 0.5, 2.3)
    b.span("DarkWood", -h, h, -0.27, 0.27, 2.3, 2.4)
    for sign in (-1, 1):
        b.grid("RoofKawara", 40, 6, lambda s, t, sg=sign: Vector((-h + s * length, sg * (0.6 - 0.58 * t),
                                                                   2.42 + 0.34 * t ** 1.4 + abs(math.sin(math.pi * (-h + s * length) / 0.3)) * 0.04)),
               flip=sign > 0)
        b.grid("DarkWood", 8, 2, lambda s, t, sg=sign: Vector((-h + s * length, sg * (0.6 - 0.58 * t), 2.36 + 0.34 * t ** 1.4)),
               flip=sign < 0)
    b.tube("RoofKawara", [Vector((-h, 0, 2.8)), Vector((h, 0, 2.8))], 0.1)
    return b.finish("GardenWall")


bpy.ops.wm.read_factory_settings(use_empty=True)
objs = [dojo_hall(), garden_wall()]
print("OBJECTS:", [(o.name, len(o.data.vertices)) for o in objs])

if PREVIEW:
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x, scene.render.resolution_y = 1200, 700
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'MATERIAL'
    objs[1].location = (10.5, -1.0, 0)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = (4, -24, 4.5)
    target = Vector((1.5, 0, 3.0))
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)
    objs[1].location = (0, 0, 0)
    bpy.data.objects.remove(cam, do_unlink=True)

if OUT_FBX:
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', path_mode='STRIP')
    print("FBX:", OUT_FBX)
