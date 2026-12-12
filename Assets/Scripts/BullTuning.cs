using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Bull Tuning")]
    public sealed class BullTuning : ScriptableObject
    {
        [Header("Drive")]
        [Range(5, 40)] public float acceleration = 22f;
        [Range(4, 22)] public float maxSpeed = 13f;
        [Range(0.1f, 4)] public float forwardFriction = 0.8f;
        [Range(0.2f, 12)] public float lateralFriction = 2.5f;
        [Min(0.02f)] public float dashSeconds = 2f;
        [Range(0.5f, 5f)] public float dashSpeedMultiplier = 1f;

        [Header("Rage")]
        [Min(0)] public float startingRage = 100f;
        [Min(1)] public float maxRage = 300f;
        [Min(0)] public float ragePerMovingSecond = 1f;
        [Min(0)] public float ragePerDash = 10f;
        [Min(0)] public float rageReductionPerHit = 50f;
        [Min(1)] public float maxRageSpeed = 30f;

        [Header("Steering")]
        [Range(2, 30)] public float turnAcceleration = 13f;
        [Range(0.5f, 10)] public float angularFriction = 3f;
        [Min(0.1f)] public float maxAngularSpeed = 4f;
        [Range(0.5f, 6f)] public float minTurnRadius = 2f;
        [Range(0, 1)] public float steeringAtMaxSpeed = 0.45f;
        [Min(0)] public float mouseDeadZone = 0.4f;

        [Header("Wall impact")]
        [Range(0, 1)] public float reboundRatio = 0.65f;
        [Min(0)] public float minimumReboundSpeed = 3f;
        [Range(0, 5)] public float recoilSeconds = 2f;
    }
}
