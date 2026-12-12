using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Matador Tuning")]
    public sealed class MatadorTuning : ScriptableObject
    {
        [Header("Starting health (inclusive)")]
        [Min(1)] public int minimumHealth = 3;
        [Min(1)] public int maximumHealth = 5;

        [Header("Taunt")]
        [Min(0.1f)] public float tauntInterval = 10f;
        [Min(0.1f)] public float tauntDuration = 3f;
        [Min(0)] public int ragePerTaunt = 50;

        [Header("Pattern recovery")]
        [Min(0f)] public float patternRecoverySeconds = 1f;

        [Header("Hop")]
        [Min(0.1f)] public float hopInterval = 0.5f;
        [Min(0.1f)] public float stepDistance = 1f;
        [Min(0)] public int smallStepsBeforeLargeStep = 3;
        [Min(0)] public int counterSmallStepsBeforeLargeStep = 4;
        [Min(1f)] public float largeStepMultiplier = 5f;
        [Min(0f)] public float hopHeight = 0.35f;

        [Header("Harpoon matador")]
        [Min(0.1f)] public float harpoonInterval = 4f;
        [Min(1f)] public float harpoonMinimumDistance = 6f;
        [Min(0.1f)] public float harpoonWindup = 0.45f;
        [Min(1f)] public float harpoonSpeed = 18f;
        [Min(0f)] public float harpoonSlowSeconds = 1.25f;
        [Range(0.1f, 1f)] public float harpoonSpeedMultiplier = 0.55f;

        [Header("Rear matador")]
        [Min(0.1f)] public float rearAppearInterval = 5f;
        [Min(2.5f)] public float rearAppearDistance = 6f;
    }
}
