using UnityEngine;

namespace BullFighting
{
    static class SpectatorTrail
    {
        static Material material;

        public static TrailRenderer Begin(Transform body)
        {
            if (!material) material = Resources.Load<Material>("MatadorDashStreak");
            var anchor = new GameObject("Spectator trail").transform;
            anchor.SetParent(body, false);
            var trail = anchor.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.time = 0.16f;
            trail.minVertexDistance = 0.08f;
            trail.numCapVertices = 3;
            trail.startWidth = 0.19f;
            trail.endWidth = 0f;
            trail.startColor = new Color(1f, 0.95f, 0.82f, 0.58f);
            trail.endColor = new Color(1f, 0.83f, 0.6f, 0f);
            return trail;
        }

        public static void End(ref TrailRenderer trail, bool fade = true)
        {
            if (!trail) return;
            trail.emitting = false;
            // Let the last segment fade independently of the disappearing spectator.
            trail.transform.SetParent(trail.transform.parent.parent, true);
            if (!fade) trail.Clear();
            Object.Destroy(trail.gameObject, fade ? trail.time : 0f);
            trail = null;
        }
    }

    readonly struct SpectatorFlight
    {
        static readonly Plane[] planes = new Plane[6];
        readonly Vector3 start, velocity, axis;
        readonly Quaternion rotation;
        readonly float spin;

        public SpectatorFlight(Transform body, Vector3 direction, float speed, float spin)
        {
            start = body.localPosition;
            rotation = body.localRotation;
            velocity = direction * speed;
            axis = Vector3.Cross(Vector3.up, direction);
            this.spin = spin;
        }

        public bool Tick(Transform body, float age, Camera camera)
        {
            // Ease out of the initial lift while continuing to clear the stands.
            float lift = 6f * (1f - Mathf.Exp(-2f * age)) + 6f * age;
            // Slow horizontal travel on long flights so even a head-on shoulder
            // camera sees the spectator clear the top of the frame.
            float travel = age <= 1f ? age : 2f - Mathf.Exp(1f - age);
            body.localPosition = start + velocity * travel + Vector3.up * lift;
            body.localRotation = Quaternion.AngleAxis(spin * age, axis) * rotation;

            // Enclose the head and capsule at every rotation, even during camera zooms.
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            float radius = body.lossyScale.y + body.lossyScale.x;
            var bounds = new Bounds(body.position, Vector3.one * (2f * radius));
            return GeometryUtility.TestPlanesAABB(planes, bounds);
        }
    }

    sealed class FleeingSpectator : MonoBehaviour
    {
        const float FlightTime = 0.95f;
        const float RunStart = FlightTime + 0.45f;
        const float RunSpeed = 3.6f;
        BullMotor bull;
        CapsuleCollider target;
        Vector3 start, landing, approach, exit, spinAxis;
        SpectatorFlight flight;
        TrailRenderer trail;
        float age, approachDistance, distanceToDoor;
        bool hit;
        ArenaGates.Door door;
        Quaternion runFacing, exitFacing;

        public FleeingSpectator Initialize(BullMotor player)
        {
            bull = player;
            target = GetComponent<CapsuleCollider>();
            target.isTrigger = true;
            target.enabled = false;
            return this;
        }

        public void Launch(float depth, ArenaGates gates)
        {
            trail = SpectatorTrail.Begin(transform);
            start = transform.localPosition;
            Vector2 reach = gates != null ? gates.Radii * 0.4f : Vector2.one * 2f;
            Vector2 offset = Vector2.Scale(Random.insideUnitCircle, reach);
            landing = new Vector3(offset.x, transform.localScale.y - 0.02f, offset.y);
            spinAxis = Vector3.Cross(Vector3.up, landing - start).normalized;
            door = gates?.NearestDoor(landing);
            Vector3 threshold = door?.center ?? Vector3.forward * depth;
            threshold.y = landing.y;
            // Approach straight on so diagonal runs clear the open leaf.
            Vector3 outward = door != null ? door.center.normalized : Vector3.forward;
            float straight = door != null ? 3.5f : 0f;
            approach = threshold - outward * straight;
            approachDistance = Vector3.Distance(landing, approach);
            distanceToDoor = approachDistance + straight;
            runFacing = Quaternion.LookRotation(approach - landing);
            exitFacing = Quaternion.LookRotation(outward);
            exit = threshold + outward * (door != null ? 1.1f : 2f);
        }

        public bool Tick(float dt)
        {
            age += dt;
            if (hit)
            {
                if (flight.Tick(transform, age, bull.viewCamera)) return true;
                SpectatorTrail.End(ref trail);
                return false;
            }
            if (age < FlightTime)
            {
                float t = Mathf.Clamp01(age / FlightTime);
                transform.localPosition = Vector3.Lerp(start, landing, t) + Vector3.up * (18f * t * (1f - t));
                transform.localRotation = Quaternion.AngleAxis(720f * t, spinAxis);
                return true;
            }

            if (trail) SpectatorTrail.End(ref trail);
            float distance = Mathf.Max(0f, age - RunStart) * RunSpeed;
            float finalLeg = distance - approachDistance;
            Vector3 position = finalLeg < 0f
                ? Vector3.MoveTowards(landing, approach, distance)
                : Vector3.MoveTowards(approach, exit, finalLeg);
            Quaternion facing = Quaternion.Slerp(runFacing, exitFacing, Mathf.InverseLerp(-0.5f, 0.5f, finalLeg));
            float remaining = distanceToDoor - distance;
            door?.Swing(95f * Mathf.SmoothStep(0f, 1f, (4f - remaining) / 1.5f));
            target.enabled = remaining > (door != null ? 0.6f : 2f);
            float tremble = Mathf.Sin(age * 68f);
            float stride = Mathf.Sin(distance * 6f);
            position += facing * Vector3.right * (0.065f * tremble + 0.13f * stride);
            position.y += Mathf.Abs(stride) * 0.13f;
            // Arenas without doors use a short vault over the north wall.
            if (door == null) position.y += 1.8f * Mathf.Clamp01(1f - remaining * remaining / 4f);
            transform.localPosition = position;
            transform.localRotation = facing * Quaternion.Euler(12f, 0f, 8f * tremble + 10f * stride);
            return finalLeg < Vector3.Distance(approach, exit);
        }

        void OnTriggerEnter(Collider other) => TryHit(other);
        void OnTriggerStay(Collider other) => TryHit(other);

        void TryHit(Collider other)
        {
            if (!target.enabled || !bull.DashStep || bull.RageFull || other.gameObject != bull.gameObject) return;
            KnockAway(bull.DashDirection);
        }

        public void KnockAway(Vector3 worldDirection)
        {
            if (hit) return;
            target.enabled = false;
            hit = true;
            if (!trail) trail = SpectatorTrail.Begin(transform);
            age = 0f;
            Vector3 direction = transform.parent.InverseTransformDirection(worldDirection.normalized);
            flight = new SpectatorFlight(transform, direction, 24f, 720f);
            bull.OnDashHit();
        }

        public void Remove()
        {
            door?.Swing(0f);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
