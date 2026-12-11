using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Pool-local ladder. The group sits at the basin floor on the pool wall,
    // with local +Z pointing inward and local -Z over the coping.
    public sealed class PoolLadderAccess : MonoBehaviour
    {
        public static readonly List<PoolLadderAccess> Live = new List<PoolLadderAccess>();
        public float RimHeight { get; private set; } = .77f;
        public float RungOffset = .55f, DeckOffset = .78f;

        public void Initialize(float rimHeight) { RimHeight = Mathf.Max(.2f,rimHeight); }
        public Vector3 LadderPoint(float height) => transform.TransformPoint(new Vector3(0,height,RungOffset));
        public Vector3 TopLanding => transform.TransformPoint(new Vector3(0,RimHeight+.10f,-DeckOffset));

        private void OnEnable() { if (Application.isPlaying && !Live.Contains(this)) Live.Add(this); }
        private void OnDisable() => Live.Remove(this);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => Live.Clear();

        public bool NearLadder(Vector3 player)
        {
            Vector3 local = transform.InverseTransformPoint(player);
            return local.y >= -.65f && local.y <= RimHeight-.12f &&
                new Vector2(local.x,local.z-RungOffset).magnitude*transform.lossyScale.x < 1.2f;
        }
    }
}
