using UnityEngine;

namespace Ermo
{
    // O sino não só soa: ele rasga a escola por um instante. Um dropout escuro
    // curto, com ondulação e rasgos, cobre a reconstrução dos chunks. Os
    // valores vão como globais para o shader Ermo/Pixel Lens, então o efeito é
    // capturado pelo Dreamcore e aparece nas capturas de Logs/Escola.
    public static class SchoolShift
    {
        public const float Duration = 1.35f;
        // O rebuild começa com a tela já escura. O flash fica alto até 0,55 s,
        // cobrindo com folga um rebuild de até ~300 ms.
        public const float RebuildDelay = .22f;

        const float Rise = .14f;
        const float FadeStart = .52f;
        const float FlashIn = .16f;
        const float FlashHold = .55f;
        const float FlashOut = .95f;
        const float FlashPeak = .92f;
        const float MaxRollDegrees = 1.8f;

        static float startedAt;
        static bool active;
        static float motion = 1f;
        static float currentDuration = Duration;

        public static bool Active => active;
        public static float Elapsed => Time.time - startedAt;
        public static float CurrentDuration => currentDuration;

        // intensity escala só a distorção (roll/onda/dessaturação); o dropout
        // continua inteiro, porque é ele que cobre o rebuild. O final da fase
        // usa uma duração maior para a náusea não acabar antes do fade.
        public static void Begin(float intensity, float duration = Duration)
        {
            motion = Mathf.Clamp(intensity, 0f, 1.5f);
            currentDuration = Mathf.Max(.2f, duration);
            startedAt = Time.time;
            active = true;
            Apply(0f);
        }

        public static void Tick()
        {
            if (!active) return;
            float t = Elapsed;
            if (t >= currentDuration) { Finish(); return; }
            Apply(t);
        }

        public static void Finish()
        {
            active = false;
            ResetGlobals();
        }

        public static void Reset()
        {
            active = false;
            startedAt = 0f;
            currentDuration = Duration;
            ResetGlobals();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            active = false;
            startedAt = 0f;
            motion = 1f;
            currentDuration = Duration;
            ResetGlobals();
        }

        static void Apply(float t)
        {
            float k = currentDuration / Duration;
            float rise = Rise * k, fadeStart = FadeStart * k;
            float flashIn = FlashIn * k, flashHold = FlashHold * k, flashOut = FlashOut * k;
            float amount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, rise, t)) *
                           (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeStart, currentDuration, t)));
            float flash = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, flashIn, t)) *
                          (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(flashHold, flashOut, t)));
            Shader.SetGlobalFloat("_ErmoShiftAmount", amount * motion);
            Shader.SetGlobalFloat("_ErmoShiftPhase", t * 6f);
            Shader.SetGlobalFloat("_ErmoShiftFlash", flash * FlashPeak);
            Shader.SetGlobalFloat("_ErmoShiftRoll", Mathf.Deg2Rad * MaxRollDegrees * amount * motion);
            Shader.SetGlobalFloat("_ErmoShiftBypass", flash > .35f ? 1f : 0f);
        }

        static void ResetGlobals()
        {
            Shader.SetGlobalFloat("_ErmoShiftAmount", 0f);
            Shader.SetGlobalFloat("_ErmoShiftPhase", 0f);
            Shader.SetGlobalFloat("_ErmoShiftFlash", 0f);
            Shader.SetGlobalFloat("_ErmoShiftRoll", 0f);
            Shader.SetGlobalFloat("_ErmoShiftBypass", 0f);
        }
    }
}
