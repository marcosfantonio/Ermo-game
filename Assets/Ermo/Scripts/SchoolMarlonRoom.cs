using UnityEngine;

namespace Ermo
{
    // Laboratório de jogos: sala especial que nasce quando o jogador digita
    // "marlon" na Escola. Tem o letreiro na parede e na porta, porta de
    // madeira, ar-condicionados, mesas em U com cadeiras de rodinha e
    // notebooks, e um humano de braços cruzados que acompanha o olhar.
    public sealed class SchoolMarlonRoom : MonoBehaviour
    {
        public const string HolderName = "Laboratório de jogos";
        public const string HumanResource = "Ermo/Human/humano@Idle_Pe";
        public const string HumanTexture = "Ermo/Human/texturas/textura_personagem_09_polo_loiro_oculos";
        public const string RoomLabel = "LABORATÓRIO DE JOGOS";
        public static SchoolMarlonRoom Current { get; private set; }

        public bool Entered { get; private set; }

        static Material boardMaterial, inkMaterial, humanMaterial;
        static Material tableMaterial, metalMaterial, chairMaterial, laptopMaterial;
        static Material screenMaterial, acWhiteMaterial, acDarkMaterial;
        static Material doorWoodMaterial, doorMetalMaterial;
        static Texture2D woodTexture;

        SchoolDoor styledDoor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            boardMaterial = inkMaterial = humanMaterial = null;
            tableMaterial = metalMaterial = chairMaterial = laptopMaterial = null;
            screenMaterial = acWhiteMaterial = acDarkMaterial = null;
            doorWoodMaterial = doorMetalMaterial = null;
            plantGreenMaterial = null;
            woodTexture = null;
        }

        public void Initialize(string seed)
        {
            var holder = new GameObject(HolderName);
            holder.transform.SetParent(transform, false);
            BuildSigns(holder.transform);
            BuildHuman(holder.transform);
            BuildAirConditioners(holder.transform);
            BuildLabFurniture(holder.transform);
            StyleDoor();
            var music = new GameObject("Música do laboratório");
            music.transform.SetParent(transform, false);
            var beat = music.AddComponent<SchoolMarlonBeat>();
            music.AddComponent<SchoolMarlonMusic>().Initialize();
            BuildPartyLights(holder.transform, beat);
        }

        void OnEnable() => Current = this;
        void OnDisable() { if (Current == this) Current = null; }
        public void MarkEntered() => Entered = true;

        void Update()
        {
            if (styledDoor == null) StyleDoor();
        }

        // ---- Letreiros (dentro e fora da porta) ---------------------------

        void BuildSigns(Transform parent)
        {
            // Parede do fundo, acima da lousa.
            AddSign(parent, "Placa do laboratório",
                new Vector3(7.63f, 2.66f, -2f), new Vector3(.03f, .52f, 3.8f),
                new Vector3(7.60f, 2.66f, -2f), 3.4f);
            // Parede do corredor, acima da porta, virada para quem passa.
            AddSign(parent, "Placa externa do laboratório",
                new Vector3(-.515f, 2.47f, 0f), new Vector3(.03f, .42f, 2.3f),
                new Vector3(-.545f, 2.47f, 0f), 2.0f);
        }

        void AddSign(Transform parent, string name, Vector3 platePosition, Vector3 plateScale,
                     Vector3 labelPosition, float labelWidth)
        {
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.localPosition = platePosition;
            plate.transform.localRotation = Quaternion.identity;
            plate.transform.localScale = plateScale;
            var collider = plate.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = plate.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = Board();

            Mesh mesh = ArialSign.Build(RoomLabel, labelWidth);
            if (mesh == null) return;
            var label = new GameObject("Letreiro " + RoomLabel);
            label.transform.SetParent(parent, false);
            label.transform.localPosition = labelPosition;
            label.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            label.transform.localScale = Vector3.one;
            label.AddComponent<MeshFilter>().sharedMesh = mesh;
            var text = label.AddComponent<MeshRenderer>();
            text.sharedMaterial = Ink();
            text.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            text.receiveShadows = false;
        }

        // ---- Porta de madeira ---------------------------------------------

        void StyleDoor()
        {
            SchoolDoor best = null;
            float bestDistance = 16f;
            for (int i = 0; i < SchoolDoor.All.Count; i++)
            {
                var candidate = SchoolDoor.All[i];
                if (candidate == null) continue;
                float d = (candidate.LeafCenter - transform.position).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = candidate; }
            }
            if (best == null) return;
            styledDoor = best;
            foreach (var renderer in best.GetComponentsInChildren<Renderer>(true))
            {
                int slots = Mathf.Max(1, renderer.sharedMaterials.Length);
                var materials = new Material[slots];
                for (int i = 0; i < slots; i++)
                    materials[i] = i == 0 ? DoorWood() : DoorMetal();
                renderer.sharedMaterials = materials;
            }
        }

        // ---- Humano -------------------------------------------------------

        void BuildHuman(Transform parent)
        {
            var prefab = Resources.Load<GameObject>(HumanResource);
            if (prefab == null)
            {
                Debug.LogWarning("Escola: modelo humano ausente em Resources/Ermo/Human.");
                return;
            }
            var instance = Instantiate(prefab, parent, false);
            instance.name = "Humano de braços cruzados";
            instance.transform.localPosition = new Vector3(4.6f, 0f, -1.95f);
            instance.transform.localRotation = Quaternion.Euler(0f, -67f, 0f);
            // Mais alto e mais forte que os pedestres comuns do prólogo.
            instance.transform.localScale = new Vector3(1.28f, 1.20f, 1.28f);

            Material body = HumanMaterial();
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                int slots = Mathf.Max(1, renderer.sharedMaterials.Length);
                var assigned = new Material[slots];
                for (int i = 0; i < slots; i++) assigned[i] = body;
                renderer.sharedMaterials = assigned;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            foreach (var col in instance.GetComponentsInChildren<Collider>(true))
                if (col != null) Destroy(col);
            instance.AddComponent<SchoolMarlonHuman>().Initialize();
        }

        // ---- Iluminação de festa ------------------------------------------

        void BuildPartyLights(Transform parent, SchoolMarlonBeat beat)
        {
            var root = new GameObject("Iluminação de festa");
            root.transform.SetParent(parent, false);
            Color[] colors =
            {
                new Color(1f, .16f, .52f),
                new Color(.14f, .78f, 1f),
                new Color(.25f, 1f, .35f),
                new Color(.66f, .26f, 1f),
                new Color(1f, .76f, .15f),
                new Color(1f, .34f, .14f)
            };
            Vector3[] positions =
            {
                new Vector3(1.5f, 2.78f, -5.15f),
                new Vector3(1.5f, 2.78f, 1.15f),
                new Vector3(4.2f, 2.78f, -5.15f),
                new Vector3(4.2f, 2.78f, 1.15f),
                new Vector3(6.6f, 2.78f, -3.25f),
                new Vector3(6.6f, 2.78f, -.75f)
            };
            var lights = new Light[positions.Length];
            var bulbMaterials = new Material[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                var go = new GameObject("Luz de festa " + (i + 1));
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = positions[i];
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = colors[i];
                light.intensity = .6f;
                light.range = 6.5f;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                lights[i] = light;
                var bulb = Prim(PrimitiveType.Sphere, "Lâmpada colorida", go.transform,
                    Vector3.zero, Vector3.one * .14f, Unlit("Lâmpada festa " + (i + 1), colors[i]));
                var renderer = bulb.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bulbMaterials[i] = renderer.sharedMaterial;
                }
            }
            Light fluorescent = null;
            var fluorescentHolder = transform.Find("Fluorescente");
            if (fluorescentHolder != null) fluorescent = fluorescentHolder.GetComponent<Light>();
            root.AddComponent<SchoolMarlonPartyLights>().Initialize(beat, lights, bulbMaterials, colors,
                fluorescent);
        }

        // ---- Ar-condicionados ---------------------------------------------

        void BuildAirConditioners(Transform parent)
        {
            BuildAirConditioner(parent, new Vector3(4f, 2.48f, -5.63f), 0f);
            BuildAirConditioner(parent, new Vector3(4f, 2.48f, 1.63f), 180f);
        }

        void BuildAirConditioner(Transform parent, Vector3 localPosition, float yaw)
        {
            var root = new GameObject("Ar-condicionado");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Prim(PrimitiveType.Cube, "Corpo", root.transform,
                Vector3.zero, new Vector3(1.15f, .30f, .22f), acWhiteMaterial ?? WhitePaint());
            Prim(PrimitiveType.Cube, "Bocal", root.transform,
                new Vector3(0f, -.095f, .115f), new Vector3(.94f, .065f, .014f), acDarkMaterial ?? Black());
            Prim(PrimitiveType.Cube, "Aleta", root.transform,
                new Vector3(0f, -.125f, .12f), new Vector3(.94f, .012f, .018f), acDarkMaterial ?? Black());
            Prim(PrimitiveType.Cube, "Luz", root.transform,
                new Vector3(.46f, .03f, .116f), new Vector3(.025f, .018f, .01f), PlantGreen());
        }

        // ---- Mesas brancas conectadas em U, cadeiras e notebooks ----------

        void BuildLabFurniture(Transform parent)
        {
            var lab = new GameObject("Móveis do laboratório");
            lab.transform.SetParent(parent, false);

            const float depth = .75f;
            // Parede do fundo (x = 7,75): 5 mesas encostadas e ligadas.
            float backX = 7.75f - depth * .5f;
            for (int i = 0; i < 5; i++)
            {
                float z = -5.75f + (i + .5f) * 1.5f;
                bool corner = i == 0 || i == 4;
                BuildTableSet(lab.transform, new Vector3(backX, 0f, z),
                    new Vector3(depth, .06f, 1.5f),
                    new Vector3(-depth * .5f - .45f, 0f, 0f),
                    -90f, !corner);
            }
            // Paredes laterais: 4 mesas encostadas em cada uma, emendadas
            // nas mesas do fundo.
            const float sideStart = 2.75f;
            const float sideLength = 7.0f - sideStart;
            const float sideWidth = sideLength / 4f;
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? -5.75f + depth * .5f : 1.75f - depth * .5f;
                float chairZ = side == 0 ? 1f : -1f;
                for (int i = 0; i < 4; i++)
                {
                    float x = sideStart + (i + .5f) * sideWidth;
                    BuildTableSet(lab.transform, new Vector3(x, 0f, z),
                        new Vector3(sideWidth, .06f, depth),
                        new Vector3(0f, 0f, chairZ * (depth * .5f + .45f)),
                        side == 0 ? 0f : 180f, true);
                }
            }
        }

        void BuildTableSet(Transform parent, Vector3 position, Vector3 tableSize,
                           Vector3 chairOffset, float laptopYaw, bool hasChair)
        {
            var root = new GameObject("Mesa branca");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            root.transform.localRotation = Quaternion.identity;
            BuildTable(root.transform, tableSize.x, tableSize.z);
            if (hasChair)
            {
                float chairYaw = Mathf.Atan2(-chairOffset.x, -chairOffset.z) * Mathf.Rad2Deg;
                BuildChair(root.transform, chairOffset, chairYaw);
            }
            BuildNotebook(root.transform, laptopYaw);
        }

        void BuildTable(Transform parent, float sizeX, float sizeZ)
        {
            const float topY = .74f;
            Material white = WhiteTable();
            Prim(PrimitiveType.Cube, "Tampo branco", parent,
                new Vector3(0f, topY, 0f), new Vector3(sizeX, .06f, sizeZ),
                white, keepCollider: true);
            float lx = Mathf.Max(.12f, sizeX * .5f - .12f);
            float lz = Mathf.Max(.12f, sizeZ * .5f - .12f);
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                Prim(PrimitiveType.Cube, "Pé", parent,
                    new Vector3(sx * lx, .36f, sz * lz), new Vector3(.07f, .72f, .07f),
                    white);
        }

        void BuildChair(Transform parent, Vector3 offset, float yaw)
        {
            var root = new GameObject("Cadeira de rodinha");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = offset;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Material plastic = ChairPlastic();
            Material metal = DarkPaint();
            // Assento e encosto.
            Prim(PrimitiveType.Cube, "Assento", root.transform,
                new Vector3(0f, .47f, 0f), new Vector3(.46f, .07f, .46f), plastic);
            Prim(PrimitiveType.Cube, "Encosto", root.transform,
                new Vector3(0f, .82f, -.23f), new Vector3(.44f, .40f, .07f), plastic,
                Quaternion.Euler(-8f, 0f, 0f));
            // Haste central e base em estrela com rodinhas.
            Prim(PrimitiveType.Cylinder, "Haste", root.transform,
                new Vector3(0f, .25f, 0f), new Vector3(.06f, .21f, .06f), metal);
            Prim(PrimitiveType.Cylinder, "Base", root.transform,
                new Vector3(0f, .07f, 0f), new Vector3(.16f, .03f, .16f), metal);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 72f;
                Quaternion rot = Quaternion.Euler(0f, angle, 0f);
                Vector3 dir = rot * Vector3.forward;
                Prim(PrimitiveType.Cube, "Braço da base", root.transform,
                    dir * .18f + Vector3.up * .065f, new Vector3(.045f, .045f, .32f), metal, rot);
                Prim(PrimitiveType.Sphere, "Rodinha", root.transform,
                    dir * .31f + Vector3.up * .035f, Vector3.one * .075f, metal);
            }
        }

        void BuildNotebook(Transform parent, float yaw)
        {
            var root = new GameObject("Notebook");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, .77f, 0f);
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Material body = LaptopBody();
            Prim(PrimitiveType.Cube, "Base", root.transform,
                new Vector3(0f, .015f, 0f), new Vector3(.36f, .022f, .25f), body);
            Prim(PrimitiveType.Cube, "Teclado", root.transform,
                new Vector3(0f, .027f, .015f), new Vector3(.31f, .004f, .14f), DarkPaint());
            var screen = new GameObject("Tampa");
            screen.transform.SetParent(root.transform, false);
            screen.transform.localPosition = new Vector3(0f, .025f, -.115f);
            screen.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            Prim(PrimitiveType.Cube, "Tela — moldura", screen.transform,
                new Vector3(0f, .105f, 0f), new Vector3(.34f, .21f, .015f), body);
            Prim(PrimitiveType.Cube, "Tela", screen.transform,
                new Vector3(0f, .105f, .011f), new Vector3(.30f, .17f, .004f),
                Screen());
        }

        // ---- Materiais ----------------------------------------------------

        static GameObject Prim(PrimitiveType type, string name, Transform parent,
                               Vector3 localPosition, Vector3 localScale, Material material,
                               Quaternion? localRotation = null, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation ?? Quaternion.identity;
            go.transform.localScale = localScale;
            if (!keepCollider)
            {
                var collider = go.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
            }
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return go;
        }

        static Shader LitShader()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return shader;
        }

        static Shader UnlitShader()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = LitShader();
            return shader;
        }

        static Material Lit(string name, Color color, float smoothness = .15f, float metallic = 0f)
        {
            var material = new Material(LitShader()) { name = name, hideFlags = HideFlags.DontSave };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            return material;
        }

        static Material Unlit(string name, Color color)
        {
            var material = new Material(UnlitShader()) { name = name, hideFlags = HideFlags.DontSave };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }

        static Material Board()
        {
            if (boardMaterial != null) return boardMaterial;
            boardMaterial = Lit("Placa laboratório", new Color(.10f, .16f, .13f), .1f);
            return boardMaterial;
        }

        static Material Ink()
        {
            if (inkMaterial != null) return inkMaterial;
            var paint = new Material(LitShader()) { hideFlags = HideFlags.DontSave };
            var color = new Color(.94f, .92f, .82f);
            if (paint.HasProperty("_BaseColor")) paint.SetColor("_BaseColor", color);
            if (paint.HasProperty("_Color")) paint.SetColor("_Color", color);
            inkMaterial = ArialSign.Ink(paint);
            Destroy(paint);
            return inkMaterial;
        }

        static Material WhiteTable() => tableMaterial != null ? tableMaterial :
            tableMaterial = Lit("Mesa branca", new Color(.89f, .90f, .89f), .32f);
        static Material DarkPaint() => metalMaterial != null ? metalMaterial :
            metalMaterial = Lit("Metal escuro", new Color(.12f, .13f, .15f), .35f, .3f);
        static Material ChairPlastic() => chairMaterial != null ? chairMaterial :
            chairMaterial = Lit("Cadeira azul", new Color(.10f, .18f, .30f), .30f);
        static Material LaptopBody() => laptopMaterial != null ? laptopMaterial :
            laptopMaterial = Lit("Notebook corpo", new Color(.16f, .17f, .19f), .45f, .15f);
        static Material Screen() => screenMaterial != null ? screenMaterial :
            screenMaterial = Unlit("Notebook tela", new Color(.34f, .68f, .82f));
        static Material AcWhite() => acWhiteMaterial != null ? acWhiteMaterial :
            acWhiteMaterial = Lit("Ar-condicionado branco", new Color(.86f, .87f, .86f), .32f);
        static Material AcDark() => acDarkMaterial != null ? acDarkMaterial :
            acDarkMaterial = Lit("Ar-condicionado bocal", new Color(.06f, .07f, .08f), .12f);
        static Material WhitePaint() => AcWhite();
        static Material Black() => AcDark();
        static Material PlantGreen() => plantGreenMaterial != null ? plantGreenMaterial :
            plantGreenMaterial = Unlit("Led verde", new Color(.25f, .85f, .35f));
        static Material plantGreenMaterial;

        static Material DoorWood()
        {
            if (doorWoodMaterial != null) return doorWoodMaterial;
            doorWoodMaterial = Lit("Porta de madeira", Color.white, .16f);
            var texture = WoodTexture();
            if (texture != null)
            {
                if (doorWoodMaterial.HasProperty("_BaseMap")) doorWoodMaterial.SetTexture("_BaseMap", texture);
                doorWoodMaterial.mainTexture = texture;
            }
            return doorWoodMaterial;
        }

        static Material DoorMetal() => doorMetalMaterial != null ? doorMetalMaterial :
            doorMetalMaterial = Lit("Maçaneta da porta", new Color(.55f, .45f, .22f), .55f, .65f);

        static Texture2D WoodTexture()
        {
            if (woodTexture != null) return woodTexture;
            const int size = 32;
            woodTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Madeira da porta do laboratório",
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float grain = Mathf.Sin((x * .55f + Mathf.Sin(y * .73f) * 1.4f)) * .06f +
                              Mathf.Sin(y * 1.9f + x * .21f) * .025f;
                float plank = (x % 8 == 0 || x % 8 == 7) ? -.09f : 0f;
                float v = Mathf.Clamp01(.60f + grain + plank);
                pixels[y * size + x] = new Color(v * .92f, v * .66f, v * .40f, 1f);
            }
            woodTexture.SetPixels(pixels);
            woodTexture.Apply();
            return woodTexture;
        }

        static Material HumanMaterial()
        {
            if (humanMaterial != null) return humanMaterial;
            var texture = Resources.Load<Texture2D>(HumanTexture);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
            }
            humanMaterial = new Material(LitShader())
            {
                name = "Pessoa — blusa preta, loiro, óculos",
                hideFlags = HideFlags.DontSave
            };
            if (humanMaterial.HasProperty("_BaseColor")) humanMaterial.SetColor("_BaseColor", Color.white);
            if (humanMaterial.HasProperty("_Color")) humanMaterial.SetColor("_Color", Color.white);
            if (texture != null)
            {
                if (humanMaterial.HasProperty("_BaseMap")) humanMaterial.SetTexture("_BaseMap", texture);
                humanMaterial.mainTexture = texture;
            }
            if (humanMaterial.HasProperty("_Smoothness")) humanMaterial.SetFloat("_Smoothness", .08f);
            if (humanMaterial.HasProperty("_Glossiness")) humanMaterial.SetFloat("_Glossiness", .08f);
            return humanMaterial;
        }
    }
}
