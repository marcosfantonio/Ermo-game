using UnityEngine;

namespace Ermo
{
    // The special park tobogã no longer grows a sky inside the sector. Its
    // closed tube is the threshold to the separate cloud/sea transition scene.
    public sealed class TobogaSequence : MonoBehaviour
    {
        WaterSlideRide parkRide;
        Vector3 approach;
        float approachYaw;
        bool entered;

        public void Initialize(WaterSlideRide park) => parkRide = park;

        // Sector-local standing spot at the top of the model's own stairs.
        public Vector3 Approach => approach;
        public float ApproachForward => approachYaw;
        public void SetApproach(Vector3 point,float yaw) { approach = point; approachYaw = yaw; }

        void Update()
        {
            if (entered || parkRide == null || !parkRide.Riding) return;
            TobogaTransitionFlow.Preload();
            // Hand off a few seconds into the special descent instead of
            // waiting for the park tube to finish.
            if (parkRide.RideTime >= 2.35f) parkRide.HandOffSpecial();
        }

        // Called by the park ride when the closed tube ends. The rider keeps
        // the same rig and continues seamlessly into the open giant slide.
        public void Enter(FirstPersonWalker player, WaterSlideRide from)
        {
            if (entered || player == null) return;
            entered = true;
            TobogaTransitionFlow.Enter(player, from);
        }
    }
}
