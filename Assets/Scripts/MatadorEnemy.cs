using UnityEngine;

namespace BullFighting
{
    [DefaultExecutionOrder(-10)] // Set the steering target before BullMotor's physics step.
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class MatadorEnemy : MonoBehaviour
    {
        public enum Variant { Basic, Shotgun, Rear, Counter, Confuse, Troupe, Joker }
        MatadorZone zone;
        MatadorTroupe troupe;
        bool IsTroupe => Kind == Variant.Troupe;
        internal bool Scattered => IsTroupe && troupe.Scattered;
        internal int MembersLeft => troupe.Count;
        internal void ConfigureTroupe(BullArenaPrototype arena, BullDashFocus focus, Material color)
        {
            troupe = new MatadorTroupe(arena, focus, color, model, bull, hitSettings, standardRadii);
        }
        bool IsCounter => Kind == Variant.Counter;
        bool offeringCape;
        bool clearingCape;
        internal bool CounterHit { get; private set; }
        public event System.Action Hit;
        public event System.Action<Vector3> WallHit;
        public event System.Action Dodged;
        public event System.Action DashDodged;
        public bool InMotion => flight != null || flipping;
        bool flipping;
        Quaternion flipFacing;
        Vector3 flipAxis;
        const double MaxCapeRushSeconds = 0.25;
        double tauntEnds;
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
        const float DartSpread = 90f;
        readonly MatadorDart[] darts = new MatadorDart[3];
        bool aimingDart, dartsInFlight;
        MatadorShotgun shotgun;
        internal bool AimingShotgun { get; private set; }
        Vector2 arenaRadii, standardRadii;
        Vector2 Fence => arenaRadii - Vector2.one * BullArenaPrototype.StandingDepth;
        float Clearance => IsTroupe ? 1.45f : 0.9f;
        Vector2 MovementRadii => Fence - Vector2.one * Clearance;
        Vector3 spawn, from, to;
        float nextTaunt, nextHop, moveStarted;
        float nextSpecial;
        double fireAt;
        float patternReadyAt;
        Vector3 shotDirection;
        int hopsInPattern;
        public int Health { get; private set; }
        public int MaxHealth { get; private set; }
        public Vector3 HeadPosition => model.Root.TransformPoint(Vector3.up * BodyHeight);

        public Variant Kind { get; private set; }
        float HopDuration => settings.hopInterval * 0.7f;

        internal void Initialize(MatadorTuning tuning, BullMotor player, MatadorModel visual, Vector2 radii, BullHitTuning hit,
            MatadorShotgun weapon, Material dartColor, MatadorZone controlZone)
        {
            settings = tuning;
            hitSettings = hit;
            bull = player;
            model = visual;
            shotgun = weapon;
            zone = controlZone;
            for (int i = 0; i < darts.Length; i++)
                darts[i] = MatadorDart.Create(transform.parent, dartColor);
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
            ClearDarts();
            zone.Clear();
            if (IsTroupe) troupe.Reset();
            gameObject.SetActive(false);
        }

        internal bool TrySpawn(Variant variant, float largeRadius = 0f, bool atGate = false, MatadorTuning tuning = null)
        {
            Kind = variant;
            if (tuning) settings = tuning;
            arenaRadii = largeRadius > 0f ? Vector2.one * largeRadius : standardRadii;
            Vector3 position = spawn;
            position.z = Mathf.Min(position.z, transform.parent.position.z + MovementRadii.y);
            if (atGate) position.z = transform.parent.position.z + arenaRadii.y - 2.5f;
            else if (variant == Variant.Rear && !TryFindRearPosition(out position)) return false;
            else if (variant == Variant.Shotgun || variant == Variant.Confuse || variant == Variant.Joker)
            {
                float side = bull.Position.x < transform.parent.position.x ? 1f : -1f;
                position = transform.parent.position + new Vector3(side * arenaRadii.x * 0.5f, BodyHeight, 0f);
            }

            CounterHit = offeringCape = clearingCape = false;
            Health = MaxHealth = IsTroupe ? 1 : IsCounter ? Mathf.Max(1, settings.counterHealth)
                : Random.Range(settings.minimumHealth, Mathf.Max(settings.minimumHealth, settings.maximumHealth) + 1);
            // Reactivating a Rigidbody reads its initial pose from the transform.
            transform.position = position;
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            gameObject.SetActive(true);
            body.position = position;
            body.rotation = Quaternion.identity;
            if (!atGate && variant != Variant.Basic) FaceBull(position);
            BeginFight();
            return true;
        }

        internal void PrepareEntrance()
        {
            // The gate animation poses the lead performer, not the stacked group.
            if (IsTroupe) troupe.Reset();
        }

        internal void BeginFight()
        {
            if (IsTroupe) troupe.Spawn();
            StopAiming();
            zone.Clear();
            ClearDarts();
            patternReadyAt = Time.fixedTime;
            nextTaunt = Time.fixedTime + settings.tauntInterval;
            float interval = Kind switch
            {
                Variant.Shotgun => settings.shotgunInterval,
                Variant.Confuse => settings.dartInterval,
                Variant.Joker => settings.zoneInterval,
                _ => settings.rearAppearInterval
            };
            nextSpecial = Time.fixedTime + interval;
            StartHopping(body.position);
        }

        internal Collider StandForFinalCharge()
        {
            // The arena can be empty after a knockout or while a rear spawn is blocked.
            if (!gameObject.activeSelf || Health == 0)
            {
                if (IsTroupe) troupe.Reset();
                TrySpawn(Variant.Basic);
            }
            streaks.Stop();
            StopAiming();
            ClearDarts();
            zone.Clear();
            if (IsTroupe)
            {
                troupe.Reset();
                flipping = false;
            }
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
            if (IsTroupe && bull.RageFull) { FaceBull(); return; }
            if (IsTroupe)
            {
                TickTroupe();
                return;
            }
            if (Kind == Variant.Joker) zone.Tick();
            if (dartsInFlight && !System.Array.Exists(darts, dart => dart.gameObject.activeSelf))
            {
                dartsInFlight = false;
                patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
            }


            if (flipping)
            {
                float t = MoveInArc(0.45f, 1.35f);
                float spin = Mathf.SmoothStep(0f, 360f, t);
                body.MoveRotation(flipFacing * Quaternion.AngleAxis(spin, flipAxis));
                if (t >= 1f)
                {
                    StartHopping(to, IsCounter);
                    patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
                }
                return;
            }
            // Keep the firing direction fixed until the recoil animation finishes.
            if (shotgun.Firing) return;
            if (bull.RageFull)
            {
                FaceBull();
                return;
            }
            if (flight != null)
            {
                body.MovePosition(flight.Position);
                if (flight.TryConsumeWallHit(out var point)) WallHit?.Invoke(point);
                if (Health == 0)
                    body.MoveRotation(Quaternion.AngleAxis(1080f * flight.Progress, flight.tumbleAxis));
                if (flight.Progress >= 1f || (IsCounter && Health == 0 && OutsideCamera()))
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
            if (offeringCape || bull.RushingCape)
            {
                TickCape();
                return;
            }
            if (clearingCape && Vector3.ProjectOnPlane(bull.Position - body.position, Vector3.up).sqrMagnitude > 4f)
                clearingCape = false;
            if (!AimingShotgun && !clearingCape && !bull.Dashing && (!IsCounter || !bull.AtDashSpeed) && TrySideFlip()) return;
            if (aimingDart)
            {
                if (Time.fixedTime >= fireAt)
                {
                    StopAiming();
                    foreach (var dart in darts) dart.Launch(settings, 2f * arenaRadii.magnitude);
                    dartsInFlight = true;
                    nextSpecial = Time.fixedTime + settings.dartInterval;
                    nextHop = Time.fixedTime + settings.hopInterval;
                }
                return;
            }

            if (AimingShotgun)
            {
                if (Time.fixedTimeAsDouble + 0.000001 >= fireAt)
                {
                    AimingShotgun = false;
                    shotgun.Fire(model.Root);
                    Vector3 offset = Vector3.ProjectOnPlane(bull.Position - body.position, Vector3.up);
                    if (MatadorShotgun.Contains(offset, shotDirection, settings.shotgunRange, settings.shotgunAngle))
                        bull.ApplyShotgunHit(offset.normalized, settings.ragePerShotgunHit);
                    nextSpecial = Time.fixedTime + settings.shotgunInterval;
                    patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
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

            if (dartsInFlight || (!capeDue && Time.fixedTime < patternReadyAt))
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
                body.position = mark;
                FaceBull(mark);
                model.Cape.SetActive(true);
                model.Pose(0f, 1f);
                tauntEnds = Time.fixedTime + settings.tauntDuration;
                nextTaunt = Time.fixedTime + settings.tauntInterval;
                offeringCape = true;
                TickCape();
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
                if (bull.Recoiling)
                {
                    EndTaunt();
                    StartHopping(body.position, true);
                }
                else if (bull.Dashing && bull.CanCounter)
                {
                    CounterHit = true;
                    EndTaunt();
                    TakeHit(bull.DashDirection);
                }
                else if (bull.PassedCape)
                {
                    clearingCape = true;
                    EndTaunt();
                    StartHopping(body.position, true);
                    DashDodged?.Invoke();
                }
                else if (Time.fixedTimeAsDouble + 0.000001 >= tauntEnds)
                {
                    EndTaunt();
                    StartHopping(body.position, true);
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
            if (IsCounter && gap.sqrMagnitude > 15f * 15f) return;

            // Lock the line once so steering cannot turn back after crossing the cloth.
            Vector3 target = model.CapePassPoint;
            Vector3 direction = Vector3.ProjectOnPlane(target - bull.Position, Vector3.up).normalized;
            if (direction == Vector3.zero) direction = bull.Forward;
            offeringCape = false;
            bull.RushCape(body.position, target, direction, IsCounter);
            // Release on the last physics tick within the rush limit.
            double steps = System.Math.Floor(MaxCapeRushSeconds / Time.fixedDeltaTime + 0.000001);
            tauntEnds = Time.fixedTimeAsDouble + steps * Time.fixedDeltaTime;
        }

        void ClearDarts()
        {
            dartsInFlight = false;
            foreach (var dart in darts) dart.gameObject.SetActive(false);
        }

        void StopAiming()
        {
            AimingShotgun = false;
            aimingDart = false;
            foreach (var dart in darts) dart.HideAim();
            shotgun.Hide();
        }

        bool TryStartSpecial()
        {
            if (Kind == Variant.Joker)
            {
                if (zone.Busy) return false;
                body.position = to;
                FaceBull(to);
                zone.Throw(to + Vector3.up * 0.65f, MovementRadii, settings);
                nextSpecial = Time.fixedTime + settings.zoneInterval;
                patternReadyAt = Time.fixedTime + settings.zoneFlightSeconds + settings.patternRecoverySeconds;
                nextHop = Time.fixedTime + settings.hopInterval;
                return true;
            }
            if (Kind == Variant.Shotgun)
            {
                Vector3 offset = Vector3.ProjectOnPlane(bull.Position - to, Vector3.up);
                if (offset.sqrMagnitude < settings.shotgunMinimumDistance * settings.shotgunMinimumDistance ||
                    !MatadorShotgun.Contains(offset, body.rotation * Vector3.back, settings.shotgunRange, settings.shotgunAngle))
                    return false;

                // The model faces local -Z. Lock both the pose and the cone at the warning.
                body.position = to;
                shotDirection = body.rotation * Vector3.back;
                shotgun.Aim(settings.shotgunRange, settings.shotgunAngle);
                fireAt = Time.fixedTimeAsDouble + settings.shotgunWindup;
                AimingShotgun = true;
                return true;
            }

            if (Kind == Variant.Confuse && !dartsInFlight)
            {
                // Aim during the windup so the player can move out of the line.
                Vector3 target = bull.Position;
                Vector3 origin = new Vector3(to.x, target.y, to.z);
                Vector3 offset = target - origin;
                if (offset.sqrMagnitude < settings.dartMinimumDistance * settings.dartMinimumDistance) return false;

                for (int i = 0; i < darts.Length; i++)
                {
                    float angle = DartSpread * ((float)i / (darts.Length - 1) - 0.5f);
                    darts[i].Aim(origin, Quaternion.AngleAxis(angle, Vector3.up) * offset);
                }
                body.MovePosition(to);
                FaceBull(to);
                fireAt = Time.fixedTime + settings.dartWindup;
                aimingDart = true;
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

        bool IsInsideArena(Vector3 position) => ArenaScale(position - transform.parent.position) <= 1f;

        void FaceBull()
        {
            // The model faces local -Z.
            var away = body.position - bull.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f) body.MoveRotation(Quaternion.LookRotation(away));
        }

        void EndTaunt()
        {
            offeringCape = false;
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            bull.EndTaunt();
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
            return new Vector2(offset.x / MovementRadii.x, offset.z / MovementRadii.y).magnitude;
        }

        void Hop()
        {
            if (Kind == Variant.Shotgun && Time.fixedTime >= patternReadyAt)
            {
                Vector3 away = Vector3.ProjectOnPlane(body.position - bull.Position, Vector3.up);
                if (away.sqrMagnitude > 0.001f)
                    body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(away),
                        360f * Time.fixedDeltaTime));
            }
            if (Time.fixedTime >= nextHop)
            {
                from = to;
                float distance = settings.stepDistance;
                int smallSteps = IsCounter ? settings.counterSmallStepsBeforeLargeStep : settings.smallStepsBeforeLargeStep;
                bool largeStep = !IsTroupe && hopsInPattern >= smallSteps;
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

        void LateUpdate()
        {
            streaks?.Tick(Time.deltaTime);
            shotgun?.Tick();
        }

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
            bull.ClearConfusion();
            if (bull.RageFull || bull.RushingCape || clearingCape) return;
            if (IsCounter && !bull.DashStep)
            {
                if (bull.AtDashSpeed) TakeHit(bull.Velocity.normalized);
                else TrySideFlip(true);
                return;
            }
            if (!bull.DashStep) return;
            if (bull.Provoked) EndTaunt();
            TakeHit(bull.DashDirection);
        }

        void TickTroupe()
        {
            troupe.TickHoops();
            if (flight != null)
            {
                if (!flight.AtWall) body.MovePosition(flight.Position);
                else
                {
                    if (flight.TryConsumeWallHit(out var point)) WallHit?.Invoke(point);
                    Vector3 wall = flight.Wall;
                    flight = null;
                    body.position = troupe.Scatter(wall);
                }
                return;
            }
            if (Scattered)
            {
                if (troupe.Gather(body.position))
                {
                    bull.CelebrateHit(hitSettings.lapSeconds, bull.DashDirection);
                    Hit?.Invoke();
                    if (troupe.Count == 0) Health = 0;
                }
                if (troupe.Finished) Despawn();
                else if (!Scattered) StartHopping(body.position);
                return;
            }
            FaceBull();
            if (flipping)
            {
                if (MoveInArc(0.78f, 3.8f) >= 1f) StartHopping(to);
                return;
            }
            if (bull.Celebrating) return;
            var away = Vector3.ProjectOnPlane(body.position - bull.Position, Vector3.up);
            if (!troupe.Spinning && !bull.Dashing && away.sqrMagnitude < 9f)
            {
                // Search either side of the escape heading for a full ten-metre landing.
                var direction = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.forward;
                for (int i = 0; i <= 36; i++)
                {
                    float angle = ((i + 1) / 2) * (i % 2 == 0 ? 10f : -10f);
                    var step = Quaternion.AngleAxis(angle, Vector3.up) * direction * 10f;
                    if (ArenaScale(body.position + step - transform.parent.position) > 1f) continue;
                    BeginFlip(direction, step, Vector3.right);
                    Dodged?.Invoke();
                    return;
                }
            }
            if (troupe.Spin(body.position))
            {
                var mark = body.position;
                mark.y = spawn.y;
                body.MovePosition(mark);
                SetHopOrigin(mark);
                return;
            }
            Hop();
        }

        void TakeHit(Vector3 direction)
        {
            streaks.Stop();
            StopAiming();
            if (IsTroupe) troupe.CancelSpin();
            else Health--;
            if (Health == 0)
            {
                ClearDarts();
                zone.Clear();
            }
            hitbox.enabled = false;
            var center = transform.parent.position + Vector3.up * BodyHeight;
            flight = new MatadorFlight(hitSettings, body.position, center, direction, MovementRadii,
                BodyRadius, knockout: Health == 0, useFence: true);
            bull.CelebrateHit(hitSettings.lapSeconds, direction);
            Hit?.Invoke();
        }
    }
}
