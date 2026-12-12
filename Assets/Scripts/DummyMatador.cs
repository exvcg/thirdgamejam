using UnityEngine;

namespace BullFighting
{
    public sealed class DummyMatador : MonoBehaviour
    {
        public event System.Action Hit;
        public event System.Action<Vector3> WallHit;
        public bool InMotion => flight != null;
        MatadorFlight flight;
        BullHitTuning tuning;
        Vector3 spawn;
        Transform model, shadow;
        Vector2 radii;

        public void Initialize(BullHitTuning settings, Transform visual, Transform groundShadow, Vector2 arenaRadii)
        {
            tuning = settings;
            model = visual;
            shadow = groundShadow;
            radii = arenaRadii;
            spawn = transform.position;
        }

        void OnTriggerEnter(Collider other) => TryHit(other);
        void OnTriggerStay(Collider other) => TryHit(other);

        void TryHit(Collider other)
        {
            if (InMotion || !tuning || !other.attachedRigidbody ||
                !other.attachedRigidbody.TryGetComponent<BullMotor>(out var bull) || bull.RageFull || !bull.IsDashContact(other)) return;

            var center = transform.parent.position + Vector3.up * 0.9f;
            flight = new MatadorFlight(tuning, transform.position + Vector3.up * 0.9f,
                center, bull.DashDirection, radii, 0.3f);
            bull.CelebrateHit(tuning.lapSeconds, bull.DashDirection);
            Hit?.Invoke();
        }

        void FixedUpdate()
        {
            if (!InMotion) return;
            float t = flight.AirProgress;
            var position = flight.Position;
            position.y = spawn.y;
            transform.position = position;
            if (flight.TryConsumeWallHit(out var point)) WallHit?.Invoke(point);
            model.localPosition = Vector3.up * (0.9f + flight.Height);
            model.localRotation = Quaternion.AngleAxis(360f * t, flight.tumbleAxis);
            shadow.localScale = Vector3.Lerp(new Vector3(0.95f, 0.01f, 0.65f),
                new Vector3(0.5f, 0.01f, 0.35f), 4f * t * (1f - t));
            if (flight.Progress >= 1f) flight = null;
        }

        public void ResetDummy()
        {
            transform.position = spawn;
            Settle();
        }

        internal Collider StandForFinalCharge()
        {
            Settle();
            return GetComponent<CapsuleCollider>();
        }

        void Settle()
        {
            flight = null;
            model.localPosition = Vector3.up * 0.9f;
            model.localRotation = Quaternion.identity;
            shadow.localScale = new Vector3(0.95f, 0.01f, 0.65f);
        }
    }
}
