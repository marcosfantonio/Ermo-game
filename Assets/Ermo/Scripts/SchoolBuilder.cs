using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Turns one chunk plan (SchoolLayout) into objects. The shell (corridor
    // tiles and room boxes) is built for the whole render radius and carries
    // a self-lit material so distant rooms stay bright even with URP's
    // per-camera light limit; lamps, furniture and bells are details built
    // only near the player.
    public sealed class SchoolBuilder
    {
        static readonly Color LampColor = new Color(.84f, .95f, .78f);
        const float LampIntensity = 1.7f;
        const float LampRange = 7.5f;
        const float SelfLitStrength = .1f;
        static readonly Dictionary<Material, Material> glowMaterials = new Dictionary<Material, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGlowMaterials() => glowMaterials.Clear();

        readonly Transform root;
        readonly SchoolLayout layout;
        readonly SchoolKit kit;
        readonly string seed;
        readonly List<GameObject> tiles = new List<GameObject>();
        readonly List<SchoolLayout.Item> tileItems = new List<SchoolLayout.Item>();
        readonly List<GameObject> rooms = new List<GameObject>();
        readonly List<SchoolLayout.Room> roomSpecs = new List<SchoolLayout.Room>();

        public SchoolBuilder(Transform root, SchoolLayout layout, SchoolKit kit, string seed)
        {
            this.root = root;
            this.layout = layout;
            this.kit = kit;
            this.seed = seed;
        }

        public IEnumerable<int> BuildShellSteps()
        {
            root.gameObject.SetActive(true);
            yield return 1;
            foreach (var item in layout.Items)
            {
                SpawnShell(item);
                yield return 1;
            }
            foreach (var room in layout.Rooms)
            {
                SpawnRoomShell(room);
                yield return 1;
            }
        }

        public IEnumerable<int> BuildDetailSteps(List<GameObject> detailObjects)
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                AddLamp(tiles[i], tileItems[i], detailObjects);
                yield return 1;
            }
            for (int i = 0; i < rooms.Count; i++)
            {
                AddRoomDetails(rooms[i], roomSpecs[i], detailObjects);
                yield return 1;
            }
            foreach (var bell in layout.Bells)
            {
                SpawnBell(bell, detailObjects);
                yield return 1;
            }
        }

        void SpawnShell(SchoolLayout.Item item)
        {
            var prefab = kit != null ? kit.Prefab(item.Kind, item.Style, item.Door) : null;
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, root);
            go.name = item.Kind + (item.Door ? " porta " : " ") +
                      Mathf.RoundToInt(item.World.x / SchoolLayout.Tile) + "," +
                      Mathf.RoundToInt(item.World.z / SchoolLayout.Tile);
            go.transform.localPosition = item.World - layout.Origin;
            go.transform.localRotation = Quaternion.Euler(0f, item.Yaw, 0f);
            go.transform.localScale = Vector3.one;
            ApplySelfLit(go);
            tiles.Add(go);
            tileItems.Add(item);
        }

        // URP no OpenGL só enxerga 32 luzes adicionais por câmera. A casca
        // usa materiais com emissão na cor base para as salas e corredores
        // continuarem iluminados além desse limite; as luzes reais entram
        // como destaque perto do jogador.
        static void ApplySelfLit(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var renderer = renderers[r];
                var source = renderer.sharedMaterials;
                if (source == null || source.Length == 0) continue;
                var lit = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                    lit[i] = GlowMaterial(source[i]);
                renderer.sharedMaterials = lit;
            }
        }

        static Material GlowMaterial(Material source)
        {
            if (source == null) return null;
            if (glowMaterials.TryGetValue(source, out var cached)) return cached;
            // Painéis de luz já têm emissão própria; mantém o brilho original.
            if (source.HasProperty("_EmissionColor") &&
                source.GetColor("_EmissionColor").maxColorComponent > .01f)
            {
                glowMaterials[source] = source;
                return source;
            }
            var glow = new Material(source) { name = source.name + " (escola acesa)" };
            glow.hideFlags = HideFlags.DontSave;
            Color baseColor = glow.HasProperty("_BaseColor") ? glow.GetColor("_BaseColor") : glow.color;
            Color emission = baseColor * LampColor * SelfLitStrength;
            emission.a = 1f;
            glow.SetColor("_EmissionColor", emission);
            glow.SetKeyword(new LocalKeyword(glow.shader, "_EMISSION"), true);
            glowMaterials[source] = glow;
            return glow;
        }

        void SpawnRoomShell(SchoolLayout.Room room)
        {
            var prefab = kit != null ? kit.Sala(room.Large) : null;
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, root);
            go.name = (room.Marlon ? "Laboratório de jogos " :
                       room.Special ? "Sala especial " :
                       room.Large ? "Sala A " : "Sala B ") +
                      Mathf.RoundToInt(room.World.x / SchoolLayout.Tile) + "," +
                      Mathf.RoundToInt(room.World.z / SchoolLayout.Tile);
            go.transform.localPosition = room.World - layout.Origin;
            go.transform.localRotation = Quaternion.Euler(0f, room.Yaw, 0f);
            go.transform.localScale = Vector3.one;
            AddCeiling(go, room.Large);
            ApplySelfLit(go);
            rooms.Add(go);
            roomSpecs.Add(room);
        }

        void AddRoomDetails(GameObject go, SchoolLayout.Room room, List<GameObject> detailObjects)
        {
            var holder = new GameObject("Fluorescente");
            holder.transform.SetParent(go.transform, false);
            holder.transform.localPosition = new Vector3(4f, 2.55f, room.Large ? -2f : 0f);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = LampColor;
            light.intensity = LampIntensity;
            light.range = LampRange;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            var hash = WorldHash.Of(seed + ":luz:sala:" + room.World.x + ":" + room.World.z);
            holder.AddComponent<SchoolLamp>().Begin(light, hash);
            detailObjects.Add(holder);

            if (room.Marlon)
            {
                go.AddComponent<SchoolMarlonRoom>().Initialize(seed);
                AddIfPresent(go.transform, SchoolMarlonRoom.HolderName, detailObjects);
                return;
            }
            if (room.Special)
            {
                var special = go.AddComponent<SchoolSpecialRoom>();
                special.Initialize(room.Visit, seed);
                AddIfPresent(go.transform, "Riscos de giz", detailObjects);
                AddIfPresent(go.transform, "Bagunça", detailObjects);
                AddIfPresent(go.transform, "Luz de emergência", detailObjects);
            }
            SchoolFurniture.Populate(go.transform, room.Large, room.World, layout.Ring, kit, seed,
                                     room.Special ? room.Visit : 0, detailObjects);
        }

        static void AddIfPresent(Transform parent, string name, List<GameObject> detailObjects)
        {
            var child = parent.Find(name);
            if (child != null) detailObjects.Add(child.gameObject);
        }

        // Os prefabs de sala têm piso e quatro paredes, mas nenhum collider de
        // teto: pulando de cima de uma carteira a cabeça atravessa a malha do
        // forro. A caixa invisível fecha a sala em y = 3,0..3,1, na mesma
        // altura da malha, e acompanha a rotação da sala.
        static void AddCeiling(GameObject room, bool large)
        {
            var ceiling = new GameObject("Teto (colisão)");
            ceiling.transform.SetParent(room.transform, false);
            ceiling.transform.localPosition = new Vector3(4f, 3.05f, large ? -2f : 0f);
            var box = ceiling.AddComponent<BoxCollider>();
            box.size = new Vector3(8f, .1f, large ? 8f : 4f);
        }

        void SpawnBell(SchoolLayout.Bell bell, List<GameObject> detailObjects)
        {
            if (kit == null || kit.sino == null) return;
            var go = Object.Instantiate(kit.sino, root);
            go.name = "Sino";
            go.transform.localPosition = bell.World - layout.Origin;
            go.transform.localRotation = Quaternion.Euler(0f, bell.Yaw, 0f);
            go.transform.localScale = Vector3.one;
            go.AddComponent<SchoolBell>();
            detailObjects.Add(go);
        }

        void AddLamp(GameObject tile, SchoolLayout.Item item, List<GameObject> detailObjects)
        {
            var holder = new GameObject("Fluorescente");
            holder.transform.SetParent(tile.transform, false);
            holder.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = LampColor;
            light.intensity = LampIntensity;
            light.range = LampRange;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            var hash = WorldHash.Of(seed + ":luz:" + item.World.x + ":" + item.World.z);
            holder.AddComponent<SchoolLamp>().Begin(light, hash);
            detailObjects.Add(holder);

            // O batente é um túnel de 0,75 m: a luz do forro fica acima da
            // face inferior e não ilumina o fundo do vão. Uma luz fraca logo
            // abaixo do batente tira o breu do topo da porta.
            if (!item.Door) return;
            var fill = new GameObject(item.Special ? "Luz da sala especial" : "Luz do vão");
            fill.transform.SetParent(tile.transform, false);
            fill.transform.localPosition = new Vector3(1.2f, 2.05f, 0f);
            var doorLight = fill.AddComponent<Light>();
            doorLight.type = LightType.Point;
            doorLight.color = item.Special ? new Color(.62f, .90f, 1f) : LampColor;
            doorLight.intensity = item.Special ? 1.15f : .25f;
            doorLight.range = item.Special ? 5.5f : 1.6f;
            doorLight.shadows = LightShadows.None;
            doorLight.renderMode = item.Special ? LightRenderMode.ForcePixel : LightRenderMode.ForceVertex;
            if (item.Special) fill.AddComponent<SchoolDoorGlow>().Begin(doorLight);
            detailObjects.Add(fill);
        }
    }
}
