using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Pool-local ladder. The group sits at the basin floor on the pool wall,
    // with local +Z pointing inward and local -Z over the coping.
    public sealed class PoolLadderAccess : MonoBehaviour
    {
        public static readonly List<PoolLadderAccess> Live = new List<PoolLadderAccess>();
        private static readonly Dictionary<Vector2Int,List<PoolLadderAccess>> byCell = new Dictionary<Vector2Int,List<PoolLadderAccess>>();
        public Vector2Int Cell { get; private set; }
        public float RimHeight { get; private set; } = .77f;
        public float RungOffset = .30f, DeckOffset = .78f;
        public float[] StepHeights { get; private set; } = new float[0];
        private bool registered;

        public void Initialize(float rimHeight, float[] steps, Vector2Int cell)
        {
            RimHeight = Mathf.Max(.2f,rimHeight);
            if (steps == null || steps.Length == 0)
                steps = new[] { RimHeight-.55f, RimHeight-.286f, RimHeight-.022f };
            var sorted = new List<float>(steps.Length);
            foreach (float step in steps) sorted.Add(Mathf.Clamp(step,.05f,RimHeight-.01f));
            sorted.Sort();
            StepHeights = sorted.ToArray();
            if (registered) Unregister();
            Cell = cell;
            Register();
        }

        // The moulded ladder has real treads, not a continuous rail. Each E press
        // climbs to the next tread instead of sliding up at an arbitrary speed.
        public bool TryNextStep(float height, bool up, out float step)
        {
            step = height;
            if (up)
            {
                foreach (float candidate in StepHeights)
                    if (candidate > height+.015f) { step = candidate; return true; }
            }
            else
            {
                for (int i = StepHeights.Length-1; i >= 0; i--)
                    if (StepHeights[i] < height-.015f) { step = StepHeights[i]; return true; }
            }
            return false;
        }

        public Vector3 LadderPoint(float height) => transform.TransformPoint(new Vector3(0,height,RungOffset));
        public Vector3 TopLanding => transform.TransformPoint(new Vector3(0,RimHeight+.10f,-DeckOffset));

        public static List<PoolLadderAccess> InCell(Vector2Int cell) =>
            byCell.TryGetValue(cell,out var list) ? list : null;
        private void Register()
        {
            if (registered || !Application.isPlaying) return;
            registered = true;
            if (!Live.Contains(this)) Live.Add(this);
            if (!byCell.TryGetValue(Cell,out var list))
            {
                list = new List<PoolLadderAccess>();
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

        public bool NearLadder(Vector3 player)
        {
            Vector3 local = transform.InverseTransformPoint(player);
            return local.y >= -.65f && local.y <= RimHeight-.12f &&
                new Vector2(local.x,local.z-RungOffset).magnitude*transform.lossyScale.x < 1.2f;
        }
    }
}
