using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Matador Tuning")]
    public sealed class MatadorTuning : ScriptableObject
    {
        [Header("Starting health (inclusive)")]
        [Min(1)] public int minimumHealth = 3;
        [Min(1)] public int maximumHealth = 5;
        [Min(1)] public int counterHealth = 1;

        [Header("Taunt")]
        [Min(0.1f)] public float tauntInterval = 10f;
        [Min(0.1f)] public float tauntDuration = 2f;
        [Min(0.1f)] public float basicTauntRadius = 8f;

        [Header("Giant matador")]
        [Min(1f)] public float giantScale = 2.5f;
        [Min(0.1f)] public float giantClashSeconds = 0.7f;
        [Min(0.1f)] public float giantRestSeconds = 4f;
        [Min(0.1f)] public float giantTauntInterval = 20f;

        [Header("Pattern recovery")]
        [Min(0f)] public float patternRecoverySeconds = 1f;

        [Header("Hop")]
        [Min(0.1f)] public float hopInterval = 0.5f;
        [Min(0.1f)] public float stepDistance = 1f;
        [Min(0)] public int smallStepsBeforeLargeStep = 3;
        [Min(1f)] public float largeStepMultiplier = 5f;
        [Min(0f)] public float hopHeight = 0.35f;

        [Header("Shotgun matador")]
        [Min(0.1f)] public float shotgunInterval = 4f;
        [Min(1f)] public float shotgunMinimumDistance = 6f;
        [Min(0.1f)] public float shotgunWindup = 1.5f;
        [Min(1f)] public float shotgunRange = 32f;
        [Range(1f, 179f)] public float shotgunAngle = 40f;
        [Min(0)] public int ragePerShotgunHit = 30;

        [Header("Confuse matador")]
        [Min(0.1f)] public float dartInterval = 1f;
        [Min(1f)] public float dartMinimumDistance = 6f;
        [Min(0.1f)] public float dartWindup = 0.45f;
        [Min(1f)] public float dartSpeed = 27f;
        [UnityEngine.Serialization.FormerlySerializedAs("harpoonTurnLockSeconds")]
        [UnityEngine.Serialization.FormerlySerializedAs("dartTurnLockSeconds")]
        [Min(0f)] public float confusionSeconds = 5f;

        [Header("Joker matador")]
        [Min(0.1f)] public float zoneInterval = 7f;
        [Min(0.1f)] public float zoneFlightSeconds = 0.6f;
        [Min(0.5f)] public float zoneRadius = 4f;
        [Min(0.1f)] public float zoneDuration = 4f;

        [Header("Ninja matador")]
        [Min(0.1f)] public float ninjaRecoverySeconds = 4f;
        [Min(1f)] public float shurikenSpeed = 23.4f;
        [Min(0)] public int ragePerShurikenHit = 10;
    }
}
