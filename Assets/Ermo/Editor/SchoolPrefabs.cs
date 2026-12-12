using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo.Editor
{
    // Links the Escola de Férias FBX kit (exported by
    // Assets/Ermo/Modelos/Escola/exportar_escola.py) to URP materials, box
    // colliders, prefabs and the SchoolKit asset. Also builds Escola.unity.
    // Safe to run again: it only fixes what differs.
    public static class SchoolPrefabs
    {
        const string ModelDir = "Assets/Ermo/Modelos/Escola/";
        const string MobiliaDir = ModelDir + "Mobilia/";
        const string KitJson = ModelDir + "kit.json";
        const string MaterialDir = "Assets/Ermo/Materials/Escola/";
        const string PrefabDir = "Assets/Ermo/Prefabs/Escola/";
        const string KitAssetPath = "Assets/Ermo/Settings/SchoolKit.asset";
        const string ScenePath = "Assets/Ermo/Scenes/Escola.unity";
        const string SettingsPath = "Assets/Ermo/Settings/MeadowWorld.asset";
        const string LensShaderPath = "Assets/Ermo/Shaders/PixelLens.shader";

        static readonly Dictionary<string, string> KitFields = new Dictionary<string, string>
        {
            { "CorredorA", "corredorA" }, { "CorredorB", "corredorB" }, { "CorredorC", "corredorC" },
            { "CorredorAPorta", "corredorAPorta" }, { "CorredorBPorta", "corredorBPorta" },
            { "CorredorCPorta", "corredorCPorta" },
            { "CruzamentoA", "cruzamentoA" }, { "CruzamentoB", "cruzamentoB" },
            { "CruzamentoC", "cruzamentoC" },
            { "SalaA", "salaA" }, { "SalaB", "salaB" },
            { "Porta", "porta" }, { "MarcoSala", "marcoSala" }, { "Sino", "sino" },
            { "MesaAluno", "mesaAluno" }, { "CadeiraAluno", "cadeiraAluno" },
            { "MesaProfessor", "mesaProfessor" }, { "MesaSecretaria", "mesaSecretaria" }
        };

        [MenuItem("Ermo/Rebuild School Prefabs")]
        public static void RebuildFromMenu() => Rebuild(false);

        [MenuItem("Ermo/Rebuild School Scene")]
        public static void RebuildSceneFromMenu() => Rebuild(true);

        // Forces Escola.unity to be rewritten even if it already exists.
        [MenuItem("Ermo/Rebuild School Scene (force)")]
        public static void ForceSceneFromMenu()
        {
            BuildScene(true);
            AssetDatabase.SaveAssets();
        }

        // Unity -batchmode -executeMethod Ermo.Editor.SchoolPrefabs.ForceSceneBatch
        public static void ForceSceneBatch()
        {
            int code = 0;
            try { BuildScene(true); AssetDatabase.SaveAssets(); }
            catch (Exception e) { Debug.LogError("ESCOLA SCENE FAILED: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        // Batch entry: Unity -batchmode -executeMethod Ermo.Editor.SchoolPrefabs.RebuildBatch
        public static void RebuildBatch()
        {
            int code = 0;
            try { Rebuild(true); }
            catch (Exception e) { Debug.LogError("ESCOLA PREFABS FAILED: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static void Rebuild(bool withScene)
        {
            if (!File.Exists(KitJson)) throw new FileNotFoundException("Kit da escola não encontrado", KitJson);
            var kit = JsonUtility.FromJson<KitFile>(File.ReadAllText(KitJson));
            if (kit?.assets == null || kit.assets.Length == 0) throw new InvalidOperationException("kit.json sem modelos.");

            AssetDatabase.Refresh();
            foreach (var asset in kit.assets) ConfigureImporter(FbxPath(asset));
            AssetDatabase.Refresh();
            int materials = SyncMaterials(kit);
            var problems = new List<string>();
            int created = 0;
            foreach (var asset in kit.assets)
            {
                string fbx = FbxPath(asset);
                var mesh = LoadMesh(fbx, asset.file);
                if (mesh == null) { problems.Add("malha ausente: " + fbx); continue; }
                CheckBounds(asset, mesh, problems);
                CheckColliders(asset, mesh, problems);
                string path = PrefabDir + asset.folder + "/" + asset.prefab + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { CreatePrefab(asset, mesh, path); created++; }
                else RelinkPrefab(asset, mesh, path);
            }
            AttachDetails(problems);
            CheckOrientation(problems);
            int linked = AssignKit(problems);
            AssetDatabase.SaveAssets();
            if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems));
            if (withScene) BuildScene(false);
            Debug.Log($"ERMO ESCOLA PREFABS PASSED: {kit.assets.Length} modelos, {created} prefabs novos, " +
                      $"{materials} materiais, {linked} campos do kit.");
        }

        static void ConfigureImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) { AssetDatabase.ImportAsset(path); importer = AssetImporter.GetAtPath(path) as ModelImporter; }
            if (importer == null) return;
            bool dirty = importer.globalScale != 1f || !importer.useFileScale || importer.addCollider ||
                         importer.bakeAxisConversion || importer.materialImportMode != ModelImporterMaterialImportMode.None ||
                         importer.importAnimation || importer.importCameras || importer.importLights;
            if (!dirty) return;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.addCollider = false;
            importer.bakeAxisConversion = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
        }

        // Material colours are serialized in sRGB; the exporter writes the
        // Blender colour already converted. URP/Lit, Metallic 0, Smoothness .1.
        static int SyncMaterials(KitFile kit)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP/Lit não encontrado.");
            // _EMISSION é uma keyword local do URP; EnableKeyword(string) pode
            // gravar uma keyword global que o shader local ignora. É por isso
            // que os painéis e o forro do vão saíam pretos.
            var emission = new LocalKeyword(shader, "_EMISSION");
            var glow = new Dictionary<string, float>();
            if (kit.emissive != null) foreach (var e in kit.emissive) glow[e.name] = e.strength;
            // A mobília repete a mesma malha dezenas de vezes por sala; GPU
            // instancing mantém o custo de desenho baixo quando as salas
            // carregadas se enchem de carteiras.
            var instanced = new HashSet<string>();
            if (kit.assets != null)
                foreach (var asset in kit.assets)
                    if (asset.folder == "Mobilia" && asset.materials != null)
                        foreach (var name in asset.materials) instanced.Add(name);
            int count = 0;
            Directory.CreateDirectory(MaterialDir);
            foreach (var entry in kit.palette ?? Array.Empty<Swatch>())
            {
                if (!ColorUtility.TryParseHtmlString("#" + entry.hex, out var color)) continue;
                string path = MaterialDir + entry.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader) { name = entry.name };
                    AssetDatabase.CreateAsset(material, path);
                }
                if (material.shader != shader) material.shader = shader;
                material.SetColor("_BaseColor", color);
                material.SetColor("_Color", color);
                bool metal = entry.name == "metal_sino" || entry.name == "mobilia_metal";
                material.SetFloat("_Metallic", metal ? .65f : 0f);
                material.SetFloat("_Smoothness", metal ? .5f : .1f);
                material.SetFloat("_Glossiness", metal ? .5f : .1f);
                material.enableInstancing = instanced.Contains(entry.name);
                if (glow.TryGetValue(entry.name, out float strength))
                {
                    material.SetKeyword(emission, true);
                    material.SetColor("_EmissionColor", color * strength);
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else
                {
                    material.SetKeyword(emission, false);
                    material.SetColor("_EmissionColor", Color.black);
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                }
                EditorUtility.SetDirty(material);
                count++;
            }
            return count;
        }

        static Mesh LoadMesh(string fbxPath, string meshName)
        {
            var matches = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Mesh>().ToArray();
            return matches.FirstOrDefault(mesh => mesh.name == meshName) ?? matches.FirstOrDefault();
        }

        static void CheckBounds(KitAsset asset, Mesh mesh, List<string> problems)
        {
            if (asset.min == null || asset.max == null) return;
            Vector3 pivot = ToVector(asset.pivot);
            Vector3 min = mesh.bounds.min + pivot, max = mesh.bounds.max + pivot;
            Vector3 wantMin = ToVector(asset.min), wantMax = ToVector(asset.max);
            if ((min - wantMin).magnitude > .02f || (max - wantMax).magnitude > .02f)
                problems.Add($"{asset.file}: medida na Unity {min:F3}..{max:F3}, Blender {wantMin:F3}..{wantMax:F3}");
            else Debug.Log($"{asset.file} {mesh.bounds.size.x:0.###} x {mesh.bounds.size.y:0.###} x " +
                           $"{mesh.bounds.size.z:0.###} m, {mesh.triangles.Length / 3} tri");
        }

        // A folha da porta já foi exportada com o collider atrás da dobradiça
        // e o CheckBounds não percebe: ele só compara malha e kit. Toda caixa
        // precisa caber nos bounds da própria malha.
        static void CheckColliders(KitAsset asset, Mesh mesh, List<string> problems)
        {
            if (asset.colliders == null) return;
            Vector3 pivot = ToVector(asset.pivot);
            Vector3 min = mesh.bounds.min + pivot, max = mesh.bounds.max + pivot;
            const float tolerance = .03f;
            for (int i = 0; i < asset.colliders.Length; i++)
            {
                Vector3 center = ToVector(asset.colliders[i].center);
                Vector3 size = ToVector(asset.colliders[i].size);
                Vector3 boxMin = center - size * .5f, boxMax = center + size * .5f;
                bool inside = boxMin.x >= min.x - tolerance && boxMax.x <= max.x + tolerance &&
                              boxMin.y >= min.y - tolerance && boxMax.y <= max.y + tolerance &&
                              boxMin.z >= min.z - tolerance && boxMax.z <= max.z + tolerance;
                if (!inside)
                    problems.Add($"{asset.file}: collider {i} ({boxMin:F3}..{boxMax:F3}) " +
                                 $"fora da malha ({min:F3}..{max:F3}).");
            }
        }

        // The door of corredor_A_porta was modelled on the +X wall and the one
        // of sala_A on the x = 0 wall. Rays through the meshes tell whether the
        // opening landed on the expected side; if not, the axis conversion in
        // exportar_escola.py is wrong and every prefab would face the wrong way.
        static void CheckOrientation(List<string> problems)
        {
            var corridor = LoadMesh(ModelDir + "corredor_A_porta.fbx", "corredor_A_porta");
            if (corridor == null) { problems.Add("corredor_A_porta.fbx ausente."); return; }
            if (!DoorProbe(corridor, new Vector3(0f, 1.2f, 0f), Vector3.right, Vector3.left, 2.2f))
                problems.Add("ORIENTACAO INVERTIDA no corredor: a porta não está na parede +X. " +
                             "Confira os eixos em exportar_escola.py.");

            var room = LoadMesh(ModelDir + "sala_A.fbx", "sala_A");
            if (room == null) { problems.Add("sala_A.fbx ausente."); return; }
            if (!DoorProbe(room, new Vector3(4f, 1.2f, 0f), Vector3.left, Vector3.right, 4.5f))
                problems.Add("ORIENTACAO INVERTIDA na sala: a porta não está na parede x = 0.");
            if (problems.Count == 0)
                Debug.Log("ERMO ESCOLA ORIENTATION PASSED: porta do corredor em +X, porta da sala em x = 0.");
        }

        // The origin must see the opening on `open` and a solid wall on `solid`.
        static bool DoorProbe(Mesh mesh, Vector3 origin, Vector3 open, Vector3 solid, float distance)
        {
            var probe = new GameObject("Probe");
            try
            {
                probe.AddComponent<MeshCollider>().sharedMesh = mesh;
                Physics.SyncTransforms();
                bool through = !Physics.Raycast(origin, open, out _, distance);
                bool wall = Physics.Raycast(origin, solid, out var hit, distance) && hit.distance > 1.3f;
                return through && wall;
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
        }

        static Material[] Materials(KitAsset asset) => asset.materials
            .Select(name => AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + name + ".mat")).ToArray();

        static void CreatePrefab(KitAsset asset, Mesh mesh, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "Assets");
            var root = new GameObject(asset.prefab);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = Materials(asset);
                renderer.shadowCastingMode = ShadowCastingMode.On;
                if (asset.file == "porta") root.AddComponent<SchoolDoor>();
                AddColliders(root, asset);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static void RelinkPrefab(KitAsset asset, Mesh mesh, string path)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var filter = root.GetComponent<MeshFilter>();
                var renderer = root.GetComponent<MeshRenderer>();
                var materials = Materials(asset);
                var boxes = root.GetComponents<BoxCollider>();
                bool dirty = filter == null || filter.sharedMesh != mesh || renderer == null ||
                             !renderer.sharedMaterials.SequenceEqual(materials) ||
                             !CollidersMatch(boxes, asset) ||
                             (asset.file == "porta" && root.GetComponent<SchoolDoor>() == null);
                if (!dirty) return;
                if (filter == null) filter = root.AddComponent<MeshFilter>();
                if (renderer == null) renderer = root.AddComponent<MeshRenderer>();
                filter.sharedMesh = mesh;
                renderer.sharedMaterials = materials;
                if (asset.file == "porta" && root.GetComponent<SchoolDoor>() == null) root.AddComponent<SchoolDoor>();
                foreach (var box in boxes) UnityEngine.Object.DestroyImmediate(box);
                AddColliders(root, asset);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // Etapa 2: a folha da porta vive dentro das variantes com porta do
        // corredor (dobradiça em z = -0,6) e o batente da sala dentro das salas.
        // Instâncias de prefab aninhadas mantêm a folha em sincronia.
        static void AttachDetails(List<string> problems)
        {
            var leaf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Detalhe/Porta.prefab");
            var frame = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Detalhe/MarcoSala.prefab");
            var lining = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Detalhe/Batente.prefab");
            if (leaf == null || frame == null || lining == null)
            {
                problems.Add("Prefabs Porta/MarcoSala/Batente ausentes para a Etapa 2.");
                return;
            }
            foreach (var name in new[] { "CorredorAPorta", "CorredorBPorta", "CorredorCPorta" })
            {
                // A dobradiça recuou 3 cm para o vão: com a folha estendida
                // 3 cm para trás, a porta fechada cobre o batente e, aberta,
                // gira sem a espessura entrar na parede.
                string path = PrefabPath(name);
                Nest(leaf, "Porta", path, new Vector3(1.75f, 0f, -0.57f), problems);
                // A folha fica no meio dos 0,75 m de parede; o forro fecha o
                // túnel entre o marco do corredor e o da sala.
                Nest(lining, "Batente", path, Vector3.zero, problems);
            }
            foreach (var name in new[] { "SalaA", "SalaB" })
                Nest(frame, "MarcoSala", PrefabPath(name), Vector3.zero, problems);
        }

        static string PrefabPath(string name) =>
            Directory.GetFiles(PrefabDir, name + ".prefab", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/')).FirstOrDefault();

        static string FbxPath(KitAsset asset) =>
            (asset.folder == "Mobilia" ? MobiliaDir : ModelDir) + asset.file + ".fbx";

        static void Nest(GameObject child, string name, string path, Vector3 local, List<string> problems)
        {
            if (path == null) { problems.Add("Prefab ausente para aninhar " + name + "."); return; }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var existing = root.transform.Find(name);
                if (existing != null)
                {
                    // Conserta instâncias antigas que ficaram na posição errada.
                    if ((existing.localPosition - local).sqrMagnitude > 1e-6f ||
                        existing.localRotation != Quaternion.identity || existing.localScale != Vector3.one)
                    {
                        existing.localPosition = local;
                        existing.localRotation = Quaternion.identity;
                        existing.localScale = Vector3.one;
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                    }
                    return;
                }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(child, root.transform);
                instance.name = name;
                instance.transform.localPosition = local;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void AddColliders(GameObject root, KitAsset asset)
        {
            if (asset.colliders == null) return;
            foreach (var entry in asset.colliders)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = ToVector(entry.center);
                box.size = ToVector(entry.size);
            }
        }

        // O kit é a fonte dos colliders; comparar centro e tamanho evita que
        // um prefab fique com a caixa antiga só porque a contagem não mudou.
        static bool CollidersMatch(BoxCollider[] boxes, KitAsset asset)
        {
            int count = asset.colliders?.Length ?? 0;
            if (boxes.Length != count) return false;
            for (int i = 0; i < count; i++)
            {
                Vector3 center = ToVector(asset.colliders[i].center);
                Vector3 size = ToVector(asset.colliders[i].size);
                if ((boxes[i].center - center).sqrMagnitude > 1e-6f ||
                    (boxes[i].size - size).sqrMagnitude > 1e-6f) return false;
            }
            return true;
        }

        static int AssignKit(List<string> problems)
        {
            var kit = AssetDatabase.LoadAssetAtPath<SchoolKit>(KitAssetPath);
            if (kit == null) { problems.Add("SchoolKit.asset ausente."); return 0; }
            var serialized = new SerializedObject(kit);
            int linked = 0;
            foreach (var pair in KitFields)
            {
                string path = Directory.GetFiles(PrefabDir, pair.Key + ".prefab", SearchOption.AllDirectories)
                    .Select(p => p.Replace('\\', '/')).FirstOrDefault();
                var prefab = path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
                var property = serialized.FindProperty(pair.Value);
                if (property == null) { problems.Add("Campo do kit ausente: " + pair.Value); continue; }
                if (prefab == null) { problems.Add("Prefab ausente: " + pair.Key); continue; }
                property.objectReferenceValue = prefab;
                linked++;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(kit);
            return linked;
        }

        // Escola.unity: one root with the world and the bootstrap, like the
        // other phases. Rebuild only when missing, unless forced.
        public static void BuildScene(bool force)
        {
            if (!force && File.Exists(ScenePath)) return;
            // A nova cena descarrega assets não usados; carregue as referências
            // depois dela, senão viram "null" silencioso na hora de salvar.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var kit = AssetDatabase.LoadAssetAtPath<SchoolKit>(KitAssetPath);
            var settings = AssetDatabase.LoadAssetAtPath<WorldSettings>(SettingsPath);
            var lens = AssetDatabase.LoadAssetAtPath<Shader>(LensShaderPath);
            if (kit == null || settings == null || lens == null)
                throw new InvalidOperationException("Falta SchoolKit, WorldSettings ou PixelLens para montar a cena.");
            var root = new GameObject("Escola");
            var world = root.AddComponent<SchoolWorld>();
            var boot = root.AddComponent<SchoolBootstrap>();
            SetReference(world, "kit", kit);
            SetReference(boot, "settings", settings);
            SetReference(boot, "lensShader", lens);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath) ?? "Assets");
            EditorSceneManager.SaveScene(scene, ScenePath);

            // Read the file back: a reference the editor could not serialize
            // would leave the phase unable to build its own school.
            var written = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var writtenWorld = UnityEngine.Object.FindAnyObjectByType<SchoolWorld>();
            var writtenBoot = UnityEngine.Object.FindAnyObjectByType<SchoolBootstrap>();
            RequireReference(writtenWorld, "kit");
            RequireReference(writtenBoot, "settings");
            RequireReference(writtenBoot, "lensShader");
            Debug.Log("ERMO ESCOLA SCENE: " + ScenePath + " (" + written.name + ")");
        }

        static void SetReference(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            if (value == null) throw new InvalidOperationException($"Referência {field} nula em {target.GetType().Name}.");
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property == null) throw new InvalidOperationException($"Campo {field} ausente em {target.GetType().Name}.");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"SetReference {field} -> {value.name} ({value.GetType().Name}), lido de volta: " +
                      $"{property.objectReferenceValue?.name ?? "NULO"}");
        }

        static void RequireReference(UnityEngine.Object target, string field)
        {
            if (target == null) throw new InvalidOperationException($"A cena não tem o componente com {field}.");
            var property = new SerializedObject(target).FindProperty(field);
            if (property == null || property.objectReferenceValue == null)
                throw new InvalidOperationException($"A referência {field} não ficou salva em {ScenePath}.");
        }

        static Vector3 ToVector(float[] value) =>
            value == null || value.Length < 3 ? Vector3.zero : new Vector3(value[0], value[1], value[2]);

        [Serializable] class KitFile { public KitAsset[] assets; public Swatch[] palette; public Glow[] emissive; }
        [Serializable] class KitAsset
        {
            public string file, prefab, folder, kind, style;
            public bool door;
            public string[] materials;
            public float[] pivot, min, max;
            public KitCollider[] colliders;
        }
        [Serializable] class KitCollider { public float[] center, size; }
        [Serializable] class Swatch { public string name, hex; }
        [Serializable] class Glow { public string name; public float strength; }
    }
}
