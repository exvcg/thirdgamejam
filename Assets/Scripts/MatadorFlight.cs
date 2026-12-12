using UnityEngine;

namespace BullFighting
{
    public sealed class MatadorFlight
    {
        readonly double started;
        readonly float duration, wallTime, height;
        readonly Vector3 start, wall, landing;
        Vector3? pendingWallHit;
        readonly bool knockout;
        readonly Vector3 launchDirection;
        public readonly Vector3 tumbleAxis;

        float Elapsed => (float)(Time.fixedTimeAsDouble - started) + 0.000001f;
        public float Progress => Mathf.Clamp01(Elapsed / duration);
        internal bool AtWall => Elapsed >= wallTime;
        internal Vector3 Wall => wall;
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

        // Solve the positive ray intersection with the oval, even at a gate or broken panel.
        internal static float DistanceToEdge(Vector3 offset, Vector3 direction, Vector2 radii)
        {
            var start = new Vector2(offset.x / radii.x, offset.z / radii.y);
            var step = new Vector2(direction.x / radii.x, direction.z / radii.y);
            float dot = Vector2.Dot(start, step);
            float discriminant = dot * dot + step.sqrMagnitude * (1f - start.sqrMagnitude);
            return Mathf.Max(0f, (Mathf.Sqrt(Mathf.Max(0f, discriminant)) - dot) / step.sqrMagnitude);
        }

        internal bool TryConsumeWallHit(out Vector3 point)
        {
            point = pendingWallHit.GetValueOrDefault();
            if (!pendingWallHit.HasValue || Elapsed < wallTime) return false;
            pendingWallHit = null;
            return true;
        }

        public MatadorFlight(BullHitTuning settings, Vector3 position, Vector3 ground, Vector3 direction,
            Vector2 radii, float bodyRadius, bool knockout = false, bool useFence = false, bool landAtCenter = false)
        {
            started = Time.fixedTimeAsDouble;
            float step = Time.fixedDeltaTime;
            duration = Mathf.Max(2, Mathf.RoundToInt(settings.totalSeconds / step)) * step;
            this.knockout = knockout;
            start = position;
            var origin = new Vector3(position.x, ground.y, position.z);
            var center = ground;
            const float margin = 2.55f;
            Vector3 InsideArena(Vector3 point)
            {
                var offset = point - center;
                float radius = new Vector2(offset.x / radii.x, offset.z / radii.y).magnitude;
                float limit = 1f - margin / Mathf.Min(radii.x, radii.y);
                return radius > limit ? center + offset * (limit / radius) : point;
            }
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
            if (useFence) distance = DistanceToEdge(origin - center, direction, radii);
            else foreach (var hit in Physics.SphereCastAll(origin, bodyRadius, direction, distance,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody || hit.distance >= distance) continue;
                distance = hit.distance;
                pendingWallHit = hit.point;
            }
            wall = origin + direction * distance;
            if (useFence) pendingWallHit = wall;
            var inward = (center - wall).normalized;
            var bounce = Quaternion.AngleAxis(Random.Range(-35f, 35f), Vector3.up) * inward;
            landing = landAtCenter ? center : InsideArena(wall + bounce * (settings.landingDistance * Random.Range(0.75f, 1.25f)));
            tumbleAxis = Vector3.Cross(Vector3.up, bounce).normalized;
        }
    }
}
