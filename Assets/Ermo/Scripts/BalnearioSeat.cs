using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // A chair or lounger anchor that the WaterPassage can offer for sitting.
    public sealed class BalnearioSeat : MonoBehaviour
    {
        public static readonly List<BalnearioSeat> Live = new List<BalnearioSeat>();
        private static readonly Dictionary<Vector2Int,List<BalnearioSeat>> byCell = new Dictionary<Vector2Int,List<BalnearioSeat>>();
        public Vector2Int Cell { get; private set; }
        public float EyeHeight { get; private set; } = 1.32f;
        public Vector3 InteractionPoint => transform.position + Vector3.up * .55f;
        public float FacingYaw => transform.eulerAngles.y;
        private bool registered;

        public void Initialize(float eyeHeight, Vector2Int cell)
        {
            EyeHeight = Mathf.Max(.7f,eyeHeight);
            if (registered) Unregister();
            Cell = cell;
            Register();
        }

        public static List<BalnearioSeat> InCell(Vector2Int cell) =>
            byCell.TryGetValue(cell,out var list) ? list : null;

        private void Register()
        {
            if (registered || !Application.isPlaying) return;
            registered = true;
            if (!Live.Contains(this)) Live.Add(this);
            if (!byCell.TryGetValue(Cell,out var list))
            {
                list = new List<BalnearioSeat>();
                byCell.Add(Cell,list);
            }
            list.Add(this);
        }

        private void Unregister()
        {
            if (!registered) return;
            registered = false;
            Live.Remove(this);
            if (byCell.TryGetValue(Cell,out var list)) list.Remove(this);
        }

        private void OnEnable() => Register();
        private void OnDisable() => Unregister();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() { Live.Clear(); byCell.Clear(); }
    }
}
