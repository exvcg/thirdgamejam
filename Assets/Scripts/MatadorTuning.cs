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
        [Min(0)] public int ragePerTaunt = 50;

        [Header("Hop")]
        [Min(0.1f)] public float hopInterval = 0.5f;
        [Min(0.1f)] public float stepDistance = 1f;
        [Min(1f)] public float largeStepMultiplier = 5f;
        [Min(0f)] public float hopHeight = 0.35f;

        [Header("Wall impact and landing")]
        [Min(1f)] public float knockbackSpeed = 24f;
        [Min(0.1f)] public float flightSeconds = 2f;
        [Min(0f)] public float flightHeight = 4f;
        [Min(0f)] public float landingRadius = 4f;
    }
}
