using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Hit Tuning")]
    public sealed class BullHitTuning : ScriptableObject
    {
        [Range(0f, 0.5f)] public float hitStopSeconds = 0.08f;

        [Header("Camera shake")]
        [Tooltip("Maximum camera displacement in world units.")]
        [Range(0f, 1f)] public float shakeAmplitude = 0.18f;
        [Range(0f, 1f)] public float shakeSeconds = 0.2f;
        [Range(1f, 40f)] public float shakeFrequency = 18f;

        [Header("Matador knockback")]
        [Tooltip("Impact to matador landing, excluding hit stop.")]
        [Min(0.2f)] public float totalSeconds = 0.5f;
        [Tooltip("Wall bounce to landing. The remaining time is spent reaching the wall.")]
        [Min(0.1f)] public float flightSeconds = 0.3f;
        [Min(0f)] public float flightHeight = 4.5f;
        [Min(1f)] public float landingDistance = 4f;
        [Tooltip("Vertical distance on a finishing hit. The matador exits without landing.")]
        [Min(1f)] public float knockoutHeight = 30f;

        [Header("Bull lap")]
        [Tooltip("Speed is based on one lap of the chalk ring. Control resumes facing inward at 120 degrees.")]
        [Min(0.5f)] public float lapSeconds = 2.344f;

        void OnValidate()
        {
            flightSeconds = Mathf.Clamp(flightSeconds, 0.1f, totalSeconds - 0.02f);
        }
    }
}
