using UnityEngine;

namespace BullFighting
{
    [DefaultExecutionOrder(-10)] // Set the steering target before BullMotor's physics step.
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed partial class MatadorEnemy : MonoBehaviour
    {
        // These IDs are serialized in MatadorDefinition assets. Leave retired ID 4 unused.
        public enum Variant { Basic = 0, Shotgun = 1, Ninja = 2, Large = 3, Troupe = 5, Witch = 6, Giant = 7 }
        MatadorZone zone;
        MatadorTroupe troupe;
        bool IsTroupe => Kind == Variant.Troupe;
        internal bool Scattered => IsTroupe && troupe.Scattered;
        internal int MembersLeft => troupe.Count;
        internal void ConfigureTroupe(BullArenaPrototype arena, BullDashFocus focus, Material color)
        {
            troupe = new MatadorTroupe(arena, focus, color, model, bull, hitSettings, arenaRadii);
        }
        float BodyScale => IsGiant ? settings.giantScale : Kind == Variant.Large ? 1.2f : Kind == Variant.Shotgun ? 1.3f : 1f;
        internal GameObject TauntZone { get; set; }
        bool dodgedRush;
        public event System.Action Hit;
        public event System.Action<Vector3> WallHit;
        public event System.Action Dodged;
        public event System.Action DashDodged;
        public bool InMotion => flight != null || flipping || substituting;
        bool flipping;
        Vector3 flipAxis;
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
        bool openingStep;
        public int Health { get; private set; }
        public Vector3 HeadPosition => model.Root.TransformPoint(Vector3.up * BodyHeight);

        public Variant Kind { get; private set; }
        float HopDuration => settings.hopInterval * 0.7f;

        internal void Initialize(MatadorTuning tuning, BullMotor player, MatadorModel visual, Vector2 radii, BullHitTuning hit,
            MatadorShotgun weapon, MatadorZone controlZone)
        {
            settings = tuning;
            hitSettings = hit;
            bull = player;
            model = visual;
            shotgun = weapon;
            zone = controlZone;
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
            model.SetCostume(variant);
            if (IsNinja) ninja.Show();
            if (atGate) position.z = transform.parent.position.z + arenaRadii.y - 2.5f;
            else if (IsGiant) position = GuardPoint(GuardAngle(bull.Track.Center - bull.Position));
            else if (variant == Variant.Shotgun || variant == Variant.Witch)
            {
                float side = bull.Position.x < transform.parent.position.x ? 1f : -1f;
                position = transform.parent.position + new Vector3(side * arenaRadii.x * 0.5f, BodyHeight * BodyScale, 0f);
            }

            dodgedRush = false;
            Health = variant switch
            {
                Variant.Basic or Variant.Shotgun or Variant.Giant or Variant.Witch => 2,
                Variant.Troupe or Variant.Ninja => 1,
                _ => Random.Range(settings.minimumHealth, Mathf.Max(settings.minimumHealth, settings.maximumHealth) + 1)
            };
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
            float firstSpecialAt = Time.fixedTime + 1f;
            if (IsTroupe) troupe.Spawn(firstSpecialAt);
            StopAiming();
            zone.Clear();
            substituting = recovering = throwingStar = false;
            patternReadyAt = Time.fixedTime;
            if (Kind == Variant.Basic) nextTaunt = Time.fixedTime + settings.tauntInterval * (twinSide > 0 ? 1.5f : 1f);
            nextSpecial = Kind is Variant.Shotgun or Variant.Witch
                ? firstSpecialAt : float.PositiveInfinity;
            if (IsGiant) ResetGiant();
            StartHopping(body.position);
        }

        internal void StartOpeningStep()
        {
            float side = twinSide != 0 ? twinSide : (Random.value < 0.5f ? -1f : 1f);
            var step = new Vector3(side, 0f, -0.75f).normalized * (settings.stepDistance * settings.largeStepMultiplier);
            openingStep = true;
            BeginHop(ClampLanding(from + step) - from, true);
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
            openingStep = false;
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
            if (openingStep)
            {
                if (MoveInArc(HopDuration, settings.hopHeight) >= 1f) openingStep = false;
                return;
            }
            if (IsGiant && flight == null && !bull.RageFull)
            {
                TickGiant();
                return;
            }
            if (Health > 0) body.MoveRotation(AimingShotgun || shotgun.Firing ? Quaternion.LookRotation(-shotDirection) : Facing(body.position));
            if (IsTroupe && bull.RageFull) return;
            if (IsTroupe)
            {
                TickTroupe();
                return;
            }
            if (IsNinja && !bull.RageFull && flight == null && TickNinja()) return;
            if (Kind == Variant.Witch) zone.Tick();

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
                {
                    body.MoveRotation(flight.KnockoutRotation);
                    model.Pose(flight.Scoop, 0f);
                }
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
            if (Kind == Variant.Basic && (model.Cape.activeSelf || bull.TauntLap))
            {
                TickBasicTaunt();
                return;
            }
            if (bull.Celebrating)
            {
                // Let the bull finish facing center before another taunt can take over.
                if (Kind == Variant.Basic)
                    nextTaunt = Mathf.Max(nextTaunt, Time.fixedTime + settings.hopInterval);
                return;
            }
            if (!AimingShotgun && !bull.Dashing &&
                (UsesLongDodge ? TryLongDodge() : TrySideFlip())) return;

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

            if (Time.fixedTime < patternReadyAt)
            {
                Hop();
                return;
            }

            if (Time.fixedTime >= nextSpecial && TryStartSpecial()) return;
            if (Kind == Variant.Basic && Time.fixedTime >= nextTaunt &&
                (!partner || !partner.isActiveAndEnabled || !partner.model.Cape.activeSelf))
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
                dodgedRush = false;
                TickBasicTaunt();
                return;
            }
            Hop();
        }

        // The expanding area is a warning. Sample the full footprint once at expiry.
        bool UpdateTauntZone(out float progress)
        {
            const float warning = 0.5f, hold = 1f;
            double remaining = tauntEnds - Time.fixedTimeAsDouble;
            if (remaining <= 0.000001)
            {
                progress = 1f;
                if (double.IsNegativeInfinity(tauntEnds)) return false;
                tauntEnds = double.NegativeInfinity;
                TauntZone.SetActive(false);
                bool caught = IsGiant
                    ? bull.TouchesOval(bull.Track.Center, bull.Track.MarkingRadii)
                    : bull.TouchesTaunt(body.position, settings.basicTauntRadius);
                if (caught)
                {
                    ownsTauntLap = true;
                    bull.BeginTauntLap(body.position, hitSettings.lapSeconds);
                }
                return false;
            }
            float elapsed = settings.tauntDuration - (float)remaining;
            progress = Mathf.InverseLerp(warning, settings.tauntDuration - hold, elapsed);
            TauntZone.SetActive(progress > 0f);
            return true;
        }

        void TickBasicTaunt()
        {
            if (dodgedRush) return;
            if (UpdateTauntZone(out float progress))
            {
                float radius = settings.basicTauntRadius * progress;
                TauntZone.transform.localScale = Vector3.one * (2f * radius);
                return;
            }
            if (!bull.TauntLap)
            {
                EndTaunt();
                StartHopping(body.position, true);
                return;
            }

            if (!bull.RushingCape) return;
            // Start the sidestep about a quarter second before contact.
            float gap = Vector3.Dot(body.position - bull.Position, bull.RushDirection);
            if (gap > 1.5f + bull.CapeRushSpeed * 0.25f) return;
            dodgedRush = true;
            TauntZone.SetActive(false);
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            SideFlip(bull.RushDirection, 1f);
            Dodged?.Invoke();
        }

        void StopAiming()
        {
            AimingShotgun = false;
            shotgun.Hide();
        }

        bool TryStartSpecial()
        {
            if (Kind == Variant.Witch)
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

                // Keep the held prop and warning facing the same way.
                body.position = to;
                shotDirection = offset.normalized;
                body.rotation = Quaternion.LookRotation(-shotDirection);
                shotgun.Aim(settings.shotgunRange, settings.shotgunAngle, shotDirection);
                fireAt = Time.fixedTimeAsDouble + settings.shotgunWindup;
                AimingShotgun = true;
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
            to = ClampLanding(from + displacement);
        }

        Vector3 ClampLanding(Vector3 position)
        {
            var offset = position - transform.parent.position;
            float scale = ArenaScale(offset);
            if (scale > 1f) position = transform.parent.position + offset / scale;
            position.y = spawn.y;
            return position;
        }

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
                // Keep the twins' landing positions apart.
                if (partner && partner.isActiveAndEnabled && !partner.InMotion &&
                    (from + step - partner.to).sqrMagnitude < 1.5f * 1.5f)
                {
                    var away = Vector3.ProjectOnPlane(from - partner.to, Vector3.up);
                    if (away.sqrMagnitude < 0.001f) away = transform.parent.right * twinSide;
                    var alternative = away.normalized * distance;
                    step = IsInsideArena(from + alternative) ? alternative : Vector3.zero;
                }
                BeginHop(step, largeStep);
            }
            MoveInArc(HopDuration, settings.hopHeight);
        }

        void BeginHop(Vector3 step, bool largeStep)
        {
            to = from + step;
            if (largeStep && step.sqrMagnitude > 0f) streaks.Play(step, HopDuration);
            moveStarted = Time.fixedTime;
            nextHop = moveStarted + settings.hopInterval;
        }

        void LateUpdate()
        {
            streaks?.Tick(Time.deltaTime);
            model?.TickCostume();
            shotgun?.Tick();
            if (IsGiant && !bull.RageFull)
            {
                if (giantState == GiantState.Grip) model.GripHorns(bull.head);
                if (TauntZone.activeSelf) TauntZone.transform.SetPositionAndRotation(zoneCenter, Quaternion.Euler(90f, 0f, 0f));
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
            if (InMotion || !hitbox.enabled || !other.attachedRigidbody ||
                other.attachedRigidbody.gameObject != bull.gameObject) return;
            if (IsGiant)
            {
                if (bull.IsDashContact(other)) TryGiantContact();
                return;
            }
            if (!bull.IsDashContact(other)) return;
            if (bull.RageFull || bull.RushingCape || bull.TauntLap) return;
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
                    bull.CelebrateHit(hitSettings.lapSeconds, bull.DashDirection, finishing: true);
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
                StartHopping(body.position);
            }
            if (throwingStar)
            {
                // Finish the big step before allowing a dodge to interrupt.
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
            openingStep = false;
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
            else
            {
                Health--;
                if (Health == 1 && (Kind is Variant.Basic or Variant.Shotgun or Variant.Giant or Variant.Witch))
                    model.LaunchAccessory(direction);
            }
            if (Health == 0)
            {
                zone.Clear();
            }
            hitbox.enabled = false;
            var center = transform.parent.position + Vector3.up * (BodyHeight * BodyScale);
            flight = new MatadorFlight(hitSettings, body.position, center, direction, MovementRadii,
                BodyRadius * BodyScale, knockout: Health == 0, useFence: true, landAtCenter: IsGiant,
                initialRotation: body.rotation);
            if (IsGiant && Health > 0) bull.BeginBuck();
            else bull.CelebrateHit(hitSettings.lapSeconds, direction, finishing: Health == 0);
            Hit?.Invoke();
        }
    }
}
