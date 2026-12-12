using UnityEngine;

namespace BullFighting
{
    [DefaultExecutionOrder(-10)] // Set the steering target before BullMotor's physics step.
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed partial class MatadorEnemy : MonoBehaviour
    {
        public enum Variant { Basic, Shotgun, Ninja, Large, Confuse, Troupe, Joker, Giant }
        MatadorZone zone;
        MatadorTroupe troupe;
        bool IsTroupe => Kind == Variant.Troupe;
        internal bool Scattered => IsTroupe && troupe.Scattered;
        internal int MembersLeft => troupe.Count;
        internal void ConfigureTroupe(BullArenaPrototype arena, BullDashFocus focus, Material color)
        {
            troupe = new MatadorTroupe(arena, focus, color, model, bull, hitSettings, arenaRadii);
        }
        float BodyScale => IsGiant ? settings.giantScale : Kind == Variant.Large ? 1.2f : 1f;
        bool clearingCape;
        internal GameObject TauntZone { get; set; }
        bool dodgedRush;
        public event System.Action Hit;
        public event System.Action<Vector3> WallHit;
        public event System.Action Dodged;
        public event System.Action DashDodged;
        public bool InMotion => flight != null || flipping || substituting;
        bool flipping;
        Vector3 flipAxis;
        const double MaxCapeRushSeconds = 0.25;
        double tauntEnds;
        MatadorFlight flight;
        BullHitTuning hitSettings;
        const float BodyHeight = 0.9f;
        const float BodyRadius = 0.35f;

        MatadorNinja ninja;
        bool IsNinja => Kind == Variant.Ninja;
        bool UsesLongDodge => IsNinja || Kind == Variant.Large || IsTroupe;
        bool throwingStar, substituting, recovering;
        float recoverUntil;

        internal void ConfigureNinja(BullArenaPrototype arena, Material indigo, Material red, Material ivory,
            Transform chest, Transform rump)
        {
            ninja = new MatadorNinja(arena, model.Root, indigo, red, ivory, chest, rump);
        }

        internal void ClearShuriken() => ninja.ClearHits();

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
        Vector2 arenaRadii;
        Vector2 Fence => arenaRadii - Vector2.one * BullArenaPrototype.StandingDepth;
        float Clearance => IsTroupe ? 1.45f : 0.9f * BodyScale;
        Vector2 MovementRadii => Fence - Vector2.one * Clearance;
        Vector3 spawn, from, to;
        float nextTaunt, nextHop, moveStarted;
        MatadorEnemy partner;
        int twinSide;
        bool ownsTauntLap;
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
            streaks = new MatadorDashStreaks(transform);
        }

        internal void Despawn()
        {
            if (IsGiant) ResetGiant();
            TauntZone.SetActive(false);
            flight = null;
            flipping = false;
            streaks.Stop();
            StopAiming();
            ClearDarts();
            zone.Clear();
            if (IsTroupe) troupe.Reset();
            if (IsNinja) ninja.Hide();
            gameObject.SetActive(false);
        }

        internal void Spawn(Variant variant, bool atGate = false, MatadorTuning tuning = null,
            MatadorEnemy other = null, int spawnSide = 0)
        {
            partner = other;
            twinSide = spawnSide;
            ownsTauntLap = false;
            Kind = variant;
            if (tuning) settings = tuning;
            transform.localScale = Vector3.one * BodyScale;
            spawn.y = transform.parent.position.y + BodyHeight * BodyScale;
            Vector3 position = spawn + transform.parent.right * (twinSide * (atGate ? 0.75f : 1.6f));
            position.z = Mathf.Min(position.z, transform.parent.position.z + MovementRadii.y);
            if (IsNinja) ninja.Show();
            if (IsGiant) position = transform.parent.position + Vector3.up * (BodyHeight * BodyScale);
            else if (atGate) position.z = transform.parent.position.z + arenaRadii.y - 2.5f;
            else if (variant == Variant.Shotgun || variant == Variant.Confuse || variant == Variant.Joker)
            {
                float side = bull.Position.x < transform.parent.position.x ? 1f : -1f;
                position = transform.parent.position + new Vector3(side * arenaRadii.x * 0.5f, BodyHeight, 0f);
            }

            clearingCape = dodgedRush = false;
            Health = MaxHealth = IsGiant ? 3 : IsTroupe || IsNinja ? 1 : Random.Range(settings.minimumHealth, Mathf.Max(settings.minimumHealth, settings.maximumHealth) + 1);
            // Reactivating a Rigidbody reads its initial pose from the transform.
            transform.position = position;
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            gameObject.SetActive(true);
            body.position = position;
            body.rotation = atGate ? Quaternion.identity : Facing(position);
            BeginFight();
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
            substituting = recovering = throwingStar = false;
            patternReadyAt = Time.fixedTime;
            nextTaunt = Time.fixedTime + settings.tauntInterval * (twinSide > 0 ? 1.5f : 1f);
            float interval = Kind switch
            {
                Variant.Shotgun => settings.shotgunInterval,
                Variant.Confuse => settings.dartInterval,
                Variant.Joker => settings.zoneInterval,
                _ => float.PositiveInfinity
            };
            nextSpecial = Time.fixedTime + interval;
            if (IsGiant) ResetGiant();
            StartHopping(body.position);
        }

        internal Collider StandForFinalCharge()
        {
            if (IsGiant) ResetGiant();
            TauntZone.SetActive(false);
            // The arena can be empty after a knockout.
            if (!gameObject.activeSelf || Health == 0)
            {
                if (IsTroupe) troupe.Reset();
                Spawn(Variant.Basic);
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
            if (IsNinja)
            {
                ninja.EndPattern();
                substituting = recovering = throwingStar = false;
            }
            // Finish an existing dodge before enabling body contact again.
            if (!flipping)
            {
                var mark = body.position;
                mark.y = spawn.y;
                body.position = mark;
                StartHopping(mark);
                body.rotation = Facing(mark);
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
            if (IsGiant && flight == null && !bull.RageFull)
            {
                TickGiant();
                return;
            }
            if (Health > 0) body.MoveRotation(Facing(body.position));
            if (IsTroupe && bull.RageFull) return;
            if (IsTroupe)
            {
                TickTroupe();
                return;
            }
            if (IsNinja && !bull.RageFull && flight == null && TickNinja()) return;
            if (Kind == Variant.Joker) zone.Tick();
            if (dartsInFlight && !System.Array.Exists(darts, dart => dart.gameObject.activeSelf))
            {
                dartsInFlight = false;
                patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
            }


            if (flipping && UsesLongDodge)
            {
                TickLongDodge();
                return;
            }
            if (flipping)
            {
                float t = MoveInArc(0.45f, 1.35f, true);
                if (t >= 1f)
                {
                    StartHopping(to);
                    patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
                }
                return;
            }
            // Keep the firing direction fixed until the recoil animation finishes.
            if (shotgun.Firing) return;
            if (bull.RageFull) return;
            if (flight != null)
            {
                body.MovePosition(flight.Position);
                if (flight.TryConsumeWallHit(out var point)) WallHit?.Invoke(point);
                if (Health == 0)
                    body.MoveRotation(Quaternion.AngleAxis(1080f * flight.Progress, flight.tumbleAxis));
                if (flight.Progress >= 1f)
                {
                    if (Health == 0)
                    {
                        Despawn();
                    }
                    else if (IsGiant)
                    {
                        body.position = flight.Position;
                        StartHopping(body.position);
                        StartGiantTaunt();
                    }
                    else StartHopping(flight.Position);
                }
                return;
            }

            if (!bull.TauntLap) ownsTauntLap = false;
            // Only the twin that triggered the lap should dodge the forced charge.
            if (partner && bull.TauntLap && !ownsTauntLap) return;
            if (Kind == Variant.Basic && (TauntZone.activeSelf || bull.TauntLap))
            {
                TickBasicTaunt();
                return;
            }
            if (bull.Celebrating)
            {
                // Let the bull finish facing center before another taunt can take over.
                nextTaunt = Mathf.Max(nextTaunt, Time.fixedTime + settings.hopInterval);
                return;
            }
            if (bull.RushingCape)
            {
                TickCape();
                return;
            }
            if (clearingCape && Vector3.ProjectOnPlane(bull.Position - body.position, Vector3.up).sqrMagnitude > 4f)
                clearingCape = false;
            if (!AimingShotgun && !clearingCape && !bull.Dashing &&
                (UsesLongDodge ? TryLongDodge() : TrySideFlip())) return;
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

            if (Time.fixedTime < moveStarted + HopDuration)
            {
                MoveInArc(HopDuration, settings.hopHeight);
                return;
            }

            if (dartsInFlight || Time.fixedTime < patternReadyAt)
            {
                Hop();
                return;
            }

            if (Time.fixedTime >= nextSpecial && TryStartSpecial()) return;
            if (Time.fixedTime >= nextTaunt && (!partner || !partner.TauntZone.activeSelf))
            {
                streaks.Stop();
                var mark = body.position;
                mark.y = spawn.y;
                body.position = mark;
                body.rotation = Facing(mark);
                model.Cape.SetActive(true);
                model.Pose(0f, 1f);
                tauntEnds = Time.fixedTimeAsDouble + settings.tauntDuration;
                nextTaunt = Time.fixedTime + settings.tauntInterval;
                if (Kind == Variant.Basic)
                {
                    dodgedRush = false;
                    TauntZone.SetActive(true);
                    TickBasicTaunt();
                }
                else TickCape();
                return;
            }
            Hop();
        }

        void TickBasicTaunt()
        {
            if (TauntZone.activeSelf)
            {
                double remaining = tauntEnds - Time.fixedTimeAsDouble;
                float progress = Mathf.Clamp01(1f - (float)remaining / settings.tauntDuration);
                float radius = settings.basicTauntRadius * progress;
                TauntZone.transform.localScale = Vector3.one * (2f * radius);
                if (!bull.TauntLap && bull.TouchesTaunt(body.position, radius))
                {
                    ownsTauntLap = true;
                    bull.BeginTauntLap(body.position, hitSettings.lapSeconds);
                }

                if (remaining <= 0.000001)
                {
                    TauntZone.SetActive(false);
                    if (!bull.TauntLap)
                    {
                        EndTaunt();
                        StartHopping(body.position, true);
                        return;
                    }
                }
            }

            if (!bull.RushingCape || dodgedRush) return;
            // Start the sidestep about a quarter second before contact.
            float gap = Vector3.Dot(body.position - bull.Position, bull.RushDirection);
            if (gap > 1.5f + bull.CapeRushSpeed * 0.25f) return;
            dodgedRush = true;
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            SideFlip(bull.RushDirection, 1f);
            Dodged?.Invoke();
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

            if (Time.fixedTime >= tauntEnds)
            {
                EndTaunt();
                StartHopping(body.position, true);
                return;
            }

            // Lock the line once so steering cannot turn back after crossing the cloth.
            Vector3 target = model.CapePassPoint;
            Vector3 direction = Vector3.ProjectOnPlane(target - bull.Position, Vector3.up).normalized;
            if (direction == Vector3.zero) direction = bull.Forward;
            bull.RushCape(target, direction);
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
                    offset.sqrMagnitude > settings.shotgunRange * settings.shotgunRange)
                    return false;

                // Keep the warning and hit test on the same world direction while the actor turns.
                body.position = to;
                shotDirection = offset.normalized;
                shotgun.Aim(settings.shotgunRange, settings.shotgunAngle, shotDirection);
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
                fireAt = Time.fixedTime + settings.dartWindup;
                aimingDart = true;
                return true;
            }

            return false;
        }

        Quaternion Facing(Vector3 position) => MatadorModel.FacingBull(position, bull.Position, body.rotation);

        bool IsInsideArena(Vector3 position) => ArenaScale(position - transform.parent.position) <= 1f;

        void EndTaunt()
        {
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            bull.EndTaunt();
            patternReadyAt = Time.fixedTime + settings.patternRecoverySeconds;
        }

        bool TrySideFlip()
        {
            // The head extends beyond the bull's body collider. Its pivot is on the top face.
            var head = bull.head;
            if (!head) return false;
            Vector3 center = head.TransformPoint(0f, -0.28f, 0.1f);
            const float radius = 0.4f;
            if ((hitbox.ClosestPoint(center) - center).sqrMagnitude > radius * radius) return false;

            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float side = Vector3.Dot(body.position - center, right) >= 0f ? 1f : -1f;
            SideFlip(forward, side);
            EndTaunt();
            Dodged?.Invoke();
            return true;
        }

        void SideFlip(Vector3 forward, float side)
        {
            Vector3 step = Vector3.Cross(Vector3.up, forward) * 3f;
            if (!IsInsideArena(body.position + side * step)) side = -side;

            streaks.Stop();
            StopAiming();
            BeginFlip(side * step, -side * Vector3.forward);
        }

        void BeginFlip(Vector3 displacement, Vector3 axis)
        {
            flipping = true;
            hitbox.enabled = false;
            moveStarted = Time.fixedTime;
            from = body.position;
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
            if (Time.fixedTime >= nextHop)
            {
                from = to;
                float distance = settings.stepDistance;
                int smallSteps = settings.smallStepsBeforeLargeStep;
                bool largeStep = !IsTroupe && hopsInPattern >= smallSteps;
                throwingStar = IsNinja && largeStep;
                if (largeStep) distance *= settings.largeStepMultiplier;
                hopsInPattern = largeStep ? 0 : hopsInPattern + 1;
                float angle = Random.value * Mathf.PI * 2f;
                var step = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                // Keep the entire hitbox inside the oval, including near the wall.
                var offset = from - transform.parent.position;
                Vector3 candidate = offset + step;
                if (ArenaScale(candidate) > 1f)
                    step = Vector3.ClampMagnitude(new Vector3(-offset.x, 0f, -offset.z), distance);
                // Keep the twins' landing positions and health bars apart.
                if (partner && partner.isActiveAndEnabled && !partner.InMotion &&
                    (from + step - partner.to).sqrMagnitude < 1.5f * 1.5f)
                {
                    var away = Vector3.ProjectOnPlane(from - partner.to, Vector3.up);
                    if (away.sqrMagnitude < 0.001f) away = transform.parent.right * twinSide;
                    var alternative = away.normalized * distance;
                    step = IsInsideArena(from + alternative) ? alternative : Vector3.zero;
                }
                to = from + step;
                if (largeStep && step.sqrMagnitude > 0f) streaks.Play(step, settings.hopInterval * 0.7f);
                moveStarted = Time.fixedTime;
                nextHop = moveStarted + settings.hopInterval;
            }
            MoveInArc(settings.hopInterval * 0.7f, settings.hopHeight);
        }

        void LateUpdate()
        {
            streaks?.Tick(Time.deltaTime);
            shotgun?.Tick();
            if (IsGiant && !bull.RageFull)
            {
                if (giantState == GiantState.Grip) model.GripHorns(bull.head);
                if (TauntZone.activeSelf) TauntZone.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        float MoveInArc(float duration, float height, bool roll = false)
        {
            float t = Mathf.Clamp01((Time.fixedTime - moveStarted) / duration);
            Vector3 position = Vector3.Lerp(from, to, t);
            position.y += 4f * height * t * (1f - t);
            body.MovePosition(position);
            var facing = Facing(position);
            if (roll) facing *= Quaternion.AngleAxis(Mathf.SmoothStep(0f, 360f, t), flipAxis);
            body.MoveRotation(facing);
            return t;
        }

        void OnTriggerEnter(Collider other) => TryHit(other);
        void OnTriggerStay(Collider other) => TryHit(other);

        void TryHit(Collider other)
        {
            if (InMotion || !other.attachedRigidbody || other.attachedRigidbody.gameObject != bull.gameObject) return;
            bull.ClearConfusion();
            if (IsGiant)
            {
                TryGiantContact();
                return;
            }
            if (bull.RageFull || bull.RushingCape || bull.TauntLap || clearingCape) return;
            if (!bull.DashStep) return;
            if (TauntZone.activeSelf) TauntZone.SetActive(false);
            if (bull.Provoked || model.Cape.activeSelf) EndTaunt();
            TakeHit(bull.DashDirection);
        }

        bool TryLongDodge()
        {
            var away = Vector3.ProjectOnPlane(body.position - bull.Position, Vector3.up);
            if (away.sqrMagnitude >= 9f) return false;
            // Search either side of the escape heading for a full ten-metre landing.
            var direction = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.forward;
            for (int i = 0; i <= 36; i++)
            {
                float angle = ((i + 1) / 2) * (i % 2 == 0 ? 10f : -10f);
                var step = Quaternion.AngleAxis(angle, Vector3.up) * direction * 10f;
                if (ArenaScale(body.position + step - transform.parent.position) > 1f) continue;
                streaks.Stop();
                BeginFlip(step, Vector3.right);
                Dodged?.Invoke();
                return true;
            }
            return false;
        }

        void TickLongDodge()
        {
            if (MoveInArc(0.78f, 3.8f) >= 1f)
                StartHopping(to, keepPattern: !IsTroupe);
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
            if (flipping)
            {
                TickLongDodge();
                return;
            }
            if (bull.Celebrating) return;
            if (!troupe.Spinning && !bull.Dashing && TryLongDodge()) return;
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

        bool TickNinja()
        {
            ninja.Travel(bull, settings, arenaRadii);
            if (substituting)
            {
                float t = MoveInArc(0.75f, 4f);
                model.Pose(Mathf.Sin(t * Mathf.PI), 0f);
                if (t >= 1f)
                {
                    substituting = false;
                    recovering = true;
                    recoverUntil = Time.fixedTime + settings.ninjaRecoverySeconds;
                    StartHopping(to);
                }
                return true;
            }
            if (recovering)
            {
                if (Time.fixedTime < recoverUntil)
                {
                    ninja.Stun(recoverUntil - Time.fixedTime);
                    return true;
                }
                recovering = false;
                ninja.Recover();
                nextTaunt = Time.fixedTime + settings.tauntInterval;
                StartHopping(body.position);
            }
            if (throwingStar)
            {
                // Finish the big step before allowing a dodge or cape to interrupt.
                if (MoveInArc(HopDuration, settings.hopHeight) >= 1f)
                {
                    throwingStar = false;
                    ninja.Throw(to, bull.Position);
                }
                return true;
            }
            return false;
        }

        void Substitute(Vector3 direction)
        {
            throwingStar = false;
            substituting = true;
            hitbox.enabled = false;
            moveStarted = Time.fixedTime;
            from = body.position;
            ninja.LeaveStraw(from);
            var center = transform.parent.position;
            center.y = spawn.y;
            var across = Vector3.ProjectOnPlane(center - from, Vector3.up);
            if (across.sqrMagnitude < 1f) across = -direction;
            across.Normalize();
            to = center + across * (0.78f * MatadorFlight.DistanceToEdge(Vector3.zero, across, MovementRadii));
            DashDodged?.Invoke();
        }

        void TakeHit(Vector3 direction)
        {
            streaks.Stop();
            StopAiming();
            if (IsNinja)
            {
                if (!recovering)
                {
                    Substitute(direction);
                    return;
                }
                recovering = false;
                ninja.EndPattern();
            }
            if (IsTroupe) troupe.CancelSpin();
            else Health--;
            if (Health == 0)
            {
                ClearDarts();
                zone.Clear();
            }
            hitbox.enabled = false;
            var center = transform.parent.position + Vector3.up * (BodyHeight * BodyScale);
            flight = new MatadorFlight(hitSettings, body.position, center, direction, MovementRadii,
                BodyRadius * BodyScale, knockout: Health == 0, useFence: true, landAtCenter: IsGiant);
            if (IsGiant && Health > 0) bull.BeginBuck();
            else bull.CelebrateHit(hitSettings.lapSeconds, direction);
            Hit?.Invoke();
        }
    }
}
