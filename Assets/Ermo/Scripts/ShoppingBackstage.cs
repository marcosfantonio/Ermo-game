using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Interaction point that takes the player out of the backstage and back to
    // the corridor door they came through.
    public sealed class ShoppingBackstageExit : MonoBehaviour
    {
        private ShoppingBackstage backstage;

        // Outward normal of the leaf, pointing into the walkable corridor. The
        // same door is used to enter the cinema and to return to the corridor,
        // so callers can probe it without assuming a wall direction.
        public Vector3 Facing { get; private set; } = Vector3.forward;

        public void Initialize(ShoppingBackstage owner, Vector3 facing)
        {
            backstage = owner;
            Facing = facing.sqrMagnitude > .001f ? facing.normalized : Vector3.forward;
        }

        public void Interact()
        {
            if (backstage != null) backstage.Exit();
        }
    }

    // One shared backstage, built once at a remote origin so it never takes part
    // in corridor streaming. Two mirrors of the same L-shaped service corridor
    // end in the placeholder cinema; a door chooses one deterministically.
    public sealed class ShoppingBackstage : MonoBehaviour
    {
        public struct Pose
        {
            public Vector3 position;
            public float yaw;
        }

        private sealed class Variant
        {
            public Transform root;
            public float turn;
            public ShoppingCinemaRoom room;
            public ShoppingCinemaTransition transition;
        }

        private ShoppingCorridorSettings settings;
        private ShoppingCorridorWorld corridor;
        private Transform root;
        private readonly Variant[] variants = new Variant[2];
        private readonly List<Object> owned = new List<Object>();
        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private Shader surfaceShader, neonShader, cinemaShader;

        private Material wall, floor, ceiling, metal, neonRed, neonAmber, neonCool, seat, curtain;
        private Material serviceWall, serviceFloor, serviceCeiling;
        private Texture2D white;
        private Texture2D[] securityFeeds;
        private Texture2D destinationPreview;
        private readonly List<ShoppingBackstageExit> exits = new List<ShoppingBackstageExit>();
        private ShoppingCinemaRoom lastRoom;

        public bool Ready { get; private set; }
        public int VariantCount => variants.Length;
        public int LastVariant { get; private set; }
        public ShoppingCinemaRoom LastRoom => lastRoom;
        public Texture2D[] SecurityFeeds => securityFeeds;
        public ShoppingCinemaRoom RoomFor(int variant)
            => variants[Mathf.Clamp(variant, 0, variants.Length - 1)]?.room;

        public void Build(Transform parent, ShoppingCorridorSettings config)
        {
            if (Ready) return;
            settings = config;
            surfaceShader = Resources.Load<Shader>("Ermo/MallSurface");
            neonShader = Resources.Load<Shader>("Ermo/MallNeon");
            cinemaShader = Resources.Load<Shader>("Ermo/MallCinema");
            if (surfaceShader == null) surfaceShader = Shader.Find("Ermo/Mall Surface");
            if (neonShader == null) neonShader = Shader.Find("Ermo/Mall Neon");
            if (cinemaShader == null) cinemaShader = Shader.Find("Ermo/Mall Cinema");
            if (surfaceShader == null || neonShader == null || cinemaShader == null)
                throw new System.InvalidOperationException("Ermo backstage shaders are missing from Resources/Ermo.");

            white = new Texture2D(1, 1, TextureFormat.RGB24, false) { name = "Backstage white" };
            white.SetPixel(0, 0, Color.white);
            white.Apply(false, true);
            owned.Add(white);

            wall = serviceWall;
            floor = serviceFloor;
            ceiling = serviceCeiling;
            metal = Surface("Backstage steel", new Color(.52f, .54f, .56f), .3f);
            // The service corridors behind the corridor doors inherit the
            // stained plaster / bare concrete look of the mall's old service
            // wing, instead of the cinema's warm plaster.
            serviceWall = Surface("Backstage service plaster", new Color(.95f, .92f, .86f),
                .55f, default, 0f, "grime", .55f);
            serviceFloor = Surface("Backstage service concrete", new Color(.84f, .81f, .76f),
                .40f, default, 0f, "concrete", 1.05f);
            serviceCeiling = Surface("Backstage service ceiling", new Color(.34f, .33f, .31f),
                .30f, default, 0f, "concrete", 1.35f);
            seat = Surface("Backstage seat", new Color(.42f, .06f, .08f));
            neonRed = Neon("Backstage red", new Color(.95f, .16f, .20f), 2.1f);
            neonAmber = Neon("Backstage amber", new Color(1f, .58f, .20f), 1.8f);
            neonCool = Neon("Backstage cool tube", new Color(.72f, .86f, .96f), 1.7f);
            curtain = Surface("Backstage curtain", new Color(.30f, .03f, .05f), 0f);
            securityFeeds = ShoppingCinemaFeeds.Build(settings, owned);
            destinationPreview = ShoppingCinemaFeeds.DestinationPreview(owned);

            var host = new GameObject("Backstage do shopping");
            host.transform.SetParent(parent, false);
            // Far enough that no streamed corridor chunk can ever reach it.
            host.transform.localPosition = new Vector3(0f, 0f, -5000f);
            root = host.transform;
            for (int i = 0; i < variants.Length; i++)
            {
                var variant = new Variant { turn = i == 0 ? 1f : -1f };
                var go = new GameObject(i == 0 ? "Corredor em L (direita)" : "Corredor em L (esquerda)");
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(0f, 0f, i * 90f);
                variant.root = go.transform;
                BuildVariant(variant);
                variants[i] = variant;
            }
            Ready = true;
        }

        public void Bind(ShoppingCorridorWorld world)
        {
            corridor = world;
            foreach (var variant in variants)
            {
                if (variant == null) continue;
                if (variant.room != null) variant.room.Bind(world);
                if (variant.transition != null) variant.transition.Bind(world);
            }
        }

        public void Exit()
        {
            if (corridor != null) corridor.ExitBackstage();
        }

        // The interaction ray still focuses the panel itself, but a player who
        // stands close and looks roughly at it should always be able to leave.
        // This proxy never opens a path on its own: E still has to be pressed.
        public ShoppingBackstageExit NearestExit(Vector3 from, Vector3 forward, float maxDistance)
        {
            ShoppingBackstageExit best = null;
            float bestScore = float.MaxValue;
            foreach (var exit in exits)
            {
                if (exit == null) continue;
                Vector3 delta = exit.transform.position - from;
                float distance = delta.magnitude;
                if (distance < .05f || distance > maxDistance) continue;
                float facing = Vector3.Dot(delta / distance, forward);
                if (facing < .25f) continue;
                float score = distance - facing * .85f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = exit;
                }
            }
            return best;
        }

        public Pose EntryFor(int corridorIndex, int side, bool forceAnomaly = false)
        {
            LastVariant = (int)(WorldHash.Of(settings.seed + "/backstage/" + corridorIndex + "/" + side) % 2u);
            var variant = variants[Mathf.Clamp(LastVariant, 0, variants.Length - 1)];
            bool anomaly = forceAnomaly || ShoppingCorridorPlan.IsAnomaly(settings, corridorIndex, side);
            if (variant.room != null)
            {
                int feed = ShoppingCorridorPlan.SecurityFeed(settings, corridorIndex, side,
                    securityFeeds != null ? securityFeeds.Length : ShoppingCinemaFeeds.FeedCount);
                variant.room.Configure(corridorIndex, side, anomaly, feed);
                lastRoom = variant.room;
            }
            // The player arrives just inside the corridor door. Turning around
            // uses that same leaf to leave; there is no second exit.
            return new Pose
            {
                position = variant.root.TransformPoint(new Vector3(0f, .06f, 1.0f)),
                yaw = variant.root.eulerAngles.y
            };
        }

        // ------------------------------------------------------------- geometry

        private void BuildVariant(Variant variant)
        {
            Transform parent = variant.root;
            float turn = variant.turn;
            float w = settings.lCorridorWidth;
            float h = settings.lCorridorHeight;
            float length = settings.lCorridorLength;
            float straight = length + w * .5f;
            float turnLength = Mathf.Max(4f, length * .8f);
            float sideStart = length - w * .5f;
            float nearX = turn * (w * .5f + turnLength);
            float cinemaDepth = settings.cinemaDepth;
            float cinemaWidth = settings.cinemaWidth;
            float cinemaHeight = settings.cinemaHeight;
            float cinemaCenterX = turn * (w * .5f + turnLength + cinemaWidth * .5f);
            float farX = turn * (w * .5f + turnLength + cinemaWidth);

            // Bare concrete floor, stained plaster walls and a dark service
            // ceiling: the same palette as the mall's old service wing.
            Box("Piso do corredor de serviço", parent,
                new Vector3(0f, -.12f, straight * .5f), new Vector3(w, .24f, straight), serviceFloor);
            Box("Piso da curva", parent,
                new Vector3(turn * (w * .5f + turnLength * .5f), -.12f, length),
                new Vector3(turnLength, .24f, w), serviceFloor);
            Box("Forro do corredor de serviço", parent,
                new Vector3(0f, h + .10f, straight * .5f), new Vector3(w + .30f, .20f, straight), serviceCeiling);
            Box("Forro da curva", parent,
                new Vector3(turn * (w * .5f + turnLength * .5f), h + .10f, length),
                new Vector3(turnLength + .30f, .20f, w + .30f), serviceCeiling);

            // Straight walls: the turn side is opened near the corner.
            float oppositeX = -turn * w * .5f;
            Box("Parede do serviço", parent, new Vector3(oppositeX, h * .5f, straight * .5f),
                new Vector3(.22f, h, straight), serviceWall);
            float openEnd = sideStart;
            if (openEnd > .05f)
                Box("Parede do serviço", parent, new Vector3(turn * w * .5f, h * .5f, openEnd * .5f),
                    new Vector3(.22f, h, openEnd), serviceWall);
            float tail = straight - (length + w * .5f);
            if (tail > .05f)
                Box("Parede do serviço", parent, new Vector3(turn * w * .5f, h * .5f, straight - tail * .5f),
                    new Vector3(.22f, h, tail), serviceWall);

            // End wall across the straight corridor and the turn corridor.
            float endMin = Mathf.Min(-w * .5f, nearX);
            float endMax = Mathf.Max(w * .5f, nearX);
            Box("Fundo do corredor de serviço", parent,
                new Vector3((endMin + endMax) * .5f, h * .5f, straight),
                new Vector3(endMax - endMin, h, .22f), serviceWall);
            Box("Parede da curva", parent,
                new Vector3(turn * (w * .5f + turnLength * .5f), h * .5f, sideStart),
                new Vector3(turnLength, h, .22f), serviceWall);

            // Exposed conduit along the ceiling, like the old service wing.
            Box("Cano do serviço", parent, new Vector3(turn * w * .30f, h - .24f, straight * .5f),
                new Vector3(.075f, .075f, straight - .5f), metal, false);
            Box("Cano do serviço", parent, new Vector3(-turn * w * .30f, h - .34f, straight * .5f),
                new Vector3(.055f, .055f, straight - .5f), metal, false);
            Box("Cano da curva", parent,
                new Vector3(turn * (w * .5f + turnLength * .5f), h - .28f, length - w * .30f),
                new Vector3(turnLength - .5f, .07f, .07f), metal, false);

            // Cool tubes and a thin line guide the L without any lettering.
            Box("Neon do serviço", parent, new Vector3(oppositeX + turn * .12f, 2.25f, straight * .5f),
                new Vector3(.035f, .035f, straight - .3f), neonCool, false);
            Box("Neon do serviço", parent,
                new Vector3(turn * (w * .5f + turnLength * .5f), 2.25f, length - w * .5f + .12f),
                new Vector3(turnLength - .3f, .035f, .035f), neonCool, false);
            Box("Neon de piso do serviço", parent, new Vector3(0f, .04f, straight * .5f),
                new Vector3(.035f, .02f, straight - .3f), neonRed, false);
            Box("Neon de piso da curva", parent,
                new Vector3(turn * (w * .5f + turnLength * .5f), .04f, length),
                new Vector3(turnLength - .3f, .02f, .035f), neonRed, false);

            // Recessed service fixtures: a cool tube and a small breaker panel.
            int lights = Mathf.Max(2, Mathf.CeilToInt(length / 3.5f));
            for (int i = 0; i < lights; i++)
            {
                float z = (i + .5f) * straight / lights;
                Box("Luminária do serviço", parent, new Vector3(0f, h - .035f, z),
                    new Vector3(1.3f, .06f, .32f), neonCool, false);
                Point("Luz do serviço", parent, new Vector3(0f, h - .40f, z),
                    new Color(.70f, .84f, .95f), .85f, 6f);
            }
            Box("Quadro de energia", parent,
                new Vector3(oppositeX + turn * .15f, 1.55f, length * .62f),
                new Vector3(.10f, .80f, .52f), metal, false);
            Box("Caixa elétrica", parent,
                new Vector3(oppositeX + turn * .15f, 1.55f, length * .34f),
                new Vector3(.12f, .42f, .34f), metal, false);

            BuildCinema(parent, variant, turn, nearX, farX, cinemaCenterX, length,
                cinemaWidth, cinemaDepth, cinemaHeight, w, h);

            // The corridor door is the only way in and out of the cinema room.
            // The player arrives just inside it; turning around leaves through
            // the same leaf, so no second exit panel exists.
            BuildEntryDoor(parent, w, h);
        }

        private void BuildCinema(Transform parent, Variant variant, float turn, float nearX, float farX,
            float centerX, float z, float width, float depth, float height, float corridorWidth,
            float corridorHeight)
        {
            float nearSide = z - depth * .5f;
            float farSide = z + depth * .5f;

            Box("Piso do cinema", parent, new Vector3(centerX, -.12f, z),
                new Vector3(width, .24f, depth), floor);
            Box("Forro do cinema", parent, new Vector3(centerX, height + .10f, z),
                new Vector3(width + .40f, .20f, depth), ceiling);

            // Near wall around the entrance opening.
            float opening = corridorWidth;
            foreach (float segment in new[] { nearSide, z + opening * .5f })
            {
                float start = segment;
                float end = segment < z ? z - opening * .5f : farSide;
                if (end - start > .05f)
                    Box("Parede do cinema", parent,
                        new Vector3(nearX, height * .5f, (start + end) * .5f),
                        new Vector3(.22f, height, end - start), wall);
            }
            Box("Verga do cinema", parent,
                new Vector3(nearX, (corridorHeight + height) * .5f, z),
                new Vector3(.22f, height - corridorHeight, opening), wall);
            foreach (float side in new[] { nearSide, farSide })
                Box("Lateral do cinema", parent, new Vector3(centerX, height * .5f, side),
                    new Vector3(width, height, .22f), wall);

            // The wall opposite the entrance is split around the anomalous slit.
            // The plug fills that opening in normal rooms; anomalous rooms hide
            // it, leaving a real gap wide enough for the player capsule.
            float slitWidth = Mathf.Clamp(settings.cinemaSlitWidth, .8f, depth * .6f);
            float slitHeight = Mathf.Clamp(settings.cinemaSlitHeight, 1.8f, height - .5f);
            float gapMin = z - slitWidth * .5f;
            float gapMax = z + slitWidth * .5f;
            if (gapMin - nearSide > .05f)
                Box("Fundo do cinema", parent,
                    new Vector3(farX, height * .5f, (nearSide + gapMin) * .5f),
                    new Vector3(.22f, height, gapMin - nearSide), wall);
            if (farSide - gapMax > .05f)
                Box("Fundo do cinema", parent,
                    new Vector3(farX, height * .5f, (gapMax + farSide) * .5f),
                    new Vector3(.22f, height, farSide - gapMax), wall);
            if (height - slitHeight > .05f)
                Box("Verga do fundo do cinema", parent,
                    new Vector3(farX, (slitHeight + height) * .5f, z),
                    new Vector3(.22f, height - slitHeight, slitWidth), wall);

            // Screen: large enough to cover the opening, so the slit is invisible
            // from a distance. It has no collider in either state.
            float screenWidth = Mathf.Max(depth * .62f, slitWidth + 2.4f);
            float screenHeight = Mathf.Max(height * .74f, slitHeight + .6f);
            float screenCenterY = screenHeight * .5f + .04f;
            var screenMaterial = new Material(cinemaShader) { name = "Cinema screen" };
            screenMaterial.SetTexture("_MainTex", securityFeeds != null && securityFeeds.Length > 0
                ? securityFeeds[0] : white);
            screenMaterial.SetColor("_Tint", new Color(.86f, .91f, .82f));
            screenMaterial.SetFloat("_Brightness", 1.75f);
            screenMaterial.SetFloat("_Glitch", 0f);
            screenMaterial.SetFloat("_GlitchIntensity", 0f);
            screenMaterial.SetFloat("_PixelSize", 2.2f);
            screenMaterial.SetFloat("_Noise", .035f);
            screenMaterial.SetFloat("_Scanline", .14f);
            screenMaterial.SetFloat("_Vignette", .40f);
            screenMaterial.SetFloat("_CrackGlow", .35f);
            screenMaterial.SetFloat("_CrackReveal", 0f);
            screenMaterial.SetVector("_CrackCenter", new Vector4(.5f, .5f, 0f, 0f));
            screenMaterial.SetFloat("_Cull", 0f);
            owned.Add(screenMaterial);

            var screenGo = Box("Tela do cinema", parent,
                new Vector3(farX - turn * .12f, screenCenterY, z),
                new Vector3(.05f, screenHeight, screenWidth), screenMaterial, false);
            var cinemaScreen = screenGo.AddComponent<ShoppingCinemaScreen>();
            cinemaScreen.Initialize(null, settings, screenMaterial, securityFeeds);

            // Neon frame around the larger screen.
            foreach (float side in new[] { -1f, 1f })
                Box("Moldura da tela", parent,
                    new Vector3(farX - turn * .20f, screenCenterY, z + side * (screenWidth * .5f + .05f)),
                    new Vector3(.04f, screenHeight + .16f, .05f), neonRed, false);
            Box("Moldura da tela", parent,
                new Vector3(farX - turn * .20f, screenCenterY + screenHeight * .5f + .06f, z),
                new Vector3(.04f, .05f, screenWidth + .16f), neonRed, false);
            Box("Moldura da tela", parent,
                new Vector3(farX - turn * .20f, screenCenterY - screenHeight * .5f - .06f, z),
                new Vector3(.04f, .05f, screenWidth + .16f), neonRed, false);

            // Removable plug: solid in normal rooms, hidden in anomalous ones.
            var plug = Box("Bloqueio do cinema", parent,
                new Vector3(farX, slitHeight * .5f, z),
                new Vector3(.28f, slitHeight + .05f, slitWidth + .05f), wall);

            // Placeholder seating: four rows of red seats with a centre aisle.
            float seatStart = nearX + turn * 2.4f;
            for (int row = 0; row < 4; row++)
            {
                float x = seatStart + turn * row * 1.55f;
                foreach (float offset in new[] { -4.2f, -2.85f, -1.5f, 1.5f, 2.85f, 4.2f })
                {
                    float seatZ = z + offset;
                    Box("Poltrona do cinema", parent, new Vector3(x, .46f, seatZ),
                        new Vector3(.56f, .50f, .55f), seat);
                    Box("Encosto da poltrona", parent, new Vector3(x - turn * .22f, .78f, seatZ),
                        new Vector3(.18f, .78f, .55f), seat);
                }
            }
            // Aisle carpet.
            Box("Corredor do cinema", parent,
                new Vector3(centerX + turn * depth * .18f, .02f, z),
                new Vector3(width * .62f, .03f, 1.45f), curtain, false);
            // Crimson curtains framing the side walls.
            foreach (float side in new[] { nearSide + .16f, farSide - .16f })
            {
                Box("Cortina do cinema", parent, new Vector3(centerX, height * .48f, side),
                    new Vector3(width - .5f, height * .86f, .06f), curtain, false);
                Box("Neon da cortina", parent, new Vector3(centerX, height * .90f, side),
                    new Vector3(width - .7f, .04f, .05f), neonRed, false);
            }
            // The house darkened for the screening: only the screen glow remains.
            Point("Luz do cinema", parent, new Vector3(centerX, height - .55f, z),
                new Color(1f, .58f, .46f), 0f, 12f);
            Point("Luz da tela", parent, new Vector3(farX - turn * 1.2f, 1.4f, z),
                new Color(.62f, .70f, .66f), .25f, 8f);

            // The transition corridor starts behind the screen.
            var transition = BuildTransition(parent, turn, farX, z);

            // Trigger area in the slit opening (also backed by the room's own
            // position test, because CharacterController trigger callbacks are
            // not guaranteed on every platform).
            var slitGo = new GameObject("Gatilho da fresta");
            slitGo.transform.SetParent(parent, false);
            slitGo.transform.localPosition = new Vector3(farX + turn * .30f, slitHeight * .5f, z);
            var slitCollider = slitGo.AddComponent<BoxCollider>();
            slitCollider.size = new Vector3(.85f, slitHeight, slitWidth);
            slitCollider.isTrigger = true;
            slitGo.SetActive(false);

            var room = parent.gameObject.AddComponent<ShoppingCinemaRoom>();
            room.Initialize(settings, cinemaScreen, transition, plug, slitGo,
                new Vector3(farX, slitHeight * .5f, z), new Vector3(turn, 0f, 0f));
            slitGo.AddComponent<ShoppingCinemaSlit>().Initialize(room);
            variant.room = room;
            variant.transition = transition;
        }

        private ShoppingCinemaTransition BuildTransition(Transform parent, float turn, float farX,
            float z)
        {
            float length = settings.cinemaTransitionLength;
            float halfWidth = Mathf.Max(1.2f, settings.cinemaTransitionWidth * .5f);
            float height = Mathf.Max(2.4f, settings.cinemaTransitionHeight);
            float startX = farX + turn * .10f;
            float endX = farX + turn * length;
            float centerX = (startX + endX) * .5f;

            Box("Piso do corredor de transição", parent,
                new Vector3(centerX, -.12f, z),
                new Vector3(length + .2f, .24f, halfWidth * 2f + .4f), floor);
            Box("Forro do corredor de transição", parent,
                new Vector3(centerX, height + .10f, z),
                new Vector3(length + .2f, .20f, halfWidth * 2f + .4f), ceiling);
            foreach (float side in new[] { -1f, 1f })
                Box("Lateral do corredor de transição", parent,
                    new Vector3(centerX, height * .5f, z + side * (halfWidth + .06f)),
                    new Vector3(length + .1f, height, .22f), wall);

            // Gate opening at the far end.
            float gateWidth = halfWidth * 1.55f;
            float gateHeight = height * .84f;
            if (halfWidth * 2f - gateWidth > .05f)
            {
                float sideWidth = (halfWidth * 2f - gateWidth) * .5f;
                foreach (float side in new[] { -1f, 1f })
                    Box("Fundo do corredor de transição", parent,
                        new Vector3(endX, height * .5f,
                            z + side * (gateWidth * .5f + sideWidth * .5f)),
                        new Vector3(.22f, height, sideWidth), wall);
            }
            Box("Verga do corredor de transição", parent,
                new Vector3(endX, (gateHeight + height) * .5f, z),
                new Vector3(.22f, height - gateHeight, gateWidth), wall);
            if (gateHeight > .05f)
                Box("Peitoril do corredor de transição", parent,
                    new Vector3(endX, gateHeight * .5f - .01f, z),
                    new Vector3(.22f, .02f, gateWidth), wall);

            // Preload gate: a clean countryside still under glitchy static. The
            // transition script turns it clear as the next scene approaches ready.
            var gateMaterial = new Material(cinemaShader) { name = "Cinema gate" };
            gateMaterial.SetTexture("_MainTex", destinationPreview != null ? destinationPreview : white);
            gateMaterial.SetColor("_Tint", new Color(.72f, .76f, .68f));
            gateMaterial.SetFloat("_Brightness", .85f);
            gateMaterial.SetFloat("_Glitch", 1f);
            gateMaterial.SetFloat("_GlitchIntensity", .9f);
            gateMaterial.SetFloat("_PixelSize", 2.6f);
            gateMaterial.SetFloat("_Noise", .08f);
            gateMaterial.SetFloat("_Scanline", .14f);
            gateMaterial.SetFloat("_Vignette", .30f);
            gateMaterial.SetFloat("_CrackReveal", 0f);
            gateMaterial.SetVector("_CrackCenter", new Vector4(.5f, .5f, 0f, 0f));
            gateMaterial.SetFloat("_Cull", 0f);
            owned.Add(gateMaterial);
            Box("Portal da próxima fase", parent,
                new Vector3(endX - turn * .02f, gateHeight * .5f, z),
                new Vector3(.05f, gateHeight, gateWidth), gateMaterial, false);

            foreach (float side in new[] { -1f, 1f })
                Box("Moldura do portal", parent,
                    new Vector3(endX - turn * .10f, gateHeight * .5f,
                        z + side * (gateWidth * .5f + .06f)),
                    new Vector3(.05f, gateHeight + .18f, .06f), neonAmber, false);
            Box("Moldura do portal", parent,
                new Vector3(endX - turn * .10f, gateHeight + .08f, z),
                new Vector3(.05f, .06f, gateWidth + .18f), neonAmber, false);

            // Light strips pull the eye to the gate.
            foreach (float side in new[] { -1f, 1f })
                Box("Neon do corredor de transição", parent,
                    new Vector3(centerX, height - .16f, z + side * (halfWidth - .06f)),
                    new Vector3(length - .3f, .035f, .035f), neonAmber, false);
            Box("Neon de piso do corredor de transição", parent,
                new Vector3(centerX, .05f, z),
                new Vector3(length - .3f, .02f, .035f), neonRed, false);
            int lamps = Mathf.Max(2, Mathf.CeilToInt(length / 4f));
            for (int i = 0; i < lamps; i++)
            {
                float x = startX + turn * (i + .5f) * length / lamps;
                Point("Luz do corredor de transição", parent,
                    new Vector3(x, height - .30f, z), new Color(1f, .74f, .52f), .7f, 6f);
            }

            var transition = parent.gameObject.AddComponent<ShoppingCinemaTransition>();
            float exitX = endX - turn * .45f;
            transition.Initialize(settings, gateMaterial,
                new Vector3(exitX, height * .5f, z), new Vector3(turn, 0f, 0f));

            var trigger = new GameObject("Gatilho da próxima fase");
            trigger.transform.SetParent(parent, false);
            trigger.transform.localPosition = new Vector3(exitX, height * .5f, z);
            var collider = trigger.AddComponent<BoxCollider>();
            collider.size = new Vector3(.9f, height, halfWidth * 2f);
            collider.isTrigger = true;
            trigger.AddComponent<ShoppingCinemaExitTrigger>().Initialize(transition);
            return transition;
        }

        // One full-height steel leaf closes the L at the point where the player
        // arrives from the corridor. It is both the entrance and the exit: red
        // neon frame, an amber marker and a pool of red light on the threshold
        // make it obvious when the player turns back.
        private void BuildEntryDoor(Transform parent, float width, float height)
        {
            // Close the open south end so the door reads as a real wall.
            Box("Fundo da entrada do serviço", parent, new Vector3(0f, height * .5f, -.11f),
                new Vector3(width, height, .22f), serviceWall);

            var leaf = Box("Saída do backstage", parent, new Vector3(0f, 1.05f, .03f),
                new Vector3(1.55f, 2.10f, .10f), metal);
            if (leaf == null) return;

            foreach (float side in new[] { -1f, 1f })
                Box("Moldura da saída", parent, new Vector3(side * .86f, 1.08f, .10f),
                    new Vector3(.06f, 2.24f, .06f), neonRed, false);
            Box("Moldura da saída", parent, new Vector3(0f, 2.17f, .10f),
                new Vector3(1.78f, .06f, .06f), neonRed, false);
            Box("Marcador da saída", parent, new Vector3(0f, 1.92f, .13f),
                new Vector3(.46f, .22f, .04f), neonAmber, false);
            Box("Luz da saída", parent, new Vector3(0f, .025f, .46f),
                new Vector3(1.80f, .03f, .55f), neonRed, false);

            var exit = leaf.AddComponent<ShoppingBackstageExit>();
            exit.Initialize(this, parent.TransformDirection(Vector3.forward));
            exits.Add(exit);
        }

        // -------------------------------------------------------------- helpers

        private Material Surface(string name, Color color, float gloss = .05f,
            Color emission = default, float emissionStrength = 0f, string texture = null,
            float textureScale = 1f)
        {
            if (materials.TryGetValue(name, out var cached)) return cached;
            var material = new Material(surfaceShader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetTexture("_MainTex", texture == null ? white : Texture(texture));
            // Triplanar sampling keeps the procedural grime/concrete readable
            // on every box without hand-authored UVs.
            material.SetFloat("_UVMode", texture == null ? 0f : 4f);
            material.SetFloat("_TextureScale", texture == null ? 1f : textureScale);
            material.SetFloat("_Gloss", gloss);
            material.SetFloat("_Cull", 2f);
            material.SetColor("_AmbientColor", new Color(.22f, .18f, .21f, 1f));
            if (emission.a > 0f)
            {
                material.SetColor("_EmissionColor", emission);
                material.SetFloat("_EmissionStrength", emissionStrength);
            }
            owned.Add(material);
            materials.Add(name, material);
            return material;
        }

        private Texture2D Texture(string kind)
        {
            if (textures.TryGetValue(kind, out var cached)) return cached;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false)
            {
                name = "Backstage / " + kind,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = Pixel(kind, x, y);
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            owned.Add(texture);
            textures.Add(kind, texture);
            return texture;
        }

        private static float Hash01(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177;
                return (h & 0xffffff) / 16777215f;
            }
        }

        private static Color Pixel(string kind, int x, int y)
        {
            float noise = Mathf.PerlinNoise(x * .17f + 5, y * .17f + 9);
            float grain = Hash01(x, y);
            switch (kind)
            {
                case "concrete":
                {
                    float v = .48f + noise * .14f;
                    bool crack = Mathf.Abs(Mathf.PerlinNoise(x * .09f + 3, y * .04f) - .5f) < .007f;
                    if (crack) v *= .62f;
                    return new Color(v, v * .98f, v * .93f);
                }
                case "grime":
                {
                    float v = .46f + noise * .12f;
                    float drip = Mathf.PerlinNoise(x * .35f, y * .015f);
                    if (drip > .62f) v *= .55f;
                    if (grain < .008f) v *= .7f;
                    return new Color(v, v * .97f, v * .88f);
                }
                default:
                    return Color.white;
            }
        }

        private Material Neon(string name, Color color, float intensity)
        {
            if (materials.TryGetValue("neon/" + name, out var cached)) return cached;
            var material = new Material(neonShader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Intensity", intensity);
            material.SetFloat("_Cull", 2f);
            owned.Add(material);
            materials.Add("neon/" + name, material);
            return material;
        }

        private GameObject Box(string name, Transform parent, Vector3 center, Vector3 size,
            Material material, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Discard(go.GetComponent<Collider>());
            return go;
        }

        private void Point(string name, Transform parent, Vector3 position, Color color,
            float intensity, float range)
        {
            var go = new GameObject(name, typeof(Light));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity * 4f;
            light.range = range;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
        }

        private static void Discard(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Object.Destroy(value);
            else Object.DestroyImmediate(value);
        }

        private void OnDestroy()
        {
            foreach (var resource in owned)
                if (resource != null)
                {
                    if (Application.isPlaying) Destroy(resource);
                    else DestroyImmediate(resource);
                }
            owned.Clear();
            materials.Clear();
            textures.Clear();
            Ready = false;
        }
    }
}
