using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Rua deserta da cutscene final. É um corredor reto de três trechos iguais
    // de 110 m: casas baixas à esquerda, muro alto com vegetação à direita,
    // paralelepípedos e postes amarelos separados por breu. Uma lâmpada
    // mais alaranjada perto do início repete a mancha quente da referência.
    public sealed class FinalStreetWorld : MonoBehaviour
    {
        public const float PassLength = 110f;
        public const int PassCount = 3;
        public const float TotalLength = PassLength * PassCount;

        public Vector3 Spawn => new Vector3(.35f, .08f, 1.2f);
        public float SpawnYaw => 0f;
        public float EndZ => TotalLength;

        private Transform street;
        private readonly List<Vector3> lamps = new List<Vector3>();
        private readonly List<Transform> glows = new List<Transform>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();

        private Material cobble, sidewalk, wallWhite, wallWarm, wallGrey, wallBlue, roof, concrete;
        private Material doorWood, windowDark, poleMetal, wood, leaf, trunk, lampCool, lampWarm;
        private Material glowCool, glowWarm;

        public void Build(string seed = null)
        {
            transform.position = Vector3.zero;
            street = new GameObject("Rua deserta").transform;
            street.SetParent(transform, false);

            BuildMaterials();
            BuildGround();
            BuildHouses(seed);
            BuildRightWall();
            BuildLamps();
            BuildTrestle();
            Physics.SyncTransforms();
        }

        public void SetVisible(bool visible)
        {
            if (street != null) street.gameObject.SetActive(visible);
        }

        public Vector3 NearestLamp(Vector3 position)
        {
            Vector3 best = position + Vector3.forward * 10f;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < lamps.Count; i++)
            {
                float dx = lamps[i].x - position.x;
                float dz = lamps[i].z - position.z;
                float distance = dx * dx + dz * dz;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = lamps[i];
            }
            return best;
        }

        private void Update()
        {
            Camera view = Camera.main;
            if (view == null || glows.Count == 0) return;
            Quaternion facing = view.transform.rotation;
            for (int i = 0; i < glows.Count; i++)
                if (glows[i] != null && glows[i].gameObject.activeInHierarchy)
                    glows[i].rotation = facing;
        }

        // ---------------- ground and limits ----------------

        private void BuildGround()
        {
            const float start = -10f;
            float length = TotalLength + 28f;
            float center = start + length * .5f;

            var road = Box("Paralelepípedos", street, new Vector3(0f, -.08f, center),
                new Vector3(7.4f, .16f, length), cobble, true, false);
            Box("Calçada esquerda", street, new Vector3(-4.475f, -.02f, center),
                new Vector3(1.55f, .28f, length), sidewalk, true, false);
            Box("Calçada direita", street, new Vector3(4.3f, -.02f, center),
                new Vector3(1.2f, .28f, length), sidewalk, true, false);

            Barrier("Limite esquerdo", new Vector3(-5.15f, 2f, center), new Vector3(.2f, 4f, length));
            Barrier("Limite direito", new Vector3(4.78f, 2f, center), new Vector3(.2f, 4f, length));
            Barrier("Limite inicial", new Vector3(0f, 2f, -3.5f), new Vector3(12f, 4f, .2f));
            Barrier("Fim da rua", new Vector3(0f, 2f, TotalLength + 2.5f), new Vector3(12f, 4f, .2f));
        }

        // ---------------- left side: low houses ----------------

        private void BuildHouses(string seed)
        {
            int rngSeed = string.IsNullOrWhiteSpace(seed)
                ? 9143 : unchecked((int)WorldHash.Of(seed));
            var rng = new System.Random(rngSeed);
            float cursor = -10f;
            int index = 0;
            Material[] palette = { wallWhite, wallWhite, wallWarm, wallGrey, wallBlue };
            while (cursor < TotalLength + 14f)
            {
                float width = 8.2f + Range(rng, 0f, 3.6f);
                float height = 2.65f + Range(rng, 0f, .95f);
                float depth = 5.4f + Range(rng, 0f, 1.1f);
                Material wall = palette[rng.Next(palette.Length)];
                int firstChild = street.childCount;
                BuildHouse(cursor + width * .5f, width, height, depth, wall, index, rng);
                AttachHouseLod(firstChild, new Vector3(-5.2f - depth * .5f, .12f + height * .5f, cursor + width * .5f),
                    wall, roof);
                cursor += width;
                index++;
            }
        }

        private void AttachHouseLod(int firstChild, Vector3 center, Material wall, Material roof)
        {
            if (!Application.isPlaying || street == null || street.childCount <= firstChild) return;
            var renderers = new List<Renderer>();
            for (int i = firstChild; i < street.childCount; i++)
                renderers.AddRange(street.GetChild(i).GetComponentsInChildren<Renderer>(true));
            if (renderers.Count == 0) return;
            var lodRoot = new GameObject("Casa — LOD").transform;
            lodRoot.SetParent(street, false);
            lodRoot.position = center;
            LodProxy.AttachHouse(lodRoot.gameObject, renderers.ToArray(), wall, roof, 100f);
        }

        private void BuildHouse(float centerZ, float width, float height, float depth, Material wall,
            int index, System.Random rng)
        {
            const float frontX = -5.2f;
            const float baseY = .12f;
            float xCenter = frontX - depth * .5f;

            Box("Casa", street, new Vector3(xCenter, baseY + height * .5f, centerZ),
                new Vector3(depth, height, width), wall, false, true);
            Box("Telhado", street, new Vector3(xCenter - .12f, baseY + height + .12f, centerZ),
                new Vector3(depth + .72f, .22f, width + .3f), roof, false, true);
            Box("Cornija", street, new Vector3(frontX + .03f, baseY + height - .16f, centerZ),
                new Vector3(.1f, .15f, width + .04f), concrete, false, false);
            Box("Rodapé", street, new Vector3(frontX + .025f, baseY + .19f, centerZ),
                new Vector3(.07f, .38f, width), concrete, false, false);

            float doorZ = centerZ + Range(rng, -width * .31f, width * .31f);
            Box("Porta", street, new Vector3(frontX + .045f, baseY + 1.05f, doorZ),
                new Vector3(.07f, 2.1f, .96f), doorWood, false, false);
            Box("Batente topo", street, new Vector3(frontX + .04f, baseY + 2.14f, doorZ),
                new Vector3(.07f, .09f, 1.14f), concrete, false, false);
            Box("Batente esquerdo", street, new Vector3(frontX + .04f, baseY + 1.06f, doorZ - .535f),
                new Vector3(.07f, 2.12f, .075f), concrete, false, false);
            Box("Batente direito", street, new Vector3(frontX + .04f, baseY + 1.06f, doorZ + .535f),
                new Vector3(.07f, 2.12f, .075f), concrete, false, false);
            Box("Degrau", street, new Vector3(frontX + .34f, baseY + .035f, doorZ),
                new Vector3(.58f, .07f, 1.3f), concrete, false, false);
            Box("Maçaneta", street, new Vector3(frontX + .095f, baseY + 1.0f, doorZ + .34f),
                new Vector3(.04f, .11f, .04f), poleMetal, false, false);

            int windows = 2 + (width > 9.6f ? 1 : 0);
            for (int i = 0; i < windows; i++)
            {
                float t = windows == 2 ? (i == 0 ? -.32f : .32f) : Mathf.Lerp(-.34f, .34f, i / (float)(windows - 1));
                float wz = centerZ + width * t + Range(rng, -.28f, .28f);
                if (Mathf.Abs(wz - doorZ) < 1.12f) wz += wz < doorZ ? -1.2f : 1.2f;
                if (Mathf.Abs(wz - centerZ) > width * .5f - .72f) continue;
                BuildWindow(frontX, baseY + 1.55f, wz, baseY);
            }

            // Pequeno toldo de alvenaria em algumas casas quebra a repetição.
            if (index % 3 == 1)
                Box("Toldo", street, new Vector3(frontX + .22f, baseY + 2.34f, doorZ),
                    new Vector3(.46f, .08f, 1.5f), concrete, false, false);
        }

        private void BuildWindow(float frontX, float y, float z, float baseY)
        {
            Box("Janela", street, new Vector3(frontX + .045f, y, z),
                new Vector3(.07f, 1.12f, .92f), windowDark, false, false);
            Box("Peitoril", street, new Vector3(frontX + .06f, y - .61f, z),
                new Vector3(.09f, .08f, 1.08f), concrete, false, false);
            Box("Caixa topo", street, new Vector3(frontX + .06f, y + .6f, z),
                new Vector3(.09f, .075f, 1.08f), concrete, false, false);
            Box("Caixa esq.", street, new Vector3(frontX + .06f, y, z - .5f),
                new Vector3(.09f, 1.14f, .07f), concrete, false, false);
            Box("Caixa dir.", street, new Vector3(frontX + .06f, y, z + .5f),
                new Vector3(.09f, 1.14f, .07f), concrete, false, false);
        }

        // ---------------- right side: tall wall and vegetation ----------------

        private void BuildRightWall()
        {
            int segment = 0;
            for (float z = -10f; z < TotalLength + 16f; z += 6f)
            {
                float height = 2.38f + (segment % 5) * .07f;
                Material wall = segment % 7 == 3 ? wallGrey : wallWhite;
                Box("Muro", street, new Vector3(4.98f, .12f + height * .5f, z + 3f),
                    new Vector3(.26f, height, 6.02f), wall, false, true);
                Box("Topo do muro", street, new Vector3(4.98f, .12f + height + .045f, z + 3f),
                    new Vector3(.4f, .09f, 6.03f), concrete, false, false);
                if (segment % 3 == 0)
                    Box("Pilastra", street, new Vector3(4.82f, .12f + height * .5f, z),
                        new Vector3(.16f, height + .08f, .26f), wallWhite, false, false);

                if (segment % 2 == 0)
                {
                    float x = 6.1f + (segment % 4) * .35f;
                    float mass = 2.9f + (segment % 3) * .45f;
                    Primitive(PrimitiveType.Sphere, "Vegetação", street,
                        new Vector3(x, 3.7f + (segment % 3) * .35f, z + 2.4f + (segment % 2) * 1.1f),
                        new Vector3(mass * 1.35f, mass, 4.2f), leaf);
                }
                if (segment % 5 == 2)
                {
                    Primitive(PrimitiveType.Sphere, "Vegetação alta", street,
                        new Vector3(7.4f, 5.1f, z + 4.2f), new Vector3(4.1f, 3.5f, 4.8f), leaf);
                }
                if (segment % 9 == 1)
                {
                    Cylinder("Tronco", street, new Vector3(6.5f, 2.2f, z + 3.5f), .14f, 4.2f, trunk);
                }
                segment++;
            }
        }

        // ---------------- lamps ----------------

        private void BuildLamps()
        {
            // Lâmpada quente antiga, à esquerda, perto de onde o jogador acorda.
            AddLamp(3.5f, false, true, 5.5f, 2.9f, 3.1f);

            int index = 0;
            for (float z = 13f; z <= TotalLength - 4f; z += 26f, index++)
                AddLamp(z, index % 2 == 0, false, 6.55f, 4.25f, 2.6f);
        }

        private void AddLamp(float z, bool rightSide, bool warm, float height, float glowSize, float lightRange)
        {
            float poleX = rightSide ? 4.42f : -4.42f;
            float headX = rightSide ? 2.98f : -2.98f;
            float baseY = .12f;
            float poleTop = baseY + height;
            Material bulb = warm ? lampWarm : lampCool;

            Cylinder("Poste", street, new Vector3(poleX, baseY + height * .5f, z), .065f, height, poleMetal);
            Box("Braço do poste", street, new Vector3((poleX + headX) * .5f, poleTop - .04f, z),
                new Vector3(Mathf.Abs(poleX - headX) + .24f, .065f, .065f), poleMetal, false, false);
            Box("Luminária", street, new Vector3(headX, poleTop - .14f, z),
                new Vector3(.52f, .13f, .25f), poleMetal, false, false);
            Vector3 bulbPosition = new Vector3(headX, poleTop - .23f, z);
            Box("Lâmpada", street, bulbPosition, new Vector3(.34f, .05f, .17f), bulb, false, false);

            var lightObject = new GameObject(warm ? "Luz quente" : "Luz fria");
            lightObject.transform.SetParent(street, false);
            lightObject.transform.position = new Vector3(headX, poleTop - .34f, z);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = warm ? new Color(1f, .61f, .29f) : new Color(1f, .82f, .45f);
            light.intensity = warm ? 1.45f : 2.15f;
            light.range = warm ? 18f : 26f;
            light.shadows = LightShadows.None;
            light.bounceIntensity = 0f;
            light.renderMode = LightRenderMode.Auto;

            lamps.Add(lightObject.transform.position);

            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glow.name = "Halo da lâmpada";
            glow.transform.SetParent(street, false);
            glow.transform.position = bulbPosition + Vector3.down * .06f;
            glow.transform.localScale = Vector3.one * glowSize;
            var renderer = glow.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = warm ? glowWarm : glowCool;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Destroy(glow.GetComponent<Collider>());
            glows.Add(glow.transform);
        }

        // ---------------- foreground detail ----------------

        private void BuildTrestle()
        {
            const float x = -4.32f;
            const float z = 10.4f;
            BuildAFrame(x, z - .72f, .12f, 1.16f, .34f);
            BuildAFrame(x, z + .72f, .12f, 1.16f, .34f);
            Box("Travessa do cavalete", street, new Vector3(x, 1.14f, z),
                new Vector3(.075f, .075f, 1.9f), wood, false, false);
            Box("Travessa inferior", street, new Vector3(x, .58f, z),
                new Vector3(.06f, .06f, 1.65f), wood, false, false);
            Board("Tábua apoiada", new Vector3(x - .16f, .42f, z + 1.45f),
                new Vector3(x + .12f, 1.72f, z - .45f), .24f, .05f, wood);
            Board("Tábua caída", new Vector3(x - .55f, .14f, z - 1.55f),
                new Vector3(x + .65f, .2f, z - .35f), .2f, .045f, wood);
        }

        private void BuildAFrame(float x, float z, float bottomY, float topY, float halfWidth)
        {
            Board("Perna A", new Vector3(x - halfWidth, bottomY, z), new Vector3(x, topY, z), .07f, .07f, wood);
            Board("Perna B", new Vector3(x + halfWidth, bottomY, z), new Vector3(x, topY, z), .07f, .07f, wood);
        }

        private void Board(string name, Vector3 a, Vector3 b, float width, float thickness, Material material)
        {
            Vector3 delta = b - a;
            if (delta.sqrMagnitude < .0001f) return;
            var go = Box(name, street, (a + b) * .5f, new Vector3(thickness, width, delta.magnitude),
                material, false, false);
            go.transform.rotation = Quaternion.LookRotation(delta,
                Mathf.Abs(delta.normalized.y) > .98f ? Vector3.right : Vector3.up);
        }

        // ---------------- materials and textures ----------------

        private void BuildMaterials()
        {
            Texture2D cobbleTexture = MakeCobbleTexture();
            Texture2D plasterTexture = MakePlasterTexture();
            Texture2D glowTexture = MakeGlowTexture();

            cobble = Lit("Paralelepípedo", Color.white, cobbleTexture,
                new Vector2(3.5f, TotalLength / 2.35f), .34f);
            sidewalk = Lit("Calçada", new Color(.67f, .65f, .6f), plasterTexture,
                new Vector2(1.5f, TotalLength / 3.2f), .12f);
            wallWhite = Lit("Parede branca", new Color(.74f, .73f, .69f), plasterTexture, new Vector2(1.6f, 1.3f), .08f);
            wallWarm = Lit("Parede encardida", new Color(.67f, .62f, .5f), plasterTexture, new Vector2(1.6f, 1.3f), .08f);
            wallGrey = Lit("Parede cinza", new Color(.48f, .51f, .53f), plasterTexture, new Vector2(1.6f, 1.3f), .08f);
            wallBlue = Lit("Parede azulada", new Color(.55f, .62f, .64f), plasterTexture, new Vector2(1.6f, 1.3f), .08f);
            roof = Lit("Telha", new Color(.16f, .145f, .15f), plasterTexture, new Vector2(2f, 1f), .1f);
            concrete = Lit("Concreto", new Color(.33f, .33f, .32f), plasterTexture, new Vector2(1f, 1f), .09f);
            doorWood = Lit("Porta escura", new Color(.105f, .075f, .055f), null, Vector2.one, .2f);
            windowDark = Lit("Janela apagada", new Color(.012f, .016f, .024f), null, Vector2.one, .72f);
            poleMetal = Lit("Metal do poste", new Color(.21f, .24f, .27f), null, Vector2.one, .45f, .55f);
            wood = Lit("Madeira", new Color(.34f, .24f, .15f), null, Vector2.one, .15f);
            leaf = Lit("Vegetação", new Color(.012f, .028f, .016f), null, Vector2.one, .05f);
            trunk = Lit("Tronco", new Color(.045f, .033f, .022f), null, Vector2.one, .05f);

            lampCool = Unlit("Lâmpada amarela", new Color(1f, .88f, .55f, 1f));
            lampWarm = Unlit("Lâmpada quente", new Color(1f, .71f, .37f, 1f));
            glowCool = Glow("Halo amarelo", new Color(1f, .79f, .38f, 1f), glowTexture);
            glowWarm = Glow("Halo quente", new Color(1f, .62f, .3f, 1f), glowTexture);
        }

        private Material Lit(string name, Color color, Texture2D texture, Vector2 tiling,
            float smoothness, float metallic = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            material.color = color;
            if (texture != null)
            {
                material.mainTexture = texture;
                material.mainTextureScale = tiling;
            }
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            ownedMaterials.Add(material);
            return material;
        }

        private Material Unlit(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            material.color = color;
            ownedMaterials.Add(material);
            return material;
        }

        private Material Glow(string name, Color color, Texture2D texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_Color", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent + 20;
            ownedMaterials.Add(material);
            return material;
        }

        private Texture2D MakeCobbleTexture()
        {
            const int size = 256;
            const int stone = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Paralelepípedos procedurais", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = y / stone;
                int offset = (row & 1) * (stone / 2);
                for (int x = 0; x < size; x++)
                {
                    int sx = (x + offset) % size;
                    int column = sx / stone;
                    int lx = sx % stone;
                    int ly = y % stone;
                    int edgeX = Mathf.Min(lx, stone - 1 - lx);
                    int edgeY = Mathf.Min(ly, stone - 1 - ly);
                    float hash = Hash(column, row, 17);
                    float detail = Hash(x, y, 3);
                    Color color;
                    if (edgeX < 3 || edgeY < 3 || (edgeX + edgeY < 7 && Hash(column + 7, row + 3, 9) > .45f))
                    {
                        float mortar = .115f + detail * .035f;
                        color = new Color(mortar * 1.04f, mortar, mortar * .92f, 1f);
                    }
                    else
                    {
                        float bevel = Mathf.Clamp01((Mathf.Min(edgeX, edgeY) - 3) / 4f);
                        float crown = .43f + hash * .15f + detail * .045f;
                        float shade = Mathf.Lerp(.62f, 1f, bevel) * crown;
                        float wear = Hash(column * 3 + 1, row * 5 + 2, 23) > .78f ? .82f : 1f;
                        color = new Color(shade * 1.04f * wear, shade * .95f * wear, shade * .86f * wear, 1f);
                    }
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            ownedTextures.Add(texture);
            return texture;
        }

        private Texture2D MakePlasterTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Reboco procedural", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float broad = Mathf.Sin(u * Mathf.PI * 2f * 2f + 1.1f) * .025f +
                                  Mathf.Sin(v * Mathf.PI * 2f * 3f + .4f) * .022f +
                                  Mathf.Sin((u + v) * Mathf.PI * 2f + 2.3f) * .018f;
                    float grain = (Hash(x, y, 11) - .5f) * .07f;
                    float value = Mathf.Clamp01(.84f + broad + grain);
                    pixels[y * size + x] = new Color(value, value * .985f, value * .955f, 1f);
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            ownedTextures.Add(texture);
            return texture;
        }

        private Texture2D MakeGlowTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Halo radial", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f;
                    float dy = (y + .5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 3.6f);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r * 3.4f), 2f) * .95f;
                    float streak = (Mathf.Exp(-Mathf.Abs(dy) * 34f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dx)), 4f) +
                                    Mathf.Exp(-Mathf.Abs(dx) * 34f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dy)), 4f)) * .38f;
                    float value = Mathf.Clamp01(halo * .5f + core + streak);
                    pixels[y * size + x] = new Color(value, value, value, value);
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            ownedTextures.Add(texture);
            return texture;
        }

        private static float Hash(int x, int y, int seed)
        {
            uint value = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            value = (value ^ (value >> 13)) * 1274126177u;
            value ^= value >> 16;
            return (value & 0x00FFFFFF) / 16777215f;
        }

        // ---------------- primitives ----------------

        private GameObject Box(string name, Transform parent, Vector3 center, Vector3 size,
            Material material, bool collider, bool shadows)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = shadows;
            if (!collider) Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject Cylinder(string name, Transform parent, Vector3 center, float radius, float height,
            Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = new Vector3(radius * 2f, height * .5f, radius * 2f);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 center,
            Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private void Barrier(string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(street, false);
            go.transform.position = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        private static float Range(System.Random rng, float min, float max) =>
            min + (float)rng.NextDouble() * (max - min);

        private void OnDestroy()
        {
            for (int i = 0; i < ownedMaterials.Count; i++)
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            for (int i = 0; i < ownedTextures.Count; i++)
                if (ownedTextures[i] != null) Destroy(ownedTextures[i]);
        }
    }
}
