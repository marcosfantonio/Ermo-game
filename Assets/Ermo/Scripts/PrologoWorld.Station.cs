using UnityEngine;

namespace Ermo
{
    public sealed partial class PrologoWorld
    {
        // ---------------- primitive helpers ----------------

        private static readonly Color SignWhite = new Color(.93f, .94f, .90f);
        private static readonly Color SignNavy = new Color(.07f, .17f, .32f);
        private static readonly Color SignBlue = new Color(.08f, .28f, .55f);
        private static readonly Color SignGreen = new Color(.08f, .38f, .25f);
        private static readonly Color SignYellow = new Color(.93f, .79f, .18f);
        private static readonly Color SignBlack = new Color(.04f, .05f, .05f);

        private GameObject LocalBox(string name, Transform parent, Vector3 localCenter, Vector3 size,
            Material material, bool collider = true, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject LocalPrimitive(PrimitiveType type, string name, Transform parent, Vector3 localCenter,
            Vector3 localScale, Material material, bool collider = false, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = localScale;
            if (rotation.HasValue) go.transform.localRotation = rotation.Value;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private Transform Anchor(string name, Transform parent, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        // Sign attached to an arbitrary frame (snack stall, lane bay, etc.).
        private GameObject SignOn(Transform frame, string name, string text, Vector3 localCenter,
            Vector3 localFacing, float width, Color ink, Color paper, bool emissive = false, float glow = 2f)
        {
            Vector3 center = frame != null ? frame.TransformPoint(localCenter) : localCenter;
            Vector3 facing = frame != null ? frame.TransformDirection(localFacing) : localFacing;
            return Signs.PlateWidth(frame != null ? frame : structure, name, text, center, facing, width,
                ink, paper, emissive, glow);
        }

        // High-resolution painted sign from Resources, falling back to the
        // pixel-font plate if the texture is not present.
        private void SignTexture(Transform frame, string name, string texture, string fallbackText,
            Vector3 localCenter, Vector3 localFacing, float width, Color ink, Color paper,
            bool emissive = false, float glow = 1.5f)
        {
            Vector3 center = frame != null ? frame.TransformPoint(localCenter) : localCenter;
            Vector3 facing = frame != null ? frame.TransformDirection(localFacing) : localFacing;
            var parent = frame != null ? frame : structure;
            if (Signs.TexturePlate(parent, name, texture, center, facing, width, emissive, glow) != null) return;
            Signs.PlateWidth(parent, name, fallbackText, center, facing, width, ink, paper, emissive, glow);
        }

        // ---------------- ground and shell ----------------

        private void BuildGround()
        {
            var grass = Art.Tiled(Art.Grass, "station ground", 340, 340, 7);
            geo.Box("Terreno da estação", new Vector3(0f, -.35f, 40f), new Vector3(340f, .4f, 340f),
                grass, true, false);
            var pavers = Art.Tiled(Art.FloorPlatform, "forecourt pavers", 52, 9, 3);
            geo.Box("Calçadão da entrada", new Vector3(0f, -.09f, -38.5f), new Vector3(52f, .14f, 11f), pavers, true, false);
            geo.Box("Rua da entrada", new Vector3(0f, -.12f, -52f), new Vector3(58f, .12f, 16f),
                Art.Tiled(Art.RoadAsphalt, "street asphalt", 58, 16, 4), true, false);
            geo.Box("Calçada da rua", new Vector3(0f, -.07f, -61f), new Vector3(64f, .14f, 3f), pavers, true, false);
        }

        private void BuildHall()
        {
            float hallLength = HallNorth - HallSouth;
            float hallCenterZ = (HallNorth + HallSouth) * .5f;
            float hallWidth = HallEast - HallWest;
            var floor = Art.Tiled(Art.FloorHall, "hall floor", hallWidth, hallLength, 3);
            var wall = Art.Tiled(Art.Wall, "hall walls", hallLength, 8.6f, 8.6f);

            geo.Box("Piso do saguão", new Vector3(0f, -.08f, hallCenterZ),
                new Vector3(hallWidth, .16f, hallLength), floor);

            // West, east and south walls. The south wall keeps the glazed
            // double entrance of the old station, now behind the opening shot.
            geo.Box("Parede oeste", new Vector3(HallWest - .2f, 4.3f, hallCenterZ),
                new Vector3(.4f, 8.6f, hallLength), wall);
            geo.Box("Parede leste", new Vector3(HallEast + .2f, 4.3f, hallCenterZ),
                new Vector3(.4f, 8.6f, hallLength), wall);
            geo.Box("Parede sul esquerda", new Vector3(-11.5f, 4.3f, HallSouth - .2f),
                new Vector3(17f, 8.6f, .4f), wall);
            geo.Box("Parede sul direita", new Vector3(11.5f, 4.3f, HallSouth - .2f),
                new Vector3(17f, 8.6f, .4f), wall);
            geo.Box("Verga da entrada", new Vector3(0f, 6.1f, HallSouth - .2f),
                new Vector3(6f, 5f, .4f), wall);
            LocalBox("Batente esquerdo", structure, new Vector3(-3f, 1.8f, HallSouth),
                new Vector3(.16f, 3.6f, .16f), Art.DarkMetal);
            LocalBox("Batente direito", structure, new Vector3(3f, 1.8f, HallSouth),
                new Vector3(.16f, 3.6f, .16f), Art.DarkMetal);
            LocalBox("Vidro da entrada esquerda", structure, new Vector3(-4.4f, 1.8f, HallSouth),
                new Vector3(2.6f, 3.5f, .06f), Art.BusGlass, false);
            LocalBox("Vidro da entrada direita", structure, new Vector3(4.4f, 1.8f, HallSouth),
                new Vector3(2.6f, 3.5f, .06f), Art.BusGlass, false);

            // North wall: a broad portal onto the covered platform. The bank
            // of catracas sits inside this opening.
            geo.Box("Parede norte oeste", new Vector3(-16.5f, 4.3f, HallNorth + .2f),
                new Vector3(7f, 8.6f, .4f), wall);
            geo.Box("Parede norte leste", new Vector3(16.5f, 4.3f, HallNorth + .2f),
                new Vector3(7f, 8.6f, .4f), wall);
            geo.Box("Verga da plataforma", new Vector3(0f, 6.7f, HallNorth + .2f),
                new Vector3(26f, 3.8f, .4f), wall);
            LocalBox("Pilar do portal oeste", structure, new Vector3(-13.15f, 2.4f, HallNorth + .2f),
                new Vector3(.55f, 4.8f, .6f), Art.Concrete);
            LocalBox("Pilar do portal leste", structure, new Vector3(13.15f, 2.4f, HallNorth + .2f),
                new Vector3(.55f, 4.8f, .6f), Art.Concrete);
            geo.Box("Viga do portal", new Vector3(0f, 4.72f, HallNorth + .2f),
                new Vector3(26.8f, .46f, .62f), Art.Concrete, false);

            // Exposed structure: concrete beams, open-web steel trusses and the
            // green ribbed ceiling with long daylight panels.
            geo.Box("Laje de cobertura", new Vector3(0f, 8.78f, hallCenterZ),
                new Vector3(hallWidth + .8f, .3f, hallLength + .8f), Art.Concrete, false);
            var ceiling = Art.Tiled(Art.CeilingHall, "hall ceiling", hallWidth, hallLength, 3);
            geo.Box("Forro metálico do saguão", new Vector3(0f, 8.58f, hallCenterZ),
                new Vector3(hallWidth + .2f, .08f, hallLength + .2f), ceiling, false, false);

            for (int i = -3; i <= 3; i++)
            {
                float z = -29f + (i + 3) * 7f;
                geo.Box("Viga transversal", new Vector3(0f, 8.28f, z),
                    new Vector3(hallWidth + .4f, .36f, .34f), Art.Concrete, false);
            }
            for (int i = -1; i <= 1; i += 2)
                geo.Box("Viga longitudinal", new Vector3(i * 9.4f, 8.38f, hallCenterZ),
                    new Vector3(.3f, .3f, hallLength), Art.Concrete, false);

            for (int i = 0; i < 4; i++)
                OpenTruss(-27f + i * 13.2f, hallWidth);
            LocalBox("Claraboia central", structure, new Vector3(0f, 8.5f, hallCenterZ),
                new Vector3(2.2f, .04f, hallLength - 2f), Art.Skylight, false, false);
            for (int i = -1; i <= 1; i += 2)
                LocalBox("Claraboia lateral", structure, new Vector3(i * 5.4f, 8.5f, hallCenterZ),
                    new Vector3(.7f, .04f, hallLength - 4f), Art.Skylight, false, false);

            // Concrete columns along the two aisles of the hall.
            for (int i = 0; i < 4; i++)
            {
                float z = -28f + i * 14f;
                geo.Box("Coluna oeste", new Vector3(-7.8f, 4.3f, z), new Vector3(.55f, 8.6f, .55f), Art.Concrete);
                geo.Box("Coluna leste", new Vector3(5.4f, 4.3f, z), new Vector3(.55f, 8.6f, .55f), Art.Concrete);
            }

            BuildMezzanine();
        }

        // A shallow Warren truss suspended under the roof: the "ventilated"
        // openwork structure seen under the station ceiling.
        private void OpenTruss(float z, float width)
        {
            float half = width * .5f - .2f;
            float bottom = 7.62f, top = 8.3f;
            geo.Beam("Treliça — banzo inferior", new Vector3(-half, bottom, z), new Vector3(half, bottom, z),
                .12f, Art.DarkMetal);
            geo.Beam("Treliça — banzo superior", new Vector3(-half, top, z), new Vector3(half, top, z),
                .12f, Art.DarkMetal);
            const int panels = 16;
            float step = width / panels;
            for (int i = 0; i < panels; i++)
            {
                float x0 = -half + i * step;
                float x1 = i == panels - 1 ? half : -half + (i + 1) * step;
                bool up = i % 2 == 0;
                geo.Beam("Treliça — diagonal",
                    new Vector3(x0, up ? bottom : top, z),
                    new Vector3(x1, up ? top : bottom, z), .075f, Art.DarkMetal);
            }
        }

        private void BuildMezzanine()
        {
            var floorMat = Art.Tiled(Art.MezzanineFloor, "mezzanine", 8, 35, 2);
            geo.Box("Mezanino", new Vector3(-16f, 4.2f, -15.5f), new Vector3(8f, .3f, 35f), floorMat);
            geo.Box("Fascia do mezanino", new Vector3(-11.9f, 3.98f, -15.5f),
                new Vector3(.22f, .62f, 35f), Art.WhitePaint, false);
            for (float z = -30f; z <= 1f; z += 6.2f)
                geo.Box("Coluna do mezanino", new Vector3(-12.25f, 2.18f, z),
                    new Vector3(.36f, 4.36f, .36f), Art.Concrete);
            var blue = Art.Base.BluePaint;
            geo.Railing(new Vector3(-12f, 4.35f, -32.5f), new Vector3(-12f, 4.35f, 1.6f),
                1.05f, blue, 2.5f);
            geo.Railing(new Vector3(-20f, 4.35f, 1.8f), new Vector3(-12f, 4.35f, 1.8f),
                1.05f, blue, 2.4f);
            geo.StairFlight("Escada do mezanino", new Vector3(-14f, 4.35f, 2f), 6.5f, 2.8f, 4.35f, 16,
                Art.FloorPlatform, Art.Concrete);

            // Shop fronts on the upper deck, visible above the blue railing.
            string[] shops = { "VIVO", "BANCA", "CAFE", "LEMBRANCAS" };
            string[] shopTextures = { "loja_vivo", "loja_banca", "loja_cafe", "loja_lembrancas" };
            Color[] papers = { new Color(.37f, .10f, .47f), SignNavy, new Color(.50f, .22f, .08f), SignGreen };
            for (int i = 0; i < shops.Length; i++)
            {
                float z = -28.2f + i * 6.9f;
                LocalBox("Fachada de loja", structure, new Vector3(-19.85f, 5.85f, z),
                    new Vector3(.22f, 3f, 5.9f), Art.Base.Wood, false);
                LocalBox("Vitrine", structure, new Vector3(-19.69f, 5.55f, z),
                    new Vector3(.08f, 1.55f, 4.7f), Art.Base.Glass, false, false);
                for (int b = -1; b <= 1; b++)
                    LocalBox("Produto na vitrine", structure, new Vector3(-19.63f, 5.0f, z + b * 1.35f),
                        new Vector3(.18f, .42f, .5f), b == 0 ? Art.Base.YellowPaint : Art.Base.BluePaint,
                        false, false);
                SignTexture(null, "Letreiro " + shops[i], shopTextures[i], shops[i],
                    new Vector3(-19.58f, 6.78f, z), Vector3.right, 4.4f, SignWhite, papers[i], true, 1.0f);
            }
        }

        // ---------------- ticket counters and furniture ----------------

        private void BuildCounters()
        {
            // The ticket wall runs down the east side, facing the main aisle.
            var tile = Art.Tiled(Art.TileBlue, "counter tile", 20f, 1.1f, .5f);
            geo.Box("Balcão dos guichês", new Vector3(18.2f, .5f, -18f),
                new Vector3(3.6f, 1f, 20f), tile, true, true);
            geo.Box("Tampo do balcão", new Vector3(16.55f, 1.05f, -18f),
                new Vector3(.95f, .08f, 20.4f), Art.CounterTop, false);
            geo.Box("Travessa dos guichês", new Vector3(16.24f, 2.42f, -18f),
                new Vector3(.09f, .09f, 20.4f), Art.DarkMetal, false);
            geo.Box("Vidro dos guichês", new Vector3(16.24f, 1.74f, -18f),
                new Vector3(.055f, 1.34f, 20f), Art.BusGlass, false);

            float[] centers = { -26f, -22f, -18f, -14f, -10f };
            string[] names = { "ITAPEMIRIM", "SAO GERALDO", "CAPITAL", "TRANSBROTHERS", "SERENA" };
            string[] textures = { "guiche_itapemirim", "guiche_sao_geraldo", "guiche_capital", "guiche_transbrothers", "guiche_serena" };
            Color[] papers = { SignYellow, SignGreen, new Color(.16f, .40f, .62f), SignNavy, new Color(.45f, .16f, .12f) };
            Color[] inks = { SignNavy, SignWhite, SignWhite, SignWhite, SignWhite };
            for (int i = 0; i < centers.Length; i++)
            {
                float z = centers[i];
                LocalBox("Poste do guichê", structure, new Vector3(16.24f, 1.76f, z - 1.95f),
                    new Vector3(.09f, 1.4f, .09f), Art.DarkMetal, false);
                LocalBox("Monitor do guichê", structure, new Vector3(17.25f, 1.32f, z),
                    new Vector3(.34f, .38f, .46f), Art.Dark, false, false);
                LocalBox("Cadeira do atendente", props, new Vector3(18.7f, .55f, z),
                    new Vector3(.55f, 1.0f, .55f), Art.Dark, false, false);
                SignTexture(null, "Guichê " + names[i], textures[i], names[i],
                    new Vector3(16.18f, 3.02f, z), Vector3.left, 3.55f, inks[i], papers[i], false, 1.0f);
            }
            SignTexture(null, "Bilheteria", "bilheteria", "BILHETERIA",
                new Vector3(16.16f, 3.98f, -18f), Vector3.left, 3.8f, SignWhite, SignNavy, false, 1.0f);

            // The departure board hangs from the truss over the right aisle.
            string boardText = "PARTIDAS\n\nJOAO PESSOA     14:40   BOX 2\nSERENA          15:10   BOX 1\nEXPRESSO NORTE  15:30   BOX 3\nTRANSCAMPO      16:05   BOX 2";
            SignTexture(null, "Quadro de partidas", "painel_partidas", boardText,
                new Vector3(7.4f, 5.1f, 14.8f), Vector3.back, 5.8f,
                new Color(.55f, .84f, .58f), new Color(.012f, .018f, .016f), true, 1.15f);
            LocalBox("Suporte do quadro esquerdo", structure, new Vector3(4.55f, 6.35f, 14.8f),
                new Vector3(.06f, 1.05f, .06f), Art.DarkMetal, false, false);
            LocalBox("Suporte do quadro direito", structure, new Vector3(10.25f, 6.35f, 14.8f),
                new Vector3(.06f, 1.05f, .06f), Art.DarkMetal, false, false);
        }

        private void Bench(Vector3 position, float yaw, int seats, Transform parent)
        {
            var root = Anchor("Banco verde", parent, position);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var frame = Art.Base.BluePaint;
            float total = seats * .82f + .2f;
            LocalBox("Estrutura do banco", root, new Vector3(0f, .42f, 0f), new Vector3(total, .08f, .52f), frame);
            for (int i = 0; i < 3; i++)
            {
                float x = -total * .5f + .35f + i * (total - .7f) * .5f;
                LocalBox("Pé do banco", root, new Vector3(x, .21f, 0f), new Vector3(.09f, .42f, .46f), frame);
            }
            for (int i = 0; i < seats; i++)
            {
                float x = (i - (seats - 1) * .5f) * .82f;
                LocalBox("Assento", root, new Vector3(x, .49f, .02f), new Vector3(.76f, .08f, .48f), Art.SeatGreen);
                var back = LocalBox("Encosto", root, new Vector3(x, .79f, -.23f), new Vector3(.76f, .56f, .08f), Art.SeatGreen);
                back.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
                LocalBox("Braço", root, new Vector3(x - .4f, .63f, -.02f), new Vector3(.05f, .24f, .46f), frame);
            }
            LocalBox("Braço externo", root, new Vector3(total * .5f - .04f, .63f, -.02f),
                new Vector3(.05f, .24f, .46f), frame);
        }

        private void BuildBenches()
        {
            // Four facing rows on the east side of the main aisle, like the
            // green fibreglass chairs of the reference hall.
            for (int row = 0; row < 4; row++)
            {
                float z = -26.5f + row * 5.7f;
                Bench(new Vector3(10.2f, 0f, z), -90f, 4, props);
            }
            Bench(new Vector3(-5.9f, 0f, -23f), 90f, 3, props);
            Bench(new Vector3(-5.9f, 0f, -11.5f), 90f, 3, props);
            Bench(new Vector3(20.6f, 0f, 35f), -90f, 3, props);
            Bench(new Vector3(20.6f, 0f, 43.5f), -90f, 3, props);

            geo.Cylinder("Lixeira do saguão", new Vector3(6.2f, .4f, -27.5f), .28f, .8f, Art.Base.BluePaint);
            geo.Cylinder("Lixeira da espera", new Vector3(6.3f, .4f, -8f), .28f, .8f, Art.Base.BluePaint);
            geo.Cylinder("Lixeira da catraca", new Vector3(4.6f, .4f, 16.2f), .28f, .8f, Art.Base.BluePaint);
            geo.Cylinder("Lixeira da plataforma", new Vector3(2.2f, .4f, 30.5f), .28f, .8f, Art.Base.BluePaint);
            geo.Cylinder("Lixeira do terminal", new Vector3(14.2f, .4f, 34.5f), .28f, .8f, Art.Base.BluePaint);
        }

        // ---------------- snack bars ----------------

        private void SnackBar(Vector3 origin, float yaw, float width, string label, string texture, Color paper,
            Material counter, Material awning)
        {
            var root = Anchor("Lanchonete " + label, props, origin);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);

            LocalBox("Parede de fundo", root, new Vector3(0f, 1.55f, -1.55f),
                new Vector3(width, 3.1f, .18f), Art.Tiled(Art.Wall, "snack wall", width, 3.1f, 3f));
            for (int s = -1; s <= 1; s += 2)
                LocalBox("Lateral", root, new Vector3(s * (width * .5f - .09f), 1.55f, -.1f),
                    new Vector3(.18f, 3.1f, 2.9f), Art.Concrete);
            LocalBox("Balcão", root, new Vector3(0f, .47f, .88f), new Vector3(width - .25f, .94f, .62f), counter);
            LocalBox("Tampo do balcão", root, new Vector3(0f, .97f, .88f),
                new Vector3(width - .1f, .07f, .74f), Art.CounterTop, false);
            LocalBox("Prateleira", root, new Vector3(0f, 2.05f, -1.25f),
                new Vector3(width - .6f, .07f, .42f), Art.Base.Wood, false);
            LocalBox("Toldo", root, new Vector3(0f, 2.72f, .42f),
                new Vector3(width + .25f, .12f, 1.65f), awning, false);
            LocalBox("Luz da lanchonete", root, new Vector3(0f, 2.6f, .45f),
                new Vector3(width - .8f, .04f, .12f), Art.LightStrip, false, false);

            for (int i = -1; i <= 1; i++)
            {
                LocalBox("Mercadoria", root, new Vector3(i * width * .26f, 1.12f, .9f),
                    new Vector3(.32f, .24f, .28f), i == 0 ? Art.Base.YellowPaint : Art.Base.RedPaint,
                    false, false);
            }
            string menu = label + "\nCAFE  PAO  SALGADOS";
            SignTexture(root, "Cardápio " + label, texture, menu,
                new Vector3(0f, 2.02f, -1.44f), Vector3.forward, width - 1.6f,
                SignWhite, paper, true, 1.0f);
        }

        private void BuildSnackBars()
        {
            // Three stalls under the west mezzanine and one kiosk on the
            // covered platform.
            SnackBar(new Vector3(-16.8f, 0f, -27f), 90f, 5.3f, "LANCHES", "lanche_lanches",
                new Color(.42f, .16f, .10f), Art.TileBlue, Art.Base.RedPaint);
            SnackBar(new Vector3(-16.8f, 0f, -20f), 90f, 5.3f, "CAFE", "lanche_cafe",
                new Color(.13f, .31f, .22f), Art.Base.Wood, Art.Base.GreenPaint);
            SnackBar(new Vector3(-16.8f, 0f, -13.2f), 90f, 5.3f, "PASTEL", "lanche_pastel",
                new Color(.52f, .36f, .08f), Art.TileBlue, Art.Base.YellowPaint);
            SnackBar(new Vector3(19.4f, 0f, 29.2f), -90f, 4.4f, "AGUA  CAFE", "lanche_agua",
                new Color(.08f, .28f, .48f), Art.Base.Wood, Art.Base.BluePaint);
        }

        // ---------------- turnstiles at the hall exit ----------------

        private void BuildTurnstiles()
        {
            // A realistic bank of five tripod catracas, each lane 0.85 m wide.
            const float laneWidth = .85f;
            const float wingReach = 13f;
            float outerPedestal = 2.5f * laneWidth;
            float wingLength = wingReach - outerPedestal - .15f;
            float wingCentre = (wingReach + outerPedestal + .15f) * .5f;
            geo.Box("Guarda-corpo esquerdo", new Vector3(-wingCentre, .52f, TurnstileZ),
                new Vector3(wingLength, 1.04f, .16f), Art.SignalMetal);
            geo.Box("Guarda-corpo direito", new Vector3(wingCentre, .52f, TurnstileZ),
                new Vector3(wingLength, 1.04f, .16f), Art.SignalMetal);
            geo.Box("Tampa esquerda", new Vector3(-wingCentre, 1.06f, TurnstileZ),
                new Vector3(wingLength + .1f, .075f, .26f), Art.DarkMetal, false);
            geo.Box("Tampa direita", new Vector3(wingCentre, 1.06f, TurnstileZ),
                new Vector3(wingLength + .1f, .075f, .26f), Art.DarkMetal, false);
            geo.Box("Vidro do guarda-corpo esquerdo", new Vector3(-wingCentre, 1.5f, TurnstileZ),
                new Vector3(wingLength - .25f, .72f, .05f), Art.BusGlass, false);
            geo.Box("Vidro do guarda-corpo direito", new Vector3(wingCentre, 1.5f, TurnstileZ),
                new Vector3(wingLength - .25f, .72f, .05f), Art.BusGlass, false);
            geo.Barrier("Bloqueio lateral esquerdo", new Vector3(-wingCentre, 1.5f, TurnstileZ),
                new Vector3(wingLength, 3f, .18f));
            geo.Barrier("Bloqueio lateral direito", new Vector3(wingCentre, 1.5f, TurnstileZ),
                new Vector3(wingLength, 3f, .18f));

            Material greenLed = Art.Lit("LED verde da catraca", new Color(.16f, 1f, .42f), null, .2f);

            // Six slim stainless cabinets form the five lanes.
            for (int i = 0; i < 6; i++)
            {
                float x = (i - 2.5f) * laneWidth;
                LocalBox("Rodapé da catraca", structure, new Vector3(x, .05f, TurnstileZ),
                    new Vector3(.3f, .1f, .44f), Art.DarkMetal, true);
                LocalBox("Gabinete da catraca", structure, new Vector3(x, .52f, TurnstileZ),
                    new Vector3(.27f, .86f, .38f), Art.Metal);
                LocalBox("Friso de inox", structure, new Vector3(x, .36f, TurnstileZ - .2f),
                    new Vector3(.25f, .06f, .025f), Art.SignalMetal, false, false);
                LocalBox("Tampa da catraca", structure, new Vector3(x, .99f, TurnstileZ),
                    new Vector3(.31f, .075f, .44f), Art.DarkMetal, true);
                LocalBox("Leitor de cartão", structure, new Vector3(x, 1.055f, TurnstileZ - .09f),
                    new Vector3(.2f, .055f, .18f), Art.Dark, false, false);
                LocalBox("Visor do leitor", structure, new Vector3(x, 1.087f, TurnstileZ - .10f),
                    new Vector3(.13f, .012f, .08f), greenLed, false, false);
                LocalBox("Seta de passagem", structure, new Vector3(x, .82f, TurnstileZ - .2f),
                    new Vector3(.16f, .055f, .025f), Art.SafetyYellow, false, false);
            }

            // Closed lanes and the working lane share the same tripod form.
            for (int i = 0; i < 5; i++)
            {
                float laneX = (i - 2f) * laneWidth;
                if (i == 2) continue;
                BuildTripod(laneX - laneWidth * .5f, Art.Metal, 0f);
            }
            armPivot = Anchor("Catraca central — eixo", structure,
                new Vector3(-laneWidth * .5f, .94f, TurnstileZ));
            BuildTripodArms(armPivot, Art.Metal);

            // Only the working lane carries the red/green status lights.
            turnstileRed = LocalBox("Led vermelho da catraca", structure,
                new Vector3(-laneWidth * .5f, .9f, TurnstileZ - .215f),
                new Vector3(.08f, .05f, .03f), Art.Base.RedPaint, false, false);
            turnstileGreen = LocalBox("Led verde da catraca", structure,
                new Vector3(-laneWidth * .5f, .9f, TurnstileZ - .215f),
                new Vector3(.08f, .05f, .03f), greenLed, false, false);
            turnstileGreen.SetActive(false);

            var barrier = geo.Barrier("Bloqueio da catraca", new Vector3(0f, 1.5f, TurnstileZ),
                new Vector3(laneWidth, 3f, .14f));
            turnstileBarrier = barrier.GetComponent<BoxCollider>();

            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 2; i++)
                    LocalPrimitive(PrimitiveType.Sphere, "Sinaleira", structure,
                        new Vector3(s * (3.2f + i * 1.6f), 1.45f, TurnstileZ - .12f),
                        Vector3.one * .11f, Art.SafetyYellow, false);
        }

        private void BuildTripod(float hubX, Material metal, float yaw)
        {
            var pivot = Anchor("Catraca fechada — eixo", structure, new Vector3(hubX, .94f, TurnstileZ));
            pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            BuildTripodArms(pivot, metal);
        }

        private void BuildTripodArms(Transform pivot, Material metal)
        {
            // Steel hub and three tubular arms at 120 degrees.
            LocalPrimitive(PrimitiveType.Cylinder, "Cubo da catraca", pivot,
                Vector3.zero, new Vector3(.17f, .13f, .17f), Art.DarkMetal, false);
            for (int arm = 0; arm < 3; arm++)
            {
                var armPivotLocal = Anchor("Braço da catraca " + arm, pivot, Vector3.zero);
                armPivotLocal.localRotation = Quaternion.Euler(0f, arm * 120f, 0f);
                LocalPrimitive(PrimitiveType.Cylinder, "Braço tubular", armPivotLocal,
                    new Vector3(.42f, 0f, 0f), new Vector3(.055f, .42f, .055f), metal, false,
                    Quaternion.Euler(0f, 0f, -90f));
                LocalPrimitive(PrimitiveType.Sphere, "Ponta do braço", armPivotLocal,
                    new Vector3(.84f, 0f, 0f), Vector3.one * .075f, Art.DarkMetal, false);
            }
        }

        // ---------------- covered platform and 45-degree bus lane ----------------

        private void BuildPlatform()
        {
            // Large concrete apron with expansion joints.
            var slab = Art.Tiled(Art.FloorPlatform, "terminal slab", 58, 60, 4);
            geo.Box("Calçada do terminal", new Vector3(2f, -.08f, 50f),
                new Vector3(56f, .16f, 60f), slab, true, false);
            for (int x = -22; x <= 26; x += 6)
                LocalBox("Junta longitudinal", structure, new Vector3(x, .012f, 50f),
                    new Vector3(.045f, .02f, 60f), Art.Concrete, false, false);
            for (int z = 26; z <= 74; z += 6)
                LocalBox("Junta transversal", structure, new Vector3(2f, .012f, z),
                    new Vector3(56f, .02f, .045f), Art.Concrete, false, false);

            // The bus lane and bay sit at 45 degrees, cut into the concrete.
            laneFrame = Anchor("Eixo da baia 45 graus", structure, Vector3.zero);
            laneFrame.position = BusCenter;
            laneFrame.rotation = Quaternion.Euler(0f, BusYaw, 0f);
            var laneMat = Art.Tiled(Art.RoadAsphalt, "angled bus lane", 7.4f, 48f, 3f);
            LocalBox("Pista dos ônibus em 45 graus", laneFrame, new Vector3(0f, .035f, -8f),
                new Vector3(7.4f, .05f, 48f), laneMat, false, false);
            var yellow = Art.SafetyYellow;
            // Bay outline around the ERMO coach.
            LocalBox("Faixa da baia oeste", laneFrame, new Vector3(-2.55f, .07f, .35f),
                new Vector3(.14f, .02f, 13.5f), yellow, false, false);
            LocalBox("Faixa da baia leste", laneFrame, new Vector3(2.55f, .07f, .35f),
                new Vector3(.14f, .02f, 13.5f), yellow, false, false);
            LocalBox("Faixa da baia fundo", laneFrame, new Vector3(0f, .07f, -6.4f),
                new Vector3(5.24f, .02f, .14f), yellow, false, false);
            LocalBox("Faixa da baia frente", laneFrame, new Vector3(0f, .07f, 7.1f),
                new Vector3(5.24f, .02f, .14f), yellow, false, false);
            for (int s = -1; s <= 1; s += 2)
            {
                for (float z = -30f; z < -7f; z += 4.2f)
                    LocalBox("Borda tracejada da pista", laneFrame, new Vector3(s * 3.5f, .07f, z),
                        new Vector3(.11f, .02f, 2.3f), yellow, false, false);
                for (float z = 9.3f; z < 14f; z += 4.2f)
                    LocalBox("Borda tracejada da pista", laneFrame, new Vector3(s * 3.5f, .07f, z),
                        new Vector3(.11f, .02f, 2.3f), yellow, false, false);
            }

            var tactile = Art.Tiled(Art.Tactile, "tactile strip", .45f, 13f, .9f);
            geo.Box("Faixa tátil", new Vector3(.7f, .035f, 28f), new Vector3(.45f, .05f, 13f),
                tactile, false, false);

            // Deep concrete canopy with the green ribbed soffit and beams.
            geo.Box("Cobertura da plataforma", new Vector3(2f, 5.8f, 47.5f),
                new Vector3(58f, .36f, 55f), Art.Tiled(Art.Base.Roof, "platform roof", 58, 55, 4),
                false, true);
            var ceiling = Art.Tiled(Art.Ceiling, "platform ceiling", 57.2f, 54.2f, 3f);
            geo.Box("Forro verde da cobertura", new Vector3(2f, 5.56f, 47.5f),
                new Vector3(57.4f, .06f, 54.4f), ceiling, false, false);
            geo.Box("Viga de borda sul", new Vector3(2f, 5.34f, 20.35f),
                new Vector3(58.2f, .8f, .45f), Art.Concrete, false);
            geo.Box("Viga de borda norte", new Vector3(2f, 5.34f, 74.65f),
                new Vector3(58.2f, .8f, .45f), Art.Concrete, false);
            geo.Box("Viga de borda oeste", new Vector3(-26.65f, 5.34f, 47.5f),
                new Vector3(.45f, .8f, 54.6f), Art.Concrete, false);
            geo.Box("Viga de borda leste", new Vector3(30.65f, 5.34f, 47.5f),
                new Vector3(.45f, .8f, 54.6f), Art.Concrete, false);
            float[] beamZ = { 29f, 38f, 47f, 56f, 65f, 72f };
            for (int i = 0; i < beamZ.Length; i++)
            {
                geo.Box("Viga da cobertura", new Vector3(2f, 5.26f, beamZ[i]),
                    new Vector3(58f, .46f, .38f), Art.Concrete, false);
                geo.Beam("Viga transversal oeste", new Vector3(-26.8f, 5.05f, beamZ[i]),
                    new Vector3(-13f, 5.05f, beamZ[i]), .16f, Art.DarkMetal);
                geo.Beam("Viga transversal leste", new Vector3(17f, 5.05f, beamZ[i]),
                    new Vector3(30.8f, 5.05f, beamZ[i]), .16f, Art.DarkMetal);
            }

            // Columns clear of the 45-degree lane on both sides.
            float[] columnZ = { 26f, 37f, 48f, 59f, 70f };
            for (int i = 0; i < columnZ.Length; i++)
            {
                geo.Box("Coluna da cobertura oeste", new Vector3(-8.6f, 2.9f, columnZ[i]),
                    new Vector3(.55f, 5.8f, .55f), Art.Concrete);
                geo.Box("Coluna da cobertura leste", new Vector3(27.6f, 2.9f, columnZ[i]),
                    new Vector3(.55f, 5.8f, .55f), Art.Concrete);
            }
            for (int i = 0; i < 4; i++)
                geo.Box("Coluna da cobertura central", new Vector3(16f, 2.9f, 25f + i * 8.5f),
                    new Vector3(.5f, 5.8f, .5f), Art.Concrete);
            geo.Box("Luminária da plataforma", new Vector3(1.2f, 5.46f, 30f),
                new Vector3(5f, .05f, .32f), Art.LightStrip, false, false);
            geo.Box("Luminária da plataforma", new Vector3(9f, 5.46f, 45f),
                new Vector3(5f, .05f, .32f), Art.LightStrip, false, false);

            var blue = Art.Base.BluePaint;
            geo.Railing(new Vector3(-25.6f, 0f, 21f), new Vector3(-25.6f, 0f, 79f), 1.1f, blue, 2.5f);
            geo.Railing(new Vector3(29.6f, 0f, 21f), new Vector3(29.6f, 0f, 79f), 1.1f, blue, 2.5f);

            // Vegetation outside the open sides, matching the bus ride.
            float[] treeX = { -32f, -37f, -34f, -40f, 34f, 39f, 35f, 42f };
            for (int i = 0; i < 16; i++)
            {
                float x = treeX[i % treeX.Length] + (i >= 8 ? (i % 2 == 0 ? -3f : 3f) : 0f);
                float z = 23f + (i % 8) * 8.5f;
                PrologoRoad.CreateTree(props, Art, new Vector3(x, -.15f, z), 1.45f + (i % 3) * .24f);
            }
            PrologoRoad.CreateHill(structure, Art, new Vector3(-58f, -6f, 46f), new Vector3(55f, 15f, 45f));
            PrologoRoad.CreateHill(structure, Art, new Vector3(58f, -6f, 42f), new Vector3(55f, 16f, 48f));
            PrologoRoad.CreateHill(structure, Art, new Vector3(-48f, -5f, 88f), new Vector3(45f, 12f, 48f));
            PrologoRoad.CreateHill(structure, Art, new Vector3(62f, -5f, 88f), new Vector3(45f, 12f, 42f));
        }

        // ---------------- the ERMO coach ----------------

        private void BuildBusExterior()
        {
            // Kept outside the station root so the coach survives HideStation
            // during the road sequence.
            busExterior = Art.Base.Place("Onibus", transform, BusCenter, Vector3.forward, BusYaw, 0f);
            if (busExterior == null)
            {
                Debug.LogWarning("Prólogo: modelo Onibus ausente em Resources/Ermo/Rodoviaria/Modelos.");
                return;
            }
            busExterior.transform.SetPositionAndRotation(BusCenter, Quaternion.Euler(0f, BusYaw, 0f));
            PrologoBusSkin.Apply(busExterior, Art);
            var busTransform = busExterior.transform;

            busDoor = busExterior.GetComponentInChildren<BusDoor>();
            var door = busDoor != null ? busDoor.Door : null;

            SignTexture(busTransform, "Letreiro João Pessoa", "letreiro_transbrothers", "JOAO PESSOA 14:40",
                new Vector3(0f, 2.55f, 5.52f), Vector3.forward, 1.25f,
                new Color(.98f, .88f, .58f), new Color(.06f, .06f, .06f), true, 1.6f);
            SignTexture(door != null ? door : busTransform, "Destino na porta", "destino_porta", "JOAO PESSOA\nTRANSBROTHERS 14:40",
                new Vector3(1.74f, 1.9f, 4.2f), Vector3.right, .74f,
                new Color(.96f, .88f, .60f), new Color(.05f, .05f, .05f), true, 1.4f);

            // Freestanding box sign beside the lane, facing the approach.
            var post = Anchor("Poste do box", laneFrame, new Vector3(-2.9f, 0f, 6.6f));
            LocalPrimitive(PrimitiveType.Cylinder, "Poste", post, new Vector3(0f, 1.15f, 0f),
                new Vector3(.09f, 1.15f, .09f), Art.SignalMetal, false);
            SignTexture(post, "Placa do box", "placa_box", "BOX 2\nTRANSBROTHERS",
                new Vector3(0f, 2.45f, 0f), Vector3.back, 1.05f, SignYellow, SignNavy);
        }

        // ---------------- small background figures ----------------

        private void Figure(Vector3 feet, float yaw, bool seated, Material shirt, Material trousers, Material hair)
        {
            var root = Anchor("Figura", props, feet);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float hip = seated ? .5f : .86f;
            LocalBox("Pernas", root, new Vector3(0f, hip * .55f, 0f), new Vector3(.34f, hip, .26f), trousers, false);
            LocalBox("Torso", root, new Vector3(0f, hip + .35f, 0f), new Vector3(.42f, .7f, .24f), shirt, false);
            LocalBox("Braço esquerdo", root, new Vector3(-.26f, hip + .38f, 0f), new Vector3(.12f, .56f, .16f), shirt, false);
            LocalBox("Braço direito", root, new Vector3(.26f, hip + .38f, 0f), new Vector3(.12f, .56f, .16f), shirt, false);
            LocalPrimitive(PrimitiveType.Sphere, "Cabeça", root,
                new Vector3(0f, hip + .87f, 0f), Vector3.one * .3f, Art.Skin, false);
            LocalBox("Cabelo", root, new Vector3(0f, hip + .98f, -.02f), new Vector3(.29f, .12f, .27f), hair, false);
            LocalBox("Sapato esquerdo", root, new Vector3(-.1f, .04f, seated ? .18f : .02f),
                new Vector3(.14f, .08f, seated ? .4f : .28f), Art.Dark, false);
            LocalBox("Sapato direito", root, new Vector3(.1f, .04f, seated ? .18f : .02f),
                new Vector3(.14f, .08f, seated ? .4f : .28f), Art.Dark, false);
            if (seated) LocalBox("Pernas sentadas", root, new Vector3(0f, .52f, .27f), new Vector3(.3f, .16f, .45f), trousers, false);
        }

        private void BuildPeople()
        {
            PrologoPeople.BuildTerminalPeople(props, Art);
        }

        // ---------------- station signs and lights ----------------

        private void BuildStationSigns()
        {
            SignTexture(null, "Nome da estação", "estacao", "ESTACAO RODOVIARIA",
                new Vector3(19.92f, 5.2f, 5f), Vector3.left, 7.2f, SignWhite, SignNavy);
            SignTexture(null, "Nome da estação oeste", "estacao", "ESTACAO RODOVIARIA",
                new Vector3(-19.92f, 5.5f, 9.5f), Vector3.right, 6.4f, SignWhite, SignNavy);

            // Over the turnstile portal and along the covered platform.
            SignTexture(null, "Embarque interestadual", "embarque_interestadual",
                "EMBARQUE  INTERESTADUAL", new Vector3(0f, 5.72f, 19.93f), Vector3.back, 10.2f,
                SignWhite, SignBlue);
            SignTexture(null, "Passagem Transbrothers", "passagem_transbrothers", "PASSAGEM  TRANSBROTHERS",
                new Vector3(0f, 4.32f, 19.95f), Vector3.back, 2.8f, SignYellow, SignNavy);
            SignTexture(null, "Plataformas", "plataformas", "PLATAFORMAS 1-6  >",
                new Vector3(7.6f, 4.95f, 7.2f), Vector3.back, 4.4f, SignWhite, SignNavy);
            SignTexture(null, "Aviso de embarque", "aviso_embarque",
                "EMBARQUE PELO BOX 2\nMOSTRE A PASSAGEM",
                new Vector3(16.5f, 2.15f, 19.9f), Vector3.back, 2.8f,
                new Color(.84f, .82f, .70f), new Color(.16f, .16f, .14f));

            SignTexture(null, "Desembarque", "desembarque", "DESEMBARQUE  v",
                new Vector3(-2.8f, 4.35f, 29.25f), Vector3.back, 4.2f, SignWhite, SignBlue);
            SignTexture(null, "Box 2 Transbrothers", "box2_transbrothers", "BOX 2  TRANSBROTHERS  14:40",
                new Vector3(6.2f, 4.35f, 38.25f), Vector3.back, 5.0f, SignWhite, SignNavy);
            SignTexture(null, "Saída da plataforma", "saida", "SAIDA  >",
                new Vector3(15.2f, 4.5f, 56.25f), Vector3.back, 2.4f, SignWhite, SignNavy);
        }

        private void BuildStationLights()
        {
            AddPointLight("Saguão sul", new Vector3(-6f, 7.2f, -25f), new Color(1f, .94f, .82f), .64f, 22f);
            AddPointLight("Saguão leste", new Vector3(8f, 7.2f, -22f), new Color(1f, .94f, .82f), .64f, 22f);
            AddPointLight("Saguão centro", new Vector3(0f, 7.4f, -5f), new Color(1f, .95f, .86f), .64f, 25f);
            AddPointLight("Lanchonetes", new Vector3(-13f, 3.2f, -20f), new Color(1f, .88f, .70f), .66f, 14f);
            AddPointLight("Bilheteria", new Vector3(15f, 3.2f, -18f), new Color(1f, .92f, .78f), .56f, 13f);
            AddPointLight("Catracas", new Vector3(0f, 4.2f, 17f), new Color(1f, .96f, .88f), .56f, 15f);
            AddPointLight("Plataforma sul", new Vector3(0f, 4.7f, 31f), new Color(1f, .95f, .86f), .58f, 20f);
            AddPointLight("Plataforma centro", new Vector3(8f, 4.7f, 47f), new Color(1f, .95f, .86f), .58f, 22f);
            AddPointLight("Plataforma norte", new Vector3(2f, 4.7f, 64f), new Color(1f, .95f, .86f), .5f, 20f);
        }

        private void AddPointLight(string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(lights, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }
    }
}
