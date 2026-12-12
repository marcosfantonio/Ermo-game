using System.Collections;
using UnityEngine;

namespace Ermo
{
    // Encenação da sala bagunçada: riscos de giz no quadro, papéis/livros no
    // chão e a luz da sala mudando a cada visita. A mobília em si vem do
    // SchoolFurniture.PlanSpecial. Nada disso usa HUD.
    public sealed class SchoolSpecialRoom : MonoBehaviour
    {
        public static SchoolSpecialRoom Current { get; private set; }

        public int Level { get; private set; }
        public int TallyCount { get; private set; }

        bool initialized;
        bool entered;
        Light roomLight;
        Coroutine flicker;
        static Material chalk, paper, bookA, bookB, backpack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            chalk = paper = bookA = bookB = backpack = null;
        }

        public void Initialize(int level, string seed)
        {
            Level = Mathf.Clamp(level, 1, 3);
            initialized = true;
            BuildTallies();
            BuildDebris(seed);
            ConfigureLight();
            TryBeginGuide();
            TryStartFlicker();
        }

        void OnEnable()
        {
            Current = this;
            TryBeginGuide();
            TryStartFlicker();
        }

        void OnDisable()
        {
            if (flicker != null) StopCoroutine(flicker);
            flicker = null;
            if (Current == this)
            {
                Current = null;
                SchoolGuide.End();
            }
        }

        public void MarkEntered()
        {
            entered = true;
            SchoolGuide.End();
        }

        void TryBeginGuide()
        {
            if (!initialized || entered || Level <= 0) return;
            var world = SchoolWorld.Instance;
            if (world == null || !world.SpecialActive) return;
            SchoolGuide.Begin(transform, Level);
        }

        // Três riscos no quadro; a terceira visita também ganha rabiscos.
        void BuildTallies()
        {
            var holder = new GameObject("Riscos de giz");
            holder.transform.SetParent(transform, false);
            TallyCount = Level;
            for (int i = 0; i < 3; i++)
            {
                var mark = Cube("Risco " + (i + 1), holder.transform,
                    new Vector3(7.655f, 1.72f, -3.48f + i * .34f),
                    new Vector3(.01f, .34f, .035f),
                    Quaternion.Euler(0f, 0f, i == 2 ? 8f : -4f), Chalk());
                mark.SetActive(i < Level);
            }
            if (Level < 3) return;
            Cube("Rabisco 1", holder.transform, new Vector3(7.65f, 1.55f, -2.55f),
                new Vector3(.009f, .42f, .03f), Quaternion.Euler(0f, 0f, 34f), Chalk());
            Cube("Rabisco 2", holder.transform, new Vector3(7.65f, 2.02f, -3.72f),
                new Vector3(.009f, .38f, .03f), Quaternion.Euler(0f, 0f, -28f), Chalk());
        }

        // Papéis e livros no chão. São detritos sem collider: a sala já está
        // cheia de móveis e o jogador só precisa entrar para contar a visita.
        void BuildDebris(string seed)
        {
            var holder = new GameObject("Bagunça");
            holder.transform.SetParent(transform, false);
            uint state = WorldHash.Of(seed + ":especial:" + Mathf.RoundToInt(transform.position.x) +
                                      ":" + Mathf.RoundToInt(transform.position.z) + ":" + Level);
            float Unit()
            {
                state = state * 1664525u + 1013904223u;
                return (state % 10001u) / 10000f;
            }

            int papers = Level == 1 ? 3 : Level == 2 ? 9 : 16;
            for (int i = 0; i < papers; i++)
            {
                var position = new Vector3(1.7f + Unit() * 5.6f, .012f, -5.2f + Unit() * 6.4f);
                Cube("Papel " + (i + 1), holder.transform, position,
                    new Vector3(.22f, .006f, .30f),
                    Quaternion.Euler(0f, Unit() * 360f, 0f), Paper());
            }

            int books = Level == 1 ? 0 : Level == 2 ? 3 : 6;
            for (int i = 0; i < books; i++)
            {
                var position = new Vector3(2f + Unit() * 5.2f, .028f, -5.1f + Unit() * 6.2f);
                Cube("Livro " + (i + 1), holder.transform, position,
                    new Vector3(.18f, .05f, .25f),
                    Quaternion.Euler(0f, Unit() * 360f, 0f), i % 2 == 0 ? BookA() : BookB());
            }

            if (Level >= 3)
                Cube("Mochila", holder.transform,
                    new Vector3(3.1f + Unit() * 2.4f, .22f, -4.7f + Unit() * 1.4f),
                    new Vector3(.30f, .44f, .20f),
                    Quaternion.Euler(0f, Unit() * 360f, 0f), Backpack());
        }

        void ConfigureLight()
        {
            var holder = transform.Find("Fluorescente");
            if (holder == null) return;
            roomLight = holder.GetComponent<Light>();
            var schoolLamp = holder.GetComponent<SchoolLamp>();
            if (schoolLamp != null) schoolLamp.enabled = false;
            if (roomLight == null) return;

            if (Level == 1)
            {
                roomLight.color = new Color(.84f, .95f, .78f);
                roomLight.intensity = 2.1f;
                return;
            }
            if (Level == 2)
            {
                roomLight.color = new Color(.80f, .88f, .66f);
                roomLight.intensity = 1.8f;
            }
            else
            {
                roomLight.color = new Color(1f, .55f, .42f);
                roomLight.intensity = 3.4f;
                // O vermelho sozinho lia como breu no Dreamcore. Uma luz de
                // emergência fraca mantém a mobília visível sem perder o tom.
                var emergency = new GameObject("Luz de emergência");
                emergency.transform.SetParent(transform, false);
                emergency.transform.localPosition = new Vector3(2.2f, 2.25f, -1f);
                var fill = emergency.AddComponent<Light>();
                fill.type = LightType.Point;
                fill.color = new Color(1f, .38f, .28f);
                fill.intensity = 2.2f;
                fill.range = 6f;
                fill.shadows = LightShadows.None;
                fill.renderMode = LightRenderMode.ForcePixel;
            }
        }

        void TryStartFlicker()
        {
            if (!initialized || Level < 2 || roomLight == null || flicker != null ||
                !isActiveAndEnabled) return;
            flicker = StartCoroutine(Flicker());
        }

        IEnumerator Flicker()
        {
            float baseIntensity = roomLight.intensity;
            while (roomLight != null)
            {
                float amount = Level == 2 ? .18f : .42f;
                float value = .78f + amount * Mathf.Sin(Time.time * 11f) +
                              amount * .7f * Mathf.Sin(Time.time * 27f + 1.3f);
                roomLight.intensity = baseIntensity * Mathf.Clamp(value, .35f, 1.5f);
                yield return null;
            }
        }

        static GameObject Cube(string name, Transform parent, Vector3 localPosition,
                               Vector3 localScale, Quaternion localRotation, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return go;
        }

        static Material Make(string name, Color color, bool unlit)
        {
            var shader = unlit ? Shader.Find("Universal Render Pipeline/Unlit") : null;
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .05f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", .05f);
            return material;
        }

        static Material Chalk() => chalk != null ? chalk : chalk = Make("Giz", new Color(.91f, .93f, .87f), false);
        static Material Paper() => paper != null ? paper : paper = Make("Papel", new Color(.84f, .82f, .73f), false);
        static Material BookA() => bookA != null ? bookA : bookA = Make("Livro vermelho", new Color(.45f, .12f, .10f), false);
        static Material BookB() => bookB != null ? bookB : bookB = Make("Livro verde", new Color(.10f, .28f, .16f), false);
        static Material Backpack() => backpack != null ? backpack : backpack = Make("Mochila", new Color(.09f, .12f, .18f), false);
    }
}
