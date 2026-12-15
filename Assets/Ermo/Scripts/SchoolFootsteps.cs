using UnityEngine;

namespace Ermo
{
    // Passos da Escola de Férias: usa a gravação contínua de concreto ao andar
    // e a de corrida ao correr, com reverb no corredor. A cadência por
    // distância continua contando os passos para a validação.
    public sealed class SchoolFootsteps : MonoBehaviour
    {
        const float TeleportDistance = 4f;

        FirstPersonWalker walker;
        WorldSettings settings;
        ConcreteStepLoop concreteSteps;
        readonly StepCadence cadence = new StepCadence();
        Vector3 previousPosition;

        public bool HasClip => concreteSteps != null && concreteSteps.Available;
        public int StepsPlayed { get; private set; }

        public void Begin(FirstPersonWalker player, WorldSettings config)
        {
            walker = player;
            settings = config;
            previousPosition = transform.position;
            if (concreteSteps != null) return;

            AudioClip walk = config != null ? config.concreteWalkClip : null;
            AudioClip run = config != null ? config.concreteRunClip : null;
            if (walk == null && run == null)
            {
                Debug.LogWarning("[Escola] Passos: clipes de concreto ausentes.");
                enabled = false;
                return;
            }
            concreteSteps = new ConcreteStepLoop(transform, "Passos da escola", walk, run,
                AudioReverbPreset.Hallway);
            enabled = true;
        }

        void LateUpdate()
        {
            if (walker == null || concreteSteps == null) return;

            Vector3 feet = walker.transform.position;
            Vector3 delta = feet - previousPosition;
            previousPosition = feet;
            float distance = new Vector2(delta.x, delta.z).magnitude;

            // Origem flutuante/teleporte não é passada.
            if (distance > TeleportDistance)
            {
                concreteSteps.Stop();
                cadence.Advance(0f, false, true, false);
                return;
            }

            bool paused = walker.MenuOpen || walker.InputLocked || walker.TraversalActive || walker.WakingUp;
            if (paused)
            {
                concreteSteps.Stop();
                cadence.Advance(0f, false, true, false);
                return;
            }

            bool moving = walker.enabled && walker.Grounded && StepCadence.IsMoving(distance,Time.deltaTime);
            concreteSteps.Tick(moving, walker.IsRunning,
                ConcreteStepLoop.Gain(settings, walker.IsRunning), 1f);
            if (cadence.Advance(distance, walker.Grounded, false, walker.IsRunning)) StepsPlayed++;
        }

        void OnDisable()
        {
            if (concreteSteps != null) concreteSteps.Stop();
        }
    }
}
