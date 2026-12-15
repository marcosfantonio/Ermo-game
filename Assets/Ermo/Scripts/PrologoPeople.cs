using UnityEngine;

namespace Ermo
{
    // Places the posed human models from Resources/Ermo/Human around the
    // terminal and inside the coach, varying their clothing atlases and adding
    // a light procedural idle.
    public static class PrologoPeople
    {
        private const string IdlePe = "Ermo/Human/humano@Idle_Pe";
        private const string IdleSentado = "Ermo/Human/humano@Idle_Sentado";
        private const string IdleCelular = "Ermo/Human/humano@Idle_Celular";
        private static readonly string[] Textures =
        {
            "textura_personagem_01_loiro_jaqueta_preta",
            "textura_personagem_02_negro_jaqueta_verde",
            "textura_personagem_03_ruivo_sardas_vinho",
            "textura_personagem_04_pele_escura_jaqueta_cinza",
            "textura_personagem_05_grisalho_caramelo",
            "textura_personagem_06_bronzeado_azul_marinho",
            "textura_personagem_07_branco_idoso_mostarda",
            "textura_personagem_08_oliva_jaqueta_azul_petroleo"
        };
        private static Material[] atlas;
        private static Material phoneBody, phoneScreen;
        private static EstacaoAssets cachedArt;
        private static bool warned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            atlas = null;
            phoneBody = null;
            phoneScreen = null;
            cachedArt = null;
            warned = false;
        }

        public static void BuildTerminalPeople(Transform parent, EstacaoAssets art)
        {
            if (!Ensure(art)) return;
            // Standing idle around the hall and platform.
            Add(parent, IdlePe, new Vector3(-13.4f, 0f, -24.4f), 78f, 0, 1.0f);
            Add(parent, IdlePe, new Vector3(15.25f, 0f, -25.4f), 90f, 1, .98f);
            Add(parent, IdlePe, new Vector3(15.25f, 0f, -12.4f), 90f, 2, 1.02f);
            Add(parent, IdlePe, new Vector3(5.9f, 0f, 2.4f), 165f, 3, .96f);
            Add(parent, IdlePe, new Vector3(4.9f, 0f, 27.6f), 195f, 4, 1.0f);
            Add(parent, IdlePe, new Vector3(12.8f, 0f, 29.6f), 225f, 5, .97f);
            Add(parent, IdlePe, new Vector3(-4.8f, 0f, 32.2f), 25f, 6, 1.01f);
            Add(parent, IdlePe, new Vector3(-13.5f, 0f, -11.8f), 85f, 7, .95f);
            // Phone idle (standing, looking down at the screen).
            Add(parent, IdleCelular, new Vector3(-2.9f, 0f, -18.1f), 28f, 1, 1.0f);
            Add(parent, IdleCelular, new Vector3(13.6f, 0f, -17.8f), 265f, 4, .98f);
            Add(parent, IdleCelular, new Vector3(-7.3f, 0f, 7.8f), 100f, 2, 1.02f);
            Add(parent, IdleCelular, new Vector3(8.4f, 0f, 34.8f), 285f, 6, .97f);
            // Seated idle on the green waiting benches.
            Add(parent, IdleSentado, new Vector3(10.22f, 0f, -26.09f), -90f, 0, 1.0f);
            Add(parent, IdleSentado, new Vector3(10.22f, 0f, -21.21f), -90f, 3, .97f);
            Add(parent, IdleSentado, new Vector3(10.22f, 0f, -13.87f), -90f, 5, 1.01f);
            Add(parent, IdleSentado, new Vector3(10.22f, 0f, -10.63f), -90f, 7, .96f);
            Add(parent, IdleSentado, new Vector3(-5.9f, 0f, -23.82f), 90f, 2, 1.0f);
            Add(parent, IdleSentado, new Vector3(-5.9f, 0f, -10.68f), 90f, 6, .98f);
        }

        public static void BuildBusPassengers(Transform propsRoot, EstacaoAssets art)
        {
            if (!Ensure(art)) return;
            const float window = 1.18f;
            const float aisle = .68f;
            // Mixed occupancy across both sides: single aisle seats, single
            // window seats, and pairs sharing the two seats of a row. Seat 14
            // (left window, fourth row) and the adjacent aisle stay free.
            BusSeat(propsRoot, -window, 2.635f, 2, 1.0f);
            BusSeat(propsRoot, -aisle, 2.635f, 5, .98f);
            BusSeat(propsRoot, aisle, 2.635f, 3, .99f);
            BusSeat(propsRoot, window, 2.635f, 0, .97f);

            BusSeat(propsRoot, -aisle, 1.625f, 3, .96f);
            BusSeat(propsRoot, window, 1.625f, 4, 1.01f);

            BusSeat(propsRoot, -window, .58f, 5, .98f);
            BusSeat(propsRoot, aisle, .58f, 6, .97f);

            BusSeat(propsRoot, aisle, -.36f, 7, .97f);
            BusSeat(propsRoot, window, -.36f, 1, 1.0f);

            // Rows 5-9 use the actual seat centres from Onibus.obj: the
            // double rows tighten slightly toward the back, and the rear
            // five-seat bench sits at z = -4.99, not at a guessed 1 m step.
            BusSeat(propsRoot, -window, -1.27f, 2, .96f);
            BusSeat(propsRoot, -aisle, -1.27f, 0, 1.0f);
            BusSeat(propsRoot, window, -1.27f, 6, 1.0f);

            BusSeat(propsRoot, -aisle, -2.18f, 4, .96f);
            BusSeat(propsRoot, aisle, -2.18f, 7, .97f);
            BusSeat(propsRoot, window, -2.18f, 5, .99f);

            BusSeat(propsRoot, -window, -3.11f, 1, 1.0f);
            BusSeat(propsRoot, window, -3.11f, 6, 1.01f);

            BusSeat(propsRoot, -aisle, -4.03f, 0, .98f);
            BusSeat(propsRoot, window, -4.03f, 3, .97f);

            BusSeat(propsRoot, -window, -4.99f, 2, .96f);
            BusSeat(propsRoot, window, -4.99f, 5, .98f);
        }

        private static void BusSeat(Transform parent, float x, float z, int textureIndex, float scale) =>
            Add(parent, IdleSentado, new Vector3(x, PrologoBusInterior.FloorY, z), 0f, textureIndex, scale);

        public static void BuildBusDriverInside(Transform parent, EstacaoAssets art)
        {
            if (!Ensure(art)) return;
            // The cab seat is on the left side of the coach, opposite the +X door.
            // Its cushion sits about 0.18 m lower than the passenger rows, so the
            // driver keeps the same seat-relative height as the other passengers.
            Add(parent, IdleSentado, new Vector3(-1.03f, PrologoBusInterior.FloorY - .18f, 4.51f),
                0f, 3, 1.0f);
        }

        public static void BuildBusDriverOutside(Transform parent, EstacaoAssets art,
            Vector3 localPosition, float yaw)
        {
            if (!Ensure(art)) return;
            Add(parent, IdleCelular, localPosition, yaw, 3, 1.0f);
        }

        private static bool Ensure(EstacaoAssets art)
        {
            // The materials belong to the EstacaoAssets and are destroyed with
            // it, so a new world (epilogue or another run) must rebuild them.
            if (atlas != null && cachedArt == art) return true;
            cachedArt = art;
            atlas = new Material[Textures.Length];
            for (int i = 0; i < Textures.Length; i++)
            {
                var texture = Resources.Load<Texture2D>("Ermo/Human/texturas/" + Textures[i]);
                if (texture != null)
                {
                    texture.filterMode = FilterMode.Point;
                    texture.wrapMode = TextureWrapMode.Clamp;
                }
                atlas[i] = art.Lit("Pessoa — " + Textures[i], Color.white, texture, .08f);
            }
            phoneBody = art.Lit("Celular — corpo", new Color(.035f, .04f, .05f), null, .35f);
            phoneScreen = art.Lit("Celular — tela", new Color(.3f, .82f, .96f), null, .25f);
            phoneScreen.EnableKeyword("_EMISSION");
            phoneScreen.SetColor("_EmissionColor", new Color(.22f, .72f, .95f) * 1.4f);
            return true;
        }

        private static void Add(Transform parent, string resource, Vector3 localPosition, float yaw,
            int textureIndex, float scale)
        {
            var prefab = Resources.Load<GameObject>(resource);
            if (prefab == null)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning("Prólogo: modelo humano ausente em Resources/Ermo/Human.");
                }
                return;
            }
            var instance = Object.Instantiate(prefab, parent, false);
            instance.name = "Pessoa " + resource.Substring(resource.LastIndexOf('@') + 1);
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.localScale = Vector3.one * scale;
            Material bodyMaterial = atlas[Mathf.Abs(textureIndex) % atlas.Length];
            bool phone = resource == IdleCelular;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                // Fill EVERY material slot of every submesh. Setting only
                // sharedMaterial leaves extra slots on the imported FBX with
                // the default pink material.
                int slots = Mathf.Max(1, renderer.sharedMaterials.Length);
                var assigned = new Material[slots];
                bool isPhone = renderer.name.ToLowerInvariant().Contains("celular");
                for (int i = 0; i < slots; i++)
                    assigned[i] = isPhone ? (i == 0 ? phoneBody : phoneScreen) : bodyMaterial;
                renderer.sharedMaterials = assigned;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                if (collider != null) Object.Destroy(collider);
            var idle = instance.AddComponent<PrologoHumanIdle>();
            idle.Initialize(localPosition.x * 3.1f + localPosition.z * 1.7f + yaw * .03f,
                resource == IdleSentado, phone);
        }
    }
}
