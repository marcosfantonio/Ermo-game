using UnityEngine;

namespace Ermo
{
    // Passos da Escola de Férias. A cadência é por distância, então parar,
    // esbarrar numa parede ou pular não emite passo. Correr mantém a mesma
    // gravação, mas com pitch mais alto e cadência maior.
    public sealed class SchoolFootsteps : MonoBehaviour
    {
        const string ResourcePath = "Ermo/Audio/passos_escola";
        const float TeleportDistance = 4f;
        // O passo é curto e compete com a porta e o sino; 2,5x deixa o volume
        // dele na mesma faixa dos outros efeitos sem estourar o PlayOneShot.
        const float FootstepGain = 2.5f;

        FirstPersonWalker walker;
        WorldSettings settings;
        AudioSource source;
        AudioClip clip;
        readonly StepCadence cadence = new StepCadence();
        System.Random variation;
        Vector3 previousPosition;
        bool leftFoot;

        public bool HasClip => clip != null;
        public int StepsPlayed { get; private set; }

        public void Begin(FirstPersonWalker player, WorldSettings config)
        {
            walker = player;
            settings = config;
            previousPosition = transform.position;
            if (variation == null)
                variation = WorldHash.Random(config != null ? config.seed : "ermo-001", 0, 0, "passos-escola");
            if (source != null) return;

            clip = Resources.Load<AudioClip>(ResourcePath);
            if (clip == null)
            {
                Debug.LogWarning("[Escola] Passos: Resources/" + ResourcePath + " ausente.");
                enabled = false;
                return;
            }

            var host = new GameObject("Passos da escola");
            host.transform.SetParent(transform, false);
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            enabled = true;
        }

        void LateUpdate()
        {
            if (walker == null || source == null) return;

            Vector3 feet = walker.transform.position;
            Vector3 delta = feet - previousPosition;
            previousPosition = feet;
            float distance = new Vector2(delta.x, delta.z).magnitude;

            // Origem flutuante/teleporte não é passada.
            if (distance > TeleportDistance)
            {
                cadence.Advance(0f, false, true, false);
                return;
            }

            bool paused = walker.MenuOpen || walker.InputLocked || walker.TraversalActive;
            if (paused)
            {
                if (source.isPlaying) source.Stop();
                cadence.Advance(0f, false, true, false);
                return;
            }

            if (!cadence.Advance(distance, walker.Grounded, false, walker.IsRunning)) return;
            PlayStep();
        }

        void OnDisable()
        {
            if (source != null) source.Stop();
        }

        void PlayStep()
        {
            if (settings != null && settings.audioVolume <= .0001f) return;

            leftFoot = !leftFoot;
            source.panStereo = leftFoot ? -.055f : .055f;
            source.pitch = .97f + (float)variation.NextDouble() * .06f
                           + (walker.IsRunning ? .14f : 0f);

            float gain = settings != null ? settings.audioVolume * settings.footstepVolume : .34f;
            gain *= FootstepGain;
            gain *= walker.IsRunning ? 1.12f : .95f;
            gain *= .96f + (float)variation.NextDouble() * .08f;
            source.PlayOneShot(clip, Mathf.Clamp01(gain));
            StepsPlayed++;
        }
    }
}
