using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Turns one sector plan (AtacarejoLayout) into objects: floor and ceiling
    // first so the sector is walkable at once, then one piece per step.
    // Fixtures get their lights here; the cold room interior, the meat locker
    // and door lintels come from AtacarejoDressing.
    public sealed class AtacarejoBuilder
    {
        // Light levels are tuned against the Dreamcore auto exposure, which
        // can only lift a frame by about 2.5 EV. Below this the market reads black.
        static readonly Color PathColor = new Color(.88f, .94f, 1f);
        public static readonly Color ColdColor = new Color(.58f, .78f, 1f);
        static readonly Color ExitColor = new Color(1f, .96f, .86f);
        static readonly Color FaintColor = new Color(.95f, .62f, .38f);
        static readonly Color TubeGlow = new Color(.72f, .84f, .90f);
        static readonly Color ColdGlow = new Color(.36f, .58f, .98f);
        static readonly Color ExitGlow = new Color(.96f, .93f, .82f);
        static readonly Color StoreColor = new Color(.98f, .99f, 1f);
        static readonly Color StoreGlow = new Color(.90f, .94f, 1f);
        static MaterialPropertyBlock block;

        readonly Transform root;
        readonly AtacarejoLayout layout;
        readonly AtacarejoKit kit;
        readonly Vector3 origin;
        readonly bool freezerArrival;
        readonly List<Bounds> proxyBounds = new List<Bounds>();
        readonly List<Material> proxyMaterials = new List<Material>();
        ColdDoor roomDoor;
        const float SectorLodDistance = 64f;
        const float DressingProxyMinSize = 1.6f;

        public AtacarejoBuilder(Transform root, AtacarejoLayout layout, AtacarejoKit kit, bool freezerArrival = false)
        {
            this.root = root;
            this.layout = layout;
            this.kit = kit;
            this.freezerArrival = freezerArrival;
            origin = AtacarejoLayout.SectorOrigin(layout.Sector);
        }

        public IEnumerable<int> BuildSteps()
        {
            root.gameObject.SetActive(true);
            foreach (var item in layout.Items)
            {
                if (item.Kind != AtacarejoLayout.Kind.Piso && item.Kind != AtacarejoLayout.Kind.Forro) continue;
                Spawn(item);
            }
            yield return 1;
            foreach (var item in layout.Items)
            {
                if (item.Kind == AtacarejoLayout.Kind.Piso || item.Kind == AtacarejoLayout.Kind.Forro) continue;
                Spawn(item);
                yield return 0;
            }
            if (layout.HasColdRoom)
            {
                var templateOrigin = AtacarejoLayout.SectorOrigin(AtacarejoLayout.ColdSector);
                var dressing = new AtacarejoDressing(root, templateOrigin, kit);
                int before = root.childCount;
                dressing.BuildColdRoom(layout.ColdLightsOff);
                CollectDressingProxy(before);
                yield return 0;
                before = root.childCount;
                dressing.BuildColdRoomExit();
                CollectDressingProxy(before);
                yield return 0;
            }
            if (layout.Sector == AtacarejoLayout.FrigorificoSector)
            {
                int before = root.childCount;
                new AtacarejoDressing(root, origin, kit).BuildFrigorificoHall();
                CollectDressingProxy(before);
                yield return 0;
            }
            if (layout.HasExit)
            {
                var templateOrigin = AtacarejoLayout.SectorOrigin(AtacarejoLayout.ExitSector);
                int before = root.childCount;
                new AtacarejoDressing(root, templateOrigin, kit).BuildExitBlock();
                CollectDressingProxy(before);
                yield return 0;
            }
            // Carts, price tags, banners and the checkout details of this
            // sector. Sparse on purpose: most of the store stays ordinary.
            int dressingStart = root.childCount;
            new AtacarejoDressing(root, origin, kit).BuildSector(layout);
            CollectDressingProxy(dressingStart);
            AttachSectorLod();
            yield return 0;
        }

        void AttachSectorLod()
        {
            if (!Application.isPlaying || proxyBounds.Count == 0) return;
            LodProxy.AttachBoxes(root.gameObject, proxyBounds, proxyMaterials, SectorLodDistance,
                new Vector3(0f, AtacarejoLayout.CeilingHeight * .5f, 0f),
                new Vector3(AtacarejoLayout.Half, AtacarejoLayout.CeilingHeight * .6f, AtacarejoLayout.Half));
        }

        void CollectDressingProxy(int firstChild)
        {
            for (int i = firstChild; i < root.childCount; i++)
                CollectProxy(root.GetChild(i).gameObject, DressingProxyMinSize);
        }

        void CollectProxyChildren(int firstChild)
        {
            for (int i = firstChild; i < root.childCount; i++)
                CollectProxy(root.GetChild(i).gameObject, 0f);
        }

        void CollectProxy(GameObject go, float minMaxSize = 0f)
        {
            if (go == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            bool hasBounds = false;
            Bounds world = default;
            Material material = null;
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null) continue;
                if (material == null)
                {
                    var materials = renderer.sharedMaterials;
                    if (materials != null)
                        for (int m = 0; m < materials.Length; m++)
                            if (materials[m] != null) { material = materials[m]; break; }
                    if (material == null) material = renderer.sharedMaterial;
                }
                Bounds bounds = renderer.bounds;
                if (bounds.size.sqrMagnitude <= .00001f) continue;
                if (!hasBounds) { world = bounds; hasBounds = true; }
                else world.Encapsulate(bounds);
            }
            if (!hasBounds || material == null) return;
            Vector3 size = world.size;
            if (minMaxSize > 0f && Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < minMaxSize) return;
            Matrix4x4 worldToLocal = root.worldToLocalMatrix;
            Bounds local = default;
            bool hasLocal = false;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = world.center + Vector3.Scale(world.extents, new Vector3(
                    (c & 1) == 0 ? -1f : 1f,
                    (c & 2) == 0 ? -1f : 1f,
                    (c & 4) == 0 ? -1f : 1f));
                Vector3 point = worldToLocal.MultiplyPoint3x4(corner);
                if (!hasLocal) { local = new Bounds(point, Vector3.zero); hasLocal = true; }
                else local.Encapsulate(point);
            }
            if (!hasLocal) return;
            proxyBounds.Add(local);
            proxyMaterials.Add(material);
        }

        static bool IsProxyStructure(AtacarejoLayout.Kind kind)
        {
            switch (kind)
            {
                case AtacarejoLayout.Kind.Piso:
                case AtacarejoLayout.Kind.Forro:
                case AtacarejoLayout.Kind.Pilar:
                case AtacarejoLayout.Kind.Gondola:
                case AtacarejoLayout.Kind.Testeira:
                case AtacarejoLayout.Kind.PortaPalete:
                case AtacarejoLayout.Kind.Ilha:
                case AtacarejoLayout.Kind.Freezer:
                case AtacarejoLayout.Kind.Portal:
                case AtacarejoLayout.Kind.CaixaAtendimento:
                case AtacarejoLayout.Kind.Parede:
                case AtacarejoLayout.Kind.PortaCamara:
                case AtacarejoLayout.Kind.PortaFrigorifico:
                case AtacarejoLayout.Kind.PortaSaida:
                case AtacarejoLayout.Kind.PortaFundo:
                case AtacarejoLayout.Kind.PlacaSetor:
                case AtacarejoLayout.Kind.PlacaSaida:
                case AtacarejoLayout.Kind.Evaporador:
                    return true;
                default:
                    return false;
            }
        }

        void Spawn(AtacarejoLayout.Item item)
        {
            // The Balneário arrival bay is a walk-in freezer built by FreezerPortal.
            if (freezerArrival && item.Kind == AtacarejoLayout.Kind.Freezer &&
                FreezerArrival.ReplacesFreezer(item.World)) return;
            // While the dark room occupies the rear of the hall, the glass
            // freezers of that wall would poke through it.
            if (FreezerArrival.DreamRoomActive && layout.Sector == AtacarejoLayout.FrigorificoSector &&
                item.Kind == AtacarejoLayout.Kind.Freezer) return;
            if (item.Kind == AtacarejoLayout.Kind.Freezer)
            {
                // Every freezer now uses the custom crystal-door walk-in model
                // built by FreezerPortal, aligned to the same front plane.
                int before = root.childCount;
                Quaternion turn = Quaternion.Euler(0f, item.Yaw + 180f, 0f);
                Vector3 forward = turn * Vector3.right;
                Vector3 center = item.World - forward * .47f - origin;
                FreezerPortal.BuildStaticModel(root, kit, center, turn);
                CollectProxyChildren(before);
                return;
            }
            var prefab = kit != null ? kit.Prefab(item.Kind, item.Variant) : null;
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, root);
            go.transform.localPosition = item.World - origin;
            go.transform.localRotation = Quaternion.Euler(0f, item.Yaw, 0f);
            Vector3 scale = item.Scale;
            if (item.Kind == AtacarejoLayout.Kind.Parede || item.Kind == AtacarejoLayout.Kind.Pilar)
                scale.y *= AtacarejoLayout.CeilingHeight / AtacarejoLayout.BaseCeilingHeight;
            go.transform.localScale = scale;
            switch (item.Kind)
            {
                case AtacarejoLayout.Kind.CaixaAtendimento:
                    // The imported counter reads as a toy checkout at 1:1; a
                    // real register counter is wider and deeper.
                    go.transform.localScale = new Vector3(1.6f, 1.15f, 1.45f);
                    break;
                case AtacarejoLayout.Kind.Luminaria:
                    Lamp(go, (AtacarejoLayout.Lamp)item.Variant);
                    break;
                case AtacarejoLayout.Kind.LuminariaAcesa:
                    PoweredLamp(go, item.Variant);
                    break;
                case AtacarejoLayout.Kind.LuminariaMorta:
                    if (item.Variant == 1) Faint(go);
                    break;
                case AtacarejoLayout.Kind.PortaSaida:
                {
                    var exit = go.AddComponent<AtacarejoExitDoor>();
                    exit.Destination = AtacarejoExitDoor.Leads.BackToVestibule;
                    exit.BuildHingedDoor(1.4f);
                    ExitFocus(go);
                    new AtacarejoDressing(root, origin, kit).Lintel(item.World, true);
                    break;
                }
                case AtacarejoLayout.Kind.PortaCamara:
                {
                    var door = go.AddComponent<ColdDoor>();
                    if (layout.HasColdRoom) roomDoor = door;
                    break;
                }
                case AtacarejoLayout.Kind.PortaFrigorifico:
                    go.AddComponent<ColdDoor>().Noun = "o frigorífico";
                    break;
                case AtacarejoLayout.Kind.PortaFundo:
                {
                    // The exit gap is 1.6 m: keep the root collider at that
                    // size and let the hinged door build its own frame/leaf.
                    go.transform.localScale = Vector3.one;
                    var box = go.GetComponent<BoxCollider>();
                    if (box != null) box.size = new Vector3(.12f, 2.4f, 1.6f);
                    var exit = go.AddComponent<AtacarejoExitDoor>();
                    exit.Destination = AtacarejoExitDoor.Leads.NextPhase;
                    exit.LayoutPosition = item.World;
                    exit.RoomDoor = roomDoor;
                    exit.BuildHingedDoor();
                    break;
                }
            }
            if (IsProxyStructure(item.Kind)) CollectProxy(go);
        }

        static Light AddLight(GameObject fixture, string name, Color color, float intensity, float range)
        {
            var lamp = new GameObject(name);
            lamp.transform.SetParent(fixture.transform, false);
            // Keep the light pool at the same working height as the old
            // 5.5 m ceiling even though the warehouse roof is higher now.
            float hang = AtacarejoLayout.CeilingHeight - AtacarejoLayout.BaseCeilingHeight + .95f;
            lamp.transform.localPosition = new Vector3(0f, -hang, 0f);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        static void Glow(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", color);
            renderer.SetPropertyBlock(block);
        }

        void Lamp(GameObject fixture, AtacarejoLayout.Lamp kind)
        {
            var tube = fixture.GetComponentInChildren<Renderer>();
            switch (kind)
            {
                case AtacarejoLayout.Lamp.Cold:
                {
                    if (layout.HasColdRoom && layout.ColdLightsOff)
                    {
                        Glow(tube, Color.black);
                        break;
                    }
                    var light = AddLight(fixture, "Fluorescente fria", ColdColor, 8.5f, 11f);
                    Glow(tube, ColdGlow);
                    AtacarejoLights.Register(light, light.intensity, tube, ColdGlow, AtacarejoLights.Flicker.Sick);
                    break;
                }
                case AtacarejoLayout.Lamp.Exit:
                {
                    AddLight(fixture, "Fluorescente da saída", ExitColor, 7.5f, 13f);
                    Glow(tube, ExitGlow);
                    break;
                }
                case AtacarejoLayout.Lamp.Sick:
                {
                    var light = AddLight(fixture, "Fluorescente doente", PathColor, 10.5f, 15f);
                    var buzz = AtacarejoAudio.Loop3D(light.gameObject, AtacarejoSounds.Buzz, .3f, 1f, 13f);
                    AtacarejoLights.Register(light, light.intensity, tube, TubeGlow, AtacarejoLights.Flicker.Sick, buzz);
                    break;
                }
                default:
                {
                    var light = AddLight(fixture, "Fluorescente", PathColor, 10.5f, 15f);
                    AtacarejoLights.Register(light, light.intensity, tube, TubeGlow, AtacarejoLights.Flicker.Gentle);
                    break;
                }
            }
        }

        static void Faint(GameObject fixture)
        {
            var light = AddLight(fixture, "Fluorescente quase morta", FaintColor, 1.6f, 7f);
            AtacarejoLights.Register(light, light.intensity, null, Color.black, AtacarejoLights.Flicker.Faint);
        }

        // Ordinary store lighting, outside the route. Variant 0 is a normal
        // fixture, 1 a sick starter, 2 a tube burning with no ballast.
        static void PoweredLamp(GameObject fixture, int variant)
        {
            var tube = fixture.GetComponentInChildren<Renderer>();
            switch (variant)
            {
                case 1:
                {
                    var light = AddLight(fixture, "Fluorescente doente", StoreColor, 9.5f, 16f);
                    var buzz = AtacarejoAudio.Loop3D(light.gameObject, AtacarejoSounds.Buzz, .22f, 1f, 12f);
                    AtacarejoLights.Register(light, light.intensity, tube, StoreGlow, AtacarejoLights.Flicker.Sick, buzz);
                    break;
                }
                case 2:
                {
                    // The tube still glows but the ballast is dead: a bright
                    // line on the ceiling with no pool of light under it.
                    Glow(tube, StoreGlow * .8f);
                    break;
                }
                default:
                {
                    var light = AddLight(fixture, "Fluorescente", StoreColor, 8.5f, 17f);
                    AtacarejoLights.Register(light, light.intensity, tube, StoreGlow, AtacarejoLights.Flicker.Gentle);
                    break;
                }
            }
        }

        static void ExitFocus(GameObject door)
        {
            // A ceiling spot in front of the door, aimed at the leaf. In door
            // space +X faces the corridor the player arrives from.
            var lamp = new GameObject("Foco da saída");
            lamp.transform.SetParent(door.transform, false);
            lamp.transform.localPosition = new Vector3(2.2f, 4.9f, 0f);
            lamp.transform.LookAt(door.transform.TransformPoint(new Vector3(0f, 1.1f, 0f)));
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = ExitColor;
            light.intensity = 5f;
            light.range = 8f;
            light.spotAngle = 62f;
            light.innerSpotAngle = 30f;
            light.shadows = LightShadows.None;
        }
    }
}
