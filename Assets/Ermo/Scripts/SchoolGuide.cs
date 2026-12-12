using UnityEngine;

namespace Ermo
{
    // Guia da sala bagunçada. Não existe marcador de tela: a própria
    // iluminação do corredor pulsa em uma onda que fica mais forte perto da
    // porta especial. O SchoolLamp consulta este estado a cada frame.
    public static class SchoolGuide
    {
        public const float Radius = 26f;
        // Distância do jogador até a porta em que o pisca começa a ficar
        // intenso. Sem isso, a onda só era percebida a poucos metros do vão.
        public const float ApproachRadius = 24f;

        public static bool Active { get; private set; }
        // O alvo é o transform da sala (na porta), não uma posição fixa: o
        // rebase da origem flutuante move a sala e a guia junto.
        public static Transform Anchor { get; private set; }
        public static Vector3 Target => Anchor != null ? Anchor.position : Vector3.zero;
        public static int Level { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = false;
            Anchor = null;
            Level = 0;
        }

        public static void Begin(Transform anchor, int level)
        {
            Anchor = anchor;
            Level = Mathf.Clamp(level, 1, 3);
            Active = anchor != null;
        }

        public static void End()
        {
            Active = false;
            Anchor = null;
            Level = 0;
        }

        // 0 longe da sala, 1 na porta. A onda anda pelo corredor: o jogador
        // vê as lâmpadas acendendo em sequência na direção da sala.
        public static float Influence(Vector3 world, out float wave)
        {
            wave = 0f;
            if (!Active || Anchor == null) return 0f;
            float distance = Vector3.Distance(world, Anchor.position);
            float spatial = distance >= Radius ? 0f : 1f - distance / Radius;
            spatial *= spatial;

            // A aproximação do jogador amplia o efeito nas lâmpadas ao redor
            // dele, mesmo que ainda estejam longe da porta. É isso que faz o
            // corredor inteiro piscar enquanto a sala se aproxima.
            float approach = 0f;
            var school = SchoolWorld.Instance;
            if (school != null && school.Player != null)
            {
                float playerDistance = Vector3.Distance(school.Player.position, Anchor.position);
                approach = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(1f - playerDistance / ApproachRadius));
                float playerToLamp = Vector3.Distance(world, school.Player.position);
                approach *= Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(1f - playerToLamp / ApproachRadius));
            }

            float strength = Mathf.Max(spatial, approach);
            if (strength <= 0f) return 0f;
            wave = .5f + .5f * Mathf.Sin(Time.time * (5.2f + 8f * approach) -
                                         distance * .55f);
            return strength;
        }
    }
}
