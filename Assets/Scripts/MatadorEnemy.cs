using UnityEngine;

namespace BullFighting
{
    [DefaultExecutionOrder(-10)] // Set the steering target before BullMotor's physics step.
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class MatadorEnemy : MonoBehaviour
    {
        public enum Variant { Basic, Harpoon, Rear, Counter }
        bool IsCounter => Kind == Variant.Counter;
        bool offeringCape;
        bool clearingCape;
        internal bool CounterHit { get; private set; }
        public event System.Action Hit;
        public event System.Action Dodged;
        public event System.Action DashDodged;
        public bool InMotion => flight != null || flipping;
        bool flipping;
        Quaternion flipFacing;
        Vector3 flipAxis;
        float tauntEnds;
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
        MatadorModel model;
        MatadorDashStreaks streaks;
        MatadorHarpoon harpoon;
        LineRenderer aimLine;
        Vector2 arenaRadii, standardRadii;
        Vector3 spawn, from, to;
        float nextTaunt, nextHop, moveStarted;
        float nextSpecial, throwAt;
        float patternReadyAt;
        Vector3 harpoonOrigin, harpoonDirection;
        bool aimingHarpoon;
        bool harpoonInFlight;
        int hopsInPattern;
        public int Health { get; private set; }
        public int MaxHealth { get; private set; }
        public Vector3 HeadPosition => transform.position + Vector3.up * BodyHeight;

        public Variant Kind { get; private set; }
        float HopDuration => settings.hopInterval * 0.7f;

        internal void Initialize(MatadorTuning tuning, BullMotor player, MatadorModel visual, Vector2 radii, BullHitTuning hit,
            MatadorHarpoon projectile, LineRenderer harpoonAim)
        {
            settings = tuning;
            hitSettings = hit;
            bull = player;
            model = visual;
            harpoon = projectile;
            aimLine = harpoonAim;
            standardRadii = arenaRadii = radii;
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            hitbox = GetComponent<CapsuleCollider>();
            hitbox.isTrigger = true;
            hitbox.radius = BodyRadius;
            hitbox.height = 2f * BodyHeight;
            spawn = body.position;
            streaks = new MatadorDashStreaks(transform);
        }

        internal void Despawn()
        {
            flight = null;
            flipping = false;
            streaks.Stop();
            StopAiming();
            harpoon.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        internal bool TrySpawn(Variant variant, float largeRadius = 0f)
        {
            arenaRadii = largeRadius > 0f ? Vector2.one * largeRadius : standardRadii;
            Vector3 position = spawn;
            if (variant == Variant.Rear && !TryFindRearPosition(out position)) return false;
            if (variant == Variant.Harpoon)
            {
                float side = bull.Position.x < transform.parent.position.x ? 1f : -1f;
                position = transform.parent.position + new Vector3(side * arenaRadii.x * 0.5f, BodyHeight, 0f);
            }

            Kind = variant;
            CounterHit = offeringCape = clearingCape = false;
            Health = MaxHealth = IsCounter ? 1 : Random.Range(settings.minimumHealth, Mathf.Max(settings.minimumHealth, settings.maximumHealth) + 1);
            // Reactivating a Rigidbody reads its initial pose from the transform.
            transform.position = position;
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            gameObject.SetActive(true);
            body.position = position;
            body.rotation = Quaternion.identity;
            if (variant != Variant.Basic) FaceBull(position);
            BeginFight();
            return true;
        }

        internal void BeginFight()
        {
            harpoonInFlight = false;
            patternReadyAt = Time.fixedTime;
            nextTaunt = Time.fixedTime + settings.tauntInterval;
            nextSpecial = Time.fixedTime + (Kind == Variant.Harpoon ? settings.harpoonInterval : settings.rearAppearInterval);
            StartHopping(body.position);
        }

        internal Collider StandForFinalCharge()
        {
            // The arena can be empty after a knockout or while a rear spawn is blocked.
            if (!gameObject.activeSelf || Health == 0) TrySpawn(Variant.Basic);
            streaks.Stop();
            StopAiming();
            harpoon.gameObject.SetActive(false);
            // Finish an existing dodge before enabling body contact again.
            if (!flipping)
            {
                var mark = body.position;
                mark.y = spawn.y;
                body.position = mark;
                StartHopping(mark);
                FaceBull(mark);
            }
            model.Cape.SetActive(true);
            model.Pose(0f, 1f);
            return hitbox;
        }

        void StartHopping(Vector3 position, bool keepPattern = false)
        {
            flight = null;
            flipping = false;
            hitbox.enabled = true;
            if (!keepPattern) hopsInPattern = 0;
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
            if (harpoonInFlight && !harpoon.gameObject.activeSelf)
            {
                harpoonInFlight = false;
                patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
            }

            if (flipping)
            {
                bool sideways = flipAxis.z != 0f;
                float t = sideways ? MoveInArc(0.45f, 1.35f) : MoveInArc(0.65f, 2.8f);
                float spin = Mathf.SmoothStep(0f, 360f, t);
                body.MoveRotation(flipFacing * Quaternion.AngleAxis(spin, flipAxis));
                if (t >= 1f)
                {
                    StartHopping(to, IsCounter);
                    patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
                }
                return;
            }
            if (bull.RageFull)
            {
                FaceBull();
                return;
            }
            if (flight != null)
            {
                body.MovePosition(flight.Position);
                if (Health == 0)
                    body.MoveRotation(Quaternion.AngleAxis(1080f * flight.Progress, flight.tumbleAxis));
                if (flight.Progress >= 1f || (IsCounter && OutsideCamera()))
                {
                    if (Health == 0)
                    {
                        Despawn();
                    }
                    else StartHopping(flight.Position);
                }
                return;
            }

            if (bull.Celebrating)
            {
                // Let the bull finish facing center before another taunt can take over.
                nextTaunt = Mathf.Max(nextTaunt, Time.fixedTime + settings.hopInterval);
                return;
            }
            if (IsCounter && (offeringCape || bull.RushingCape))
            {
                TickCape();
                return;
            }
            if (clearingCape && Vector3.ProjectOnPlane(bull.Position - body.position, Vector3.up).sqrMagnitude > 4f)
                clearingCape = false;
            if (!clearingCape && !bull.Dashing && (!IsCounter || !bull.AtDashSpeed) && TrySideFlip()) return;
            if (bull.Provoked)
            {
                if (Time.fixedTime >= tauntEnds)
                {
                    EndTaunt();
                    StartHopping(body.position);
                }
                else FaceBull();
                return;
            }
            if (aimingHarpoon)
            {
                if (Time.fixedTime >= throwAt)
                {
                    StopAiming();
                    harpoon.Launch(settings, harpoonOrigin, harpoonDirection, 2f * arenaRadii.magnitude);
                    harpoonInFlight = true;
                    nextSpecial = Time.fixedTime + settings.harpoonInterval;
                    nextHop = Time.fixedTime + settings.hopInterval;
                }
                return;
            }

            bool capeDue = IsCounter && Time.fixedTime >= nextTaunt;
            if (!capeDue && Time.fixedTime < moveStarted + HopDuration)
            {
                MoveInArc(HopDuration, settings.hopHeight);
                return;
            }

            if (harpoonInFlight || (!capeDue && Time.fixedTime < patternReadyAt))
            {
                Hop();
                return;
            }

            if (Time.fixedTime >= nextSpecial && TryStartSpecial()) return;
            if (Time.fixedTime >= nextTaunt)
            {
                streaks.Stop();
                var mark = body.position;
                mark.y = spawn.y;
                body.MovePosition(mark);
                FaceBull();
                model.Cape.SetActive(true);
                model.Pose(0f, 1f);
                tauntEnds = Time.fixedTime + settings.tauntDuration;
                nextTaunt = Time.fixedTime + settings.tauntInterval;
                if (IsCounter)
                {
                    offeringCape = true;
                    body.position = mark;
                    TickCape();
                }
                else bull.BeginTaunt(mark);
                return;
            }
            Hop();
        }

        bool OutsideCamera()
        {
            var camera = bull.viewCamera;
            if (!camera) return false;
            var p = camera.WorldToViewportPoint(body.position);
            float margin = 0.55f / camera.orthographicSize;
            return p.z <= camera.nearClipPlane || p.y < -margin || p.y > 1f + margin ||
                p.x < -margin / camera.aspect || p.x > 1f + margin / camera.aspect;
        }

        void TickCape()
        {
            if (bull.RushingCape)
            {
                if (bull.Dashing && bull.CanCounter)
                {
                    CounterHit = true;
                    EndTaunt();
                    TakeHit(bull.DashDirection);
                }
                else if (bull.PassedCape)
                {
                    clearingCape = true;
                    EndTaunt(settings.ragePerTaunt);
                    StartHopping(body.position, true);
                    DashDodged?.Invoke();
                }
                return;
            }

            Vector3 gap = Vector3.ProjectOnPlane(body.position - bull.Position, Vector3.up);
            if (Time.fixedTime >= tauntEnds)
            {
                EndTaunt();
                StartHopping(body.position, true);
                return;
            }
            FaceBull(body.position);
            if (gap.sqrMagnitude > 15f * 15f) return;

            // Lock the line once so steering cannot turn back after crossing the cloth.
            Vector3 target = model.CapePassPoint;
            Vector3 direction = Vector3.ProjectOnPlane(target - bull.Position, Vector3.up).normalized;
            if (direction == Vector3.zero) direction = bull.Forward;
            offeringCape = false;
            bull.RushCape(body.position, target, direction);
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
            patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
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
            // The model faces local -Z.
            var away = position - bull.Position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f) body.rotation = Quaternion.LookRotation(away);
        }

        bool IsInsideArena(Vector3 position)
        {
            // Leave clearance for the matador's hitbox.
            Vector3 offset = position - transform.parent.position;
            float x = offset.x / (arenaRadii.x - 1f);
            float z = offset.z / (arenaRadii.y - 1f);
            return x * x + z * z <= 1f;
        }

        void FaceBull()
        {
            // The model faces local -Z.
            var away = body.position - bull.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f) body.MoveRotation(Quaternion.LookRotation(away));
        }

        void EndTaunt(int rageGain = 0)
        {
            offeringCape = false;
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            bull.EndTaunt(rageGain);
            patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
        }

        bool TrySideFlip(bool touching = false)
        {
            // The head extends beyond the bull's body collider. Its pivot is on the top face.
            var head = bull.head;
            if (!head) return false;
            Vector3 center = head.TransformPoint(0f, -0.28f, 0.1f);
            const float radius = 0.4f;
            if (!touching && (hitbox.ClosestPoint(center) - center).sqrMagnitude > radius * radius) return false;

            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float side = Vector3.Dot(body.position - center, right) >= 0f ? 1f : -1f;
            Vector3 step = right * 3f;
            if (!IsInsideArena(body.position + side * step)) side = -side;

            streaks.Stop();
            StopAiming();
            BeginFlip(forward, side * step, -side * Vector3.forward);
            EndTaunt();
            Dodged?.Invoke();
            return true;
        }

        void FlipOverBull()
        {
            BeginFlip(bull.DashDirection, -bull.DashDirection * 4f, Vector3.left);
            EndTaunt(settings.ragePerTaunt);
            DashDodged?.Invoke();
        }

        void BeginFlip(Vector3 forward, Vector3 displacement, Vector3 axis)
        {
            flipping = true;
            hitbox.enabled = false;
            moveStarted = Time.fixedTime;
            from = body.position;
            flipFacing = Quaternion.LookRotation(forward);
            flipAxis = axis;
            to = from + displacement;
            to.y = spawn.y;
            var offset = to - transform.parent.position;
            float scale = ArenaScale(offset);
            if (scale > 1f)
            {
                to = transform.parent.position + offset / scale;
                to.y = spawn.y;
            }
        }

        // Leave room beyond the cloth for the bull's body before wall recoil.
        float ArenaScale(Vector3 offset)
        {
            float margin = IsCounter ? 3f : 1f;
            return new Vector2(offset.x / (arenaRadii.x - margin), offset.z / (arenaRadii.y - margin)).magnitude;
        }

        void Hop()
        {
            if (Time.fixedTime >= nextHop)
            {
                from = to;
                float distance = settings.stepDistance;
                int smallSteps = IsCounter ? settings.counterSmallStepsBeforeLargeStep : settings.smallStepsBeforeLargeStep;
                bool largeStep = hopsInPattern >= smallSteps;
                if (largeStep) distance *= settings.largeStepMultiplier;
                hopsInPattern = largeStep ? 0 : hopsInPattern + 1;
                float angle = Random.value * Mathf.PI * 2f;
                var step = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                // Keep the entire hitbox inside the oval, including near the wall.
                var offset = from - transform.parent.position;
                Vector3 candidate = offset + step;
                if (ArenaScale(candidate) > 1f)
                    step = Vector3.ClampMagnitude(new Vector3(-offset.x, 0f, -offset.z), distance);
                to = from + step;
                if (largeStep) streaks.Play(step, settings.hopInterval * 0.7f);
                moveStarted = Time.fixedTime;
                nextHop = moveStarted + settings.hopInterval;
            }
            MoveInArc(settings.hopInterval * 0.7f, settings.hopHeight);
        }

        void LateUpdate() => streaks?.Tick(Time.deltaTime);

        float MoveInArc(float duration, float height)
        {
            float t = Mathf.Clamp01((Time.fixedTime - moveStarted) / duration);
            Vector3 position = Vector3.Lerp(from, to, t);
            position.y += 4f * height * t * (1f - t);
            body.MovePosition(position);
            return t;
        }

        void OnTriggerEnter(Collider other) => TryHit(other);
        void OnTriggerStay(Collider other) => TryHit(other);

        void TryHit(Collider other)
        {
            if (InMotion || !other.attachedRigidbody || other.attachedRigidbody.gameObject != bull.gameObject) return;
            if (bull.RageFull || bull.RushingCape || clearingCape) return;
            if (IsCounter && !bull.DashStep)
            {
                if (bull.AtDashSpeed) TakeHit(bull.Velocity.normalized);
                else TrySideFlip(true);
                return;
            }
            if (!bull.DashStep) return;
            if (bull.Provoked)
            {
                FlipOverBull();
                return;
            }
            TakeHit(bull.DashDirection);
        }

        void TakeHit(Vector3 direction)
        {
            streaks.Stop();
            StopAiming();
            Health--;
            if (Health == 0) harpoon.gameObject.SetActive(false);
            hitbox.enabled = false;
            var center = transform.parent.position + Vector3.up * BodyHeight;
            flight = new MatadorFlight(hitSettings, body.position, center, direction, arenaRadii,
                BodyRadius, knockout: Health == 0);
            bull.CelebrateHit(hitSettings.lapSeconds, direction);
            Hit?.Invoke();
        }
    }
}
