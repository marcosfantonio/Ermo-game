using UnityEngine;

namespace Ermo
{
    // Shared deterministic chance curve for the three phase exits:
    // no passage before 800 m, 20% at 800 m, 70% at 1600 m and 100% at
    // 2400 m. The per-candidate chance is scaled by the local candidate
    // spacing so phases with more or fewer candidates keep the same pace.
    public static class PassageChance
    {
        public const float MinimumDistance = 800f;
        public const float BaseChance = .20f;
        public const float MidDistance = 1600f;
        public const float MidChance = .70f;
        public const float FullDistance = 2400f;
        public const float ReferenceSpacing = 250f;

        public static float ReferenceChance(float distance, float minimum = MinimumDistance, float baseChance = BaseChance)
        {
            if (distance < minimum) return 0f;
            if (distance < MidDistance)
                return Mathf.Lerp(baseChance, MidChance, Mathf.InverseLerp(minimum, MidDistance, distance));
            if (distance < FullDistance)
                return Mathf.Lerp(MidChance, 1f, Mathf.InverseLerp(MidDistance, FullDistance, distance));
            return 1f;
        }

        public static float Chance(float distance, float spacing, float minimum = MinimumDistance, float baseChance = BaseChance)
        {
            if (distance < minimum) return 0f;
            spacing = Mathf.Max(1f, spacing);
            // Guarantee the next candidate before the hard ceiling even if
            // the previous one failed its roll.
            if (distance >= FullDistance - spacing) return 1f;
            return Scale(ReferenceChance(distance, minimum, baseChance), spacing);
        }

        public static float Scale(float referenceChance, float spacing)
        {
            referenceChance = Mathf.Clamp01(referenceChance);
            if (referenceChance <= 0f) return 0f;
            if (referenceChance >= 1f) return 1f;
            spacing = Mathf.Max(1f, spacing);
            return 1f - Mathf.Pow(1f - referenceChance, spacing / ReferenceSpacing);
        }

        public static bool Rolls(float distance, float spacing, uint roll, float minimum = MinimumDistance, float baseChance = BaseChance)
        {
            float chance = Chance(distance, spacing, minimum, baseChance);
            return roll < (uint)Mathf.RoundToInt(Mathf.Clamp01(chance) * 1000f);
        }
    }
}
