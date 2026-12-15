using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // A chair or lounger anchor that the WaterPassage can offer for sitting.
    public sealed class BalnearioSeat : MonoBehaviour
    {
        public static readonly List<BalnearioSeat> Live = new List<BalnearioSeat>();
        public float EyeHeight { get; private set; } = 1.32f;
        public Vector3 InteractionPoint => transform.position + Vector3.up * .55f;
        public float FacingYaw => transform.eulerAngles.y;

        public void Initialize(float eyeHeight) => EyeHeight = Mathf.Max(.7f,eyeHeight);

        private void OnEnable()
        {
            if (Application.isPlaying && !Live.Contains(this)) Live.Add(this);
        }
        private void OnDisable() => Live.Remove(this);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => Live.Clear();
    }
}
