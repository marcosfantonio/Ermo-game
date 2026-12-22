using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Pieces of the market built from Unity primitives at run time, with URP
    // materials copied from the kit: the inside of cold room 13, the
    // freezer hall, the shared elevator shells, the dock vestibule and the
    // lintels that close the wall above each door. Deterministic. To swap
    // any of it for Blender models, this is the file.
    public sealed class AtacarejoDressing
    {
        readonly Transform root;
        readonly Vector3 origin;
        readonly AtacarejoKit kit;

        public AtacarejoDressing(Transform root, Vector3 origin, AtacarejoKit kit)
        {
            this.root = root;
            this.origin = origin;
            this.kit = kit;
        }

        Material WallMaterial => kit != null && kit.parede != null
            ? kit.parede.GetComponentInChildren<Renderer>().sharedMaterial
            : Paint(null, new Color(.78f, .76f, .71f), .1f);

        // Inside cold room 13: a cold light that leaks a little past the
        // walls (no shadows) and the evaporator hum.
        public void BuildColdRoom(bool lightsOff = false)
        {
            var cold = new GameObject("Fria");
            cold.transform.SetParent(root, false);
            cold.transform.localPosition = new Vector3(105.3f, 4.2f, 39f) - origin;
            var light = cold.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.62f, .82f, 1f);
            light.intensity = 6f;
            light.range = 9f;
            light.shadows = LightShadows.None;
            if (lightsOff) light.enabled = false;
            else AtacarejoLights.Register(light, light.intensity, null, Color.black, AtacarejoLights.Flicker.Sick);
            AtacarejoAudio.Loop3D(cold, AtacarejoSounds.Evaporator, .55f, 1.5f, 14f);
            // A cold wash on the "13" plate and the door from the aisle side.
            var sign = new GameObject("Luz da placa 13");
            sign.transform.SetParent(root, false);
            sign.transform.localPosition = new Vector3(101.2f, 3.6f, 39f) - origin;
            var wash = sign.AddComponent<Light>();
            wash.type = LightType.Point;
            wash.color = AtacarejoBuilder.ColdColor;
            wash.intensity = 1.6f;
            wash.range = 5.5f;
            wash.shadows = LightShadows.None;
            if (lightsOff) wash.enabled = false;
            else AtacarejoLights.Register(wash, wash.intensity, null, Color.black, AtacarejoLights.Flicker.Sick);
        }

        // The back wall of room 13 now holds the special elevator instead of
        // the old staff door: close the wall above the cold-room doors, keep
        // the staff entrance sign above and build the shared elevator rig.
        public void BuildColdRoomExit()
        {
            Lintel(AtacarejoLayout.ColdDoor, false);
            Lintel(AtacarejoLayout.NextDoor, false, 2.06f);
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            BuildSpecialElevatorFloorPatch();
            Sign("ENTRADA DE\nFUNCIONÁRIOS",
                new Vector3(AtacarejoLayout.NextDoor.x - .12f, 3.15f, AtacarejoLayout.NextDoor.z),
                1.2f, new Color(.16f, .17f, .18f));
            // Sit the whole rig just in front of the wall face so its facade
            // never shares a plane with the wall slabs behind it (z-fighting).
            AtacarejoElevatorRig.Build(root,
                new Vector3(AtacarejoLayout.NextDoor.x - .26f, 0f, AtacarejoLayout.NextDoor.z) - origin,
                90f, AtacarejoElevatorRig.ColdRoomWingWidth,
                AtacarejoElevator.Mode.SchoolDescent, kit);
        }

        // The shell tiles that used to cover the shaft are skipped by the
        // builder; these slabs put the rest of that floor back around the hole.
        void BuildSpecialElevatorFloorPatch()
        {
            var floorMaterial = kit != null && kit.piso != null
                ? kit.piso.GetComponentInChildren<Renderer>().sharedMaterial
                : Paint(null, new Color(.29f, .31f, .30f), .25f);
            if (floorMaterial == null) floorMaterial = Paint(null, new Color(.29f, .31f, .30f), .25f);
            Rect patch = AtacarejoLayout.SpecialElevatorFloorPatchTemplate();
            Rect hole = AtacarejoLayout.SpecialElevatorShaftTemplateRect();
            const float y = -.04f, thickness = .08f;
            void Slab(float x0, float x1, float z0, float z1)
            {
                float w = x1 - x0, d = z1 - z0;
                if (w <= .001f || d <= .001f) return;
                Solid(floorMaterial, "Piso recortado do elevador especial",
                    new Vector3((x0 + x1) * .5f, y, (z0 + z1) * .5f),
                    new Vector3(w, thickness, d));
            }
            Slab(patch.xMin, hole.xMin, patch.yMin, patch.yMax);
            Slab(hole.xMax, patch.xMax, patch.yMin, patch.yMax);
            Slab(hole.xMin, hole.xMax, patch.yMin, hole.yMin);
            Slab(hole.xMin, hole.xMax, hole.yMax, patch.yMax);
        }

        // Open, unpowered butcher/freezer hall in front of the cold room:
        // red back wall split around the cross aisle, a big yellow AÇOUGUE
        // board, dead overhead tubes and a few low cold-blue fill lights so
        // the freezer islands and the glass-door wall stay readable.
        public void BuildFrigorificoHall()
        {
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            var red = Paint(null, new Color(.30f, .055f, .045f), .25f);
            var deadMetal = Paint(null, new Color(.14f, .17f, .20f), .35f);
            var deadTube = Paint(null, new Color(.055f, .065f, .075f), .15f);
            var yellowBoard = Paint(null, new Color(.62f, .44f, .07f), .22f, new Color(.20f, .13f, .02f));
            var redInk = Paint(null, new Color(.45f, .06f, .03f), .2f, new Color(.55f, .07f, .035f));
            var blueBoard = Paint(null, new Color(.055f, .10f, .16f), .25f, new Color(.012f, .03f, .05f));
            var coldInk = Paint(null, new Color(.62f, .76f, .86f), .2f, new Color(.34f, .50f, .66f));

            // Feature wall with the cross aisle (z 30..34) left open.
            SolidPiece("Parede do frigorífico norte", cube, red,
                new Vector3(84.2f, 5f, 27f), Vector3.zero, new Vector3(.28f, 10f, 6f));
            SolidPiece("Parede do frigorífico sul", cube, red,
                new Vector3(84.2f, 5f, 38.75f), Vector3.zero, new Vector3(.28f, 10f, 9.5f));

            HallSign("FRIGORÍFICO", new Vector3(84.39f, 8.05f, 36.2f), 5.2f, blueBoard, coldInk, 2);
            HallSign("AÇOUGUE", new Vector3(84.39f, 6.1f, 36.2f), 6.2f, yellowBoard, redInk, 1);

            // Rows of dead tubes hanging high over the hall, as in the photo.
            float[] tubeX = { 87f, 91f, 95f, 99f };
            foreach (float x in tubeX)
            {
                Piece("Luminária apagada do frigorífico", cube, deadMetal,
                    new Vector3(x, 8.72f, 34.25f), Vector3.zero, new Vector3(.16f, .10f, 17.4f));
                Piece("Tubo apagado do frigorífico", cube, deadTube,
                    new Vector3(x, 8.63f, 34.25f), Vector3.zero, new Vector3(.065f, .045f, 16.6f));
                for (int side = -1; side <= 1; side += 2)
                    Piece("Cabo da luminária do frigorífico", cube, deadMetal,
                        new Vector3(x, 9.32f, 34.25f + side * 7.6f), Vector3.zero, new Vector3(.025f, 1.2f, .025f));
            }

            // Low cold fill. No white ceiling light: just enough blue-grey
            // spill to read the islands, the wall and the glass freezer doors.
            Vector3[] fills =
            {
                new Vector3(87.6f, 6.8f, 27.8f), new Vector3(95.2f, 6.8f, 27.8f),
                new Vector3(87.6f, 6.8f, 39.8f), new Vector3(95.2f, 6.8f, 39.8f)
            };
            foreach (Vector3 at in fills)
            {
                var go = new GameObject("Luz fria do frigorífico");
                go.transform.SetParent(root, false);
                go.transform.localPosition = at - origin;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(.48f, .66f, .88f);
                light.intensity = 3.2f;
                light.range = 19f;
                light.shadows = LightShadows.None;
                AtacarejoLights.Register(light, light.intensity, null, Color.black, AtacarejoLights.Flicker.Gentle);
            }
            var signLightObject = new GameObject("Luz fria do letreiro");
            signLightObject.transform.SetParent(root, false);
            signLightObject.transform.localPosition = new Vector3(86f, 7.2f, 36.2f) - origin;
            var signLight = signLightObject.AddComponent<Light>();
            signLight.type = LightType.Point;
            signLight.color = new Color(.60f, .68f, .82f);
            signLight.intensity = 2.6f;
            signLight.range = 11f;
            signLight.shadows = LightShadows.None;
            AtacarejoLights.Register(signLight, signLight.intensity, null, Color.black, AtacarejoLights.Flicker.Gentle);
        }

        void HallSign(string text, Vector3 layout, float width, Material board, Material ink, int face)
        {
            // Real Arial lettering; the blocky pixel letters are only a
            // fallback if the built-in font is unavailable.
            Mesh mesh = ArialSign.Build(text, width - .5f);
            Material labelMaterial = ink;
            float height;
            if (mesh != null)
            {
                height = mesh.bounds.size.y + .42f;
                labelMaterial = ArialSign.Ink(ink);
            }
            else
            {
                int columns = PixelLetters.Columns(text, face);
                float pixel = (width - .24f) / columns;
                mesh = LabelMesh(text, pixel, face);
                height = PixelLetters.Rows * pixel + .34f;
            }
            Piece("Placa " + text, cube, board, layout, new Vector3(0f, -90f, 0f),
                new Vector3(width, height, .08f));
            var label = Piece("Letreiro " + text, mesh, labelMaterial,
                layout + new Vector3(.055f, 0f, 0f), new Vector3(0f, -90f, 0f), Vector3.one);
            label.name = "Letreiro " + text;
        }

        GameObject SolidPiece(string name, Mesh mesh, Material material, Vector3 layout, Vector3 euler, Vector3 scale)
        {
            var go = Piece(name, mesh, material, layout, euler, scale);
            go.AddComponent<BoxCollider>();
            return go;
        }

        static Mesh cube, cylinder, capsule, sphere;
        static Material blood, meat, fat, bone, rail, bulb, letters;
        static Material metal, paper, handle, cardboard, display;
        static Material banner0, banner1, banner2, banner3;
        // Signs and banners come and go with the sectors. Cache their meshes
        // so streaming never leaks one per rebuild.
        static readonly Dictionary<string, Mesh> labelMeshes = new Dictionary<string, Mesh>();

        static Mesh LabelMesh(string text, float pixel, int face = 0)
        {
            string key = text + "|" + pixel.ToString("0.000") + "|" + face;
            if (labelMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            mesh = PixelLetters.Build(text, pixel, 2f, face);
            labelMeshes[key] = mesh;
            return mesh;
        }

        // ---- Ordinary store dressing -------------------------------------
        // Sparse on purpose. The player should read a working atacarejo first
        // and only later notice that some things were put back wrong.

        public void BuildSector(AtacarejoLayout layout)
        {
            if (layout == null) return;
            var random = new System.Random(unchecked((int)WorldHash.Of(
                "atacarejo-props/" + layout.Sector.x + "/" + layout.Sector.y)));
            if (layout.Sector == Vector2Int.zero) BuildCheckouts();
            BuildCarts(layout, random);
            BuildAisleSigns(layout);
            BuildShelfTags(layout, random);
            BuildFloorSpill(layout, random);
        }

        // Registers that keep their displays on and beep for no one.
        void BuildCheckouts()
        {
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            metal = Paint(metal, new Color(.42f, .45f, .48f), .35f);
            paper = Paint(paper, new Color(.96f, .82f, .10f), .1f);
            display = Paint(display, new Color(.10f, .35f, .14f), .3f, new Color(.06f, .9f, .18f));
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 3.6f;
                // Belt runs toward the counter from the customer side, ending
                // at the register sitting on the counter top.
                Piece("Esteira", cube, metal, new Vector3(x, .93f, -5.05f), Vector3.zero, new Vector3(.5f, .06f, 1.3f));
                Piece("Caixa registradora", cube, metal, new Vector3(x + .45f, 1.06f, -4.55f), Vector3.zero, new Vector3(.26f, .3f, .24f));
                Piece("Visor", cube, display, new Vector3(x + .45f, 1.16f, -4.68f), Vector3.zero, new Vector3(.16f, .07f, .02f));
                GameObject product = kit == null ? null : (i < 0 ? kit.pacote : (i == 0 ? kit.cartucho : kit.fardo));
                if (product != null)
                {
                    var item = Object.Instantiate(product, root);
                    item.name = "Produto na esteira";
                    item.transform.localPosition = new Vector3(x - .05f, .96f, -5.1f) - origin;
                    item.transform.localRotation = Quaternion.Euler(0f, 18f + i * 25f, 0f);
                    item.transform.localScale = Vector3.one * .75f;
                }
                else
                Piece("Produto na esteira", cube, paper, new Vector3(x - .05f, 1.03f, -5.1f), new Vector3(0f, 18f, 0f), new Vector3(.26f, .14f, .18f));
            }
            var register = new GameObject("Caixa sem operador");
            register.transform.SetParent(root, false);
            register.transform.localPosition = new Vector3(0f, 1.1f, -4.5f) - origin;
            AtacarejoAudio.Loop3D(register, AtacarejoSounds.Register, .32f, 2f, 18f);
        }

        void BuildCarts(AtacarejoLayout layout, System.Random random)
        {
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            if (cylinder == null) cylinder = Primitive(PrimitiveType.Cylinder);
            metal = Paint(metal, new Color(.55f, .58f, .61f), .4f);
            handle = Paint(handle, new Color(.55f, .07f, .06f), .3f);
            if (layout.Sector == Vector2Int.zero)
            {
                BuildCart(-5.2f, -9.5f, 28f);
                return;
            }
            if (random.NextDouble() > .55) return;
            if (!FindPropSpot(layout, random, 1.4f, out float x, out float z)) return;
            // Mostly left where a cart would be, sometimes turned into a shelf.
            float yaw = random.NextDouble() < .35
                ? 90f + random.Next(3) * 90f
                : (float)random.NextDouble() * 360f;
            BuildCart(x, z, yaw);
        }

        void BuildCart(float x, float z, float yaw)
        {
            if (kit != null && kit.carrinho != null)
            {
                var model = Object.Instantiate(kit.carrinho, root);
                model.name = "Carrinho abandonado";
                model.transform.localPosition = new Vector3(x, 0f, z) - origin;
                model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                return;
            }
            var cart = new GameObject("Carrinho abandonado");
            cart.transform.SetParent(root, false);
            cart.transform.localPosition = new Vector3(x, 0f, z) - origin;
            cart.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Part(cart, cube, metal, new Vector3(0f, .62f, .02f), Vector3.zero, new Vector3(.52f, .34f, .78f));
            Part(cart, cube, metal, new Vector3(0f, .28f, .02f), Vector3.zero, new Vector3(.46f, .04f, .68f));
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Part(cart, cube, metal, new Vector3(sx * .22f, .28f, sz * .3f), Vector3.zero, new Vector3(.035f, .42f, .035f));
                Part(cart, cylinder, metal, new Vector3(sx * .22f, .04f, sz * .3f), new Vector3(0f, 0f, 90f), new Vector3(.12f, .04f, .12f));
            }
            Part(cart, cube, handle, new Vector3(0f, .98f, .42f), Vector3.zero, new Vector3(.5f, .035f, .035f));
            Part(cart, cube, handle, new Vector3(-.25f, .98f, .36f), new Vector3(-25f, 0f, 0f), new Vector3(.03f, .3f, .03f));
            Part(cart, cube, handle, new Vector3(.25f, .98f, .36f), new Vector3(-25f, 0f, 0f), new Vector3(.03f, .3f, .03f));
            var box = cart.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, .55f, 0f);
            box.size = new Vector3(.6f, 1.1f, .85f);
        }

        // One section sign per aisle, centered over the wide aisle and hung
        // at a regular height above the tall racks. Signs face both ways down
        // the aisle and never touch the shelves.
        void BuildAisleSigns(AtacarejoLayout layout)
        {
            float minX = layout.Sector.x * AtacarejoLayout.SectorSize - AtacarejoLayout.Half;
            float maxX = layout.Sector.x * AtacarejoLayout.SectorSize + AtacarejoLayout.Half;
            int nMin = Mathf.CeilToInt((minX - 3.95f) / AtacarejoLayout.AislePitch);
            int nMax = Mathf.FloorToInt((maxX - 3.95f) / AtacarejoLayout.AislePitch);
            float z = layout.HasExit
                ? layout.ExitDoorWorld.z - 5f
                : layout.Sector.y * AtacarejoLayout.SectorSize;
            for (int n = nMin; n <= nMax; n++)
            {
                float x = n * AtacarejoLayout.AislePitch + 3.95f;
                var spot = new Vector2(x, z);
                if (AtacarejoLayout.InFrigorificoHall(spot)) continue;
                if (FreezerArrival.DreamRoomActive && AtacarejoLayout.InFrigorificoDarkRoom(spot)) continue;
                BuildBanner(layout, n, x, z);
            }
        }

        void BuildBanner(AtacarejoLayout layout, int aisle, float x, float z)
        {
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            string[] words = { "OFERTA", "ECONOMIA", "CESTA", "CARNE", "SETOR" };
            uint hash = WorldHash.Of("atacarejo-placa/" + layout.Sector.x + "/" + layout.Sector.y + "/" + aisle);
            string text = words[(int)(hash % (uint)words.Length)];
            switch (((aisle % 4) + 4) % 4)
            {
                case 0: banner0 = Paint(banner0, new Color(.78f, .10f, .06f), .2f); break;
                case 1: banner1 = Paint(banner1, new Color(.08f, .22f, .45f), .2f); break;
                case 2: banner2 = Paint(banner2, new Color(.85f, .55f, .05f), .2f); break;
                default: banner3 = Paint(banner3, new Color(.10f, .34f, .20f), .2f); break;
            }
            Material board = ((aisle % 4) + 4) % 4 == 0 ? banner0
                : ((aisle % 4) + 4) % 4 == 1 ? banner1
                : ((aisle % 4) + 4) % 4 == 2 ? banner2 : banner3;
            const float width = 2.6f;
            const float y = 4.6f;
            letters = Paint(letters, new Color(.96f, .95f, .90f), .2f, new Color(.9f, .88f, .82f));
            // Real Arial lettering; the blocky pixel letters are the fallback.
            Mesh label = ArialSign.Build(text, width - .35f);
            Material labelMaterial = letters;
            float height;
            if (label != null)
            {
                height = label.bounds.size.y + .18f;
                labelMaterial = ArialSign.Ink(letters);
            }
            else
            {
                int columns = PixelLetters.Columns(text);
                float pixel = (width - .25f) / columns;
                height = (PixelLetters.Rows + .8f) * pixel + .18f;
                label = LabelMesh(text, pixel);
            }
            Piece("Faixa " + text, cube, board, new Vector3(x, y, z), Vector3.zero, new Vector3(width, height, .04f));
            float top = y + height * .5f;
            float ceiling = AtacarejoLayout.CeilingHeight;
            for (int side = -1; side <= 1; side += 2)
                Piece("Cabo da faixa", cube, metal,
                    new Vector3(x + side * (width * .5f - .08f), (top + ceiling) * .5f, z), Vector3.zero,
                    new Vector3(.015f, ceiling - top, .015f));
            var front = Piece("Letreiro", label, labelMaterial, new Vector3(x, y, z - .025f), Vector3.zero, Vector3.one);
            front.name = "Letreiro " + text;
            var backside = Piece("Letreiro verso", label, labelMaterial, new Vector3(x, y, z + .025f), new Vector3(0f, 180f, 0f), Vector3.one);
            backside.name = "Letreiro verso " + text;
        }

        // Price tags on shelf edges. One in four bays, sometimes crooked.
        void BuildShelfTags(AtacarejoLayout layout, System.Random random)
        {
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            paper = Paint(paper, new Color(.92f, .90f, .84f), .1f);
            foreach (var item in layout.Items)
            {
                bool rack = item.Kind == AtacarejoLayout.Kind.PortaPalete;
                if (!rack && item.Kind != AtacarejoLayout.Kind.Gondola) continue;
                if (random.NextDouble() > .26) continue;
                float localX = rack ? .57f : .62f;
                float y = rack ? (random.Next(2) == 0 ? 2.98f : 4.50f) : .47f + random.Next(3) * .6f;
                Vector3 front = Rotate(item.World.x, item.World.z, item.Yaw, localX, (float)random.NextDouble() * 1.2f - .6f);
                Piece("Etiqueta", cube, paper, new Vector3(front.x, y, front.z),
                    new Vector3(0f, item.Yaw + (float)(random.NextDouble() - .5) * 8f, (float)(random.NextDouble() - .5) * 6f),
                    new Vector3(.02f, .05f, .13f));
            }
        }

        void BuildFloorSpill(AtacarejoLayout layout, System.Random random)
        {
            if (random.NextDouble() > .32) return;
            if (!FindPropSpot(layout, random, 1.1f, out float x, out float z)) return;
            if (kit != null && kit.caixa != null)
            {
                var fallen = Object.Instantiate(kit.caixa, root);
                fallen.name = "Caixa caída";
                fallen.transform.localPosition = new Vector3(x, 0f, z) - origin;
                fallen.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 180f, 0f);
                fallen.transform.localScale = Vector3.one * .72f;
                return;
            }
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            cardboard = Paint(cardboard, new Color(.68f, .52f, .36f), .1f);
            Piece("Caixa caída", cube, cardboard, new Vector3(x, .12f, z),
                new Vector3(0f, (float)random.NextDouble() * 180f, 8f), new Vector3(.3f, .24f, .22f));
        }

        bool FindPropSpot(AtacarejoLayout layout, System.Random random, float clearance, out float x, out float z)
        {
            Vector3 sectorOrigin = AtacarejoLayout.SectorOrigin(layout.Sector);
            for (int attempt = 0; attempt < 14; attempt++)
            {
                x = sectorOrigin.x + (float)(random.NextDouble() * 26.0 - 13.0);
                z = sectorOrigin.z + (float)(random.NextDouble() * 26.0 - 13.0);
                var point = new Vector2(x, z);
                if (OnRoute(layout, point)) continue;
                if (AtacarejoLayout.InFrigorificoHall(point)) continue;
                if (FreezerArrival.DreamRoomActive && AtacarejoLayout.InFrigorificoDarkRoom(point)) continue;
                if (layout.InColdRoomOrLocker(point)) continue;
                if (layout.Clearance(point) < clearance) continue;
                return true;
            }
            x = z = 0f;
            return false;
        }

        // Keep carts and loose boxes off the walks the phase depends on.
        // The cold route and room only reserve space around active slots.
        static bool OnRoute(AtacarejoLayout layout, Vector2 p)
        {
            if (Mathf.Abs(p.x - AtacarejoLayout.PathX) < 3f && p.y > -13f && p.y < 64f) return true;
            if (layout.NearColdRoute(p, 3f)) return true;
            if (layout.InColdDressingReserve(p)) return true;
            var exitBlock = Rect.MinMaxRect(-6f, 58f, 10f, 70f);
            if (AtacarejoLayout.InRepeatedRect(p, exitBlock)) return true;
            return Vector2.Distance(p, new Vector2(AtacarejoLayout.Spawn.x, AtacarejoLayout.Spawn.z)) < 4f;
        }

        static Vector3 Rotate(float x, float z, float yaw, float localX, float localZ)
        {
            float rad = yaw * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector3(x + localX * c + localZ * s, 0f, z - localX * s + localZ * c);
        }

        static Mesh Primitive(PrimitiveType type)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            return mesh;
        }

        Material Paint(Material cached, Color color, float smoothness, Color emission = default)
        {
            if (cached != null) return cached;
            var template = kit != null && kit.parede != null ? kit.parede.GetComponentInChildren<Renderer>().sharedMaterial : null;
            var material = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", null);
            material.SetTexture("_MainTex", null);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Glossiness", smoothness);
            material.enableInstancing = true;
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }

        GameObject Piece(string name, Mesh mesh, Material material, Vector3 layout, Vector3 euler, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = layout - origin;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // A puddle is a few flat discs of different sizes on top of each
        // other, so the edge is never a perfect circle.
        void Puddle(System.Random random, float x, float z, float size)
        {
            int blobs = 3 + random.Next(3);
            for (int i = 0; i < blobs; i++)
            {
                float r = size * (.45f + (float)random.NextDouble() * .55f);
                float ox = (float)(random.NextDouble() - .5) * size * .9f, oz = (float)(random.NextDouble() - .5) * size * .9f;
                float stretch = .7f + (float)random.NextDouble() * .6f;
                Piece("Sangue", cylinder, blood, new Vector3(x + ox, .002f + i * .0004f, z + oz),
                    new Vector3(0f, (float)random.NextDouble() * 180f, 0f), new Vector3(r * 2f * stretch, .002f, r * 2f));
            }
        }

        // Blood thrown at a wall: one main stain, a couple of overlapping
        // ones, a spray of small droplets fanning out, and runs going down.
        void Spatter(System.Random random, Vector3 at, Vector3 normal, float size, Transform attach = null)
        {
            Vector3 along = Mathf.Abs(normal.x) > .5f ? Vector3.forward : Vector3.right;
            Quaternion face = Quaternion.FromToRotation(Vector3.up, normal);
            int layer = 0;
            void Stain(Vector3 center, float width, float height)
            {
                var turn = Quaternion.AngleAxis((float)random.NextDouble() * 180f, normal) * face;
                var piece = Piece("Respingo", cylinder, blood, center + normal * (.004f + .0007f * layer++), turn.eulerAngles, new Vector3(width, .002f, height));
                if (attach != null) piece.transform.SetParent(attach, true);
            }
            float main = size * (.45f + (float)random.NextDouble() * .2f);
            Stain(at, main, main * (.6f + (float)random.NextDouble() * .3f));
            int extra = 1 + random.Next(2);
            for (int i = 0; i < extra; i++)
            {
                Vector3 offset = along * (float)(random.NextDouble() - .5) * main * .6f + Vector3.up * (float)(random.NextDouble() - .5) * main * .4f;
                float w = main * (.35f + (float)random.NextDouble() * .3f);
                Stain(at + offset, w, w * .7f);
            }
            float fan = (float)random.NextDouble() * Mathf.PI * 2f;
            int drops = 9 + random.Next(7);
            for (int i = 0; i < drops; i++)
            {
                float angle = fan + (float)(random.NextDouble() - .5) * 2.2f;
                float distance = main * (.55f + (float)random.NextDouble() * 1.1f);
                Vector3 offset = (along * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * distance;
                float d = .015f + (float)random.NextDouble() * .04f;
                Stain(at + offset, d, d * .75f);
            }
            int runs = 2 + random.Next(3);
            for (int i = 0; i < runs; i++)
            {
                float length = .2f + (float)random.NextDouble() * Mathf.Min(1.1f, at.y - main * .3f - .15f);
                float width = .012f + (float)random.NextDouble() * .022f;
                Vector3 top = at + along * (float)(random.NextDouble() - .5) * main * .7f + Vector3.down * main * .2f;
                Vector3 scale = Mathf.Abs(normal.x) > .5f ? new Vector3(.003f, length, width) : new Vector3(width, length, .003f);
                var run = Piece("Escorrido", cube, blood, top + Vector3.down * length * .5f + normal * .0055f, Vector3.zero, scale);
                if (attach != null) run.transform.SetParent(attach, true);
            }
        }

        // Wall running along Z, stain facing +X or -X.
        void Splash(System.Random random, float x, float facing, float y, float z, float size, Transform attach = null) =>
            Spatter(random, new Vector3(x, y, z), new Vector3(facing, 0f, 0f), size, attach);

        // Wall running along X, stain facing +Z or -Z.
        void SplashSide(System.Random random, float x, float y, float z, float facing, float size) =>
            Spatter(random, new Vector3(x, y, z), new Vector3(0f, 0f, facing), size);

        // A plate facing -X: read from the cold room side, walking toward +X.
        // Real Arial lettering, with the blocky pixel letters as fallback.
        void Sign(string text, Vector3 layout, float width, Color back, Transform attach = null)
        {
            letters = Paint(letters, new Color(.93f, .91f, .86f), .2f, new Color(.95f, .93f, .88f));
            Mesh mesh = ArialSign.Build(text, width - .1f);
            Material labelMaterial = letters;
            float height;
            if (mesh != null)
            {
                height = mesh.bounds.size.y + .1f;
                labelMaterial = ArialSign.Ink(letters);
            }
            else
            {
                int columns = PixelLetters.Columns(text);
                int lines = text.Split('\n').Length;
                float pixel = (width - .12f) / columns;
                height = (lines * PixelLetters.Rows + (lines - 1) * 2f) * pixel + .1f;
                mesh = LabelMesh(text, pixel);
            }
            var plate = Piece("Placa " + text, cube, Paint(null, back, .2f), layout, new Vector3(0f, 90f, 0f), new Vector3(width, height, .02f));
            var label = Piece("Letreiro", mesh, labelMaterial, layout + new Vector3(-.012f, 0f, 0f),
                new Vector3(0f, 90f, 0f), Vector3.one);
            label.name = "Letreiro " + text.Replace('\n', ' ');
            if (attach == null) return;
            plate.transform.SetParent(attach, true);
            label.transform.SetParent(attach, true);
        }

        // The SAÍDA wall in the exit sector stops being a free-standing panel:
        // it becomes a closed service block with a small enclosed loading-dock
        // vestibule behind the false door. The roll-up shutter stays shut.
        public void BuildExitBlock()
        {
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            if (cylinder == null) cylinder = Primitive(PrimitiveType.Cylinder);
            var wall = WallMaterial;
            var concrete = Paint(null, new Color(.38f, .40f, .39f), .15f);
            var concreteDark = Paint(null, new Color(.24f, .26f, .26f), .20f);
            var floor = Paint(null, new Color(.29f, .31f, .30f), .25f);
            var steel = Paint(null, new Color(.26f, .28f, .29f), .45f);
            var band = Paint(null, new Color(.13f, .24f, .19f), .25f);
            var ceiling = Paint(null, new Color(.20f, .21f, .20f), .10f);
            var panel = Paint(null, new Color(.86f, .90f, .78f), .15f, new Color(.70f, .78f, .56f));

            float zFront = AtacarejoLayout.ExitDoor.z;
            float xLeft = -4.7f, xRight = 8.7f, zBack = 68.2f;
            float blockHeight = AtacarejoLayout.CeilingHeight;
            // Full-height outer shell: the old wall now has sides and a back.
            Solid(wall, "Parede lateral esquerda do bloco",
                new Vector3(xLeft + .1f, blockHeight * .5f, (zFront + .1f + zBack) * .5f),
                new Vector3(.2f, blockHeight, zBack - zFront - .1f));
            Solid(wall, "Parede lateral direita do bloco",
                new Vector3(xRight - .1f, blockHeight * .5f, (zFront + .1f + zBack) * .5f),
                new Vector3(.2f, blockHeight, zBack - zFront - .1f));
            Solid(wall, "Parede dos fundos do bloco",
                new Vector3((xLeft + xRight) * .5f, blockHeight * .5f, zBack - .1f),
                new Vector3(xRight - xLeft, blockHeight, .2f));

            // Closed loading-dock vestibule behind the SAÍDA door.
            float x0 = 2.7f, x1 = 5.3f, z0 = zFront + .08f, z1 = zFront + 3.1f;
            float h = 2.8f, t = .16f;
            Solid(concrete, "Parede esquerda da antessala",
                new Vector3(x0 - t * .5f, h * .5f, (z0 + z1) * .5f),
                new Vector3(t, h, z1 - z0));
            Solid(concrete, "Parede direita da antessala",
                new Vector3(x1 + t * .5f, h * .5f, (z0 + z1) * .5f),
                new Vector3(t, h, z1 - z0));
            // The shared elevator rig covers the whole back wall (wings and
            // header included), so no extra wall slab is built behind it and
            // there is no overlapping face to flicker.
            Solid(floor, "Piso da antessala",
                new Vector3((x0 + x1) * .5f, -.01f, (z0 + z1) * .5f),
                new Vector3(x1 - x0 + t * 2f, .06f, z1 - z0 + t));
            Solid(ceiling, "Forro da antessala",
                new Vector3((x0 + x1) * .5f, h + .06f, (z0 + z1) * .5f),
                new Vector3(x1 - x0 + t * 2f, .12f, z1 - z0 + t * 2f));

            AtacarejoElevatorRig.Build(root, new Vector3(4f, 0f, z1 - .02f) - origin,
                0f, AtacarejoElevatorRig.DockWingWidth, AtacarejoElevator.Mode.Normal, kit);

            // Sparse dock dressing: pipes, electrical box and one weak light.
            Piece("Cano vertical da antessala", cylinder, steel,
                new Vector3(x0 + .12f, 1.3f, z0 + .35f), Vector3.zero, new Vector3(.07f, 1.3f, .07f));
            Piece("Cano superior da antessala", cylinder, steel,
                new Vector3(4f, h - .14f, z0 + .3f), new Vector3(0f, 0f, 90f), new Vector3(.06f, 1.15f, .06f));
            Piece("Caixa elétrica da antessala", cube, concreteDark,
                new Vector3(x1 - .1f, 1.45f, 63.25f), Vector3.zero, new Vector3(.12f, .36f, .28f));
            Piece("Luminária da antessala", cube, panel,
                new Vector3(4f, h - .04f, 63.35f), Vector3.zero, new Vector3(.62f, .05f, .18f));
            var dock = new GameObject("Luz da antessala");
            dock.transform.SetParent(root, false);
            dock.transform.localPosition = new Vector3(4f, h - .32f, 63.35f) - origin;
            var dockLight = dock.AddComponent<Light>();
            dockLight.type = LightType.Point;
            dockLight.color = new Color(.78f, .84f, .66f);
            dockLight.intensity = 2.4f;
            dockLight.range = 5.5f;
            dockLight.shadows = LightShadows.None;
            AtacarejoLights.Register(dockLight, dockLight.intensity);

            // Store-side dressing: canopy, dark base band and queue rails.
            float frontFace = zFront - .115f;
            Piece("Faixa esquerda da saída", cube, band,
                new Vector3(-.7f, .5f, frontFace), Vector3.zero, new Vector3(8.1f, 1f, .02f));
            Piece("Faixa direita da saída", cube, band,
                new Vector3(6.7f, .5f, frontFace), Vector3.zero, new Vector3(3.9f, 1f, .02f));
            Piece("Marquise da saída", cube, steel,
                new Vector3(4f, 3.15f, zFront - 1.02f), Vector3.zero, new Vector3(3.6f, .14f, 1.8f));
            float tieTop = AtacarejoLayout.CeilingHeight;
            float tieHeight = tieTop - 3.15f;
            float tieY = (3.15f + tieTop) * .5f;
            Piece("Tirante esquerdo da marquise", cube, steel,
                new Vector3(2.35f, tieY, zFront - 1.82f), Vector3.zero, new Vector3(.06f, tieHeight, .06f));
            Piece("Tirante direito da marquise", cube, steel,
                new Vector3(5.65f, tieY, zFront - 1.82f), Vector3.zero, new Vector3(.06f, tieHeight, .06f));
            Piece("Luz da marquise", cube, panel,
                new Vector3(4f, 3.07f, zFront - 1.05f), Vector3.zero, new Vector3(1.2f, .04f, .12f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = 4f + side * 1.55f;
                Solid(steel, "Poste da fila da saída", new Vector3(x, .5f, zFront - .45f),
                    new Vector3(.07f, 1f, .07f));
                Solid(steel, "Poste da fila da saída", new Vector3(x, .5f, zFront - 2.05f),
                    new Vector3(.07f, 1f, .07f));
                Solid(steel, "Corrimão da fila da saída", new Vector3(x, .96f, zFront - 1.25f),
                    new Vector3(.05f, .05f, 1.65f));
            }
        }

        GameObject Solid(Material material, string name, Vector3 layout, Vector3 scale, Vector3? euler = null)
        {
            var go = Piece(name, cube, material, layout, euler ?? Vector3.zero, scale);
            go.AddComponent<BoxCollider>();
            return go;
        }

        static void Part(GameObject parent, Mesh mesh, Material material, Vector3 position, Vector3 euler, Vector3 scale)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A 0.2 m wall slab from the top of a 2.4 m door to the ceiling.
        public void Lintel(Vector3 doorLayout, bool alongX, float width = 1.62f)
        {
            if (cube == null) cube = Primitive(PrimitiveType.Cube);
            float height = AtacarejoLayout.CeilingHeight - 2.4f;
            float centerY = (2.4f + AtacarejoLayout.CeilingHeight) * .5f;
            var slab = Piece("Verga", cube, WallMaterial, new Vector3(doorLayout.x, centerY, doorLayout.z), Vector3.zero,
                alongX ? new Vector3(width, height, .2f) : new Vector3(.2f, height, width));
            slab.AddComponent<BoxCollider>();
        }
    }
}
