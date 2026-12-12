using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Hit Tuning")]
    public sealed class BullHitTuning : ScriptableObject
    {
        [Range(0f, 0.5f)] public float hitStopSeconds = 0.08f;

        [Header("Camera zoom")]
        [Tooltip("Fraction of the current orthographic size to remove on impact.")]
        [Range(0f, 0.5f)] public float zoomAmount = 0.16f;
        [Range(0f, 1f)] public float zoomSeconds = 0.3f;

        [Header("Camera shake")]
        [Tooltip("Maximum camera displacement in world units.")]
        [Range(0f, 1f)] public float shakeAmplitude = 0.18f;
        [Range(0f, 1f)] public float shakeSeconds = 0.2f;
        [Range(1f, 40f)] public float shakeFrequency = 18f;

        [Header("Matador knockback")]
        [Tooltip("Impact to landing and one bull lap, excluding hit stop.")]
        [Min(0.2f)] public float totalSeconds = 3.6f;
        [Tooltip("Wall bounce to landing. The remaining time is spent reaching the wall.")]
        [Min(0.1f)] public float flightSeconds = 3.4f;
        [Min(0f)] public float flightHeight = 4.5f;
        [Min(1f)] public float landingDistance = 4f;

        [Header("Bull walk")]
        [Range(0.8f, 3f)] public float circleRadius = 1.35f;

        void OnValidate()
        {
            flightSeconds = Mathf.Clamp(flightSeconds, 0.1f, totalSeconds - 0.02f);
        }
    }
}
