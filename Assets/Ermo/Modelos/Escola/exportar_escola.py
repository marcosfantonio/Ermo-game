# Exporta os módulos da Escola de Férias para FBX com eixos conhecidos e
# escreve kit.json, lido por Assets/Ermo/Editor/SchoolPrefabs.cs.
#
#   blender --background --factory-startup --python exportar_escola.py -- todos
#
# 1 unidade = 1 metro. Só malha, sem câmeras nem luzes.
#
# Eixos: o exportador manda Blender +Y para FBX -Z e a Unity converte o FBX
# para mão esquerda espelhando X. O resultado bruto seria Unity X = -Blender X.
# Cada módulo é girado 180° em Z antes de exportar, o que cancela o espelho:
#   Unity X = Blender X, Unity Y = Blender Z, Unity Z = Blender Y.
# Assim a porta do corredor (parede +X no Blender) fica na parede +X na Unity,
# e a sala (x 0..8, y -6..2) fica em x 0..8, z -6..2, com a porta em (0, 0).
#
# Orientação: todas as caixas dos modelos originais estão de dentro para fora
# (volume assinado negativo). O exportador inverte as faces de cada objeto,
# apaga as normais personalizadas e a Unity mostra a superfície certa. O
# xadrez do piso é feito por duas lajes complementares por módulo
# (granito1/granito2, piso_bege/piso_bege2), que não são duplicatas.

import json
import math
import os
import re
import sys

import bpy
import bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "modelos_escola")
OUT = HERE
KIT_PATH = os.path.join(OUT, "kit.json")

TOL = 5e-4

# Nomes de material que devem brilhar (painel de luz no forro).
EMISSIVE = {"luz": 2.2}

# Materiais de parede usados para medir a altura útil do módulo.
WALL_MATERIALS = {"branco_parede", "verde_parede", "azulejo"}

# Peças que não vêm de .blend: são geradas aqui para a Etapa 2 (portas, batentes e sino).
DETAIL_SPECS = ["porta", "marco_sala", "batente", "sino"]
DETAIL_COLORS = {"verde_porta": "76b381", "marco": "89898e", "metal_sino": "7a6a4e",
                 "lousa": "22382c", "sino_latao": "a67c3d", "sino_preto": "1b1a18",
                 "sino_etiqueta": "d9d3bd", "sino_vermelho": "9e2b23"}

# Paleta fixa da Escola de Férias, inspirada no Campus Monteiro do IFPB:
# o azul original dos .blend vira verde institucional sem alterar os .blend.
PALETTE_OVERRIDES = {
    "azulejo_azul": "3c8f62",
    "rodape_azul": "2e7d4f",
}

# Mobília: fontes .blend em modelos_escola/mobilia, exportadas para Escola/Mobilia.
# As peças de aluno já vêm com madeira/metal separados; a mesa do professor é
# remapeada para a paleta e a secretária mantém as cores originais.
MOBILIA_SRC = os.path.join(SRC, "mobilia")
MOBILIA_OUT = os.path.join(OUT, "Mobilia")
MOBILIA_RENAME = {
    "Madeira": "mobilia_madeira",
    "Metal": "mobilia_metal",
    "MetalBranco": "mobilia_branco",
    "PretoMesa": "mobilia_preto",
}
MOBILIA_HEX = {
    "mobilia_madeira": "8b6a4a",
    "mobilia_metal": "5f6468",
    "mobilia_branco": "d9dad5",
    "mobilia_preto": "1b1b1b",
}


def base_name(name):
    return re.sub(r"\.\d+$", "", name)


def canonical_materials():
    """Um único material por nome base, para o join não duplicar slots."""
    canon = {}
    for material in list(bpy.data.materials):
        base = base_name(material.name)
        if base in canon:
            material.user_remap(canon[base])
            bpy.data.materials.remove(material)
        else:
            material.name = base
            canon[base] = material
    return canon


def linear_to_srgb(value):
    value = max(0.0, min(1.0, value))
    return 12.92 * value if value <= 0.0031308 else 1.055 * (value ** (1 / 2.4)) - 0.055


def material_hex(material):
    color = (0.8, 0.8, 0.8)
    if material.use_nodes:
        tree = material.node_tree
        principled = next((n for n in tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if principled is not None:
            color = tuple(principled.inputs["Base Color"].default_value)[:3]
    rgb = [round(linear_to_srgb(c) * 255) for c in color]
    return "%02x%02x%02x" % tuple(rgb)


def load_module(path):
    bpy.ops.wm.open_mainfile(filepath=path)
    for obj in list(bpy.data.objects):
        if obj.type in {"CAMERA", "LIGHT"}:
            bpy.data.objects.remove(obj, do_unlink=True)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise SystemExit("sem malha: " + path)
    canon = canonical_materials()
    return meshes, canon


def world_bounds(objects):
    low = Vector((1e9, 1e9, 1e9))
    high = Vector((-1e9, -1e9, -1e9))
    for obj in objects:
        for corner in obj.bound_box:
            point = obj.matrix_world @ Vector(corner)
            low = Vector((min(low.x, point.x), min(low.y, point.y), min(low.z, point.z)))
            high = Vector((max(high.x, point.x), max(high.y, point.y), max(high.z, point.z)))
    return low, high


def reverse_faces(obj):
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    bmesh.ops.reverse_faces(mesh, faces=mesh.faces)
    mesh.to_mesh(obj.data)
    mesh.free()
    obj.data.update()


def signed_volume(obj):
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    volume = mesh.calc_volume(signed=True)
    mesh.free()
    return volume


def orient_outward(meshes):
    """Todas as caixas dos modelos originais estão de dentro para fora.

    O volume assinado de cada objeto é negativo. Na Unity isso significa que
    a face voltada para o corredor é descartada pelo backface culling e você
    acaba vendo a face do lado oposto da caixa: as paredes parecem certas,
    mas a superfície real fica meio metro atrás, e nas emendas horizontais
    (faixa de azulejo, cantos do cruzamento, piso) falta geometria e sobra
    vazio preto.

    Inverter as faces de quem tem volume negativo resolve de uma vez. Os
    pisos continuam com as duas lajes complementares do xadrez
    (granito1/granito2, piso_bege/piso_bege2), que não são duplicatas.
    """
    for obj in meshes:
        if signed_volume(obj) < 0:
            reverse_faces(obj)
    return meshes


def join_meshes(meshes, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.hide_set(False)
        obj.hide_viewport = False
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = name
    joined.data.name = name
    bpy.ops.object.material_slot_remove_unused()
    # As normais personalizadas originais foram autoradas junto com a geometria
    # invertida. Apagá-las faz a Unity recalcular o sombreamento a partir do
    # winding já corrigido por orient_outward.
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
    # Gira 180° em Z direto nos vértices: cancela o espelho de X da conversão
    # FBX/Unity (Unity X = -Blender X, Unity Z = -Blender Y). O resultado é
    # Unity X = Blender X, Unity Z = Blender Y, com a porta na parede +X.
    joined.data.transform(Matrix.Rotation(math.pi, 4, "Z"))
    joined.data.update()
    return joined


def export_fbx(joined, path):
    bpy.ops.object.select_all(action="DESELECT")
    joined.select_set(True)
    bpy.context.view_layer.objects.active = joined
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
        embed_textures=False,
    )


def box(center, size):
    return {"center": [round(v, 4) for v in center], "size": [round(v, 4) for v in size]}


def corridor_colliders(door, height):
    """Paredes em x = ±1.75. Na variante com porta, a parede +X abre 1,2 m."""
    boxes = [
        box((0, -0.05, 0), (4, 0.1, 4)),
        box((-1.75, height / 2, 0), (0.5, height, 4)),
    ]
    if not door:
        boxes.append(box((1.75, height / 2, 0), (0.5, height, 4)))
        return boxes
    # Dois trechos de 1,4 m ladeando o vão de 1,2 m centrado em z = 0.
    boxes.append(box((1.75, height / 2, -1.3), (0.5, height, 1.4)))
    boxes.append(box((1.75, height / 2, 1.3), (0.5, height, 1.4)))
    lintel = height - 2.26
    if lintel > TOL:
        boxes.append(box((1.75, (2.26 + height) / 2, 0), (0.5, lintel, 1.2)))
    return boxes


def crossing_colliders(height):
    return [
        box((0, -0.05, 0), (4, 0.1, 4)),
        box((-1.75, height / 2, -1.75), (0.5, height, 0.5)),
        box((1.75, height / 2, -1.75), (0.5, height, 0.5)),
        box((-1.75, height / 2, 1.75), (0.5, height, 0.5)),
        box((1.75, height / 2, 1.75), (0.5, height, 0.5)),
    ]


def sala_colliders(deep, height):
    """Sala com a porta em x = 0, centrada em z = 0, e a janela na parede oposta.

    O fundo da sala fica em z = 2 - deep (sala_A: -6, sala_B: -2) e a frente
    em z = 2, como nos modelos.
    """
    z_back = 2 - deep
    middle = 2 - deep / 2
    boxes = [box((4, -0.05, middle), (8, 0.1, deep))]
    # parede da porta (x = 0): dois trechos ladeando o vão de 1,2 m.
    boxes.append(box((0.05, height / 2, (z_back - 0.6) / 2), (0.1, height, -0.6 - z_back)))
    boxes.append(box((0.05, height / 2, 1.3), (0.1, height, 1.4)))
    lintel = height - 2.26
    if lintel > TOL:
        boxes.append(box((0.05, (2.26 + height) / 2, 0), (0.1, lintel, 1.2)))
    boxes.append(box((7.95, height / 2, middle), (0.1, height, deep)))
    boxes.append(box((4, height / 2, z_back + 0.05), (8, height, 0.1)))
    boxes.append(box((4, height / 2, 1.95), (8, height, 0.1)))
    return boxes


def hex_to_linear(hex_string):
    def channel(value):
        value = value / 255.0
        return value / 12.92 if value <= 0.04045 else ((value + 0.055) / 1.055) ** 2.4
    return tuple(channel(int(hex_string[i:i + 2], 16)) for i in (0, 2, 4))


def detail_material(name):
    material = bpy.data.materials.get(name)
    if material is None:
        material = bpy.data.materials.new(name)
    material.use_nodes = True
    principled = next(node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    principled.inputs["Base Color"].default_value = (*hex_to_linear(DETAIL_COLORS[name]), 1.0)
    return material


def mesh_object(name, material, builder):
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    builder(bm)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    mesh.materials.append(material)
    return obj


def cubes(boxes):
    def build(bm):
        for center, size in boxes:
            for vert in bmesh.ops.create_cube(bm, size=1.0)["verts"]:
                vert.co = Vector((vert.co.x * size[0] + center[0],
                                  vert.co.y * size[1] + center[1],
                                  vert.co.z * size[2] + center[2]))
    return build


def cylinder_between(bm, start, end, radius, segments=10):
    """Cilindro de ``start`` até ``end``; usado no braço do badalo."""
    start, end = Vector(start), Vector(end)
    delta = end - start
    rotation = delta.to_track_quat("Z", "Y").to_matrix().to_4x4()
    matrix = Matrix.Translation((start + end) * .5) @ rotation
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments,
                          radius1=radius, radius2=radius, depth=delta.length,
                          matrix=matrix)


def torus_x(bm, center, major, tube, major_segments=24, minor_segments=8):
    """Anel em torno do eixo X, para a borda da campana."""
    rings = []
    for i in range(major_segments):
        theta = 2 * math.pi * i / major_segments
        ring = []
        for j in range(minor_segments):
            phi = 2 * math.pi * j / minor_segments
            radius = major + tube * math.cos(phi)
            ring.append(bm.verts.new((
                center[0] + tube * math.sin(phi),
                center[1] + radius * math.cos(theta),
                center[2] + radius * math.sin(theta),
            )))
        rings.append(ring)
    for i in range(major_segments):
        near, far = rings[i], rings[(i + 1) % major_segments]
        for j in range(minor_segments):
            k = (j + 1) % minor_segments
            bm.faces.new((near[j], near[k], far[k], far[j]))
    bm.normal_update()
    if bm.calc_volume(signed=True) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)


def lathe(profile, axis, segments=20):
    """Sólido de revolução em torno de um eixo vertical em (x, y)."""
    def build(bm):
        rings = []
        for radius, height in profile:
            ring = [bm.verts.new((axis[0] + radius * math.cos(2 * math.pi * s / segments),
                                  axis[1] + radius * math.sin(2 * math.pi * s / segments),
                                  height)) for s in range(segments)]
            rings.append(ring)
        for index in range(len(rings)):
            near, far = rings[index], rings[(index + 1) % len(rings)]
            for s in range(segments):
                t = (s + 1) % segments
                bm.faces.new((near[s], near[t], far[t], far[s]))
        bm.normal_update()
        if bm.calc_volume(signed=True) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
    return build


def build_porta():
    """Folha de porta com a dobradiça na origem (y = 0, z = 0).

    A porta fica na parede +X do corredor: espessura em X, largura em Y e
    altura em Z, como os outros módulos. Depois da conversão da Unity a
    dobradiça fica na origem e a folha se estende para +Z. A folha avança
    3 cm para trás da dobradiça (lado do batente) para que, ao abrir, a
    espessura gire toda para dentro do vão em vez de entrar na parede.
    """
    green = detail_material("verde_porta")
    metal = detail_material("metal_sino")
    leaf = mesh_object("porta_folha", green, cubes([
        ((0, 0.565, 1.11), (0.05, 1.19, 2.18)),
        ((0.028, 0.58, 0.62), (0.006, 0.82, 0.62)),
        ((-0.028, 0.58, 0.62), (0.006, 0.82, 0.62)),
        ((0.028, 0.58, 1.52), (0.006, 0.82, 0.62)),
        ((-0.028, 0.58, 1.52), (0.006, 0.82, 0.62)),
    ]))
    handle = mesh_object("porta_puxador", metal, cubes([
        ((0.036, 0.98, 1.00), (0.024, 0.05, 0.14)),
        ((-0.036, 0.98, 1.00), (0.024, 0.05, 0.14)),
    ]))
    return [leaf, handle], [
        box((0, 1.11, 0.565), (0.05, 2.18, 1.19)),
    ]


def build_marco_sala():
    """Batente no lado da sala (parede de 0,3 m, face interna em x = 0,3)."""
    frame = detail_material("marco")
    jamb = mesh_object("marco_sala", frame, cubes([
        ((0.3275, 0.63, 1.205), (0.065, 0.06, 2.11)),
        ((0.3275, -0.63, 1.205), (0.065, 0.06, 2.11)),
        ((0.3275, 0, 2.29), (0.065, 1.32, 0.06)),
    ]))
    return [jamb], []


def build_batente():
    """Forro de profundidade total entre o marco do corredor e o da sala.

    A folha fica em x = 1,75, no meio dos 0,75 m de parede. Os dois marcos
    só cobrem as faces externas, então sem este forro a sala aparece pelas
    frestas da folha em visão oblíqua. O batente vai de x = 1,445 (dentro do
    marco do corredor) até x = 2,355 (dentro do marco da sala), com o vão de
    1,2 x 2,2 m. A face inferior fica 1 cm abaixo da soleira do marco para
    cobrir também o revelo dele; as faces internas ficam 5 mm à frente da
    parede para não disputar o mesmo plano.
    """
    frame = detail_material("marco")
    # y em Blender = largura do vão; z = altura.
    lining = mesh_object("batente", frame, cubes([
        ((1.9, -0.625, 1.1), (0.91, 0.06, 2.2)),
        ((1.9, 0.625, 1.1), (0.91, 0.06, 2.2)),
        ((1.9, 0, 2.225), (0.91, 1.32, 0.07)),
    ]))
    return [lining], []


def build_sino():
    """Sino de alarme de escola, inspirado na referência do campus.

    A origem continua sendo o encosto na parede. A caixa preta fica embaixo
    e a campana de latão à frente (+X), com o braço do badalo no lado direito.
    """
    brass = detail_material("sino_latao")
    black = detail_material("sino_preto")
    label = detail_material("sino_etiqueta")
    red = detail_material("sino_vermelho")
    metal = detail_material("metal_sino")

    box = mesh_object("sino_caixa", black, cubes([
        ((0.070, 0, -0.190), (0.140, 0.250, 0.220)),
        ((0.142, 0, -0.190), (0.006, 0.232, 0.202)),
    ]))
    tag = mesh_object("sino_etiqueta", label, cubes([
        ((0.147, 0, -0.245), (0.004, 0.100, 0.032)),
    ]))

    def dome(bm):
        matrix = Matrix.Translation((0.110, 0, 0.030)) @ Matrix.Diagonal((.62, 1, 1, 1))
        bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=0.160, matrix=matrix)
    bell = mesh_object("sino_campana", brass, dome)

    def rim(bm):
        torus_x(bm, (0.110, 0, 0.030), 0.160, 0.010)
    edge = mesh_object("sino_aro", brass, rim)

    def bolt(bm):
        matrix = Matrix.Translation((0.212, 0, 0.030)) @ Matrix.Diagonal((.5, 1, 1, 1))
        bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.024, matrix=matrix)
    pin = mesh_object("sino_parafuso", brass, bolt)

    sticker = mesh_object("sino_selo", red, cubes([
        ((0.202, 0.030, 0.095), (0.003, 0.050, 0.027)),
    ]))

    def striker(bm):
        cylinder_between(bm, (0.135, 0.145, -0.250), (0.160, 0.155, -0.110), 0.008, 8)
        matrix = Matrix.Translation((0.160, 0.155, -0.100))
        bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.022, matrix=matrix)
    arm = mesh_object("sino_batedor", metal, striker)
    return [box, tag, bell, edge, pin, sticker, arm], []


def build_lousa():
    """Lousa e moldura na parede do fundo da sala grande.

    Fica atrás da mesa do professor (parede x = 8 no Blender, que a Unity
    mantém como x = 8). A prancheta avança ~4 cm na sala, dentro dos limites
    do módulo; a moldura aparece como uma borda em volta e a bandeja segura
    o giz. Não tem collider próprio: a parede atrás já segura o jogador.
    """
    board_mat = detail_material("lousa")
    frame_mat = detail_material("marco")
    # x/y/z no Blender: a parede do fundo em x = 8, largura em y (a mesa do
    # professor fica em y = -3) e altura em z. A face interna da parede fica
    # em x = 7,75 (a parede visual tem 25 cm); a lousa avança ~5 cm na sala.
    board = mesh_object("lousa", board_mat, cubes([
        ((7.715, -3, 1.72), (0.03, 3.00, 1.10)),
    ]))
    frame = mesh_object("lousa_marco", frame_mat, cubes([
        ((7.735, -3, 1.72), (0.03, 3.16, 1.26)),
        ((7.710, -3, 1.145), (0.06, 3.00, 0.03)),
    ]))
    return [board, frame]


def describe_detail(spec, joined, low, high, materials, colliders):
    names = {
        "porta": ("Porta", "Detalhe", "porta"),
        "marco_sala": ("MarcoSala", "Detalhe", "marco_sala"),
        "batente": ("Batente", "Detalhe", "batente"),
        "sino": ("Sino", "Detalhe", "sino"),
    }
    prefab, folder, kind = names[spec]
    return {
        "file": spec,
        "prefab": prefab,
        "folder": folder,
        "kind": kind,
        "door": spec == "porta",
        "style": "",
        "materials": materials,
        "pivot": [0, 0, 0],
        "min": [round(low.x, 4), round(low.z, 4), round(low.y, 4)],
        "max": [round(high.x, 4), round(high.z, 4), round(high.y, 4)],
        "colliders": colliders,
    }


def build_detail(spec):
    builders = {"porta": build_porta, "marco_sala": build_marco_sala,
                "batente": build_batente, "sino": build_sino}
    meshes, colliders = builders[spec]()
    low, high = world_bounds(meshes)
    meshes = orient_outward(meshes)
    joined = join_meshes(meshes, spec)
    materials = [m.name for m in joined.data.materials if m is not None]
    export_fbx(joined, os.path.join(OUT, spec + ".fbx"))
    record = describe_detail(spec, joined, low, high, materials, colliders)
    print("SCHOOL %-18s %5.2f x %5.2f x %5.2f m  %4d tri  %d mat  %d col"
          % (spec, high.x - low.x, high.z - low.z, high.y - low.y,
             len(joined.data.polygons), len(materials), len(colliders)))
    for name in materials:
        record.setdefault("hex", {})[name] = DETAIL_COLORS[name]
    return record


def describe(spec, joined, low, high, materials):
    height = high.z - 0.1
    door = spec.endswith("_porta")
    if spec.startswith("corredor"):
        colliders = corridor_colliders(door, height)
    elif spec.startswith("cruzamento"):
        colliders = crossing_colliders(height)
    else:
        # sala_A é 8x8 (y -6..2); sala_B é 8x4 (y -2..2).
        deep = 8 if spec.endswith("_A") else 4
        colliders = sala_colliders(deep, height)
    prefab = "".join(part[:1].upper() + part[1:] for part in spec.split("_"))
    folder = "Corredor" if spec.startswith("corredor") else "Cruzamento" if spec.startswith("cruzamento") else "Sala"
    kind = "corredor" if spec.startswith("corredor") else "cruzamento" if spec.startswith("cruzamento") else "sala"
    style = spec.split("_")[1]
    return {
        "file": spec,
        "prefab": prefab,
        "folder": folder,
        "kind": kind,
        "door": door,
        "style": style,
        "materials": materials,
        # Origem em (0, 0, 0); a bbox já está em coordenadas da Unity.
        "pivot": [0, 0, 0],
        "min": [round(low.x, 4), round(low.z, 4), round(low.y, 4)],
        "max": [round(high.x, 4), round(high.z, 4), round(high.y, 4)],
        "colliders": colliders,
    }


def build_one(spec):
    path = os.path.join(SRC, spec + ".blend")
    meshes, canon = load_module(path)
    if spec == "sala_A":
        # A lousa é fixa no fundo da sala grande, atrás da mesa do professor;
        # a sala pequena (coordenação) não leva lousa.
        meshes += build_lousa()
    low, high = world_bounds(meshes)
    meshes = orient_outward(meshes)
    joined = join_meshes(meshes, spec)
    materials = [m.name for m in joined.data.materials if m is not None]
    export_fbx(joined, os.path.join(OUT, spec + ".fbx"))
    record = describe(spec, joined, low, high, materials)
    print("SCHOOL %-18s %5.2f x %5.2f x %5.2f m  %4d tri  %d mat  %d col"
          % (spec, high.x - low.x, high.z - low.z, high.y - low.y,
             len(joined.data.polygons), len(materials), len(record["colliders"])))
    for name in materials:
        material = canon.get(name)
        if material is not None:
            record.setdefault("hex", {})[name] = material_hex(material)
        elif name in DETAIL_COLORS:
            record.setdefault("hex", {})[name] = DETAIL_COLORS[name]
    return record


def build_mobilia(spec):
    """Móvel avulso: escala/pivô já resolvidos no .blend, paleta plana.

    A mobília já vem com as faces viradas para fora e não passa por
    orient_outward. Várias peças são superfícies planas de um lado só (tela e
    teclado do notebook, trackpad, café, papel): o volume assinado de uma
    superfície aberta não indica orientação, e inverter o objeto inteiro
    deixaria essas faces viradas para dentro — com o backface culling da
    Unity, a tela ficaria transparente e apareceria a madeira da mesa pelos
    vãos do teclado. Os módulos da escola continuam passando por
    orient_outward, porque aquelas caixas foram autoradas de dentro para fora.
    """
    path = os.path.join(MOBILIA_SRC, spec + ".blend")
    meshes, _ = load_module(path)
    if spec == "mesa_professor":
        # A mesa do professor veio com textura em Madeira; o pipeline é de
        # material chapado, então os nomes entram na paleta da escola.
        for material in list(bpy.data.materials):
            mapped = MOBILIA_RENAME.get(material.name)
            if mapped:
                material.name = mapped
    low, high = world_bounds(meshes)
    joined = join_meshes(meshes, spec)
    materials = [m.name for m in joined.data.materials if m is not None]
    os.makedirs(MOBILIA_OUT, exist_ok=True)
    export_fbx(joined, os.path.join(MOBILIA_OUT, spec + ".fbx"))
    # A bbox já está em coordenadas da Unity, como nos módulos.
    unity_min = Vector((low.x, low.z, low.y))
    unity_max = Vector((high.x, high.z, high.y))
    center = (unity_min + unity_max) * .5
    size = unity_max - unity_min
    record = {
        "file": spec,
        "prefab": "".join(part[:1].upper() + part[1:] for part in spec.split("_")),
        "folder": "Mobilia",
        "kind": "mobilia",
        "door": False,
        "style": "",
        "materials": materials,
        "pivot": [0, 0, 0],
        "min": [round(unity_min.x, 4), round(unity_min.y, 4), round(unity_min.z, 4)],
        "max": [round(unity_max.x, 4), round(unity_max.y, 4), round(unity_max.z, 4)],
        "colliders": [box(center, size)],
    }
    for name in materials:
        if name in MOBILIA_HEX:
            record.setdefault("hex", {})[name] = MOBILIA_HEX[name]
        else:
            material = bpy.data.materials.get(name)
            if material is not None:
                record.setdefault("hex", {})[name] = material_hex(material)
    print("MOBILIA %-18s %5.2f x %5.2f x %5.2f m  %4d tri  %d mat  %d col"
          % (spec, size.x, size.y, size.z, len(joined.data.polygons), len(materials), 1))
    return record


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["todos"]
    wanted = argv[0]
    specs = sorted(
        name[:-len(".blend")]
        for name in os.listdir(SRC)
        if name.endswith(".blend")
    )
    mobilia = sorted(
        name[:-len(".blend")]
        for name in os.listdir(MOBILIA_SRC)
        if name.endswith(".blend")
    ) if os.path.isdir(MOBILIA_SRC) else []
    os.makedirs(OUT, exist_ok=True)
    if wanted == "todos":
        records = [build_one(spec) for spec in specs]
        records += [build_detail(spec) for spec in DETAIL_SPECS]
        records += [build_mobilia(spec) for spec in mobilia]
    elif wanted in DETAIL_SPECS:
        records = [build_detail(wanted)]
    elif wanted in mobilia:
        records = [build_mobilia(wanted)]
    elif wanted in specs:
        records = [build_one(wanted)]
    else:
        raise SystemExit("módulo desconhecido: " + wanted)
    palette = {}
    for record in records:
        for name, value in record.pop("hex", {}).items():
            palette[name] = value
    palette.update(PALETTE_OVERRIDES)
    kit = {
        "assets": records,
        "palette": [{"name": name, "hex": value} for name, value in sorted(palette.items())],
        "emissive": [{"name": name, "strength": strength} for name, strength in sorted(EMISSIVE.items())],
    }
    with open(KIT_PATH, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(kit, handle, indent=2)
        handle.write("\n")
    print("KIT " + KIT_PATH)


if __name__ == "__main__":
    main()
