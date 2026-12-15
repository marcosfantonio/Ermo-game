# Exporta as fontes de vegetação e poste para os FBX que o jogo carrega de
# Resources. Igual ao exportar_onibus.py, o .blend é a fonte da verdade:
#
#   blender --background --factory-startup --python exportar_vegetacao.py
#
# 1 unidade = 1 metro. Nada de chão/luz/câmera do arquivo de autoria vai para o
# jogo. A textura PS1 do mandacaru é salva ao lado do FBX como PNG, porque o
# código aplica o material em tempo de execução.

import os

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
RESOURCES = os.path.normpath(os.path.join(HERE, "..", "Resources", "Ermo"))

MODELS = (
    ("Algaroba.blend", os.path.join(RESOURCES, "Algaroba", "algaroba_texturizada.fbx")),
    ("Arbusto.blend", os.path.join(RESOURCES, "Arbusto", "arbusto.fbx")),
    ("mandacaru.blend", os.path.join(RESOURCES, "Mandacaru", "mandacaru.fbx")),
    ("Poste_concreto.blend", os.path.join(RESOURCES, "Poste", "poste_concreto.fbx")),
)
SKIP = {"Chao", "Sol", "Camera"}


def save_mandacaru_texture():
    image = bpy.data.images.get("mandacaru_ps1_tex")
    if image is None:
        return
    path = os.path.join(RESOURCES, "Mandacaru", "mandacaru_ps1.png")
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    print("TEXTURE", path)


def export_model(blend, output):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, blend))
    for obj in list(bpy.data.objects):
        if obj.type in {"CAMERA", "LIGHT"} or obj.name in SKIP:
            bpy.data.objects.remove(obj, do_unlink=True)

    if blend == "mandacaru.blend":
        save_mandacaru_texture()

    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.data.objects:
        obj.select_set(True)
        if obj.type == "MESH":
            bpy.context.view_layer.objects.active = obj

    os.makedirs(os.path.dirname(output), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=output,
        use_selection=True,
        global_scale=1.0,
        apply_scale_options="FBX_SCALE_ALL",
        apply_unit_scale=True,
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        use_mesh_modifiers=True,
        embed_textures=False,
    )
    print("EXPORTED", output, os.path.getsize(output))


def main():
    for blend, output in MODELS:
        export_model(blend, output)


main()
