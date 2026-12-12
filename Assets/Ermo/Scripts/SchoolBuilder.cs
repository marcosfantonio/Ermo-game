using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Turns one chunk plan (SchoolLayout) into objects, one piece per step so
    // the corridor is walkable almost at once. Every tile gets its own weak
    // fluorescent; rooms get one too, and the bells are just markers that the
    // world rings.
    public sealed class SchoolBuilder
    {
        static readonly Color LampColor = new Color(.84f, .95f, .78f);
        const float LampIntensity = 2.1f;
        const float LampRange = 7.5f;

        readonly Transform root;
        readonly SchoolLayout layout;
        readonly SchoolKit kit;
        readonly string seed;

        public SchoolBuilder(Transform root, SchoolLayout layout, SchoolKit kit, string seed)
        {
            this.root = root;
            this.layout = layout;
            this.kit = kit;
            this.seed = seed;
        }

        public IEnumerable<int> BuildSteps()
        {
            root.gameObject.SetActive(true);
            yield return 1;
            foreach (var item in layout.Items)
            {
                Spawn(item);
                yield return 1;
            }
            foreach (var room in layout.Rooms)
            {
                SpawnRoom(room);
                yield return 1;
            }
            foreach (var bell in layout.Bells)
            {
                SpawnBell(bell);
                yield return 1;
            }
        }

        void Spawn(SchoolLayout.Item item)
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
            AddLamp(go, item);
        }

        void SpawnRoom(SchoolLayout.Room room)
        {
            var prefab = kit != null ? kit.Sala(room.Large) : null;
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, root);
            go.name = (room.Special ? "Sala especial " :
                       room.Large ? "Sala A " : "Sala B ") +
                      Mathf.RoundToInt(room.World.x / SchoolLayout.Tile) + "," +
                      Mathf.RoundToInt(room.World.z / SchoolLayout.Tile);
            go.transform.localPosition = room.World - layout.Origin;
            go.transform.localRotation = Quaternion.Euler(0f, room.Yaw, 0f);
            go.transform.localScale = Vector3.one;
            AddCeiling(go, room.Large);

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

            if (room.Special)
            {
                var special = go.AddComponent<SchoolSpecialRoom>();
                special.Initialize(room.Visit, seed);
            }
            SchoolFurniture.Populate(go.transform, room.Large, room.World, layout.Ring, kit, seed,
                                     room.Special ? room.Visit : 0);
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

        void SpawnBell(SchoolLayout.Bell bell)
        {
            if (kit == null || kit.sino == null) return;
            var go = Object.Instantiate(kit.sino, root);
            go.name = "Sino";
            go.transform.localPosition = bell.World - layout.Origin;
            go.transform.localRotation = Quaternion.Euler(0f, bell.Yaw, 0f);
            go.transform.localScale = Vector3.one;
            go.AddComponent<SchoolBell>();
        }

        void AddLamp(GameObject tile, SchoolLayout.Item item)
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
        }
    }
}
