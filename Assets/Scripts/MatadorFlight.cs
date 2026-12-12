using UnityEngine;

namespace BullFighting
{
    // Both actors sample the same physics clock. Neither depends on script execution order.
    public sealed class MatadorFlight
    {
        readonly double started;
        readonly float duration, wallTime, height;
        readonly Vector3 start, wall, landing;
        readonly bool knockout;
        readonly Vector3 launchDirection;
        public readonly Vector3 tumbleAxis;
        public readonly Vector3 circleCenter;
        public readonly float circleRadius;

        float Elapsed => (float)(Time.fixedTimeAsDouble - started) + 0.000001f;
        public float Progress => Mathf.Clamp01(Elapsed / duration);
        public float AirProgress => Mathf.Clamp01((Elapsed - wallTime) / (duration - wallTime));
        public float Height => knockout
            ? height * Progress * (2f - Progress)
            : 4f * height * AirProgress * (1f - AirProgress);
        public Vector3 Position
        {
            get
            {
                if (knockout) return start + launchDirection * (4f * Progress) + Vector3.up * Height;
                return Elapsed < wallTime
                    ? Vector3.Lerp(start, wall, Elapsed / wallTime)
                    : Vector3.Lerp(wall, landing, AirProgress) + Vector3.up * Height;
            }
        }

        public MatadorFlight(BullHitTuning settings, Vector3 position, Vector3 ground, Vector3 direction,
            Vector2 radii, float bodyRadius, bool knockout = false)
        {
            started = Time.fixedTimeAsDouble;
            float step = Time.fixedDeltaTime;
            duration = Mathf.Max(2, Mathf.RoundToInt(settings.totalSeconds / step)) * step;
            this.knockout = knockout;
            circleRadius = settings.circleRadius;
            start = position;
            var origin = new Vector3(position.x, ground.y, position.z);
            var center = ground;
            float margin = circleRadius + 1.2f;
            Vector3 InsideArena(Vector3 point)
            {
                var offset = point - center;
                float radius = new Vector2(offset.x / radii.x, offset.z / radii.y).magnitude;
                float limit = 1f - margin / Mathf.Min(radii.x, radii.y);
                return radius > limit ? center + offset * (limit / radius) : point;
            }
            circleCenter = InsideArena(origin);
            if (knockout)
            {
                // Finish at the apex, without a wall sweep or a return to the arena.
                launchDirection = direction;
                height = settings.knockoutHeight;
                tumbleAxis = Vector3.Cross(Vector3.up, direction).normalized;
                return;
            }
            wallTime = Mathf.Clamp(Mathf.RoundToInt((duration - settings.flightSeconds) / step) * step, step, duration - step);
            height = settings.flightHeight;
            float distance = 2f * radii.magnitude;
            foreach (var hit in Physics.SphereCastAll(origin, bodyRadius, direction, distance,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.rigidbody) distance = Mathf.Min(distance, hit.distance);
            }
            wall = origin + direction * distance;
            var inward = (center - wall).normalized;
            var bounce = Quaternion.AngleAxis(Random.Range(-35f, 35f), Vector3.up) * inward;
            landing = InsideArena(wall + bounce * (settings.landingDistance * Random.Range(0.75f, 1.25f)));
            tumbleAxis = Vector3.Cross(Vector3.up, bounce).normalized;
        }
    }
}
