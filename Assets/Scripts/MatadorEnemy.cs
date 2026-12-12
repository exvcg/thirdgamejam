using UnityEngine;

namespace BullFighting
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class MatadorEnemy : MonoBehaviour
    {
        public enum Variant { Basic, Harpoon, Rear }
        public event System.Action Hit;
        public bool InMotion => flight != null;
        MatadorFlight flight;
        BullHitTuning hitSettings;
        const float BodyHeight = 0.9f;
        const float BodyRadius = 0.35f;
        const float MinimumRearDistance = 2.5f;
        static readonly float[] RearAngles = { 0f, 30f, -30f, 60f, -60f, 80f, -80f };

        BullMotor bull;
        MatadorTuning settings;
        Rigidbody body;
        CapsuleCollider hitbox;
        GameObject cape;
        MatadorHarpoon harpoon;
        LineRenderer aimLine;
        Vector2 arenaRadii;
        Vector3 spawn, from, to;
        float nextTaunt, nextHop, moveStarted;
        float nextSpecial, throwAt;
        Vector3 harpoonOrigin, harpoonDirection;
        bool aimingHarpoon;
        int hopsInPattern;
        public int Health { get; private set; }
        public Variant Kind { get; private set; }
        float HopDuration => settings.hopInterval * 0.7f;

        internal void Initialize(MatadorTuning tuning, BullMotor player, GameObject redCape, Vector2 radii,
            BullHitTuning hit, MatadorHarpoon projectile, LineRenderer harpoonAim)
        {
            settings = tuning;
            hitSettings = hit;
            bull = player;
            cape = redCape;
            harpoon = projectile;
            aimLine = harpoonAim;
            arenaRadii = radii;
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            hitbox = GetComponent<CapsuleCollider>();
            hitbox.isTrigger = true;
            hitbox.radius = BodyRadius;
            hitbox.height = 2f * BodyHeight;
            spawn = body.position;
            Despawn();
        }

        internal void Despawn()
        {
            flight = null;
            StopAiming();
            harpoon.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        internal bool TrySpawn(Variant variant)
        {
            Vector3 position = spawn;
            if (variant == Variant.Rear && !TryFindRearPosition(out position)) return false;
            if (variant == Variant.Harpoon)
            {
                float side = bull.Position.x < transform.parent.position.x ? 1f : -1f;
                position = transform.parent.position + new Vector3(side * arenaRadii.x * 0.5f, BodyHeight, 0f);
            }

            Kind = variant;
            Health = Random.Range(settings.minimumHealth, Mathf.Max(settings.minimumHealth, settings.maximumHealth) + 1);
            // Reactivating a Rigidbody reads its initial pose from the transform.
            transform.position = position;
            cape.SetActive(false);
            nextTaunt = Time.fixedTime + settings.tauntInterval;
            nextSpecial = Time.fixedTime + (variant == Variant.Harpoon ? settings.harpoonInterval : settings.rearAppearInterval);
            StartHopping(position);
            gameObject.SetActive(true);
            body.position = position;
            FaceBull(position);
            return true;
        }

        void StartHopping(Vector3 position)
        {
            flight = null;
            hitbox.enabled = true;
            hopsInPattern = 0;
            SetHopOrigin(position);
        }

        void SetHopOrigin(Vector3 position)
        {
            from = to = position;
            moveStarted = Time.fixedTime - settings.hopInterval;
            nextHop = Time.fixedTime + settings.hopInterval;
        }

        void FixedUpdate()
        {
            if (InMotion)
            {
                body.MovePosition(flight.Position);
                if (flight.Progress >= 1f)
                {
                    if (Health == 0) Despawn();
                    else StartHopping(flight.Position);
                }
                return;
            }

            cape.SetActive(bull.Provoked);
            if (aimingHarpoon)
            {
                if (Time.fixedTime >= throwAt)
                {
                    StopAiming();
                    harpoon.Launch(settings, harpoonOrigin, harpoonDirection, 2f * arenaRadii.magnitude);
                    nextSpecial = Time.fixedTime + settings.harpoonInterval;
                    nextHop = Time.fixedTime + settings.hopInterval;
                }
                return;
            }

            if (Time.fixedTime < moveStarted + HopDuration)
            {
                MoveInArc(HopDuration, settings.hopHeight);
                return;
            }

            if (!bull.Provoked)
            {
                if (Time.fixedTime >= nextSpecial && TryStartSpecial()) return;
                if (Time.fixedTime >= nextTaunt)
                {
                    body.MovePosition(to);
                    bull.BeginTaunt(transform, settings.ragePerTaunt);
                    cape.SetActive(true);
                    nextTaunt = Time.fixedTime + settings.tauntInterval;
                    return;
                }
            }

            Hop();
        }

        void StopAiming()
        {
            aimingHarpoon = false;
            aimLine.enabled = false;
        }

        bool TryStartSpecial()
        {
            if (Kind == Variant.Harpoon && !harpoon.gameObject.activeSelf)
            {
                // Aim during the windup so the player can move out of the line.
                Vector3 target = bull.Position;
                Vector3 origin = new Vector3(to.x, target.y, to.z);
                Vector3 offset = target - origin;
                if (offset.sqrMagnitude < settings.harpoonMinimumDistance * settings.harpoonMinimumDistance) return false;

                harpoonDirection = offset.normalized;
                harpoonOrigin = origin;
                aimLine.SetPosition(0, origin);
                aimLine.SetPosition(1, target);
                aimLine.enabled = true;
                body.MovePosition(to);
                FaceBull(to);
                throwAt = Time.fixedTime + settings.harpoonWindup;
                aimingHarpoon = true;
                return true;
            }

            if (Kind != Variant.Rear || !TryFindRearPosition(out Vector3 position)) return false;
            body.position = position;
            FaceBull(position);
            SetHopOrigin(position);
            nextSpecial = Time.fixedTime + settings.rearAppearInterval;
            return true;
        }

        bool TryFindRearPosition(out Vector3 position)
        {
            Vector3 rear = -bull.Velocity;
            rear.y = 0f;
            if (rear.sqrMagnitude < 0.01f) rear = -bull.Forward;
            rear.Normalize();
            Vector3 origin = bull.Position;
            origin.y = spawn.y;

            // Use a rear diagonal or a shorter distance when the wall blocks the preferred spot.
            foreach (float angle in RearAngles)
            {
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * rear;
                for (int step = 0; step <= 3; step++)
                {
                    float distance = Mathf.Lerp(settings.rearAppearDistance, MinimumRearDistance, step / 3f);
                    position = origin + direction * distance;
                    if (IsInsideArena(position)) return true;
                }
            }
            position = default;
            return false;
        }

        void FaceBull(Vector3 position)
        {
            Vector3 heading = bull.Position - position;
            heading.y = 0f;
            if (heading.sqrMagnitude > 0.0001f) body.rotation = Quaternion.LookRotation(heading);
        }

        bool IsInsideArena(Vector3 position)
        {
            // Leave clearance for the matador's hitbox.
            Vector3 offset = position - transform.parent.position;
            float x = offset.x / (arenaRadii.x - 1f);
            float z = offset.z / (arenaRadii.y - 1f);
            return x * x + z * z <= 1f;
        }

        void Hop()
        {
            if (Time.fixedTime >= nextHop)
            {
                from = to;
                float distance = settings.stepDistance;
                if (hopsInPattern == 2) distance *= settings.largeStepMultiplier;
                hopsInPattern = (hopsInPattern + 1) % 3;
                float angle = Random.value * Mathf.PI * 2f;
                var step = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (!IsInsideArena(from + step))
                {
                    Vector3 offset = from - transform.parent.position;
                    step = Vector3.ClampMagnitude(new Vector3(-offset.x, 0f, -offset.z), distance);
                }
                to = from + step;
                moveStarted = Time.fixedTime;
                nextHop = moveStarted + settings.hopInterval;
            }
            MoveInArc(HopDuration, settings.hopHeight);
        }

        void MoveInArc(float duration, float height)
        {
            float t = Mathf.Clamp01((Time.fixedTime - moveStarted) / duration);
            Vector3 position = Vector3.Lerp(from, to, t);
            position.y += 4f * height * t * (1f - t);
            body.MovePosition(position);
        }

        void OnTriggerEnter(Collider other) => TryHit(other);
        void OnTriggerStay(Collider other) => TryHit(other);

        void TryHit(Collider other)
        {
            if (InMotion || !other.attachedRigidbody || other.attachedRigidbody.gameObject != bull.gameObject) return;
            if (bull.Provoked)
            {
                bull.EndTaunt();
                cape.SetActive(false);
                return;
            }
            if (!bull.DashStep) return;
            Health--;
            StopAiming();
            if (Health == 0) harpoon.gameObject.SetActive(false);
            cape.SetActive(false);
            hitbox.enabled = false;
            var center = transform.parent.position + Vector3.up * BodyHeight;
            flight = new MatadorFlight(hitSettings, body.position, center, bull.DashDirection, arenaRadii, BodyRadius);
            bull.BeginCircle(flight);
            Hit?.Invoke();
        }
    }
}
