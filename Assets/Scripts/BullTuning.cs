using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Bull Tuning")]
    public sealed class BullTuning : ScriptableObject
    {
        [Header("Drive")]
        [Range(0, 13)] public float launchSpeed = 7.5f;
        [Range(5, 40)] public float acceleration = 9.75f;
        [Range(10, 80)] public float brakeDeceleration = 36f;
        [Range(4, 22)] public float maxSpeed = 19.5f;
        [Range(0.1f, 4)] public float forwardFriction = 0.8f;
        [Range(0.2f, 12)] public float lateralFriction = 2.5f;
        [Min(0.02f)] public float dashSeconds = 0.26f;
        [Min(0.1f)] public float baseDashDistance = 5f;
        [Min(0.1f)] public float maxDashDistance = 6.5f;
        [Min(1f)] public float maxDashDistanceRage = 250f;

        [Header("Rage")]
        [Min(0)] public float startingRage = 100f;
        [Min(1)] public float maxRage = 300f;
        [Min(0)] public float ragePerMovingSecond = 1f;
        [Min(0)] public float ragePerDash = 10f;
        [Min(0)] public float ragePerWallHit = 30f;
        [Min(0)] public float rageReductionPerHit = 50f;
        [Tooltip("스탠딩 관중이나 도망가는 관중을 맞혔을 때 한 명당 감소하는 분노입니다.")]
        [Min(0)] public float rageReductionPerSpectator = 2f;
        [Min(1)] public float stage2Rage = 150f;
        [Min(1)] public float stage3Rage = 200f;
        [Min(1)] public float stage2Speed = 33f;
        [Min(1)] public float maxRageSpeed = 45f;

        [Header("Steering")]
        [Range(2, 30)] public float turnAcceleration = 13f;
        [Range(0.5f, 10)] public float angularFriction = 3f;
        [Min(0.1f)] public float maxAngularSpeed = 4f;
        [Range(0.5f, 6f)] public float minTurnRadius = 2f;
        [Range(0.1f, 1.5f)] public float rearFollowDistance = 0.75f;
        [Range(0f, 35f)] public float maxBodyBend = 24f;
        [Range(0, 1)] public float steeringAtMaxSpeed = 0.45f;
        [Min(0)] public float mouseDeadZone = 0.4f;

        [Header("Wall impact")]
        [Range(0, 1)] public float reboundRatio = 0.65f;
        [Min(0)] public float minimumReboundSpeed = 3f;
        [Range(0, 5)] public float recoilSeconds = 0.75f;
        [Range(0, 5)] public float shotgunRecoilSeconds = 1.5f;
    }
}
