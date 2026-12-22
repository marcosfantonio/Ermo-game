# Gera materiais URP, metas de importação e prefabs a partir de kit.json.
# O fileID da malha segue o importador da Unity 2019.3+: xxHash64 de "Type:Mesh-><nome>".
# Se a Unity resolver outro id, Ermo/Rebuild Atacarejo Prefabs regrava o vínculo.

import hashlib
import json
import os
import re

ERMO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ASSETS = os.path.abspath(os.path.join(ERMO, ".."))
KIT = os.path.join(os.path.dirname(__file__), "kit.json")

MASK64 = (1 << 64) - 1
P1 = 0x9E3779B185EBCA87
P2 = 0xC2B2AE3D27D4EB4F
P3 = 0x165667B19E3779F9
P4 = 0x85EBCA77C2B2AE63
P5 = 0x27D4EB2F165667C5


def rotl(value, count):
    return ((value << count) | (value >> (64 - count))) & MASK64


def xxh_round(acc, lane):
    acc = (acc + lane * P2) & MASK64
    acc = rotl(acc, 31)
    acc = (acc * P1) & MASK64
    return acc


def xxh64(data, seed=0):
    length = len(data)
    index = 0
    if length >= 32:
        acc1 = (seed + P1 + P2) & MASK64
        acc2 = (seed + P2) & MASK64
        acc3 = seed & MASK64
        acc4 = (seed - P1) & MASK64
        while index + 32 <= length:
            acc1 = xxh_round(acc1, int.from_bytes(data[index : index + 8], "little"))
            acc2 = xxh_round(acc2, int.from_bytes(data[index + 8 : index + 16], "little"))
            acc3 = xxh_round(acc3, int.from_bytes(data[index + 16 : index + 24], "little"))
            acc4 = xxh_round(acc4, int.from_bytes(data[index + 24 : index + 32], "little"))
            index += 32
        digest = (
            rotl(acc1, 1) + rotl(acc2, 7) + rotl(acc3, 12) + rotl(acc4, 18)
        ) & MASK64
        for acc in (acc1, acc2, acc3, acc4):
            digest ^= xxh_round(0, acc)
            digest = (digest * P1 + P4) & MASK64
    else:
        digest = (seed + P5) & MASK64
    digest = (digest + length) & MASK64
    while index + 8 <= length:
        lane = int.from_bytes(data[index : index + 8], "little")
        digest ^= xxh_round(0, lane)
        digest = (rotl(digest, 27) * P1 + P4) & MASK64
        index += 8
    if index + 4 <= length:
        lane = int.from_bytes(data[index : index + 4], "little")
        digest ^= (lane * P1) & MASK64
        digest = (rotl(digest, 23) * P2 + P3) & MASK64
        index += 4
    while index < length:
        digest ^= (data[index] * P5) & MASK64
        digest = (rotl(digest, 11) * P1) & MASK64
        index += 1
    digest ^= digest >> 33
    digest = (digest * P2) & MASK64
    digest ^= digest >> 29
    digest = (digest * P3) & MASK64
    digest ^= digest >> 32
    return digest


def mesh_file_id(mesh_name):
    digest = xxh64(f"Type:Mesh->{mesh_name}".encode("utf-8"))
    return digest - (1 << 64) if digest >= (1 << 63) else digest


def guid(name):
    return hashlib.md5(f"ermo.atacarejo.{name}".encode("utf-8")).hexdigest()


def existing_guid(meta_path, fallback_key):
    if os.path.exists(meta_path):
        with open(meta_path, encoding="utf-8") as handle:
            match = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", handle.read(), re.M)
        if match:
            return match.group(1)
    return guid(fallback_key)


def existing_mesh_file_id(prefab_path, fallback_id):
    if os.path.exists(prefab_path):
        with open(prefab_path, encoding="utf-8") as handle:
            match = re.search(r"m_Mesh:\s*\{fileID:\s*(-?\d+),", handle.read())
        if match:
            return int(match.group(1))
    return fallback_id


def existing_root_file_id(prefab_path):
    if os.path.exists(prefab_path):
        with open(prefab_path, encoding="utf-8") as handle:
            match = re.search(r"^--- !u!1 &(-?\d+)\s*$", handle.read(), re.M)
        if match:
            return int(match.group(1))
    return 100000


def srgb_channel(value):
    channel = value / 255.0
    if channel <= 0.04045:
        return channel / 12.92
    return ((channel + 0.055) / 1.055) ** 2.4


def linear_color(hex_color):
    hex_color = hex_color.lstrip("#")
    channels = [int(hex_color[i : i + 2], 16) for i in (0, 2, 4)]
    red, green, blue = (srgb_channel(channel) for channel in channels)
    return red, green, blue


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)


def folder_meta(name):
    return f"fileFormatVersion: 2\nguid: {guid('folder.' + name)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"


def material_yaml(name, hex_color, texture_guid=None, emission_strength=0.0, smoothness=0.1):
    red, green, blue = linear_color(hex_color)
    color = "{r: %.8f, g: %.8f, b: %.8f, a: 1}" % (red, green, blue)
    if emission_strength > 0.0:
        emission = "{r: %.8f, g: %.8f, b: %.8f, a: 1}" % (
            red * emission_strength,
            green * emission_strength,
            blue * emission_strength,
        )
        keywords = "\n  - _EMISSION"
        lightmap_flags = 2
    else:
        emission = "{r: 0, g: 0, b: 0, a: 1}"
        keywords = " []"
        lightmap_flags = 4
    tex_ref = (
        f"{{fileID: 2800000, guid: {texture_guid}, type: 3}}"
        if texture_guid
        else "{fileID: 0}"
    )
    return f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords:{keywords}
  m_InvalidKeywords: []
  m_LightmapFlags: {lightmap_flags}
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {tex_ref}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _BumpMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailAlbedoMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailMask:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailNormalMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _EmissionMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MainTex:
        m_Texture: {tex_ref}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MetallicGlossMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _OcclusionMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _ParallaxMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _SpecGlossMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _AlphaClip: 0
    - _AlphaToMask: 0
    - _Blend: 0
    - _BumpScale: 1
    - _Cull: 2
    - _Cutoff: 0.5
    - _DetailAlbedoMapScale: 1
    - _DetailNormalMapScale: 1
    - _DstBlend: 0
    - _DstBlendAlpha: 0
    - _EnvironmentReflections: 1
    - _GlossMapScale: 0
    - _Glossiness: {smoothness}
    - _GlossyReflections: 0
    - _Metallic: 0
    - _OcclusionStrength: 1
    - _Parallax: 0.005
    - _QueueOffset: 0
    - _ReceiveShadows: 1
    - _Smoothness: {smoothness}
    - _SmoothnessTextureChannel: 0
    - _SpecularHighlights: 1
    - _SrcBlend: 1
    - _SrcBlendAlpha: 1
    - _Surface: 0
    - _WorkflowMode: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {color}
    - _Color: {color}
    - _EmissionColor: {emission}
    - _SpecColor: {{r: 0.19999996, g: 0.19999996, b: 0.19999996, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""


def material_meta(name, mat_guid):
    return f"""fileFormatVersion: 2
guid: {mat_guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 2100000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def fbx_meta(file_name, asset_guid):
    return f"""fileFormatVersion: 2
guid: {asset_guid}
ModelImporter:
  serializedVersion: 24600
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 0
    materialName: 0
    materialSearch: 1
    materialLocation: 1
    searchTexturesGlobally: 0
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    preBakeConvexCollisionMesh: 0
    preBakeTriangleCollisionMesh: 0
    importPhysicalCameras: 0
    importVisibility: 1
    importBlendShapes: 0
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 1
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    generateMeshLods: 0
    meshLodGenerationFlags: 0
    maximumMeshLod: -1
    importUVs: -1
    importVertexColors: 0
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
    calculateBlendshapeNormalsDeltaFromImportedNormals: 0
  referencedClips: []
  importAnimation: 0
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: 0
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 0
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""



def texture_meta(tex_guid):
    return f"""fileFormatVersion: 2
guid: {tex_guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 0
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Android
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
  script: {{fileID: 21037, guid: 0000000000000000e000000000000000, type: 0}}
"""


def vec(values):
    return "{x: %s, y: %s, z: %s}" % (fmt(values[0]), fmt(values[1]), fmt(values[2]))


def fmt(value):
    text = "%.5f" % float(value)
    if "." in text:
        text = text.rstrip("0").rstrip(".")
    if text in {"-0", ""}:
        return "0"
    return text


def component_header(type_id, file_id, body):
    return f"--- !u!{type_id} &{file_id}\n{body}"


def game_object(file_id, name, components):
    lines = "\n".join(f"  - component: {{fileID: {component}}}" for component in components)
    return f"""--- !u!1 &{file_id}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
{lines}
  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
"""


def transform(file_id, game_object_id, position, children):
    child_block = " []" if not children else "\n" + "\n".join(
        f"  - {{fileID: {child}}}" for child in children
    )
    return f"""--- !u!4 &{file_id}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object_id}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {vec(position)}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children:{child_block}
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
"""


def child_transform(file_id, game_object_id, father_id):
    return f"""--- !u!4 &{file_id}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object_id}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: {father_id}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
"""


def mesh_filter(file_id, game_object_id, mesh_id, mesh_guid):
    return f"""--- !u!33 &{file_id}
MeshFilter:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object_id}}}
  m_Mesh: {{fileID: {mesh_id}, guid: {mesh_guid}, type: 3}}
"""


def mesh_renderer(file_id, game_object_id, material_guids, cast_shadows=1):
    slots = "\n".join(
        f"  - {{fileID: 2100000, guid: {material_guid}, type: 2}}" for material_guid in material_guids
    )
    return f"""--- !u!23 &{file_id}
MeshRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object_id}}}
  m_Enabled: 1
  m_CastShadows: {cast_shadows}
  m_ReceiveShadows: 1
  m_DynamicOccludee: 1
  m_StaticShadowCaster: 0
  m_MotionVectors: 1
  m_LightProbeUsage: 1
  m_ReflectionProbeUsage: 1
  m_RayTracingMode: 2
  m_RayTraceProcedural: 0
  m_RayTracingAccelStructBuildFlagsOverride: 0
  m_RayTracingAccelStructBuildFlags: 1
  m_SmallMeshCulling: 1
  m_RenderingLayerMask: 1
  m_RendererPriority: 0
  m_Materials:
{slots}
  m_StaticBatchInfo:
    firstSubMesh: 0
    subMeshCount: 0
  m_StaticBatchRoot: {{fileID: 0}}
  m_ProbeAnchor: {{fileID: 0}}
  m_LightProbeVolumeOverride: {{fileID: 0}}
  m_ScaleInLightmap: 1
  m_ReceiveGI: 1
  m_PreserveUVs: 0
  m_IgnoreNormalsForChartDetection: 0
  m_ImportantGI: 0
  m_StitchLightmapSeams: 1
  m_SelectedEditorRenderState: 3
  m_MinimumChartSize: 4
  m_AutoUVMaxDistance: 0.5
  m_AutoUVMaxAngle: 89
  m_LightmapParameters: {{fileID: 0}}
  m_SortingLayerID: 0
  m_SortingLayer: 0
  m_SortingOrder: 0
  m_AdditionalVertexStreams: {{fileID: 0}}
"""


def box_collider(file_id, game_object_id, center, size):
    return f"""--- !u!65 &{file_id}
BoxCollider:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object_id}}}
  m_Material: {{fileID: 0}}
  m_IncludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_ExcludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_LayerOverridePriority: 0
  m_IsTrigger: 0
  m_ProvidesContacts: 0
  m_Enabled: 1
  m_Radius: 0.5
  m_Center: {vec(center)}
  m_Size: {vec(size)}
"""


def prefab_yaml(asset, mesh_id, mesh_guid, material_guids, root=100000):
    root_transform = root + 1
    mf_id = root + 2
    mr_id = root + 3
    col_id = root + 4
    cast_shadows = 1 if asset["colliders"] else 0
    pieces = [
        game_object(
            root,
            asset["prefab"],
            [root_transform, mf_id, mr_id] + ([col_id] if len(asset["colliders"]) == 1 else []),
        ),
        transform(
            root_transform,
            root,
            asset["pivot"],
            [200001 + index * 10 for index in range(len(asset["colliders"]))]
            if len(asset["colliders"]) > 1
            else [],
        ),
        mesh_filter(mf_id, root, mesh_id, mesh_guid),
        mesh_renderer(mr_id, root, material_guids, cast_shadows=cast_shadows),
    ]
    if len(asset["colliders"]) == 1:
        collider = asset["colliders"][0]
        pieces.append(box_collider(col_id, root, collider["center"], collider["size"]))
    elif len(asset["colliders"]) > 1:
        for index, collider in enumerate(asset["colliders"]):
            child = 200000 + index * 10
            child_transform_id = child + 1
            name = "MontanteNegativo" if index == 0 else "MontantePositivo"
            pieces.append(game_object(child, name, [child_transform_id, child + 2]))
            pieces.append(child_transform(child_transform_id, child, root_transform))
            pieces.append(box_collider(child + 2, child, collider["center"], collider["size"]))
    return "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" + "".join(
        piece if piece.endswith("\n") else piece + "\n" for piece in pieces
    )


def prefab_meta(name, asset_guid):
    return f"""fileFormatVersion: 2
guid: {asset_guid}
PrefabImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


NEW_KIT_FIELDS = (
    ("Carrinho", "carrinho"),
    ("CargaCaixas", "cargaCaixas"),
    ("CargaCaixasG", "cargaCaixasG"),
    ("CargaFardosPapel", "cargaFardosPapel"),
    ("CargaFardosLimpeza", "cargaFardosLimpeza"),
    ("CargaFardosAgua", "cargaFardosAgua"),
    ("CargaLatasCola", "cargaLatasCola"),
    ("CargaLatasLimao", "cargaLatasLimao"),
    ("CargaSacosArroz", "cargaSacosArroz"),
    ("CargaSacosAcucar", "cargaSacosAcucar"),
    ("CargaGarrafoes", "cargaGarrafoes"),
    ("FileiraLimpeza", "fileiraLimpeza"),
    ("FileiraHigiene", "fileiraHigiene"),
    ("FileiraBebidas", "fileiraBebidas"),
    ("FileiraMercearia", "fileiraMercearia"),
)


def update_kit_asset(prefab_refs):
    asset_path = os.path.join(ERMO, "Settings", "AtacarejoKit.asset")
    if not os.path.exists(asset_path):
        return
    with open(asset_path, encoding="utf-8") as handle:
        content = handle.read()
    for prefab_name, field_name in NEW_KIT_FIELDS:
        if prefab_name not in prefab_refs:
            continue
        file_id, pguid = prefab_refs[prefab_name]
        line = f"  {field_name}: {{fileID: {file_id}, guid: {pguid}, type: 3}}"
        pattern = re.compile(rf"^  {re.escape(field_name)}:.*$", re.M)
        if pattern.search(content):
            content = pattern.sub(line, content, count=1)
        else:
            if not content.endswith("\n"):
                content += "\n"
            content += line + "\n"
    write(asset_path, content)


def main():
    empty = xxh64(b"")
    if empty != 0xEF46DB3751D8E999:
        raise SystemExit("xxHash64 vazio deu %x" % empty)
    with open(KIT, encoding="utf-8") as handle:
        kit = json.load(handle)
    folders = [
        "Materials",
        "Materials/Atacarejo",
        "Modelos/Atacarejo",
        "Textures",
        "Textures/Atacarejo",
        "Prefabs",
        "Prefabs/Atacarejo",
        "Prefabs/Atacarejo/Arquitetura",
        "Prefabs/Atacarejo/Estacoes",
        "Prefabs/Atacarejo/Props",
    ]
    for folder in folders:
        meta_path = os.path.join(ERMO, folder + ".meta")
        if not os.path.exists(meta_path):
            write(meta_path, folder_meta(folder))
    tex_guids = {}
    for entry in kit.get("textures", []):
        tex_name = entry["name"]
        tex_file = entry["file"]
        tex_path = os.path.join(ERMO, "Textures", "Atacarejo", tex_file)
        if not os.path.exists(tex_path):
            raise SystemExit("Textura ausente: " + tex_path)
        tmeta = tex_path + ".meta"
        tguid = existing_guid(tmeta, "tex." + tex_name)
        write(tmeta, texture_meta(tguid))
        tex_guids[tex_name] = tguid
    emissive = {entry["name"]: float(entry["strength"]) for entry in kit.get("emissive", [])}
    smooth = {entry["name"]: float(entry["value"]) for entry in kit.get("smoothness", [])}
    mat_guids = {}
    for name, hex_color in kit["colors"].items():
        directory = os.path.join(ERMO, "Materials", "Atacarejo")
        mpath = os.path.join(directory, name + ".mat")
        mmeta = mpath + ".meta"
        mguid = existing_guid(mmeta, "mat." + name)
        write(mpath, material_yaml(name, hex_color, tex_guids.get(name), emissive.get(name, 0.0), smooth.get(name, 0.1)))
        write(mmeta, material_meta(name, mguid))
        mat_guids[name] = mguid
    prefab_refs = {}
    for asset in kit["assets"]:
        file_name = asset["file"]
        fbx = os.path.join(ERMO, "Modelos", "Atacarejo", file_name + ".fbx")
        if not os.path.exists(fbx):
            raise SystemExit("FBX ausente: " + fbx)
        fmeta = fbx + ".meta"
        fguid = existing_guid(fmeta, "fbx." + file_name)
        write(fmeta, fbx_meta(file_name, fguid))
        prefab_path = os.path.join(ERMO, "Prefabs", "Atacarejo", asset["folder"], asset["prefab"] + ".prefab")
        mesh_id = existing_mesh_file_id(prefab_path, mesh_file_id(file_name))
        pmeta = prefab_path + ".meta"
        pguid = existing_guid(pmeta, "prefab." + asset["prefab"])
        root_id = existing_root_file_id(prefab_path)
        asset_mat_guids = [mat_guids[m] for m in asset["materials"]]
        write(prefab_path, prefab_yaml(asset, mesh_id, fguid, asset_mat_guids, root=root_id))
        write(pmeta, prefab_meta(asset["prefab"], pguid))
        prefab_refs[asset["prefab"]] = (root_id, pguid)
        print(
            "%s fileID=%s size=%s tris=%s"
            % (file_name, mesh_id, asset["size"], asset["triangles"])
        )
    update_kit_asset(prefab_refs)


if __name__ == "__main__":
    main()
