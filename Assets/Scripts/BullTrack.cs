using UnityEngine;

namespace BullFighting
{
    // The celebration follows a wider oval than the chalk marking.
    internal sealed class BullTrack
    {
        readonly Vector3[] points;
        readonly float[] distances;
        public readonly Vector3 Center;
        public readonly Vector2 MarkingRadii;
        public float Length => distances[points.Length];
        const float LaneScale = 1.1f;
        public float MarkingLength => Length / LaneScale;

        public BullTrack(Vector3 center, Vector3[] vertices)
        {
            Center = center;
            foreach (var vertex in vertices)
            {
                var delta = vertex - center;
                MarkingRadii = Vector2.Max(MarkingRadii, new Vector2(Mathf.Abs(delta.x), Mathf.Abs(delta.z)));
            }
            points = new Vector3[vertices.Length];
            for (int i = 0; i < points.Length; i++)
                points[i] = center + (vertices[i] - center) * LaneScale;
            distances = new float[points.Length + 1];
            for (int i = 0; i < points.Length; i++)
                distances[i + 1] = distances[i] + Vector3.Distance(points[i], Next(i));
        }

        Vector3 Next(int i) => points[(i + 1) % points.Length];

        public float NearestDistance(Vector3 position)
        {
            float best = float.PositiveInfinity;
            float distance = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 edge = Next(i) - points[i];
                Vector3 offset = position - points[i];
                float t = Mathf.Clamp01(Vector3.Dot(offset, edge) / edge.sqrMagnitude);
                float error = (offset - edge * t).sqrMagnitude;
                if (error >= best) continue;
                best = error;
                distance = Mathf.Lerp(distances[i], distances[i + 1], t);
            }
            return distance;
        }

        public Vector3 ClockwiseTangent(float distance) =>
            (Sample(distance - 0.1f) - Sample(distance + 0.1f)).normalized;

        public float TauntArcLength(float start, Vector3 target)
        {
            // Skip a crossing only if the bull would already overlap the target.
            const float clearance = 2.1f;
            var axis = Vector3.ProjectOnPlane(target - Center, Vector3.up);
            if (axis.sqrMagnitude < 0.0001f) return 0f;
            var normal = Vector3.Cross(Vector3.up, axis.normalized);
            float best = Length;
            for (int i = 0; i < points.Length; i++)
            {
                float a = Vector3.Dot(points[i] - Center, normal);
                float b = Vector3.Dot(Next(i) - Center, normal);
                if ((a > 0f) == (b > 0f)) continue;
                float t = a / (a - b);
                var crossing = Vector3.Lerp(points[i], Next(i), t);
                if ((crossing - Center - axis).sqrMagnitude < clearance * clearance) continue;
                float exit = Mathf.Lerp(distances[i], distances[i + 1], t);
                float arc = Mathf.Repeat(start - exit, Length);
                if (Length - arc < 0.001f) return 0f;
                best = Mathf.Min(best, arc);
            }
            return best < Length ? best : 0f;
        }

        public float ClockwiseArcLength(float start, float degrees)
        {
            // Intersect the requested exit ray with the oval, not a fraction of its perimeter.
            Vector3 normal = Quaternion.AngleAxis(degrees + 90f, Vector3.up) * (Sample(start) - Center);
            for (int i = 0; i < points.Length; i++)
            {
                float a = Vector3.Dot(points[i] - Center, normal);
                float b = Vector3.Dot(Next(i) - Center, normal);
                if (a <= 0f || b > 0f) continue;
                float exit = Mathf.Lerp(distances[i], distances[i + 1], a / (a - b));
                return Mathf.Repeat(start - exit, Length);
            }
            return Length * degrees / 360f;
        }

        public Vector3 Sample(float distance)
        {
            distance = Mathf.Repeat(distance, Length);
            int i = 0;
            while (i < points.Length - 1 && distances[i + 1] < distance) i++;
            float t = Mathf.InverseLerp(distances[i], distances[i + 1], distance);
            return Vector3.Lerp(points[i], Next(i), t);
        }
    }
}
