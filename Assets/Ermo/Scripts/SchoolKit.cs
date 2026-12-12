using UnityEngine;

namespace Ermo
{
    [CreateAssetMenu(fileName = "SchoolKit", menuName = "Ermo/School Kit")]
    public sealed class SchoolKit : ScriptableObject
    {
        public GameObject corredorA, corredorB, corredorC;
        public GameObject corredorAPorta, corredorBPorta, corredorCPorta;
        public GameObject cruzamentoA, cruzamentoB, cruzamentoC;
        public GameObject salaA, salaB;
        [Header("Etapa 2")]
        public GameObject porta, marcoSala, sino;
        [Header("Mobília")]
        public GameObject mesaAluno, cadeiraAluno, mesaProfessor, mesaSecretaria;

        public GameObject Prefab(SchoolLayout.Kind kind, SchoolLayout.Style style) =>
            Prefab(kind, style, false);

        public GameObject Prefab(SchoolLayout.Kind kind, SchoolLayout.Style style, bool door)
        {
            switch (kind)
            {
                case SchoolLayout.Kind.Cruzamento:
                    switch (style)
                    {
                        case SchoolLayout.Style.B: return cruzamentoB;
                        case SchoolLayout.Style.C: return cruzamentoC;
                        default: return cruzamentoA;
                    }
                case SchoolLayout.Kind.CorredorX:
                case SchoolLayout.Kind.CorredorZ:
                    if (door)
                        switch (style)
                        {
                            case SchoolLayout.Style.B: return corredorBPorta;
                            case SchoolLayout.Style.C: return corredorCPorta;
                            default: return corredorAPorta;
                        }
                    switch (style)
                    {
                        case SchoolLayout.Style.B: return corredorB;
                        case SchoolLayout.Style.C: return corredorC;
                        default: return corredorA;
                    }
                default:
                    return null;
            }
        }

        public GameObject Door(SchoolLayout.Style style)
        {
            switch (style)
            {
                case SchoolLayout.Style.B: return corredorBPorta;
                case SchoolLayout.Style.C: return corredorCPorta;
                default: return corredorAPorta;
            }
        }

        public GameObject Sala(bool large) => large ? salaA : salaB;
    }
}
