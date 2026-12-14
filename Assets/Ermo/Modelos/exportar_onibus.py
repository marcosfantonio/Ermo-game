# Exporta o ônibus rodoviário (Assets/Ermo/Modelos/Onibus.blend) para o OBJ
# que a fase do prólogo e a rodoviária carregam de Resources. O .blend é a
# fonte da verdade; este script só o converte para o formato do jogo.
#
#   blender --background --factory-startup --python exportar_onibus.py
#
# 1 unidade = 1 metro. A malha é reduzida para a escala real (o arquivo está
# em 2x), girada para a frente apontar +Z. O lado da porta sai em +X no jogo
# (a Unity nega o X do OBJ ao importar, então no arquivo ele fica em -X). A
# origem fica no centro da base do veículo, que é o que RodoviariaAssets.Place
# espera.
#
# A porta é exportada à parte, em OnibusPorta.obj, com a origem na dobradiça
# (aresta dianteira, lado de fora). Assim o jogo consegue girá-la para abrir
# durante a cutscene de embarque. O vão da porta é aberto na lataria com um
# boolean, senão a porta abriria sobre uma parede fechada.
#
# Materiais: o modelo já vem pré-texturizado no .blend (materiais TB_* com
# suas cores/emissões). O script preserva esses materiais no OBJ/MTL em vez de
# sobrescrevê-los. O objeto Asfalto é só cenário de apoio do .blend e fica de fora.

import math
import os

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BLEND = os.path.join(HERE, "onibus.blend")
if not os.path.exists(BLEND):
    BLEND = os.path.join(HERE, "Onibus.blend")
OUT = os.path.normpath(os.path.join(HERE, "..", "Resources", "Ermo", "Rodoviaria", "Modelos"))
OBJ = os.path.normpath(os.path.join(OUT, "Onibus.obj"))
DOOR_OBJ = os.path.normpath(os.path.join(OUT, "OnibusPorta.obj"))
MTL = os.path.normpath(os.path.join(OUT, "Onibus.mtl"))
COL = os.path.normpath(os.path.join(OUT, "Onibus_col.txt"))
PIVOT = os.path.normpath(os.path.join(OUT, "Onibus_porta.txt"))

SCALE = .42          # o .blend está em ~2x; 0.42 deixa o ônibus com 10,5 m
ROTATION_Z = -90.0   # frente na Unity +Z e porta no lado +X
DOOR_NAME = "Porta"
SKIP = {"Asfalto"}


def world_bounds(obj):
    low = Vector((1e9, 1e9, 1e9))
    high = Vector((-1e9, -1e9, -1e9))
    for vertex in obj.data.vertices:
        point = obj.matrix_world @ vertex.co
        for axis in range(3):
            low[axis] = min(low[axis], point[axis])
            high[axis] = max(high[axis], point[axis])
    return low, high


def open_door_hole(door):
    """Abre o vão na lataria para a porta separada poder girar."""
    low, high = world_bounds(door)
    bpy.ops.mesh.primitive_cube_add(size=1,
                                    location=((low.x + high.x) * .5, (low.y + high.y) * .5,
                                              (low.z + high.z) * .5))
    cutter = bpy.context.object
    cutter.name = "Vão da porta"
    cutter.scale = ((high.x - low.x) - .08, (high.y - low.y) + .5, (high.z - low.z) - .06)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    chassi = bpy.data.objects["Chassi"]
    modifier = chassi.modifiers.new("Vão da porta", "BOOLEAN")
    modifier.operation = "DIFFERENCE"
    modifier.object = cutter
    modifier.solver = "EXACT"
    bpy.context.view_layer.objects.active = chassi
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    bpy.data.objects.remove(cutter, do_unlink=True)


def bake_transform(obj, matrix):
    obj.data.transform(matrix @ obj.matrix_world)
    obj.matrix_world = Matrix.Identity(4)
    obj.data.update()


def export_obj(obj, path):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.wm.obj_export(
        filepath=path,
        forward_axis="NEGATIVE_Z",
        up_axis="Y",
        export_uv=True,
        export_normals=True,
        export_materials=True,
        export_triangulated_mesh=True,
        export_selected_objects=True,
        apply_modifiers=False,
        path_mode="AUTO",
    )


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    for obj in list(bpy.data.objects):
        if obj.type in {"CAMERA", "LIGHT"}:
            bpy.data.objects.remove(obj, do_unlink=True)

    for obj in list(bpy.data.objects):
        if obj.name in SKIP:
            bpy.data.objects.remove(obj, do_unlink=True)

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise SystemExit("sem malha: " + BLEND)
    door = bpy.data.objects.get(DOOR_NAME)
    if door is None:
        raise SystemExit("sem a porta separada: " + DOOR_NAME)

    open_door_hole(door)

    # A carroceria é um objeto só; a porta sai separada para poder girar.
    body_parts = [o for o in meshes if o is not door]
    bpy.ops.object.select_all(action="DESELECT")
    for obj in body_parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = body_parts[0]
    if len(body_parts) > 1:
        bpy.ops.object.join()
    bus = bpy.context.view_layer.objects.active
    bus.name = "Onibus"
    bpy.ops.object.material_slot_remove_unused()

    # Escala e giro apenas: a frente vai para +Z, como a Unity posiciona os
    # ônibus. Nada de espelhamento aqui — a Unity converte o OBJ (mão direita)
    # para a mão esquerda negando o X, então o arquivo tem que ser exportado
    # direto. O lado da porta cruza essa conversão e sai em +X no jogo, que é
    # o lado da plataforma.
    transform = (Matrix.Scale(SCALE, 4)
                 @ Matrix.Rotation(math.radians(ROTATION_Z), 4, "Z"))
    bake_transform(bus, transform)
    bake_transform(door, transform)

    # Origem no centro da base; a porta é medida contra essa mesma origem.
    low = Vector((1e9, 1e9, 1e9))
    high = Vector((-1e9, -1e9, -1e9))
    for vertex in bus.data.vertices:
        for axis in range(3):
            low[axis] = min(low[axis], vertex.co[axis])
            high[axis] = max(high[axis], vertex.co[axis])
    offset = Vector((-(low.x + high.x) * .5, -(low.y + high.y) * .5, -low.z))
    bus.data.transform(Matrix.Translation(offset))
    bus.data.update()
    door.data.transform(Matrix.Translation(offset))
    door.data.update()
    low += offset
    high += offset

    # Dobradiça: aresta dianteira da porta, na face externa. Em Blender (Z para
    # cima) as horizontais são X e Y; a frente do ônibus é -Y e a aresta
    # dianteira da porta é o menor Y. A face externa é o X de maior módulo.
    door_low, door_high = world_bounds(door)
    outer_x = door_low.x if abs(door_low.x) > abs(door_high.x) else door_high.x
    hinge = Vector((outer_x, door_low.y, 0.0))
    door.data.transform(Matrix.Translation(Vector((-hinge.x, -hinge.y, 0.0))))
    door.data.update()

    export_obj(bus, OBJ)
    export_obj(door, DOOR_OBJ)
    patch_door_mtllib()

    write_collider(low, high)
    write_pivot(hinge, offset, door_low, door_high)
    print("ONIBUS bbox x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f" %
          (low.x, high.x, low.y, high.y, low.z, high.z))
    print("PORTA dobradiça Blender %.2f %.2f  vão %.2f..%.2f" %
          (hinge.x, hinge.y, door_low.z, door_high.z))


def patch_door_mtllib():
    lines = open(DOOR_OBJ, encoding="utf-8").read().splitlines()
    for i, line in enumerate(lines):
        if line.startswith("mtllib "):
            lines[i] = "mtllib Onibus.mtl"
            break
    with open(DOOR_OBJ, "w", encoding="utf-8") as door_file:
        door_file.write("\n".join(lines) + "\n")
    # Blender writes a companion MTL we do not use; the door reuses Onibus.mtl.
    companion = os.path.splitext(DOOR_OBJ)[0] + ".mtl"
    if os.path.exists(companion):
        os.remove(companion)


def write_collider(low, high):
    # Caixa única, ligeiramente recuada da lataria, com a base no chão.
    # low/high estão em coordenadas do Blender (Z para cima); a Unity usa
    # X = Blender X, Y = Blender Z, Z = Blender Y.
    size_x = (high.x - low.x) - .30
    size_y = (high.z - low.z) - .25
    size_z = (high.y - low.y) - .30
    with open(COL, "w", encoding="utf-8") as col:
        col.write("%.3f %.3f %.3f %.3f %.3f %.3f\n" %
                  (0.0, size_y * .5, 0.0, size_x, size_y, size_z))


def write_pivot(hinge, offset, door_low, door_high):
    # Pivô em coordenadas locais da Unity. A Unity nega o X do OBJ ao importar,
    # então X troca de sinal; Z = -Blender Y.
    pivot_x = -hinge.x
    pivot_z = -hinge.y
    with open(PIVOT, "w", encoding="utf-8") as pivot:
        pivot.write("%.3f %.3f %.3f\n" % (pivot_x, 0.0, pivot_z))
    print("PORTA pivô Unity %.2f %.2f %.2f" % (pivot_x, 0.0, pivot_z))


main()
