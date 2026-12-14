using UnityEngine;

namespace Ermo
{
    // The call button of the loading-dock elevator at the false exit. Pressing
    // E slides the two metal doors open; once they are open the player faints
    // and wakes back at the vestibule through AtacarejoWorld.Loop().
    public sealed class AtacarejoElevator : MonoBehaviour
    {
        enum State { Idle, Opening, Open, Triggered }

        const float OpenSeconds = 1.35f;
        const float HoldSeconds = .35f;
        const float Slide = .98f;

        static AudioClip elevatorClip;
        Transform leftDoor, rightDoor;
        Vector3 leftClosed, rightClosed;
        Renderer indicator;
        Light cabin;
        float cabinIntensity;
        MaterialPropertyBlock block;
        State state;
        float timer;

        public bool IsOpening => state == State.Opening;
        public bool IsOpen => state == State.Open || state == State.Triggered;
        public string Prompt => state == State.Idle ? "Aperte E para chamar o elevador" : null;

        public void Configure(Transform left, Transform right, Renderer indicatorRenderer, Light cabinLight)
        {
            leftDoor = left;
            rightDoor = right;
            indicator = indicatorRenderer;
            cabin = cabinLight;
            cabinIntensity = cabin != null ? cabin.intensity : 0f;
            if (leftDoor != null) leftClosed = leftDoor.localPosition;
            if (rightDoor != null) rightClosed = rightDoor.localPosition;
            if (elevatorClip == null) elevatorClip = Resources.Load<AudioClip>("Ermo/Audio/elevador_atacarejo");
            SetIndicator(new Color(1f, .42f, .12f));
        }

        public bool Use()
        {
            if (state != State.Idle) return false;
            var market = AtacarejoWorld.Instance;
            if (market == null || market.Looping || market.Departing || PhaseTransition.Busy) return false;
            state = State.Opening;
            timer = 0f;
            SetIndicator(new Color(.32f, 1f, .45f));
            if (elevatorClip != null)
            {
                float volume = market.Sound != null ? market.Sound.Volume : .7f;
                AudioSource.PlayClipAtPoint(elevatorClip, transform.position, volume);
            }
            else if (market.Sound != null) market.Sound.PlayDoor("door_open", .75f);
            return true;
        }

        void Update()
        {
            if (state == State.Opening)
            {
                timer += Time.deltaTime;
                float u = Mathf.Clamp01(timer / OpenSeconds);
                float ease = u * u * (3f - 2f * u);
                if (leftDoor != null) leftDoor.localPosition = leftClosed + Vector3.left * (Slide * ease);
                if (rightDoor != null) rightDoor.localPosition = rightClosed + Vector3.right * (Slide * ease);
                if (u < 1f) return;
                state = State.Open;
                timer = 0f;
                SetIndicator(new Color(.86f, .92f, .82f));
                if (cabin != null) cabin.intensity = cabinIntensity * 1.5f;
            }
            else if (state == State.Open)
            {
                timer += Time.deltaTime;
                if (timer < HoldSeconds) return;
                var market = AtacarejoWorld.Instance;
                if (market == null) return;
                if (market.LoopToVestibule()) state = State.Triggered;
            }
        }

        void SetIndicator(Color color)
        {
            if (indicator == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            indicator.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", color);
            indicator.SetPropertyBlock(block);
        }
    }
}
