# Exporta a motocicleta (Assets/Ermo/Modelos/moto.blend) para o FBX e as
# texturas PNG que o jogo carrega de Resources em tempo de execução. O .blend
# é a fonte da verdade; este script só o converte para o formato do jogo.
#
#   blender --background --factory-startup --python exportar_moto.py
#
# 1 unidade = 1 metro. Todas as peças são unidas em uma malha só, com as
# transformações aplicadas. A origem fica no meio da distância entre os eixos,
# no chão (z = 0), e a frente aponta para +Z na Unity (no Blender, -Y).
# As texturas empacotadas do arquivo viram tx_<material>.png na mesma pasta,
# para o MotorbikeRide montar os materiais URP/Lit por nome.

import math
import os

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BLEND = os.path.join(HERE, "moto.blend")
OUT = os.path.normpath(os.path.join(HERE, "..", "Resources", "Ermo", "Moto"))
FBX = os.path.join(OUT, "moto.fbx")

# Distância do centro do modelo até o meio entre os eixos, no eixo X original
# (a frente do modelo aponta para +X no .blend).
WHEELBASE_CENTER_X = .65
ROTATION_Z = -90.0


def mesh_bounds(obj):
    low = Vector((1e9, 1e9, 1e9))
    high = Vector((-1e9, -1e9, -1e9))
    for vertex in obj.data.vertices:
        for axis in range(3):
            low[axis] = min(low[axis], vertex.co[axis])
            high[axis] = max(high[axis], vertex.co[axis])
    return low, high


def save_textures():
    os.makedirs(OUT, exist_ok=True)
    saved = 0
    for image in bpy.data.images:
        if not image.name or image.name in ("Render Result", "Viewer Node"):
            continue
        path = os.path.join(OUT, image.name + ".png")
        image.filepath_raw = path
        image.file_format = "PNG"
        try:
            image.save()
            saved += 1
        except Exception as error:
            print("textura não exportada:", image.name, error)
    return saved


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    os.makedirs(OUT, exist_ok=True)
    for obj in list(bpy.data.objects):
        if obj.type in {"CAMERA", "LIGHT"}:
            bpy.data.objects.remove(obj, do_unlink=True)

    textures = save_textures()

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise SystemExit("sem malha: " + BLEND)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    moto = bpy.context.view_layer.objects.active
    moto.name = "moto"
    moto.data.name = "moto"
    bpy.ops.object.material_slot_remove_unused()

    # Assa a transformação atual na malha e centraliza entre os eixos, com a
    # frente para +Z na Unity e o pneu tocando o chão em y = 0.
    moto.data.transform(moto.matrix_world)
    moto.matrix_world = Matrix.Identity(4)
    moto.data.transform(Matrix.Rotation(math.radians(ROTATION_Z), 4, "Z")
                        @ Matrix.Translation(Vector((-WHEELBASE_CENTER_X, 0, 0))))
    moto.data.update()
    low, high = mesh_bounds(moto)
    moto.data.transform(Matrix.Translation(Vector((0, 0, -low.z))))
    moto.data.update()
    low, high = mesh_bounds(moto)

    bpy.ops.object.select_all(action="DESELECT")
    moto.select_set(True)
    bpy.context.view_layer.objects.active = moto
    bpy.ops.export_scene.fbx(
        filepath=FBX,
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="STRIP",
        embed_textures=False,
    )
    print("MOTO malha %d vértices, %d materiais, %d texturas" %
          (len(moto.data.vertices), len(moto.data.materials), textures))
    print("MOTO bbox Unity x %.2f..%.2f  z %.2f..%.2f  y %.2f..%.2f" %
          (low.x, high.x, -high.y, -low.y, low.z, high.z))
    print("MOTO fbx", FBX, os.path.getsize(FBX))


main()
