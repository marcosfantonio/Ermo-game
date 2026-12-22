# Modelagem modular do Atacarejo.
# Roda com:
#   blender --background --python gerar_atacarejo.py -- piso
#   blender --background --python gerar_atacarejo.py -- todos
#
# 1 unidade = 1 metro. Malha em Shade Flat, sem subdivisão.
# Exportação FBX: Scale 1, Apply Scalings "All Local" (enum FBX_SCALE_NONE),
# Forward -Z, Up Y, Apply Transform, só Mesh.
# Eixos: o exportador manda Blender +Y para FBX -Z, e a Unity converte o FBX
# para mão esquerda espelhando X. Resultado: Unity X = -Blender X,
# Unity Y = Blender Z, Unity Z = -Blender Y. As funções abaixo recebem medidas
# em coordenadas da Unity e fazem essa conversão (FLIP). A Unity confere a
# orientação em Ermo/Rebuild Atacarejo Prefabs (frente da placa 13 em +X).

import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from atlas_produtos import SMOOTHNESS, TEXTURES, cell_rect  # noqa: E402

ERMO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODEL_DIR = os.path.join(ERMO, "Modelos", "Atacarejo")
FBX_DIR = os.path.join(ERMO, "Modelos", "Atacarejo")
KIT_PATH = os.path.join(MODEL_DIR, "kit.json")
TEX_DIR = os.path.join(ERMO, "Textures", "Atacarejo")

TOL = 5e-4
FLIP = True


def bx(x):
    return -x if FLIP else x


def bz(z):
    return -z if FLIP else z


def hex_rgb(value):
    value = value.lstrip("#")
    return tuple(int(value[i : i + 2], 16) / 255.0 for i in (0, 2, 4))


def make_material(name, hex_color):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    textured = name in TEXTURES
    color = (1.0, 1.0, 1.0, 1.0) if textured else (*hex_rgb(hex_color), 1.0)
    mat.diffuse_color = color
    nodes = mat.node_tree.nodes
    principled = nodes.get("Principled BSDF")
    if principled is not None:
        principled.inputs["Base Color"].default_value = color
        principled.inputs["Metallic"].default_value = 0.0
        principled.inputs["Roughness"].default_value = 0.9
        if textured:
            path = os.path.join(TEX_DIR, TEXTURES[name][0])
            if not os.path.exists(path):
                raise RuntimeError("textura ausente: %s (rode gerar_texturas.py)" % path)
            image = bpy.data.images.load(path, check_existing=True)
            image.colorspace_settings.name = "sRGB"
            node = nodes.new("ShaderNodeTexImage")
            node.image = image
            node.interpolation = "Closest"  # pixel art
            node.location = (-320, 300)
            mat.node_tree.links.new(node.outputs["Color"], principled.inputs["Base Color"])
    return mat


def prepare_scene():
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = "METERS"
    collection = bpy.data.collections.get("Atacarejo")
    if collection is None:
        collection = bpy.data.collections.new("Atacarejo")
        scene.collection.children.link(collection)
    return collection


def purge():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    for image in list(bpy.data.images):
        bpy.data.images.remove(image)


CTX = {"materials": []}
UVSPEC = {}


def uv_axis(normal):
    axis = max(range(3), key=lambda i: abs(normal[i]))
    return axis, (1 if normal[axis] >= 0 else -1)


def raw_uv(axis, sign, p):
    """Projeção em metros, lida de fora da face (texto nunca espelhado).
    +X: u cresce com +Z. -X: -Z. +Z: u cresce com -X. -Z: com +X. Topo: (x, z)."""
    x, y, z = p
    if axis == 0:
        return (z * sign, y)
    if axis == 2:
        return (-x * sign, y)
    return (x, z * sign)


def unity_of(vertex):
    return (bx(vertex.co.x), vertex.co.z, bz(vertex.co.y))


def apply_uvs(bm):
    """Preenche as UVs de todas as faces: tile em metros, célula do atlas ou
    UV por vértice (sólidos de revolução)."""
    layer = bm.loops.layers.uv.verify()
    bm.normal_update()
    for face in bm.faces:
        name = CTX["materials"][face.material_index]
        spec = UVSPEC.get(face)
        n = face.normal
        normal = (bx(n.x), n.z, bz(n.y))
        if spec is not None and spec["kind"] == "verts":
            for loop in face.loops:
                loop[layer].uv = spec["uv"][loop.vert]
            continue
        axis, sign = spec.get("axis") if spec and spec.get("axis") else uv_axis(normal)
        if spec is not None and spec["kind"] == "cell":
            x0, x1, y0, y1, z0, z1 = spec["bounds"]
            corners = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
            raws = [raw_uv(axis, sign, c) for c in corners]
            umin, umax = min(r[0] for r in raws), max(r[0] for r in raws)
            vmin, vmax = min(r[1] for r in raws), max(r[1] for r in raws)
            ru0, rv0, ru1, rv1 = spec["rect"]
            for loop in face.loops:
                u, v = raw_uv(axis, sign, unity_of(loop.vert))
                tu = (u - umin) / max(umax - umin, 1e-9)
                tv = (v - vmin) / max(vmax - vmin, 1e-9)
                loop[layer].uv = (ru0 + tu * (ru1 - ru0), rv0 + tv * (rv1 - rv0))
            continue
        if name == "Produtos":
            ru0, rv0, ru1, rv1 = cell_rect("sombra", 8.0)
            for loop in face.loops:
                loop[layer].uv = ((ru0 + ru1) * 0.5, (rv0 + rv1) * 0.5)
            continue
        tile = TEXTURES.get(name, (None, 1.0))[1] or 1.0
        for loop in face.loops:
            u, v = raw_uv(axis, sign, unity_of(loop.vert))
            loop[layer].uv = (u / tile, v / tile)


def box(bm, x0, x1, y0, y1, z0, z1, material, cell=None, top=None):
    """Caixa em coordenadas da Unity: X largura, Y altura, Z profundidade.
    cell/top: nomes de células do atlas Produtos (lados / topo)."""
    if x1 < x0 or y1 < y0 or z1 < z0:
        raise RuntimeError("caixa invertida")
    if (x1 - x0) <= 0 or (y1 - y0) <= 0 or (z1 - z0) <= 0:
        raise RuntimeError("caixa degenerada")
    before = set(bm.faces)
    geom = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, verts=geom["verts"], vec=(x1 - x0, z1 - z0, y1 - y0))
    bmesh.ops.translate(
        bm,
        verts=geom["verts"],
        vec=(bx((x0 + x1) * 0.5), bz((z0 + z1) * 0.5), (y0 + y1) * 0.5),
    )
    bounds = (x0, x1, y0, y1, z0, z1)
    for face in bm.faces:
        if face in before:
            continue
        face.material_index = material
        face.smooth = False
        face.normal_update()
        if cell is not None:
            n = face.normal
            on_top = abs(n.z) > 0.5
            name = (top or cell) if on_top else cell
            UVSPEC[face] = {"kind": "cell", "rect": cell_rect(name), "bounds": bounds}


def lathe(bm, rings, segments, material_of_band, cx=0.0, cz=0.0, y0=0.0, cells=None, cap_cell=None, bottom=True):
    """Sólido de revolução, eixo Y da Unity, centrado em (cx, cz). rings = [(y, raio)].
    cells[band] = nome da célula do atlas Produtos (u pelo ângulo, v pela altura);
    cap_cell = célula da tampa de cima. Costura duplicada: coluna extra por anel."""
    uv = {}
    columns = []
    for y, radius in rings:
        column = []
        for index in range(segments + 1):
            angle = math.pi + math.tau * (index % segments) / segments
            vert = bm.verts.new(
                (bx(cx + radius * math.cos(angle)), bz(cz + radius * math.sin(angle)), y0 + y)
            )
            column.append(vert)
        columns.append(column)
    y_lo, y_hi = rings[0][0], rings[-1][0]
    for band in range(len(rings) - 1):
        rect = cell_rect(cells[band]) if cells else None
        for index in range(segments):
            nxt = index + 1
            quad = (
                columns[band][index],
                columns[band][nxt],
                columns[band + 1][nxt],
                columns[band + 1][index],
            )
            face = bm.faces.new(quad)
            face.material_index = material_of_band[band]
            face.smooth = False
            if rect is not None:
                ru0, rv0, ru1, rv1 = rect
                values = {}
                for vert, col, ring in (
                    (quad[0], index, band),
                    (quad[1], nxt, band),
                    (quad[2], nxt, band + 1),
                    (quad[3], index, band + 1),
                ):
                    t = (rings[ring][0] - y_lo) / max(y_hi - y_lo, 1e-9)
                    values[vert] = (ru0 + (col / segments) * (ru1 - ru0), rv0 + t * (rv1 - rv0))
                UVSPEC[face] = {"kind": "verts", "uv": values}
    for cap_ring, is_top in ((0, False), (len(rings) - 1, True)):
        if not is_top and not bottom:
            continue
        y, radius = rings[cap_ring]
        ring = [
            bm.verts.new(
                (
                    bx(cx + radius * math.cos(math.tau * i / segments)),
                    bz(cz + radius * math.sin(math.tau * i / segments)),
                    y0 + y,
                )
            )
            for i in range(segments)
        ]
        face = bm.faces.new(list(reversed(ring)) if not is_top else ring)
        face.material_index = material_of_band[0 if not is_top else -1]
        face.smooth = False
        name = cap_cell if (is_top and cap_cell) else (cells[-1] if cells else None)
        if name:
            ru0, rv0, ru1, rv1 = cell_rect(name, 8.0)
            mid = ((ru0 + ru1) * 0.5, (rv0 + rv1) * 0.5)
            UVSPEC[face] = {"kind": "verts", "uv": {vert: mid for vert in ring}}


def pillow(bm, x0, x1, y0, y1, z0, z1, bevel, material, cell, top=None):
    """Pacote/fardo/saco: caixa com o topo chanfrado (volume fechado, 10 faces)."""
    top = top or cell
    yb = y1 - bevel
    xa, xb, za, zb = x0 + bevel, x1 - bevel, z0 + bevel, z1 - bevel

    def v(x, y, z):
        return bm.verts.new((bx(x), bz(z), y))

    b = [v(x0, y0, z0), v(x1, y0, z0), v(x1, y0, z1), v(x0, y0, z1)]
    m = [v(x0, yb, z0), v(x1, yb, z0), v(x1, yb, z1), v(x0, yb, z1)]
    t = [v(xa, y1, za), v(xb, y1, za), v(xb, y1, zb), v(xa, y1, zb)]
    ru0, rv0, ru1, rv1 = cell_rect(cell)
    dv = (rv1 - rv0) * 0.12
    side_rect = (ru0, rv0, ru1, rv1 - dv)
    slope_rect = (ru0, rv1 - dv, ru1, rv1)
    # (aresta i -> i+1) e o eixo/sinal da face que ela forma.
    sides = ((0, 1, 2, -1), (1, 2, 0, 1), (2, 3, 2, 1), (3, 0, 0, -1))
    for i, j, axis, sign in sides:
        face = bm.faces.new((b[i], b[j], m[j], m[i]))
        face.material_index = material
        face.smooth = False
        UVSPEC[face] = {
            "kind": "cell",
            "rect": side_rect,
            "bounds": (x0, x1, y0, yb, z0, z1),
            "axis": (axis, sign),
        }
        face = bm.faces.new((m[i], m[j], t[j], t[i]))
        face.material_index = material
        face.smooth = False
        UVSPEC[face] = {
            "kind": "cell",
            "rect": slope_rect,
            "bounds": (x0, x1, yb, y1, z0, z1),
            "axis": (axis, sign),
        }
    face = bm.faces.new(t)
    face.material_index = material
    face.smooth = False
    UVSPEC[face] = {"kind": "cell", "rect": cell_rect(top), "bounds": (xa, xb, y1, y1, za, zb), "axis": (1, 1)}
    face = bm.faces.new(list(reversed(b)))
    face.material_index = material
    face.smooth = False
    UVSPEC[face] = {"kind": "cell", "rect": cell_rect("sombra", 8.0), "bounds": (x0, x1, y0, y0, z0, z1), "axis": (1, -1)}


def prism_z(bm, points, z0, z1, material):
    """Prisma convexo. points = [(x, y)] em coordenadas da Unity, extrudado de z0 a z1."""
    near = [bm.verts.new((bx(x), bz(z0), y)) for x, y in points]
    far = [bm.verts.new((bx(x), bz(z1), y)) for x, y in points]
    faces = [bm.faces.new(near), bm.faces.new(list(reversed(far)))]
    count = len(points)
    for index in range(count):
        nxt = (index + 1) % count
        faces.append(bm.faces.new((near[index], near[nxt], far[nxt], far[index])))
    for face in faces:
        face.material_index = material
        face.smooth = False


def wheel(bm, cx, cy, cz, radius, width, material, segs=8):
    """Roda de eixo X (prisma de `segs` lados)."""
    points = [
        (cz + radius * math.cos(math.tau * i / segs), cy + radius * math.sin(math.tau * i / segs))
        for i in range(segs)
    ]
    prism(bm, points, cx - width * 0.5, cx + width * 0.5, material)


def segment(bm, center_z, center_y, width_z, height_y, x0, x1, material):
    box(
        bm,
        x0,
        x1,
        center_y - height_y * 0.5,
        center_y + height_y * 0.5,
        center_z - width_z * 0.5,
        center_z + width_z * 0.5,
        material,
    )


def digit_bar_1(bm, center_z, x0, x1):
    segment(bm, center_z + 0.045, 0.0, 0.05, 0.24, x0, x1, 1)


def digit_3(bm, center_z, x0, x1):
    for z_off, y_off, wz, hy in (
        (0.0, 0.10, 0.16, 0.045),
        (0.0, 0.0, 0.16, 0.04),
        (0.0, -0.10, 0.16, 0.045),
        (0.058, 0.05, 0.045, 0.10),
        (0.058, -0.05, 0.045, 0.10),
    ):
        segment(bm, center_z + z_off, y_off, wz, hy, x0, x1, 1)


def build_piso(bm):
    box(bm, -2.0, 2.0, -0.08, 0.0, -2.0, 2.0, 0)


def build_forro(bm):
    box(bm, -2.0, 2.0, 0.0, 0.08, -2.0, 2.0, 0)


def build_luminaria(bm):
    box(bm, -0.6, 0.6, -0.03, 0.0, -0.15, 0.15, 0)
    box(bm, -0.6, -0.52, -0.12, 0.0, -0.15, 0.15, 0)
    box(bm, 0.52, 0.6, -0.12, 0.0, -0.15, 0.15, 0)
    box(bm, -0.52, 0.52, -0.12, -0.03, -0.15, -0.11, 0)
    box(bm, -0.52, 0.52, -0.12, -0.03, 0.11, 0.15, 0)
    box(bm, -0.48, 0.48, -0.10, -0.05, -0.035, 0.035, 1)


def build_pilar(bm):
    box(bm, -0.2, 0.2, 0.0, 5.5, -0.2, 0.2, 0)


def build_testeira(bm):
    box(bm, -0.6, 0.6, 0.0, 2.2, -0.075, 0.03, 0)
    box(bm, -0.6, 0.6, 0.0, 0.18, 0.03, 0.075, 0)
    box(bm, -0.6, 0.6, 2.02, 2.2, 0.03, 0.075, 0)
    box(bm, -0.6, -0.48, 0.18, 2.02, 0.03, 0.075, 0)
    box(bm, 0.48, 0.6, 0.18, 2.02, 0.03, 0.075, 0)
    box(bm, -0.48, 0.48, 0.18, 2.02, 0.03, 0.055, 1)


def build_caixa_atendimento(bm):
    box(bm, -0.4, 0.4, 0.0, 0.78, -0.8, 0.8, 0)
    box(bm, -0.4, -0.05, 0.78, 0.9, -0.8, 0.8, 0)
    box(bm, 0.30, 0.4, 0.78, 0.9, -0.8, 0.8, 0)
    box(bm, -0.05, 0.30, 0.78, 0.9, -0.8, 0.45, 0)
    box(bm, -0.05, 0.30, 0.78, 0.9, 0.45, 0.8, 1)


def build_portal(bm):
    box(bm, -0.15, 0.15, 0.0, 3.2, -2.0, -1.55, 0)
    box(bm, -0.15, 0.15, 0.0, 3.2, 1.55, 2.0, 0)
    box(bm, -0.15, 0.15, 2.4, 3.2, -1.55, 1.55, 0)


def build_ilha_freezer(bm):
    box(bm, -0.5, 0.5, 0.0, 0.75, -1.0, 1.0, 0)
    box(bm, -0.5, -0.38, 0.75, 0.9, -1.0, 1.0, 0)
    box(bm, 0.38, 0.5, 0.75, 0.9, -1.0, 1.0, 0)
    box(bm, -0.38, 0.38, 0.75, 0.9, -1.0, -0.88, 0)
    box(bm, -0.38, 0.38, 0.75, 0.9, 0.88, 1.0, 0)
    box(bm, -0.36, 0.36, 0.78, 0.86, -0.84, 0.84, 1)


def build_freezer_vertical(bm):
    box(bm, -0.375, 0.30, 0.0, 2.0, -0.6, 0.6, 0)
    box(bm, 0.30, 0.375, 1.88, 2.0, -0.6, 0.6, 0)
    box(bm, 0.30, 0.375, 0.0, 0.12, -0.6, 0.6, 0)
    box(bm, 0.30, 0.375, 0.12, 1.88, -0.04, 0.04, 0)
    box(bm, 0.30, 0.375, 0.12, 1.88, -0.6, -0.52, 0)
    box(bm, 0.30, 0.375, 0.12, 1.88, 0.52, 0.6, 0)
    box(bm, 0.325, 0.35, 0.20, 1.80, -0.50, -0.08, 1)
    box(bm, 0.325, 0.35, 0.20, 1.80, 0.08, 0.50, 1)
    box(bm, 0.35, 0.375, 0.85, 1.25, -0.08, -0.03, 0)
    box(bm, 0.35, 0.375, 0.85, 1.25, 0.03, 0.08, 0)


def build_parede(bm):
    box(bm, -0.1, 0.1, 0.15, 5.5, -2.0, 2.0, 0)
    box(bm, -0.1, 0.1, 0.0, 0.15, -2.0, 2.0, 1)


def build_porta_camara(bm):
    box(bm, -0.1, 0.06, 0.0, 2.4, -0.8, 0.8, 0)
    box(bm, 0.06, 0.1, 1.85, 2.4, -0.8, 0.8, 0)
    box(bm, 0.06, 0.1, 0.0, 1.15, -0.8, 0.8, 0)
    box(bm, 0.06, 0.1, 1.15, 1.85, -0.8, -0.28, 0)
    box(bm, 0.06, 0.1, 1.15, 1.85, 0.28, 0.8, 0)
    box(bm, 0.065, 0.085, 1.20, 1.78, -0.24, 0.24, 1)
    box(bm, 0.08, 0.1, 1.00, 1.35, 0.42, 0.55, 0)


def build_placa_setor(bm):
    box(bm, -0.025, 0.012, -0.2, 0.2, -0.6, 0.6, 0)
    digit_bar_1(bm, -0.20, 0.012, 0.025)
    digit_3(bm, 0.18, 0.012, 0.025)


def build_porta_saida(bm):
    box(bm, -0.06, 0.035, 0.0, 2.4, -0.7, 0.7, 0)
    box(bm, 0.035, 0.06, 2.05, 2.4, -0.7, 0.7, 0)
    box(bm, 0.035, 0.06, 0.0, 0.18, -0.7, 0.7, 0)
    box(bm, 0.035, 0.06, 0.18, 2.05, -0.7, -0.58, 0)
    box(bm, 0.035, 0.06, 0.18, 2.05, 0.58, 0.7, 0)
    box(bm, 0.04, 0.055, 0.28, 1.95, -0.55, 0.55, 0)
    box(bm, 0.045, 0.06, 1.05, 1.18, -0.28, 0.28, 0)


def build_placa_corredor(bm):
    box(bm, -0.025, 0.01, -0.175, 0.175, -0.6, 0.6, 0)
    box(bm, 0.01, 0.025, -0.175, -0.12, -0.6, 0.6, 0)
    box(bm, 0.01, 0.025, 0.12, 0.175, -0.6, 0.6, 0)
    box(bm, 0.01, 0.025, -0.12, 0.12, -0.6, -0.48, 0)
    box(bm, 0.01, 0.025, -0.12, 0.12, 0.48, 0.6, 0)
    box(bm, 0.01, 0.02, -0.10, 0.10, -0.46, 0.46, 0)


def prism(bm, points, x0, x1, material):
    """Prisma convexo. points = [(z, y)] em coordenadas da Unity, extrudado de x0 a x1."""
    near = [bm.verts.new((bx(x0), bz(z), y)) for z, y in points]
    far = [bm.verts.new((bx(x1), bz(z), y)) for z, y in points]
    faces = [bm.faces.new(near), bm.faces.new(list(reversed(far)))]
    count = len(points)
    for index in range(count):
        nxt = (index + 1) % count
        faces.append(bm.faces.new((near[index], near[nxt], far[nxt], far[index])))
    for face in faces:
        face.material_index = material
        face.smooth = False


def glyph(bm, rows, z_left, y_top, cell, x0, x1, material, mirror=False):
    """Letra em grade. Colunas crescem para a direita de quem lê a face.
    mirror=True para a face de trás (direita do leitor = -Z)."""
    for r, row in enumerate(rows):
        k = 0
        while k < len(row):
            if row[k] != "#":
                k += 1
                continue
            j = k
            while j < len(row) and row[j] == "#":
                j += 1
            if mirror:
                z0, z1 = z_left - j * cell, z_left - k * cell
            else:
                z0, z1 = z_left + k * cell, z_left + j * cell
            box(bm, x0, x1, y_top - (r + 1) * cell, y_top - r * cell, z0, z1, material)
            k = j


GLYPHS = {
    "S": ("###", "#..", "###", "..#", "###"),
    "A": ("###", "#.#", "###", "#.#", "#.#"),
    "I": ("#", "#", "#", "#", "#"),
    "D": ("##.", "#.#", "#.#", "#.#", "##."),
    "1": (".#.", "##.", ".#.", ".#.", "###"),
    "3": ("###", "..#", ".##", "..#", "###"),
}


def mirrored(rows):
    return tuple(row[::-1] for row in rows)


def arrow_z(bm, z0, z1, x0, x1, material, half=0.045, head=0.13, head_len=0.17):
    """Seta apontando para +Z (Unity) entre z0 e z1, centrada em y = 0."""
    box(bm, x0, x1, -half, half, z0, z1 - head_len + 0.01, material)
    prism(bm, ((z1 - head_len, -head), (z1, 0.0), (z1 - head_len, head)), x0, x1, material)


def arrow_up(bm, y0, y1, x0, x1, material, half=0.045, head=0.14, head_len=0.16):
    box(bm, x0, x1, y0, y1 - head_len + 0.01, -half, half, material)
    prism(bm, ((-head, y1 - head_len), (head, y1 - head_len), (0.0, y1)), x0, x1, material)


def wires(bm, z_offsets, y0, y1, material):
    for z in z_offsets:
        box(bm, -0.008, 0.008, y0, y1, z - 0.008, z + 0.008, material)


def build_luminaria_morta(bm):
    box(bm, -0.6, 0.6, -0.03, 0.0, -0.15, 0.15, 0)
    box(bm, -0.6, -0.52, -0.12, 0.0, -0.15, 0.15, 0)
    box(bm, 0.52, 0.6, -0.12, 0.0, -0.15, 0.15, 0)
    box(bm, -0.52, 0.52, -0.12, -0.03, -0.15, -0.11, 0)
    box(bm, -0.52, 0.52, -0.12, -0.03, 0.11, 0.15, 0)
    # Um tubo só, mais curto, encardido. O soquete do outro ficou vazio.
    box(bm, -0.48, 0.31, -0.105, -0.055, -0.07, -0.02, 1)
    box(bm, 0.40, 0.48, -0.09, -0.06, 0.02, 0.06, 1)


def build_seta_corredor(bm):
    box(bm, -0.02, 0.02, -0.25, 0.25, -0.35, 0.35, 0)
    for x0, x1 in ((0.02, 0.032), (-0.032, -0.02)):
        arrow_up(bm, -0.19, 0.19, x0, x1, 1)
    wires(bm, (-0.3, 0.3), 0.25, 2.2, 2)


def build_placa_13(bm):
    box(bm, -0.02, 0.02, -0.25, 0.25, -0.75, 0.75, 0)
    cell = 0.068
    top = 0.17
    # Frente (+X): "13" e seta para a direita do leitor (+Z).
    glyph(bm, GLYPHS["1"], -0.64, top, cell, 0.02, 0.032, 1)
    glyph(bm, GLYPHS["3"], -0.38, top, cell, 0.02, 0.032, 1)
    arrow_z(bm, 0.02, 0.66, 0.02, 0.032, 1)
    # Verso (-X): seta à esquerda do leitor (+Z) e "13" à direita dele.
    arrow_z(bm, 0.02, 0.66, -0.032, -0.02, 1)
    glyph(bm, GLYPHS["1"], -0.10, top, cell, -0.032, -0.02, 1, mirror=True)
    glyph(bm, GLYPHS["3"], -0.36, top, cell, -0.032, -0.02, 1, mirror=True)
    wires(bm, (-0.6, 0.6), 0.25, 2.2, 2)


def build_placa_saida(bm):
    # Verga sobre a porta, do topo da porta ao forro, com a caixa "SAÍDA".
    box(bm, -0.1, 0.1, 0.0, 3.1, -0.7, 0.7, 0)
    box(bm, 0.1, 0.2, 0.12, 0.58, -0.66, 0.66, 1)
    cell = 0.06
    top = 0.50
    x0, x1 = 0.2, 0.215
    z = -0.51
    for letter in "SAIDA":
        rows = GLYPHS[letter]
        glyph(bm, rows, z, top, cell, x0, x1, 2)
        if letter == "I":
            box(bm, x0, x1, top + 0.012, top + 0.05, z + 0.015, z + cell + 0.02, 2)
        z += len(rows[0]) * cell + 0.06


def build_evaporador(bm):
    box(bm, 0.0, 0.4, -0.3, 0.3, -0.8, 0.8, 0)
    for zc in (-0.4, 0.4):
        box(bm, 0.4, 0.41, -0.2, 0.2, zc - 0.2, zc + 0.2, 2)
        box(bm, 0.41, 0.45, 0.19, 0.23, zc - 0.23, zc + 0.23, 1)
        box(bm, 0.41, 0.45, -0.23, -0.19, zc - 0.23, zc + 0.23, 1)
        box(bm, 0.41, 0.45, -0.19, 0.19, zc - 0.23, zc - 0.19, 1)
        box(bm, 0.41, 0.45, -0.19, 0.19, zc + 0.19, zc + 0.23, 1)
        box(bm, 0.41, 0.44, -0.02, 0.02, zc - 0.19, zc + 0.19, 1)
        box(bm, 0.41, 0.44, -0.19, 0.19, zc - 0.02, zc + 0.02, 1)


def jit(seed, k, amp):
    """Deslocamento determinístico em [-amp, amp]."""
    return (((seed * 7919 + k * 104729) % 1000) / 1000.0 - 0.5) * 2.0 * amp


# ----------------------------------------------------------- prateleiras


def build_porta_palete(bm):
    # Estilo Atacadão: estrutura branca/cinza claro; metade inferior tipo
    # gôndola (4 prateleiras + etiquetas amarelas); metade superior com
    # 2 níveis de paletes aéreos.
    # Materiais: 0 RackBranco, 1 Bandeja, 2 Madeira, 3 Produtos (etiqueta).
    post_x = ((-0.55, -0.47), (0.47, 0.55))
    post_z = ((-1.1, -1.02), (1.02, 1.1))
    for x0, x1 in post_x:
        for z0, z1 in post_z:
            box(bm, x0, x1, 0.0, 4.2, z0, z1, 0)
    # Quadros laterais (horizontais e diagonais em zigue-zague).
    for z0, z1 in post_z:
        for y in (0.5, 2.05, 3.12, 4.05):
            box(bm, -0.47, 0.47, y, y + 0.055, z0 + 0.02, z1 - 0.02, 0)
        prism_z(bm, ((-0.47, 0.555), (0.47, 2.05), (0.47, 2.105), (-0.47, 0.61)), z0 + 0.025, z1 - 0.025, 0)
        prism_z(bm, ((0.47, 2.105), (-0.47, 3.12), (-0.47, 3.175), (0.47, 2.16)), z0 + 0.025, z1 - 0.025, 0)
        prism_z(bm, ((-0.47, 3.175), (0.47, 4.05), (0.47, 4.105), (-0.47, 3.23)), z0 + 0.025, z1 - 0.025, 0)

    # Rodapé e fundo da seção inferior de gôndola (y = 0 .. 2.04).
    box(bm, -0.52, 0.52, 0.0, 0.12, -1.02, 1.02, 0)
    box(bm, -0.52, -0.48, 0.12, 2.04, -1.02, 1.02, 0)

    # 4 prateleiras inferiores de varejo/atacado + etiquetas amarelas.
    for y in (0.12, 0.58, 1.04, 1.50):
        box(bm, -0.48, 0.51, y, y + 0.035, -1.02, 1.02, 1)
        box(bm, 0.50, 0.525, y - 0.01, y + 0.045, -1.02, 1.02, 0)
        for ez in (-0.72, -0.18, 0.36, 0.82):
            box(bm, 0.525, 0.538, y - 0.03, y + 0.03, ez - 0.055, ez + 0.055, 3, "etiqueta_amarela")

    # 2 níveis superiores de estoque aéreo (longarinas + 2 paletes por nível).
    for y_beam in (2.05, 3.12):
        for x0, x1 in post_x:
            box(bm, x0, x1, y_beam, y_beam + 0.12, -1.02, 1.02, 0)
        yp = y_beam + 0.12
        for pz0, pz1 in ((-1.00, -0.04), (0.04, 1.00)):
            for tz in (pz0 + 0.06, (pz0 + pz1) * 0.5, pz1 - 0.06):
                box(bm, -0.49, 0.49, yp, yp + 0.06, tz - 0.04, tz + 0.04, 2)
            for ix in range(4):
                rx0 = -0.49 + ix * 0.27
                box(bm, rx0, rx0 + 0.16, yp + 0.06, yp + 0.10, pz0, pz1, 2)


def build_gondola(bm):
    # Materiais: 0 Gondola (chapa pintada/perfurada), 1 Bandeja (prateleiras).
    box(bm, -0.6, 0.6, 0.0, 0.16, -1.0, 1.0, 0)  # rodapé
    box(bm, -0.6, -0.54, 0.16, 2.04, -1.0, 1.0, 0)  # painel perfurado
    box(bm, -0.54, 0.5, 0.16, 2.04, -1.0, -0.97, 0)  # laterais
    box(bm, -0.54, 0.5, 0.16, 2.04, 0.97, 1.0, 0)
    box(bm, -0.6, 0.6, 2.04, 2.2, -1.0, 1.0, 0)  # cabeceira
    for height in (0.42, 1.02, 1.62):
        box(bm, -0.54, 0.46, height, height + 0.03, -0.97, 0.97, 1)
        box(bm, 0.46, 0.5, height - 0.02, height + 0.07, -0.97, 0.97, 1)  # aba da frente
        box(bm, 0.5, 0.52, height - 0.01, height + 0.05, -0.9, 0.9, 0)  # régua de preço


def build_bandeja(bm):
    box(bm, -0.55, 0.55, 0.0, 0.025, -1.0, 1.0, 0)
    box(bm, 0.50, 0.55, 0.025, 0.04, -1.0, 1.0, 0)
    box(bm, -0.55, -0.50, 0.025, 0.04, -1.0, 1.0, 0)


def build_palete(bm):
    for x0, x1 in ((-0.6, -0.46), (-0.07, 0.07), (0.46, 0.6)):
        box(bm, x0, x1, 0.0, 0.02, -0.5, 0.5, 0)
    for center_z in (-0.38, 0.0, 0.38):
        box(bm, -0.6, 0.6, 0.02, 0.095, center_z - 0.045, center_z + 0.045, 0)
    gap = 0.125
    width = 0.14
    start = -0.6
    for index in range(5):
        x0 = start + index * (width + gap)
        box(bm, x0, x0 + width, 0.095, 0.14, -0.5, 0.5, 0)


def build_caixa_papelao(bm):
    box(bm, -0.3, 0.3, 0.0, 0.4, -0.225, 0.225, 0, "caixa_lado", "caixa_topo")


# -------------------------------------------------------------- produtos


def build_fardo(bm):
    pillow(bm, -0.25, 0.25, 0.0, 0.35, -0.15, 0.15, 0.03, 0, "fardo_papel")


def build_cartucho(bm):
    box(bm, -0.125, 0.125, 0.0, 0.30, -0.06, 0.06, 0, "fardo_oleo", "tampa_branca")


def build_garrafao(bm):
    rings = ((0.0, 0.10), (0.03, 0.125), (0.27, 0.125), (0.325, 0.04), (0.4, 0.04))
    lathe(
        bm, rings, 8, (0, 0, 0, 0), cells=("garrafao", "garrafao", "garrafao", "tampa_branca"),
        cap_cell="tampa_branca",
    )


def build_pacote(bm):
    pillow(bm, -0.2, 0.2, 0.0, 0.15, -0.175, 0.175, 0.03, 0, "saco_arroz")


# Cargas de palete: já empilhadas no tamanho final, no lugar do produto
# unitário esticado pelo layout (a textura não distorce).


def carga_caixas(bm, width, depth, height, layers, cell, seed):
    h = height / layers
    gap = 0.012
    for layer in range(layers):
        y0 = layer * h
        y1 = height if layer == layers - 1 else y0 + h - 0.004
        if layer % 2 == 0:
            parts = ((-width / 2, width / 2, -depth / 2, -gap), (-width / 2, width / 2, gap, depth / 2))
        else:
            parts = ((-width / 2, -gap, -depth / 2, depth / 2), (gap, width / 2, -depth / 2, depth / 2))
        for k, (xa, xb, za, zb) in enumerate(parts):
            dx = jit(seed, layer * 2 + k, 0.008)
            dz = jit(seed, layer * 2 + k + 50, 0.008)
            box(bm, xa + dx, xb + dx, y0, y1, za + dz, zb + dz, 0, cell, "caixa_topo")


def build_carga_caixas(bm):
    carga_caixas(bm, 0.86, 0.64, 1.45, 4, "caixa_lado", 1)


def build_carga_caixas_g(bm):
    # Metade caixas marrons grandes, metade caixas verdes de estoque (como na foto).
    carga_caixas(bm, 0.88, 0.96, 1.25, 3, "caixa_verde", 2)


def fileira_produtos(bm, cells, seed, height_range=(0.24, 0.34)):
    """Duas fileiras de profundidade (trás e frente) com 5 frascos/itens lado a lado."""
    cols = 5
    z_step = 0.62 / cols
    for row, (x0, x1) in enumerate(((-0.34, -0.04), (0.02, 0.36))):
        for c in range(cols):
            cell = cells[(c + row * 2 + seed) % len(cells)]
            z0 = -0.31 + c * z_step + 0.008
            z1 = z0 + z_step - 0.016
            h = height_range[0] + (((c * 37 + row * 19 + seed * 13) % 100) / 100.0) * (height_range[1] - height_range[0])
            box(bm, x0, x1, 0.0, h, z0, z1, 0, cell, "tampa_branca")


def build_fileira_limpeza(bm):
    fileira_produtos(bm, ("frasco_azul", "frasco_rosa", "frasco_verde", "frasco_amarelo"), 1, (0.28, 0.38))


def build_fileira_higiene(bm):
    fileira_produtos(bm, ("frasco_branco", "frasco_vermelho", "pote_creme", "frasco_rosa", "frasco_azul"), 3, (0.25, 0.36))


def build_fileira_bebidas(bm):
    fileira_produtos(bm, ("pet_refri", "latas_cola", "latas_limao", "plastico_agua"), 5, (0.26, 0.37))


def build_fileira_mercearia(bm):
    fileira_produtos(bm, ("caixa_leite", "pacote_biscoito", "saco_arroz", "saco_feijao"), 7, (0.24, 0.34))


def carga_pillows(bm, width, depth, height, cells, bevel, top):
    layers = len(cells)
    h = height / layers
    for layer, cell in enumerate(cells):
        y1 = height if layer == layers - 1 else (layer + 1) * h - 0.004
        shift = jit(7, layer, 0.01)
        pillow(
            bm,
            -width / 2 + shift, width / 2 + shift, layer * h, y1, -depth / 2, depth / 2,
            bevel, 0, cell, top or cell,
        )


def build_carga_fardos_papel(bm):
    carga_pillows(bm, 0.72, 0.63, 1.32, ("fardo_papel",) * 4, 0.035, "tampa_branca")


def build_carga_fardos_limpeza(bm):
    carga_pillows(
        bm, 0.72, 0.63, 1.32,
        ("fardo_detergente", "fardo_oleo", "fardo_detergente", "fardo_oleo"),
        0.035, "tampa_branca",
    )


def build_carga_fardos_agua(bm):
    carga_pillows(bm, 0.72, 0.63, 1.32, ("plastico_agua",) * 4, 0.035, "tampa_branca")


def build_carga_latas_cola(bm):
    carga_pillows(bm, 0.65, 0.50, 1.25, ("latas_cola",) * 4, 0.03, "tampa_branca")


def build_carga_latas_limao(bm):
    carga_pillows(bm, 0.65, 0.50, 1.25, ("latas_limao", "latas_cola", "latas_limao", "latas_cola"), 0.03, "tampa_branca")


def build_carga_sacos_arroz(bm):
    carga_pillows(bm, 0.68, 0.60, 1.25, ("saco_arroz", "saco_feijao", "saco_arroz", "saco_feijao"), 0.05, None)


def build_carga_sacos_acucar(bm):
    carga_pillows(bm, 0.68, 0.60, 1.25, ("saco_acucar", "saco_farinha", "saco_acucar", "saco_farinha"), 0.05, None)


def build_carga_garrafoes(bm):
    rings = ((0.0, 0.12), (0.30, 0.135), (0.40, 0.05), (0.46, 0.05))
    for layer in range(3):
        for sx in (-1, 1):
            for sz in (-1, 1):
                lathe(
                    bm, rings, 6, (0, 0, 0), cx=sx * 0.135, cz=sz * 0.135, y0=layer * 0.46,
                    cells=("garrafao", "garrafao", "tampa_branca"), cap_cell="tampa_branca",
                    bottom=False,
                )


def build_carrinho(bm):
    # Materiais: 0 Carrinho (arame), 1 CarrinhoAlca (vermelho), 2 Rodinha.
    t = 0.014
    # Chassi
    for x in (-0.2, 0.2):
        box(bm, x - 0.018, x + 0.018, 0.12, 0.15, -0.36, 0.32, 0)
    for z in (-0.34, 0.30):
        box(bm, -0.2, 0.2, 0.12, 0.15, z - 0.018, z + 0.018, 0)
    for x in (-0.2, 0.2):
        for z in (-0.34, 0.30):
            box(bm, x - 0.016, x + 0.016, 0.15, 0.38, z - 0.016, z + 0.016, 0)
            wheel(bm, x + (0.03 if x > 0 else -0.03), 0.055, z, 0.055, 0.04, 2)
    # Cesto: fundo em grade, aros e barras verticais.
    x0, x1, z0, z1, yb, yt = -0.28, 0.28, -0.42, 0.34, 0.38, 0.82
    for z in (z0, z1):
        for y in (yb, 0.60, yt - t * 2):
            box(bm, x0, x1, y, y + t * 2, z - t, z + t, 0)
    for x in (x0, x1):
        for y in (yb, 0.60, yt - t * 2):
            box(bm, x - t, x + t, y, y + t * 2, z0, z1, 0)
    for x in (x0, x1):
        for z in (z0, z1, (z0 + z1) / 2):
            box(bm, x - t, x + t, yb, yt, z - t, z + t, 0)
    for z in (z0 + 0.19, z1 - 0.19):
        box(bm, x0, x1, yb - 0.01, yb + 0.012, z - t, z + t, 0)
    for x in (-0.14, 0.0, 0.14):
        box(bm, x - t, x + t, yb - 0.01, yb + 0.012, z0, z1, 0)
    # Alça
    for x in (-0.27, 0.27):
        box(bm, x - 0.016, x + 0.016, 0.82, 1.0, 0.36, 0.40, 1)
    box(bm, -0.30, 0.30, 0.97, 1.01, 0.34, 0.44, 1)


def unity_bounds(obj):
    xs, ys, zs = [], [], []
    for corner in obj.bound_box:
        world = obj.matrix_world @ Vector(corner)
        xs.append(bx(world.x))
        ys.append(world.z)
        zs.append(bz(world.y))
    lower = (min(xs), min(ys), min(zs))
    upper = (max(xs), max(ys), max(zs))
    size = tuple(upper[i] - lower[i] for i in range(3))
    return lower, upper, size


def export_fbx(obj, path):
    if tuple(round(v, 6) for v in obj.scale) != (1.0, 1.0, 1.0):
        raise RuntimeError("escala do objeto não está em 1,1,1")
    if any(abs(v) > 1e-8 for v in obj.rotation_euler):
        raise RuntimeError("rotação do objeto não está em 0")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    with bpy.context.temp_override(active_object=obj, selected_objects=[obj]):
        bpy.ops.export_scene.fbx(
            filepath=path,
            use_selection=True,
            object_types={"MESH"},
            apply_scale_options="FBX_SCALE_NONE",
            apply_unit_scale=True,
            use_space_transform=True,
            bake_space_transform=True,
            axis_forward="-Z",
            axis_up="Y",
            global_scale=1.0,
            mesh_smooth_type="FACE",
            use_mesh_modifiers=False,
            use_subsurf=False,
            add_leaf_bones=False,
            bake_anim=False,
            path_mode="STRIP",
        )


def fbx_child(elem, name):
    for child in elem.elems:
        if child.id == name:
            yield child


def fbx_prop(props_elem, name):
    for prop in props_elem.elems:
        if prop.id == b"P" and prop.props and prop.props[0] == name:
            return prop.props
    return None


def parse_fbx_bounds(path):
    addon = os.path.join(
        os.path.dirname(bpy.app.binary_path),
        "5.3",
        "scripts",
        "addons_core",
    )
    addon = os.path.normpath(addon)
    if addon not in sys.path:
        sys.path.append(addon)
    from io_scene_fbx.parse_fbx import parse

    root, _version = parse(path, use_namedtuple=True)
    unit = 1.0
    for settings in fbx_child(root, b"GlobalSettings"):
        for props in fbx_child(settings, b"Properties70"):
            found = fbx_prop(props, b"UnitScaleFactor")
            if found is not None:
                unit = float(found[4])
    geometries = {}
    models = {}
    for obj in fbx_child(root, b"Objects"):
        for geom in fbx_child(obj, b"Geometry"):
            vertices = None
            for child in geom.elems:
                if child.id == b"Vertices":
                    vertices = child.props[0]
            if vertices is None:
                continue
            geometries[geom.props[0]] = vertices
        for model in fbx_child(obj, b"Model"):
            translation = (0.0, 0.0, 0.0)
            rotation = (0.0, 0.0, 0.0)
            scale = (1.0, 1.0, 1.0)
            for props in fbx_child(model, b"Properties70"):
                found = fbx_prop(props, b"Lcl Translation")
                if found is not None:
                    translation = tuple(float(v) for v in found[-3:])
                found = fbx_prop(props, b"Lcl Rotation")
                if found is not None:
                    rotation = tuple(float(v) for v in found[-3:])
                found = fbx_prop(props, b"Lcl Scaling")
                if found is not None:
                    scale = tuple(float(v) for v in found[-3:])
            models[model.props[0]] = {
                "name": model.props[1],
                "translation": translation,
                "rotation": rotation,
                "scale": scale,
            }
    connections = []
    for conn_root in fbx_child(root, b"Connections"):
        for conn in fbx_child(conn_root, b"C"):
            if len(conn.props) >= 3 and conn.props[0] == b"OO":
                connections.append((conn.props[1], conn.props[2]))
    if len(geometries) != 1 or len(models) != 1:
        raise RuntimeError(
            "FBX deveria ter 1 malha e 1 modelo, veio %d malhas e %d modelos"
            % (len(geometries), len(models))
        )
    model = next(iter(models.values()))
    if any(abs(v) > 1e-4 for v in model["rotation"]):
        raise RuntimeError("rotação do nó FBX não é zero: %s" % (model["rotation"],))
    if any(abs(v - 1.0) > 1e-4 for v in model["scale"]):
        raise RuntimeError("escala do nó FBX não é 1: %s" % (model["scale"],))
    vertices = next(iter(geometries.values()))
    tx, ty, tz = model["translation"]
    xs, ys, zs = [], [], []
    factor = unit / 100.0
    for index in range(0, len(vertices), 3):
        px = (float(vertices[index]) + tx) * factor
        py = (float(vertices[index + 1]) + ty) * factor
        pz = (float(vertices[index + 2]) + tz) * factor
        # Unity espelha X do FBX. Com FLIP o gerador já compensou isso.
        xs.append(-px if FLIP else px)
        ys.append(py)
        zs.append(pz if FLIP else -pz)
    lower = (min(xs), min(ys), min(zs))
    upper = (max(xs), max(ys), max(zs))
    size = tuple(upper[i] - lower[i] for i in range(3))
    return {
        "unit_scale_factor": unit,
        "translation_cm": model["translation"],
        "min": lower,
        "max": upper,
        "size": size,
        "connections": len(connections),
    }


ASSETS = (
    {
        "file": "piso_concreto",
        "prefab": "Piso",
        "folder": "Arquitetura",
        "materials": (("Concreto", "8A8478"),),
        "pivot_y": 0.0,
        "build": build_piso,
        "bounds": ((-2, -0.08, -2), (2, 0, 2)),
        "colliders": [{"center": [0, -0.04, 0], "size": [4, 0.08, 4]}],
    },
    {
        "file": "forro",
        "prefab": "Forro",
        "folder": "Arquitetura",
        "materials": (("Forro", "B7B2A6"),),
        "pivot_y": 5.5,
        "build": build_forro,
        "bounds": ((-2, 5.5, -2), (2, 5.58, 2)),
        "colliders": [],
    },
    {
        "file": "luminaria",
        "prefab": "Luminaria",
        "folder": "Arquitetura",
        "materials": (("Luz", "C8CBCF"), ("Tubo", "E8F6D4")),
        "pivot_y": 5.5,
        "build": build_luminaria,
        "bounds": ((-0.6, 5.38, -0.15), (0.6, 5.5, 0.15)),
        "colliders": [],
    },
    {
        "file": "pilar",
        "prefab": "Pilar",
        "folder": "Arquitetura",
        "materials": (("Concreto", "8A8478"),),
        "pivot_y": 0.0,
        "build": build_pilar,
        "bounds": ((-0.2, 0, -0.2), (0.2, 5.5, 0.2)),
        "colliders": [{"center": [0, 2.75, 0], "size": [0.4, 5.5, 0.4]}],
    },
    {
        "file": "gondola",
        "prefab": "Gondola",
        "folder": "Estacoes",
        "materials": (("Gondola", "C4622D"), ("Bandeja", "E6DECF")),
        "pivot_y": 0.0,
        "build": build_gondola,
        "bounds": ((-0.6, 0, -1), (0.6, 2.2, 1)),
        "colliders": [{"center": [0, 1.1, 0], "size": [1.2, 2.2, 2]}],
    },
    {
        "file": "bandeja",
        "prefab": "Bandeja",
        "folder": "Props",
        "materials": (("Bandeja", "E6DECF"),),
        "pivot_y": 0.0,
        "build": build_bandeja,
        "bounds": ((-0.55, 0, -1), (0.55, 0.04, 1)),
        "colliders": [],
    },
    {
        "file": "testeira",
        "prefab": "Testeira",
        "folder": "Estacoes",
        "materials": (("Gondola", "C4622D"), ("Bandeja", "E6DECF")),
        "pivot_y": 0.0,
        "build": build_testeira,
        "bounds": ((-0.6, 0, -0.075), (0.6, 2.2, 0.075)),
        "colliders": [{"center": [0, 1.1, 0], "size": [1.2, 2.2, 0.15]}],
    },
    {
        "file": "palete",
        "prefab": "Palete",
        "folder": "Props",
        "materials": (("Madeira", "8C6B3E"),),
        "pivot_y": 0.0,
        "build": build_palete,
        "bounds": ((-0.6, 0, -0.5), (0.6, 0.14, 0.5)),
        "colliders": [{"center": [0, 0.07, 0], "size": [1.2, 0.14, 1]}],
    },
    {
        "file": "caixa_papelao",
        "prefab": "CaixaPapelao",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_caixa_papelao,
        "bounds": ((-0.3, 0, -0.225), (0.3, 0.4, 0.225)),
        "colliders": [{"center": [0, 0.2, 0], "size": [0.6, 0.4, 0.45]}],
    },
    {
        "file": "porta_palete",
        "prefab": "PortaPalete",
        "folder": "Estacoes",
        "materials": (("RackBranco", "E4E2DC"), ("Bandeja", "DEDAD0"), ("Madeira", "8C6B3E"), ("Produtos", "FFFFFF")),
        "pivot_y": 0.0,
        "build": build_porta_palete,
        "bounds": ((-0.55, 0, -1.1), (0.55, 4.2, 1.1)),
        "colliders": [{"center": [0, 2.1, 0], "size": [1.1, 4.2, 2.2]}],
    },
    {
        "file": "fardo",
        "prefab": "Fardo",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_fardo,
        "bounds": ((-0.25, 0, -0.15), (0.25, 0.35, 0.15)),
        "colliders": [{"center": [0, 0.175, 0], "size": [0.5, 0.35, 0.3]}],
    },
    {
        "file": "cartucho",
        "prefab": "Cartucho",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_cartucho,
        "bounds": ((-0.125, 0, -0.06), (0.125, 0.3, 0.06)),
        "colliders": [{"center": [0, 0.15, 0], "size": [0.25, 0.3, 0.12]}],
    },
    {
        "file": "garrafao",
        "prefab": "Garrafao",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_garrafao,
        "bounds": ((-0.125, 0, -0.125), (0.125, 0.4, 0.125)),
        "colliders": [{"center": [0, 0.2, 0], "size": [0.25, 0.4, 0.25]}],
    },
    {
        "file": "pacote",
        "prefab": "Pacote",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_pacote,
        "bounds": ((-0.2, 0, -0.175), (0.2, 0.15, 0.175)),
        "colliders": [{"center": [0, 0.075, 0], "size": [0.4, 0.15, 0.35]}],
    },
    {
        "file": "caixa_atendimento",
        "prefab": "CaixaAtendimento",
        "folder": "Estacoes",
        "materials": (("Atendimento", "4A5560"), ("Registro", "2A2E32")),
        "pivot_y": 0.0,
        "build": build_caixa_atendimento,
        "bounds": ((-0.4, 0, -0.8), (0.4, 0.9, 0.8)),
        "colliders": [{"center": [0, 0.45, 0], "size": [0.8, 0.9, 1.6]}],
    },
    {
        "file": "portal_entrada",
        "prefab": "PortalEntrada",
        "folder": "Arquitetura",
        "materials": (("Portal", "2A2F34"),),
        "pivot_y": 0.0,
        "build": build_portal,
        "bounds": ((-0.15, 0, -2), (0.15, 3.2, 2)),
        "colliders": [
            {"center": [0, 1.6, -1.775], "size": [0.3, 3.2, 0.45]},
            {"center": [0, 1.6, 1.775], "size": [0.3, 3.2, 0.45]},
        ],
    },
    {
        "file": "ilha_freezer",
        "prefab": "IlhaFreezer",
        "folder": "Estacoes",
        "materials": (("Freezer", "E8E6E0"), ("Vidro", "8EA0AA")),
        "pivot_y": 0.0,
        "build": build_ilha_freezer,
        "bounds": ((-0.5, 0, -1), (0.5, 0.9, 1)),
        "colliders": [{"center": [0, 0.45, 0], "size": [1, 0.9, 2]}],
    },
    {
        "file": "freezer_vertical",
        "prefab": "FreezerVertical",
        "folder": "Estacoes",
        "materials": (("Freezer", "E8E6E0"), ("Vidro", "8EA0AA")),
        "pivot_y": 0.0,
        "build": build_freezer_vertical,
        "bounds": ((-0.375, 0, -0.6), (0.375, 2, 0.6)),
        "colliders": [{"center": [0, 1, 0], "size": [0.75, 2, 1.2]}],
    },
    {
        "file": "parede",
        "prefab": "Parede",
        "folder": "Arquitetura",
        "materials": (("Parede", "C8C2B4"), ("Rodape", "6F6B64")),
        "pivot_y": 0.0,
        "build": build_parede,
        "bounds": ((-0.1, 0, -2), (0.1, 5.5, 2)),
        "colliders": [{"center": [0, 2.75, 0], "size": [0.2, 5.5, 4]}],
    },
    {
        "file": "porta_camara",
        "prefab": "PortaCamara",
        "folder": "Arquitetura",
        "materials": (("Porta", "3C4450"), ("Vidro", "8EA0AA")),
        "pivot_y": 0.0,
        "build": build_porta_camara,
        "bounds": ((-0.1, 0, -0.8), (0.1, 2.4, 0.8)),
        "colliders": [{"center": [0, 1.2, 0], "size": [0.2, 2.4, 1.6]}],
    },
    {
        "file": "placa_setor_13",
        "prefab": "PlacaSetor13",
        "folder": "Arquitetura",
        "materials": (("PlacaSetor", "E0B33A"), ("Digito", "16181A")),
        "pivot_y": 0.0,
        "build": build_placa_setor,
        "bounds": ((-0.025, -0.2, -0.6), (0.025, 0.2, 0.6)),
        "colliders": [],
    },
    {
        "file": "porta_saida",
        "prefab": "PortaSaida",
        "folder": "Arquitetura",
        "materials": (("Porta", "3C4450"),),
        "pivot_y": 0.0,
        "build": build_porta_saida,
        "bounds": ((-0.06, 0, -0.7), (0.06, 2.4, 0.7)),
        "colliders": [{"center": [0, 1.2, 0], "size": [0.12, 2.4, 1.4]}],
    },
    {
        "file": "placa_corredor",
        "prefab": "PlacaCorredor",
        "folder": "Arquitetura",
        "materials": (("PlacaCorredor", "1E6A58"),),
        "pivot_y": 0.0,
        "build": build_placa_corredor,
        "bounds": ((-0.025, -0.175, -0.6), (0.025, 0.175, 0.6)),
        "colliders": [],
    },
    {
        "file": "luminaria_morta",
        "prefab": "LuminariaMorta",
        "folder": "Arquitetura",
        "materials": (("Luz", "C8CBCF"), ("TuboMorto", "5E615A")),
        "pivot_y": 5.5,
        "build": build_luminaria_morta,
        "bounds": ((-0.6, 5.38, -0.15), (0.6, 5.5, 0.15)),
        "colliders": [],
    },
    {
        "file": "seta_corredor",
        "prefab": "SetaCorredor",
        "folder": "Arquitetura",
        "materials": (("VerdeSaida", "1F7A45"), ("LetraSaida", "F2F5EE"), ("Metal", "5C636A")),
        "pivot_y": 0.0,
        "build": build_seta_corredor,
        "bounds": ((-0.032, -0.25, -0.35), (0.032, 2.2, 0.35)),
        "colliders": [],
    },
    {
        "file": "placa_13",
        "prefab": "Placa13",
        "folder": "Arquitetura",
        "materials": (("Placa13Azul", "2C5E8C"), ("LetraSaida", "F2F5EE"), ("Metal", "5C636A")),
        "pivot_y": 0.0,
        "build": build_placa_13,
        "bounds": ((-0.032, -0.25, -0.75), (0.032, 2.2, 0.75)),
        "colliders": [],
    },
    {
        "file": "placa_saida",
        "prefab": "PlacaSaida",
        "folder": "Arquitetura",
        "materials": (("Parede", "C8C2B4"), ("VerdeSaida", "1F7A45"), ("LetraSaida", "F2F5EE")),
        "pivot_y": 0.0,
        "build": build_placa_saida,
        "bounds": ((-0.1, 0.0, -0.7), (0.215, 3.1, 0.7)),
        "colliders": [],
    },
    {
        "file": "evaporador",
        "prefab": "Evaporador",
        "folder": "Estacoes",
        "materials": (("Freezer", "E8E6E0"), ("Metal", "5C636A"), ("Registro", "2A2E32")),
        "pivot_y": 0.0,
        "build": build_evaporador,
        "bounds": ((0.0, -0.3, -0.8), (0.45, 0.3, 0.8)),
        "colliders": [],
    },
    {
        "file": "carga_caixas",
        "prefab": "CargaCaixas",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_caixas,
        "bounds": None,
        "colliders": [{"center": [0, 0.725, 0], "size": [0.87, 1.45, 0.65]}],
    },
    {
        "file": "carga_caixas_g",
        "prefab": "CargaCaixasG",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_caixas_g,
        "bounds": None,
        "colliders": [{"center": [0, 0.725, 0], "size": [0.88, 1.45, 1.0]}],
    },
    {
        "file": "carga_fardos_papel",
        "prefab": "CargaFardosPapel",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_fardos_papel,
        "bounds": None,
        "colliders": [{"center": [0, 0.735, 0], "size": [0.73, 1.47, 0.64]}],
    },
    {
        "file": "carga_fardos_limpeza",
        "prefab": "CargaFardosLimpeza",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_fardos_limpeza,
        "bounds": None,
        "colliders": [{"center": [0, 0.735, 0], "size": [0.73, 1.47, 0.64]}],
    },
    {
        "file": "carga_fardos_agua",
        "prefab": "CargaFardosAgua",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_fardos_agua,
        "bounds": None,
        "colliders": [{"center": [0, 0.735, 0], "size": [0.73, 1.47, 0.64]}],
    },
    {
        "file": "carga_latas_cola",
        "prefab": "CargaLatasCola",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_latas_cola,
        "bounds": None,
        "colliders": [{"center": [0, 0.675, 0], "size": [0.66, 1.35, 0.51]}],
    },
    {
        "file": "carga_latas_limao",
        "prefab": "CargaLatasLimao",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_latas_limao,
        "bounds": None,
        "colliders": [{"center": [0, 0.675, 0], "size": [0.66, 1.35, 0.51]}],
    },
    {
        "file": "carga_sacos_arroz",
        "prefab": "CargaSacosArroz",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_sacos_arroz,
        "bounds": None,
        "colliders": [{"center": [0, 0.675, 0], "size": [0.6900000000000001, 1.35, 0.61]}],
    },
    {
        "file": "carga_sacos_acucar",
        "prefab": "CargaSacosAcucar",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_sacos_acucar,
        "bounds": None,
        "colliders": [{"center": [0, 0.675, 0], "size": [0.6900000000000001, 1.35, 0.61]}],
    },
    {
        "file": "carga_garrafoes",
        "prefab": "CargaGarrafoes",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_carga_garrafoes,
        "bounds": None,
        "colliders": [{"center": [0, 0.69, 0], "size": [0.55, 1.38, 0.55]}],
    },
    {
        "file": "fileira_limpeza",
        "prefab": "FileiraLimpeza",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_fileira_limpeza,
        "bounds": None,
        "colliders": [],
    },
    {
        "file": "fileira_higiene",
        "prefab": "FileiraHigiene",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_fileira_higiene,
        "bounds": None,
        "colliders": [],
    },
    {
        "file": "fileira_bebidas",
        "prefab": "FileiraBebidas",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_fileira_bebidas,
        "bounds": None,
        "colliders": [],
    },
    {
        "file": "fileira_mercearia",
        "prefab": "FileiraMercearia",
        "folder": "Props",
        "materials": (("Produtos", "FFFFFF"),),
        "pivot_y": 0.0,
        "build": build_fileira_mercearia,
        "bounds": None,
        "colliders": [],
    },
    {
        "file": "carrinho",
        "prefab": "Carrinho",
        "folder": "Props",
        "materials": (("Carrinho", "A9AEB3"), ("CarrinhoAlca", "8C1A18"), ("Rodinha", "1C1C1E")),
        "pivot_y": 0.0,
        "build": build_carrinho,
        "bounds": None,
        "colliders": [{"center": [0, 0.505, 0.01], "size": [0.6, 1.01, 0.86]}],
    },
)

# Materiais que brilham na Unity (emissão = cor x força).
EMISSIVE = (
    ("Tubo", 1.0),
    ("LetraSaida", 1.6),
    ("VerdeSaida", 0.45),
    ("Placa13Azul", 0.4),
)


def nearly(a, b):
    return all(abs(a[i] - b[i]) <= TOL for i in range(3))


def build_one(collection, spec):
    purge()
    UVSPEC.clear()
    CTX["materials"] = [name for name, _color in spec["materials"]]
    materials = [make_material(name, color) for name, color in spec["materials"]]
    mesh = bpy.data.meshes.new(spec["file"])
    obj = bpy.data.objects.new(spec["file"], mesh)
    collection.objects.link(obj)
    for material in materials:
        mesh.materials.append(material)
    bm = bmesh.new()
    spec["build"](bm)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    apply_uvs(bm)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    if hasattr(mesh, "shade_flat"):
        mesh.shade_flat()
    for polygon in mesh.polygons:
        polygon.use_smooth = False
    mesh.calc_loop_triangles()
    obj.location = (0.0, 0.0, spec["pivot_y"])
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()
    lower, upper, size = unity_bounds(obj)
    if spec["bounds"] is None:
        expect_min, expect_max = lower, upper
    else:
        expect_min, expect_max = spec["bounds"]
    if not nearly(lower, expect_min) or not nearly(upper, expect_max):
        raise RuntimeError(
            "%s fora da medida. min=%s max=%s esperado min=%s max=%s"
            % (spec["file"], lower, upper, expect_min, expect_max)
        )
    if spec["file"] == "portal_entrada":
        for vertex in mesh.vertices:
            unity_y = vertex.co.z
            unity_z = vertex.co.y
            if abs(unity_z) < 1.549 and unity_y < 2.399:
                raise RuntimeError("portal bloqueia o vão em %s" % (vertex.co,))
    blend_path = os.path.join(MODEL_DIR, spec["file"] + ".blend")
    fbx_path = os.path.join(FBX_DIR, spec["file"] + ".fbx")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    export_fbx(obj, fbx_path)
    exported = parse_fbx_bounds(fbx_path)
    if not nearly(exported["min"], expect_min) or not nearly(exported["max"], expect_max):
        raise RuntimeError(
            "%s FBX fora da medida. min=%s max=%s unit=%s translation=%s"
            % (
                spec["file"],
                exported["min"],
                exported["max"],
                exported["unit_scale_factor"],
                exported["translation_cm"],
            )
        )
    record = {
        "file": spec["file"],
        "prefab": spec["prefab"],
        "folder": spec["folder"],
        "materials": [name for name, _color in spec["materials"]],
        "pivot": [0, spec["pivot_y"], 0],
        "colliders": spec["colliders"],
        "triangles": len(mesh.loop_triangles),
        "min": [round(v, 5) for v in exported["min"]],
        "max": [round(v, 5) for v in exported["max"]],
        "size": [round(v, 5) for v in exported["size"]],
        "unit_scale_factor": exported["unit_scale_factor"],
    }
    print(
        "OK %s size=%s min=%s max=%s tris=%d unit=%s"
        % (
            spec["file"],
            tuple(round(v, 5) for v in exported["size"]),
            tuple(round(v, 5) for v in exported["min"]),
            tuple(round(v, 5) for v in exported["max"]),
            record["triangles"],
            exported["unit_scale_factor"],
        )
    )
    return record


def main():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else ["piso"]
    wanted = argv[0]
    if wanted == "todos":
        selected = ASSETS
    elif wanted == "piso":
        selected = (ASSETS[0],)
    else:
        selected = tuple(item for item in ASSETS if item["file"] == wanted)
        if not selected:
            raise SystemExit("modelo desconhecido: %s" % wanted)
    os.makedirs(MODEL_DIR, exist_ok=True)
    os.makedirs(FBX_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    collection = prepare_scene()
    records = [build_one(collection, spec) for spec in selected]
    if wanted == "todos":
        colors = {}
        for spec in ASSETS:
            for name, color in spec["materials"]:
                colors[name] = "FFFFFF" if name in TEXTURES else color
        palette = [{"name": name, "hex": color} for name, color in sorted(colors.items())]
        emissive = [{"name": name, "strength": strength} for name, strength in EMISSIVE]
        with open(KIT_PATH, "w", encoding="utf-8", newline="\n") as handle:
            json.dump(
                {
                    "assets": records,
                    "colors": colors,
                    "palette": palette,
                    "emissive": emissive,
                    "smoothness": [{"name": name, "value": val} for name, val in sorted(SMOOTHNESS.items()) if name in colors],
                    "textures": [
                        {"name": name, "file": TEXTURES[name][0]}
                        for name in sorted(colors)
                        if name in TEXTURES
                    ],
                    "flip": FLIP,
                },
                handle,
                indent=2,
            )
            handle.write("\n")
        print("KIT %s" % KIT_PATH)


if __name__ == "__main__":
    main()
