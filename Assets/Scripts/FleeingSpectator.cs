using UnityEngine;

namespace BullFighting
{
    sealed class FleeingSpectator : MonoBehaviour
    {
        const float FlightTime = 0.95f;
        const float RunStart = FlightTime + 0.45f;
        const float RunSpeed = 3.6f;
        BullMotor bull;
        CapsuleCollider target;
        Vector3 start, landing, exit, spinAxis, size;
        float age, gateZ;
        bool hit, hasGate;

        public float GateOpening { get; private set; }

        public FleeingSpectator Launch(float depth, bool gate, BullMotor player)
        {
            bull = player;
            size = transform.localScale;
            target = GetComponent<CapsuleCollider>();
            target.isTrigger = true;
            target.enabled = false;
            start = transform.localPosition;
            Vector2 offset = Random.insideUnitCircle * 2f;
            landing = new Vector3(offset.x, transform.localScale.y - 0.02f, offset.y);
            spinAxis = Vector3.Cross(Vector3.up, landing - start).normalized;
            gateZ = depth;
            hasGate = gate;
            exit = new Vector3(0f, landing.y, depth + (gate ? 1.1f : 2f));
            return this;
        }

        public bool Tick(float dt)
        {
            age += dt;
            if (hit || age < FlightTime)
            {
                float t = Mathf.Clamp01(age / FlightTime);
                transform.localPosition = Vector3.Lerp(start, landing, t) + Vector3.up * (18f * t * (1f - t));
                transform.localRotation = Quaternion.AngleAxis(720f * t, spinAxis);
                if (hit) transform.localScale = size * Mathf.SmoothStep(1f, 0f, (t - 0.85f) / 0.15f);
                return !hit || t < 1f;
            }

            float distance = Mathf.Max(0f, age - RunStart) * RunSpeed;
            Vector3 position = Vector3.MoveTowards(landing, exit, distance);
            float remaining = gateZ - position.z;
            GateOpening = Mathf.SmoothStep(0f, 1f, (4f - remaining) / 1.5f);
            target.enabled = remaining > (hasGate ? 0.6f : 2f);
            float tremble = Mathf.Sin(age * 68f);
            float stride = Mathf.Sin(distance * 6f);
            position.x += 0.065f * tremble + 0.13f * stride;
            position.y += Mathf.Abs(stride) * 0.13f;
            // Arenas without doors use a short vault over the north wall.
            if (!hasGate) position.y += 1.8f * Mathf.Clamp01(1f - remaining * remaining / 4f);
            transform.localPosition = position;
            transform.localRotation = Quaternion.Euler(12f, 0f, 8f * tremble + 10f * stride);
            return distance < Vector3.Distance(landing, exit);
        }

        void OnTriggerEnter(Collider other) => TryHit(other);
        void OnTriggerStay(Collider other) => TryHit(other);

        void TryHit(Collider other)
        {
            if (!target.enabled || !bull.DashStep || bull.RageFull || other.gameObject != bull.gameObject) return;
            target.enabled = false;
            hit = true;
            age = 0f;
            start = transform.localPosition;
            Vector3 direction = transform.parent.InverseTransformDirection(bull.DashDirection);
            landing = start + direction * 8f;
            spinAxis = Vector3.Cross(Vector3.up, direction);
            bull.OnDashHit();
        }

        public void Remove()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
