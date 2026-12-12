using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BullMotor : MonoBehaviour
    {
        public enum ControlMode { Mouse, Keyboard }
        const float WallBreakSpeed = 10f;
        internal event System.Action<Collider> WallBreak;
        public event System.Action<Vector3> WallHit;
        internal event System.Action<Collider> TriggerEntered;
        public event System.Action<int> RageChanged;
        public ControlMode mode = ControlMode.Keyboard;
        public bool controlsEnabled = true;
        public BullTuning tuning;
        Vector3 commandedVelocity;
        Vector3 recoilVelocity;
        float recoilDuration;
        float recoilRemaining;
        internal bool ProjectileRecoil => projectileRecoil && Recoiling;
        bool projectileRecoil, hoopHit;
        internal float HoopFlip => hoopHit && Recoiling ? 1f - recoilRemaining / recoilDuration : 0f;
        internal bool DashTouches(Vector3 point, float radius) =>
            DashStep && (dashHitbox.ClosestPoint(point) - point).sqrMagnitude <= radius * radius;
        int recoilStep;
        int recoilSteps;
        float wallRampScale;
        public Rect panelRect;
        public bool panelVisible;
        public Camera viewCamera;
        internal bool ShoulderView { get; set; }
        public Transform head;
        internal SphereCollider HeadCollider { get; set; }

        internal Vector3 Position => body.position;
        internal Vector3 Forward => body.rotation * Vector3.forward;
        public Vector3 Velocity => body == null ? Vector3.zero : body.linearVelocity;
        public float Speed => Velocity.magnitude;
        public bool Recoiling => recoilRemaining > 0f;
        bool brakeHeld;
        bool launchPending;
        public bool Braking => brakeHeld && !Recoiling && !Provoked && !Celebrating && !RageFull;
        public bool Dashing => HoldingDash || dashReleaseRemaining > 0f;
        // Trigger callbacks run after FixedUpdate consumes the last dash step.
        SphereCollider dashHitbox;
        public bool DashStep
        {
            get => dashHitbox.enabled;
            private set
            {
                if (dashHitbox.enabled != value) dashHitbox.enabled = value;
            }
        }
        public Vector3 DashDirection => dashDirection;
        public bool Circling { get; private set; }
        const float BuckDuration = 0.9f;
        float buckStartedAt;
        internal bool Bucking { get; private set; }
        internal bool Celebrating => Bucking || Circling;
        internal float CelebrationDuration => Circling ? lapSteps * Time.fixedDeltaTime : BuckDuration;
        internal BullTrack Track { get; set; }
        Vector3 takeoff, takeoffControl, landingControl, entryPoint;
        Quaternion takeoffRotation, landingRotation;
        internal float BuckProgress => Bucking ? Mathf.Clamp01((Time.time - buckStartedAt) / BuckDuration) : 0f;
        // Match the interpolated rigidbody, which renders one physics step behind.
        float VisualStep => circleStep - 1f + (Time.time - Time.fixedTime) / Time.fixedDeltaTime;
        internal float JumpProgress => Circling ? Mathf.Clamp01(VisualStep / approachSteps) : 0f;
        internal float TimeSinceLanding => Circling ? (VisualStep - approachSteps) * Time.fixedDeltaTime : 0f;
        internal float TurnProgress => Circling ? TurnAt(TimeSinceLanding) : 0f;
        internal float Drift => DriftAt(TurnProgress);
        float TurnAt(float elapsed) => Mathf.Clamp01((elapsed - arcSeconds) / turnSeconds);
        static float DriftAt(float t) => Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.4f)
            * Mathf.SmoothStep(1f, 0f, (t - 0.7f) / 0.3f);
        float entryDistance, trackSpeed, arcSeconds, turnSeconds, exitSpeed;
        Vector3 turnStart, turnControl, exitControl, exitPoint;
        int approachSteps, circleStep, lapSteps;
        internal const float DashReleaseSeconds = 0.1f;
        internal bool HoldingDash { get; private set; }
        float dashReleaseRemaining;
        float dashRampRemaining;
        float dashDuration;
        float dashDistance;
        float dashSpeedFloor;
        Vector3 dashDirection;
        Vector3? tauntTarget;
        float confusedUntil;
        internal bool Confused => Time.fixedTime < confusedUntil;
        Vector3 lastPosition;
        double rage;
        public float Rage => (float)rage;
        public bool RageFull => Rage >= tuning.maxRage;
        public bool GameOver { get; internal set; }
        internal bool DefeatContact { get; private set; }
        Collider finalTarget;
        float chargeAge;
        public int RageStage => Rage >= tuning.stage3Rage ? 3 : Rage >= tuning.stage2Rage ? 2 : 1;
        public float MaxSpeed => RageStage switch
        {
            3 => tuning.maxRageSpeed,
            2 => Mathf.Min(tuning.maxRageSpeed, Mathf.Max(tuning.maxSpeed, tuning.stage2Speed)),
            _ => Mathf.Min(tuning.maxSpeed, tuning.maxRageSpeed)
        };
        public float NextDashDistance => Mathf.Lerp(tuning.baseDashDistance, tuning.maxDashDistance,
            Mathf.InverseLerp(tuning.startingRage, tuning.maxDashDistanceRage, Rage));

        void AddRage(float amount)
        {
            // Match the whole points shown on the gauge, including partial gains at the cap.
            int before = Mathf.FloorToInt(Rage);
            rage = System.Math.Clamp(rage + amount, 0d, tuning.maxRage);
            int delta = Mathf.FloorToInt(Rage) - before;
            if (delta != 0) RageChanged?.Invoke(delta);
        }

        public void OnDashHit() => AddRage(-tuning.rageReductionPerHit);
        public void OnSpectatorHit() => AddRage(-tuning.rageReductionPerSpectator);
        public bool Provoked => tauntTarget != null;
        internal bool TauntLap { get; private set; }
        internal Vector3 RushDirection => capeDirection;
        CapsuleCollider torsoCollider;

        internal bool TouchesTaunt(Vector3 center, float radius)
        {
            // Project the solid body and head onto the sand, ignoring the extended dash trigger.
            center.y = Position.y;
            if ((torsoCollider.ClosestPoint(center) - center).sqrMagnitude <= radius * radius) return true;
            var headCenter = Position + body.rotation * HeadCollider.center;
            headCenter.y = center.y;
            return (headCenter - center).sqrMagnitude <= Mathf.Pow(radius + HeadCollider.radius, 2f);
        }
        internal bool TouchesOval(Vector3 center, Vector2 radii)
        {
            center.y = Position.y;
            bool Inside(Vector3 point, float padding)
            {
                var delta = point - center;
                return new Vector2(delta.x / (radii.x + padding), delta.z / (radii.y + padding)).sqrMagnitude <= 1f;
            }
            var nearest = torsoCollider.ClosestPoint(center);
            return Inside(nearest, 0.001f) || Inside(Position + body.rotation * HeadCollider.center, HeadCollider.radius);
        }

        internal const float CapeRushScale = 0.5f;
        internal float CapeRushSpeed { get; private set; }
        Vector3 capeDirection;
        internal bool RushingCape => capeDirection != Vector3.zero;
        internal bool HornsHeld { get; private set; }
        internal bool TurnPrimed => turnLead >= 0.1f;
        float turnLead, throwRemaining, throwSpeed, throwTurnRate;
        Vector3 throwHeading;
        public Vector3 AimDirection { get; private set; }
        public Vector3 HeadDirection => AimDirection != Vector3.zero ? AimDirection : transform.forward;
        Rigidbody body;
        Vector3 spawn;
        Quaternion spawnRotation;
        bool focused = true;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            torsoCollider = GetComponent<CapsuleCollider>();
            spawn = body.position;
            spawnRotation = body.rotation;
            body.useGravity = false;
            // The raised head tilts the compound inertia axes. Keep the locked
            // rotation axes aligned with the bull so steering stays horizontal.
            body.inertiaTensorRotation = Quaternion.identity;
            body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            // Extend dash reach around the horns without changing wall contacts.
            dashHitbox = gameObject.AddComponent<SphereCollider>();
            dashHitbox.enabled = false;
            dashHitbox.isTrigger = true;
            dashHitbox.center = new Vector3(0f, 0.2f, 0.98f);
            dashHitbox.radius = 0.75f;
        }

        internal bool ControlsLocked { get; private set; }

        internal void SetZoneLock(bool locked)
        {
            if (ControlsLocked == locked) return;
            ControlsLocked = locked;
            if (!locked) return;
            CancelDash();
            brakeHeld = false;
            AimDirection = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        internal void CancelDash()
        {
            HoldingDash = false;
            dashReleaseRemaining = 0f;
            DashStep = false;
        }

        void Update()
        {
            if (ControlsLocked || RageFull || Celebrating)
            {
                CancelDash();
                return;
            }
            var keyboard = Keyboard.current;
            if (HornsHeld || throwRemaining > 0f)
            {
                AimDirection = Vector3.zero;
                if (controlsEnabled && focused) ReadSteering(keyboard);
                return;
            }
            brakeHeld = controlsEnabled && focused && keyboard != null &&
                (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            if (!Provoked) AimDirection = Vector3.zero;
            if (Braking || Recoiling || !controlsEnabled || !focused)
            {
                CancelDash();
                return;
            }
            var space = keyboard?.spaceKey;
            if (space == null || Time.timeScale <= 0f)
            {
                CancelDash();
                return;
            }
            if (RushingCape) return;
            if (!Dashing && space.wasPressedThisFrame)
            {
                HoldingDash = true;
                // Lock distance before the dash adds rage or a hit reduces it.
                int steps = Mathf.Max(1, Mathf.RoundToInt(tuning.dashSeconds / Time.fixedDeltaTime));
                dashDuration = dashRampRemaining = steps * Time.fixedDeltaTime;
                dashDistance = NextDashDistance;
                // Sample once so consecutive boosts cannot compound above the driving cap.
                dashSpeedFloor = Mathf.Min(Speed, MaxSpeed) * 1.1f;
                launchPending = false;
                AddRage(tuning.ragePerDash);
            }
            // A second press during the release window continues the same dash.
            if (Dashing)
            {
                if (space.isPressed) dashReleaseRemaining = 0f;
                else if (HoldingDash || space.wasReleasedThisFrame) dashReleaseRemaining = DashReleaseSeconds;
                HoldingDash = space.isPressed;
            }
            if (!Provoked) ReadSteering(keyboard);
        }

        void ReadSteering(Keyboard keyboard)
        {
            if (mode == ControlMode.Mouse)
            {
                var mouse = Mouse.current;
                if (mouse == null || viewCamera == null) return;
                var cursor = mouse.position.ReadValue();
                if (panelVisible && panelRect.Contains(new Vector2(cursor.x, Screen.height - cursor.y))) return;
                if (ShoulderView)
                {
                    float x = viewCamera.ScreenToViewportPoint(cursor).x * 2f - 1f;
                    SteerRelative(Mathf.Sign(x) * Mathf.InverseLerp(0.06f, 1f, Mathf.Abs(x)));
                    return;
                }
                var ray = viewCamera.ScreenPointToRay(cursor);
                var origin = head ? head.position : transform.position;
                if (new Plane(Vector3.up, origin).Raycast(ray, out float distance))
                {
                    var delta = ray.GetPoint(distance) - origin;
                    delta.y = 0f;
                    // The cursor specifies heading only, never a destination or an arrival brake.
                    if (delta.sqrMagnitude > tuning.mouseDeadZone * tuning.mouseDeadZone) AimDirection = delta.normalized;
                }
            }
            else if (keyboard != null)
            {
                float inputSign = Confused ? -1f : 1f;
                float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0)
                    - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
                if (ShoulderView)
                {
                    SteerRelative(x * inputSign);
                    return;
                }
                float z = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
                AimDirection = new Vector3(x, 0f, z).normalized * inputSign;
            }
        }

        void SteerRelative(float turn)
        {
            AimDirection = turn == 0f ? Vector3.zero : Quaternion.AngleAxis(turn * 45f, Vector3.up) * Forward;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            // Measure the completed physics step so pushing against a wall doesn't count.
            Vector3 displacement = body.position - lastPosition;
            if (displacement.sqrMagnitude > 0.0001f * dt * dt)
                AddRage(tuning.ragePerMovingSecond * dt);
            lastPosition = body.position;
            if (RageFull && !ProjectileRecoil)
            {
                StepFinalCharge(dt);
                return;
            }
            if (HornsHeld)
            {
                // Keep reading clockwise steering even while the horns are pinned.
                float turn = Vector3.Cross(Forward, AimDirection).y;
                turnLead = Mathf.Clamp(turnLead + (turn > 0.15f ? dt : -dt), 0f, 0.2f);
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                return;
            }
            if (throwRemaining > 0f)
            {
                body.angularVelocity = Vector3.zero;
                body.MoveRotation(Quaternion.LookRotation(throwHeading));
                commandedVelocity = body.linearVelocity = throwHeading * throwSpeed;
                if (TurnPrimed)
                    throwHeading = Quaternion.AngleAxis(throwTurnRate * Mathf.Rad2Deg * dt, Vector3.up) * throwHeading;
                throwRemaining = Mathf.Max(0f, throwRemaining - dt);
                return;
            }
            DashStep = Dashing;
            if (dashReleaseRemaining > 0f)
            {
                dashReleaseRemaining -= dt;
                if (dashReleaseRemaining < 0.00001f) dashReleaseRemaining = 0f;
            }
            if (Bucking)
            {
                if (Time.fixedTime - buckStartedAt < BuckDuration) return;
                Bucking = false;
            }
            if (Circling)
            {
                if (circleStep < lapSteps)
                {
                    RunLap(dt);
                    return;
                }
                // Match the speed and heading of the final curve tangent.
                Circling = false;
                body.angularVelocity = Vector3.zero;
                if (TauntLap)
                {
                    // Lock the charge before the matador steps out of the way.
                    var gap = Vector3.ProjectOnPlane(tauntTarget.Value - Position, Vector3.up);
                    capeDirection = gap.sqrMagnitude > 0.001f ? gap.normalized : Forward;
                    CapeRushSpeed = NextDashDistance / Mathf.Max(dt, tuning.dashSeconds);
                }
                else body.linearVelocity = Forward * exitSpeed;
            }
            if (RushingCape && !Recoiling)
            {
                AimDirection = capeDirection;
                body.angularVelocity = Vector3.zero;
                body.MoveRotation(Quaternion.LookRotation(capeDirection));
                commandedVelocity = body.linearVelocity = capeDirection * CapeRushSpeed;
                return;
            }
            if (Provoked)
            {
                Vector3 direction = tauntTarget.Value - body.position;
                direction.y = 0f;
                AimDirection = direction.normalized;
            }
            if (Braking)
            {
                body.angularVelocity = Vector3.zero;
                commandedVelocity = Vector3.MoveTowards(body.linearVelocity, Vector3.zero,
                    tuning.brakeDeceleration * dt);
                launchPending = commandedVelocity.sqrMagnitude < 0.0001f;
            }
            else
            {
                Vector3 forward = body.rotation * Vector3.forward;
                if (Recoiling)
                {
                    body.angularVelocity = Vector3.zero;
                    commandedVelocity = StepRecoil(dt);
                }
                else
                {
                    commandedVelocity = StepDrive(forward, dt);
                    if (DashStep)
                    {
                        // Boost the normal drive vector without snapping the body to the aim.
                        dashDirection = commandedVelocity.sqrMagnitude > 0.0001f
                            ? commandedVelocity.normalized : forward;
                        commandedVelocity = dashDirection * Mathf.Max(StepDash(dt), dashSpeedFloor);
                    }
                    // Only spend distance actually travelled, and stop turning if drive reverses.
                    float forwardSpeed = Mathf.Min(Vector3.Dot(displacement, forward) / dt,
                        Vector3.Dot(commandedVelocity, forward));
                    StepSteering(forward, forwardSpeed, dt);
                }
            }
            body.linearVelocity = commandedVelocity;
        }

        internal void CatchHorns(Vector3 center, Vector3 outward, float reach)
        {
            float dt = Time.fixedDeltaTime;
            float duration = Mathf.Max(1, Mathf.RoundToInt(tuning.dashSeconds / dt)) * dt;
            throwSpeed = RushingCape ? CapeRushSpeed : Mathf.Max(1.1f * NextDashDistance / duration, Speed);
            turnLead = body.angularVelocity.y > 0.4f ? 0.2f : 0f;
            EndTaunt();
            StopForCelebration();
            HornsHeld = true;
            throwHeading = Vector3.Cross(Vector3.up, outward);
            center.y = Position.y;
            lastPosition = body.position = center + outward * reach;
            body.rotation = Quaternion.LookRotation(-outward);
        }

        internal void ReleaseHorns()
        {
            HornsHeld = false;
            // A prepared turn carries through the first quarter arc. Otherwise
            // keep the tangent until a real wall collision takes over.
            // Keep the turn inside the chalk even with the high-rage dash speed.
            float radius = Mathf.Max(1f, Mathf.Min(Track.MarkingRadii.x, Track.MarkingRadii.y) * 0.7f);
            throwTurnRate = Mathf.Max(tuning.maxAngularSpeed, throwSpeed / radius);
            throwRemaining = TurnPrimed ? Mathf.PI * 0.5f / throwTurnRate
                : Track.Length / Mathf.Max(1f, throwSpeed);
        }

        internal void BeginFinalCharge(Collider target)
        {
            ClearMatadorEffects();
            finalTarget = target;
            CancelDash();
            chargeAge = recoilRemaining = 0f;
            brakeHeld = false;
            commandedVelocity = body.linearVelocity = body.angularVelocity = Vector3.zero;
            AimDirection = Vector3.zero;
        }

        void StepFinalCharge(float dt)
        {
            DashStep = false;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            // The arena assigns the target in LateUpdate. A taunt dodge can still be airborne.
            if (!finalTarget || DefeatContact) return;
            Vector3 gap = finalTarget.transform.position - body.position;
            gap.y = 0f;
            if (gap.sqrMagnitude < 0.000001f) return;
            AimDirection = gap.normalized;
            var facing = Quaternion.LookRotation(AimDirection);
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, 720f * dt));
            if (!finalTarget.enabled) return;
            chargeAge += dt;
            if (chargeAge < 0.2f || Quaternion.Angle(body.rotation, facing) > 15f) return;
            // Follow a straight line even from a standstill. Never step past the trigger.
            float speed = Mathf.Min(MaxSpeed, 6f + (chargeAge - 0.2f) * 22f);
            body.linearVelocity = Vector3.ClampMagnitude(gap / dt, speed);
        }

        void OnTriggerEnter(Collider other)
        {
            CheckDefeatContact(other);
            TriggerEntered?.Invoke(other);
        }
        void OnTriggerStay(Collider other) => CheckDefeatContact(other);

        void CheckDefeatContact(Collider other)
        {
            if (other != finalTarget || DefeatContact) return;
            DefeatContact = true;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        internal enum Celebration { ReturnToCenter, BuckInPlace }
        internal Celebration HitCelebration { get; set; } = Celebration.ReturnToCenter;

        internal void CelebrateHit(float lapSeconds, Vector3 direction)
        {
            if (HitCelebration == Celebration.ReturnToCenter) BeginCircle(lapSeconds, direction);
            else BeginBuck();
        }

        internal void BeginBuck()
        {
            StopForCelebration();
            buckStartedAt = Time.fixedTime;
            Bucking = true;
        }

        void StopForCelebration()
        {
            brakeHeld = launchPending = false;
            CancelDash();
            recoilRemaining = 0f;
            AimDirection = Vector3.zero;
            commandedVelocity = body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        internal void BeginTauntLap(Vector3 target, float lapSeconds)
        {
            BeginTaunt(target);
            TauntLap = true;
            BeginCircle(lapSeconds, Forward);
        }

        void BeginCircle(float lapSeconds, Vector3 direction)
        {
            dashDirection = direction;
            Circling = true;
            StopForCelebration();

            float dt = Time.fixedDeltaTime;
            trackSpeed = Track.MarkingLength / lapSeconds;
            circleStep = 0;
            // Lead the nearest point so the leap lands running along the track.
            takeoff = body.position;
            takeoff.y = Track.Center.y;
            takeoffRotation = body.rotation;
            entryDistance = Track.NearestDistance(takeoff + dashDirection * 1.5f) - 5f;
            // Leave enough of a straight run after the full lap for a visible dodge.
            if (TauntLap && Vector3.ProjectOnPlane(Track.Sample(entryDistance) - tauntTarget.Value, Vector3.up).sqrMagnitude < 36f)
                entryDistance -= Track.Length * 0.25f;
            entryPoint = Track.Sample(entryDistance);
            Vector3 tangent = Track.ClockwiseTangent(entryDistance);
            landingRotation = Quaternion.LookRotation(tangent);
            float gap = Vector3.Distance(takeoff, entryPoint);
            approachSteps = Mathf.Max(1, Mathf.RoundToInt(Mathf.Clamp(gap / 20f, 0.32f, 0.48f) / dt));
            takeoffControl = takeoff + dashDirection * Mathf.Min(1.8f, gap * 0.3f);
            landingControl = entryPoint - tangent * (trackSpeed * approachSteps * dt / 3f);

            if (TauntLap)
            {
                int steps = Mathf.Max(1, Mathf.RoundToInt(Track.Length / (trackSpeed * dt)));
                lapSteps = approachSteps + steps;
                arcSeconds = steps * dt;
                trackSpeed = Track.Length / arcSeconds;
                turnSeconds = dt;
                return;
            }

            // Cut across the chalk on the last 30 degrees. Keep both endpoint velocities
            // continuous and land the end of the curve on a physics tick.
            float outerArc = Track.ClockwiseArcLength(entryDistance, 90f);
            float fullArc = Track.ClockwiseArcLength(entryDistance, 120f);
            arcSeconds = outerArc / trackSpeed;
            float turnDistance = entryDistance - outerArc;
            turnStart = Track.Sample(turnDistance);
            var outerExit = Track.Sample(entryDistance - fullArc);
            exitPoint = Vector3.Lerp(Track.Center, outerExit, 0.78f);
            exitSpeed = Mathf.Min(trackSpeed, tuning.launchSpeed, MaxSpeed);
            float duration = 1.35f * (fullArc - outerArc) / trackSpeed;
            int groundSteps = Mathf.CeilToInt((arcSeconds + duration) / dt);
            lapSteps = approachSteps + groundSteps;
            turnSeconds = groundSteps * dt - arcSeconds;
            turnControl = turnStart + Track.ClockwiseTangent(turnDistance) * (trackSpeed * turnSeconds / 3f);
            exitControl = exitPoint + (exitPoint - Track.Center).normalized * (exitSpeed * turnSeconds / 3f);
        }

        void RunLap(float dt)
        {
            int step = ++circleStep - approachSteps;
            body.angularVelocity = Vector3.zero;
            float elapsed = step * dt;
            Vector3 goal;
            if (step <= 0)
            {
                float t = (float)circleStep / approachSteps;
                float u = 1f - t;
                goal = takeoff * (u * u * u) + takeoffControl * (3f * u * u * t)
                    + landingControl * (3f * u * t * t) + entryPoint * (t * t * t);
                body.MoveRotation(Quaternion.Slerp(takeoffRotation, landingRotation, Mathf.SmoothStep(0f, 1f, t)));
            }
            else if (elapsed <= arcSeconds)
            {
                float distance = entryDistance - trackSpeed * elapsed;
                goal = Track.Sample(distance);
                body.MoveRotation(Quaternion.LookRotation(Track.ClockwiseTangent(distance)));
            }
            else
            {
                float t = TurnAt(elapsed);
                float u = 1f - t;
                goal = turnStart * (u * u * u) + turnControl * (3f * u * u * t)
                    + exitControl * (3f * u * t * t) + exitPoint * (t * t * t);
                var tangent = (turnControl - turnStart) * (u * u)
                    + (exitControl - turnControl) * (2f * u * t) + (exitPoint - exitControl) * (t * t);
                // Lead the direction of travel during the skid, then straighten for steering.
                var inward = Quaternion.LookRotation(Track.Center - goal);
                var heading = tangent.sqrMagnitude > 0.000001f ? Quaternion.LookRotation(tangent) : inward;
                body.MoveRotation(Quaternion.Slerp(heading, inward, 0.5f * DriftAt(t)));
            }
            goal.y = body.position.y;
            commandedVelocity = body.linearVelocity = (goal - body.position) / dt;
        }

        void StepSteering(Vector3 forward, float forwardSpeed, float dt)
        {
            body.maxAngularVelocity = tuning.maxAngularSpeed;
            float angularSpeed = body.angularVelocity.y;
            if (controlsEnabled && focused && AimDirection.sqrMagnitude > 0f)
            {
                float error = Vector3.SignedAngle(forward, AimDirection, Vector3.up) * Mathf.Deg2Rad;
                // Turning becomes heavier at speed; angular velocity survives direction changes.
                float speedPenalty = Mathf.Lerp(1f, tuning.steeringAtMaxSpeed, Mathf.Clamp01(Speed / MaxSpeed));
                angularSpeed += Mathf.Clamp(error * 2f, -1f, 1f) * tuning.turnAcceleration * speedPenalty * dt;
            }
            angularSpeed *= Mathf.Exp(-tuning.angularFriction * dt);
            // v = r * omega. Limit residual spin as well as new steering input.
            float limit = Mathf.Min(tuning.maxAngularSpeed,
                Mathf.Max(0f, forwardSpeed) / Mathf.Max(0.1f, tuning.minTurnRadius));
            body.angularVelocity = Vector3.up * Mathf.Clamp(angularSpeed, -limit, limit);
        }

        Vector3 StepRecoil(float dt)
        {
            float weight = recoilRemaining / recoilDuration;
            // Keep the original last step so StepDrive inherits the same low exit speed.
            if (!projectileRecoil && ++recoilStep < recoilSteps)
            {
                float remaining = (float)(recoilSteps - recoilStep) / (recoilSteps - 1);
                weight = wallRampScale * (0.1f + 0.9f * remaining * remaining * remaining);
            }
            Vector3 velocity = recoilVelocity * weight;
            recoilRemaining = Mathf.Max(0f, recoilRemaining - dt);
            if (recoilRemaining < 0.00001f) recoilRemaining = 0f;
            return velocity;
        }

        float StepDash(float dt)
        {
            // Integrate a quadratic ease-out from 80% to 110% of average speed.
            // Differences preserve the locked distance at any fixed timestep.
            static float RemainingFraction(float r) => r * (1.1f - 0.1f * r * r);

            // Sustain the final speed once the initial ramp has finished.
            if (dashRampRemaining <= 0f) return 1.1f * dashDistance / dashDuration;
            float before = RemainingFraction(dashRampRemaining / dashDuration);
            dashRampRemaining -= dt;
            if (dashRampRemaining < 0.00001f) dashRampRemaining = 0f;
            float after = RemainingFraction(dashRampRemaining / dashDuration);
            return dashDistance * (before - after) / dt;
        }

        Vector3 StepDrive(Vector3 forward, float dt)
        {
            Vector3 velocity = body.linearVelocity;
            Vector3 right = body.rotation * Vector3.right;
            float forwardSpeed = Vector3.Dot(velocity, forward) * Mathf.Exp(-tuning.forwardFriction * dt);
            float sideSpeed = Vector3.Dot(velocity, right) * Mathf.Exp(-tuning.lateralFriction * dt);
            // Keep the same acceleration curve relative to the cap despite forward friction.
            if (controlsEnabled && focused)
            {
                forwardSpeed += tuning.acceleration * (MaxSpeed / tuning.maxSpeed) * dt;
                if (launchPending) forwardSpeed = Mathf.Max(forwardSpeed, tuning.launchSpeed);
                launchPending = false;
            }
            return Vector3.ClampMagnitude(forward * forwardSpeed + right * sideSpeed, MaxSpeed);
        }

        void OnCollisionEnter(Collision collision) => TryStartRecoil(collision);
        void OnCollisionStay(Collision collision) => TryStartRecoil(collision);

        void TryStartRecoil(Collision collision)
        {
            if (collision.rigidbody != null || collision.contactCount == 0) return;
            ClearConfusion();
            if (Celebrating) return;
            if (ProjectileRecoil)
            {
                // Keep the remaining impulse when a wall blocks the shot, even at the rump.
                for (int i = 0; i < collision.contactCount; i++)
                {
                    Vector3 normal = Vector3.ProjectOnPlane(collision.GetContact(i).normal, Vector3.up).normalized;
                    if (Vector3.Dot(recoilVelocity, normal) >= 0f) continue;
                    recoilVelocity = Vector3.Reflect(recoilVelocity, normal);
                    break;
                }
                return;
            }
            if (RageFull || Recoiling) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                if (contact.thisCollider != HeadCollider && !TauntLap && throwRemaining <= 0f) continue;
                throwRemaining = 0f;
                if (TauntLap) EndTaunt();
                // The physics solver may already have removed the speed toward the wall.
                if (commandedVelocity.sqrMagnitude >= WallBreakSpeed * WallBreakSpeed)
                    WallBreak?.Invoke(contact.otherCollider);
                StartRecoil(Track.Center - body.position, tuning.ragePerWallHit);
                WallHit?.Invoke(contact.point);
                return;
            }
        }

        public void BeginTaunt(Vector3 target) => tauntTarget = target;

        internal void RushCape(Vector3 target, Vector3 direction)
        {
            BeginTaunt(target);
            float step = Time.fixedDeltaTime;
            float duration = Mathf.Max(1, Mathf.RoundToInt(tuning.dashSeconds / step)) * step;
            CapeRushSpeed = CapeRushScale * NextDashDistance / duration;
            capeDirection = direction;
            CancelDash();
            recoilRemaining = 0f;
            launchPending = false;
        }

        internal bool PassedCape => RushingCape && Vector3.Dot(Position - tauntTarget.Value, capeDirection) >= 0.4f;

        public void EndTaunt()
        {
            if (!Provoked) return;
            TauntLap = false;
            capeDirection = Vector3.zero;
            tauntTarget = null;
            AimDirection = Vector3.zero;
        }

        internal void ClearMatadorEffects()
        {
            HornsHeld = false;
            throwRemaining = turnLead = 0f;
            EndTaunt();
            SetZoneLock(false);
            ClearConfusion();
            Bucking = false;
            if (!Circling) return;
            Circling = false;
            commandedVelocity = body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        internal void ApplyShotgunHit(Vector3 direction, int rageGain)
        {
            StartRecoil(direction, rageGain, fromProjectile: true);
        }

        internal void ApplyHoopHit(Vector3 direction)
        {
            Circling = Bucking = false;
            DashStep = launchPending = false;
            StartRecoil(direction, 20, fromProjectile: true, fromHoop: true);
        }

        void StartRecoil(Vector3 direction, float rageGain, bool fromProjectile = false, bool fromHoop = false)
        {
            CancelDash();
            hoopHit = fromHoop;
            projectileRecoil = fromProjectile;
            float speed = Mathf.Max(tuning.minimumReboundSpeed, commandedVelocity.magnitude * tuning.reboundRatio);
            if (fromProjectile) speed = Mathf.Max(speed, tuning.launchSpeed);
            recoilDuration = recoilRemaining = fromHoop ? 0.85f : fromProjectile ? tuning.shotgunRecoilSeconds : tuning.recoilSeconds;
            // Sum StepRecoil's linear weights, including the final partial step, to preserve travel.
            float dt = Time.fixedDeltaTime;
            recoilStep = 0;
            recoilSteps = Mathf.Max(1, Mathf.CeilToInt(recoilDuration / dt));
            int n = recoilSteps - 1;
            float lastWeight = 1f - n * dt / Mathf.Max(dt, recoilDuration);
            float totalWeight = recoilSteps * (1f + lastWeight) * 0.5f;
            float distanceScale = (2f + dt) / (2f * dt * totalWeight);
            if (!fromProjectile && n > 0)
            {
                // Sum 0.1 + 0.9 * (i/n)^3 for i = n..1, reserving the last step.
                float rampWeight = 0.1f * n + 0.9f * (n + 1) * (n + 1) / (4f * n);
                wallRampScale = (totalWeight - lastWeight) / rampWeight;
            }
            direction.y = 0f;
            recoilVelocity = direction.normalized * (Mathf.Min(speed, MaxSpeed) * distanceScale);
            AddRage(rageGain);
        }

        internal void ApplyShurikenHit(int rageGain) => AddRage(rageGain);

        internal void ApplyConfusion(float seconds) => confusedUntil = Time.fixedTime + seconds;

        internal void ClearConfusion() => confusedUntil = 0f;

        public void ResetBull(Vector3? startPosition = null, bool keepRage = false)
        {
            CancelDash();
            ClearMatadorEffects();
            finalTarget = null;
            DefeatContact = GameOver = false;
            brakeHeld = false;
            launchPending = true;
            if (!keepRage) rage = Mathf.Min(tuning.startingRage, tuning.maxRage);
            recoilRemaining = 0f;
            commandedVelocity = Vector3.zero;
            AimDirection = Vector3.zero;
            body.position = startPosition ?? spawn;
            lastPosition = body.position;
            body.rotation = spawnRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        void OnDisable() => CancelDash();

        void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            if (!focused) CancelDash();
        }
    }
}
