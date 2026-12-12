using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Marca a posição de um sino construído no chunk. O SchoolWorld toca
    // todos os sinos carregados a cada toque.
    public sealed class SchoolBell : MonoBehaviour
    {
        static readonly List<SchoolBell> bells = new List<SchoolBell>();
        public static IReadOnlyList<SchoolBell> All => bells;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => bells.Clear();

        void OnEnable() => bells.Add(this);
        void OnDisable() => bells.Remove(this);
    }
}
