using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BullMotor : MonoBehaviour
    {
        public enum ControlMode { Mouse, Keyboard }
        public event System.Action<Vector3> WallHit;
        public event System.Action<int> RageChanged;
        public ControlMode mode = ControlMode.Keyboard;
        public bool controlsEnabled = true;
        public BullTuning tuning;
        Vector3 commandedVelocity;
        Vector3 recoilVelocity;
        float recoilDuration;
        float recoilRemaining;
        internal bool ShotgunRecoil => shotgunRecoil && Recoiling;
        bool shotgunRecoil;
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
        public bool Dashing => dashRemaining > 0f;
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
        internal BullTrack Track { get; set; }
        bool leavingCircle;
        Vector3 takeoff, takeoffControl, landingControl, entryPoint;
        Quaternion takeoffRotation, landingRotation;
        internal float BuckProgress => Bucking ? Mathf.Clamp01((Time.time - buckStartedAt) / BuckDuration) : 0f;
        internal float JumpProgress =>
            Circling ? Mathf.Clamp01((circleStep - 1f +
            (Time.time - Time.fixedTime) / Time.fixedDeltaTime) / approachSteps) : 0f;
        float entryDistance, trackSpeed, arcSeconds, returnSeconds;
        Vector3 exitPoint, turnControl;
        readonly float[] returnDistances = new float[49];
        int approachSteps, circleStep;
        const float DashCooldownSeconds = 1f;
        float? timeScaleBeforeDashHold;
        internal bool HoldingDash => timeScaleBeforeDashHold.HasValue;
        float nextDashTime;
        float dashRemaining;
        float dashDuration;
        float dashDistance;
        float dashSpeedFloor;
        Vector3 dashDirection;
        Vector3? tauntTarget;
        float turnLockedUntil;
        int blockedTurnSide;
        internal int BlockedTurnSide => Time.fixedTime < turnLockedUntil ? blockedTurnSide : 0;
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
        public bool Provoked => tauntTarget != null;
        internal const float CapeRushScale = 0.5f;
        internal float CapeRushSpeed { get; private set; }
        Vector3 capeDirection;
        Vector3 capeOwner;
        internal bool RushingCape => capeDirection != Vector3.zero;
        bool counterAllowed;
        internal bool CanCounter => RushingCape && counterAllowed &&
            Vector3.ProjectOnPlane(capeOwner - Position, Vector3.up).sqrMagnitude <= 1f;
        internal bool AtDashSpeed => Speed >= NextDashDistance / Mathf.Max(Time.fixedDeltaTime, tuning.dashSeconds);
        public Vector3 AimDirection { get; private set; }
        public Vector3 HeadDirection => AimDirection != Vector3.zero ? AimDirection : transform.forward;
        Rigidbody body;
        Vector3 spawn;
        Quaternion spawnRotation;
        bool focused = true;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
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

        internal void CancelDashHold()
        {
            if (!timeScaleBeforeDashHold.HasValue) return;
            Time.timeScale = timeScaleBeforeDashHold.Value;
            timeScaleBeforeDashHold = null;
        }

        void Update()
        {
            if (RageFull || Celebrating)
            {
                CancelDashHold();
                return;
            }
            var keyboard = Keyboard.current;
            brakeHeld = controlsEnabled && focused && keyboard != null &&
                (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            if (!Provoked) AimDirection = Vector3.zero;
            if (Braking) dashRemaining = 0f;
            if (Braking || Recoiling || !controlsEnabled || !focused)
            {
                CancelDashHold();
                return;
            }
            var space = keyboard?.spaceKey;
            if (!timeScaleBeforeDashHold.HasValue && !Dashing && Time.time >= nextDashTime &&
                Time.timeScale > 0f && space != null && space.wasPressedThisFrame)
            {
                timeScaleBeforeDashHold = Time.timeScale;
                Time.timeScale *= 0.7f;
            }

            // Let the player prepare outside counter range and check distance on release.
            bool released = timeScaleBeforeDashHold.HasValue && space != null && space.wasReleasedThisFrame;
            if (released || space == null || !space.isPressed) CancelDashHold();
            if (RushingCape && !CanCounter) return;
            if (released)
            {
                nextDashTime = Time.time + DashCooldownSeconds;
                // Lock distance before the dash adds rage or a hit reduces it.
                int steps = Mathf.Max(1, Mathf.RoundToInt(tuning.dashSeconds / Time.fixedDeltaTime));
                dashDuration = dashRemaining = steps * Time.fixedDeltaTime;
                dashDistance = NextDashDistance;
                // Sample once so consecutive boosts cannot compound above the driving cap.
                dashSpeedFloor = Mathf.Min(Speed, MaxSpeed) * 1.1f;
                if (RushingCape) dashDirection = capeDirection;
                launchPending = false;
                AddRage(tuning.ragePerDash);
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
                float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0)
                    - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
                if (ShoulderView)
                {
                    SteerRelative(x);
                    return;
                }
                float z = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
                AimDirection = new Vector3(x, 0f, z).normalized;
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
            if (RageFull && !ShotgunRecoil)
            {
                StepFinalCharge(dt);
                return;
            }
            DashStep = Dashing;
            if (Bucking)
            {
                if (Time.fixedTime - buckStartedAt < BuckDuration) return;
                Bucking = false;
            }
            if (Circling && !leavingCircle)
            {
                RunLap(dt);
                return;
            }
            if (leavingCircle)
            {
                // Stop at the center before normal acceleration resumes next step.
                leavingCircle = false;
                Circling = false;
                commandedVelocity = body.linearVelocity = body.angularVelocity = Vector3.zero;
                return;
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

        internal void BeginFinalCharge(Collider target)
        {
            ClearMatadorEffects();
            finalTarget = target;
            chargeAge = dashRemaining = recoilRemaining = 0f;
            DashStep = brakeHeld = false;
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

        void OnTriggerEnter(Collider other) => CheckDefeatContact(other);
        void OnTriggerStay(Collider other) => CheckDefeatContact(other);

        void CheckDefeatContact(Collider other)
        {
            if (other != finalTarget || DefeatContact) return;
            DefeatContact = true;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        internal enum Celebration { BuckInPlace, ReturnToCenter }
        internal Celebration HitCelebration { get; set; } = Celebration.BuckInPlace;

        internal void CelebrateHit(float lapSeconds, Vector3 direction)
        {
            if (HitCelebration == Celebration.ReturnToCenter) BeginCircle(lapSeconds, direction);
            else BeginBuck();
        }

        void BeginBuck()
        {
            StopForCelebration();
            buckStartedAt = Time.fixedTime;
            Bucking = true;
        }

        void StopForCelebration()
        {
            brakeHeld = launchPending = false;
            dashRemaining = recoilRemaining = 0f;
            DashStep = false;
            AimDirection = Vector3.zero;
            commandedVelocity = body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        void BeginCircle(float lapSeconds, Vector3 direction)
        {
            dashDirection = direction;
            Circling = true;
            leavingCircle = false;
            StopForCelebration();

            float dt = Time.fixedDeltaTime;
            trackSpeed = Track.Length / lapSeconds;
            circleStep = 0;
            // Lead the nearest point so the leap lands running along the track.
            takeoff = body.position;
            takeoff.y = Track.Center.y;
            takeoffRotation = body.rotation;
            entryDistance = Track.NearestDistance(takeoff + dashDirection * 1.5f) - 5f;
            entryPoint = Track.Sample(entryDistance);
            Vector3 tangent = Track.ClockwiseTangent(entryDistance);
            landingRotation = Quaternion.LookRotation(tangent);
            float gap = Vector3.Distance(takeoff, entryPoint);
            approachSteps = Mathf.Max(1, Mathf.RoundToInt(Mathf.Clamp(gap / 20f, 0.32f, 0.48f) / dt));
            takeoffControl = takeoff + dashDirection * Mathf.Min(1.8f, gap * 0.3f);
            landingControl = entryPoint - tangent * (trackSpeed * approachSteps * dt / 3f);

            float arc = Track.ClockwiseArcLength(entryDistance, 150f);
            arcSeconds = arc / trackSpeed;
            float exitDistance = entryDistance - arc;
            exitPoint = Track.Sample(exitDistance);
            turnControl = exitPoint + Track.ClockwiseTangent(exitDistance) * (Vector3.Distance(exitPoint, Track.Center) * 0.75f);

            // Parameterize by distance so the bend does not introduce a second acceleration.
            Vector3 previous = exitPoint;
            int count = returnDistances.Length - 1;
            for (int i = 1; i <= count; i++)
            {
                Vector3 point = ReturnPoint((float)i / count);
                returnDistances[i] = returnDistances[i - 1] + Vector3.Distance(previous, point);
                previous = point;
            }
            float duration = 2f * returnDistances[count] / trackSpeed;
            returnSeconds = Mathf.Max(dt, Mathf.RoundToInt((arcSeconds + duration) / dt) * dt - arcSeconds);
        }

        Vector3 ReturnPoint(float t)
        {
            float u = 1f - t;
            return exitPoint * (u * u) + turnControl * (2f * u * t) + Track.Center * (t * t);
        }

        Vector3 ReturnToCenter(float t)
        {
            // Integrate a smooth deceleration from track speed to rest.
            float integral = trackSpeed * (t - t * t * t * (1f - 0.5f * t));
            int count = returnDistances.Length - 1;
            // Absorb fixed-step rounding in the middle, preserving both endpoint speeds.
            float residual = returnDistances[count] - 0.5f * trackSpeed * returnSeconds;
            float correction = t * t * t * (10f + t * (6f * t - 15f));
            float distance = returnSeconds * integral + residual * correction;
            int i = 1;
            while (i < count && returnDistances[i] < distance) i++;
            float fraction = Mathf.InverseLerp(returnDistances[i - 1], returnDistances[i], distance);
            return ReturnPoint((i - 1 + fraction) / count);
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
                goal = Track.Sample(entryDistance - trackSpeed * elapsed);
            else
            {
                float t = Mathf.Clamp01((elapsed - arcSeconds) / returnSeconds);
                leavingCircle = t >= 0.99999f;
                goal = leavingCircle ? Track.Center : ReturnToCenter(t);
            }
            goal.y = body.position.y;
            commandedVelocity = body.linearVelocity = (goal - body.position) / dt;
            if (step > 0 && commandedVelocity.sqrMagnitude > 0.001f)
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(commandedVelocity), 1800f * dt));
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
            if (angularSpeed * BlockedTurnSide > 0f) angularSpeed = 0f;
            body.angularVelocity = Vector3.up * Mathf.Clamp(angularSpeed, -limit, limit);
        }

        Vector3 StepRecoil(float dt)
        {
            Vector3 velocity = recoilVelocity * (recoilRemaining / recoilDuration);
            recoilRemaining = Mathf.Max(0f, recoilRemaining - dt);
            if (recoilRemaining < 0.00001f) recoilRemaining = 0f;
            return velocity;
        }

        float StepDash(float dt)
        {
            // Integrate a quadratic ease-out from 80% to 110% of average speed.
            // Differences preserve the locked distance at any fixed timestep.
            static float RemainingFraction(float r) => r * (1.1f - 0.1f * r * r);

            float before = RemainingFraction(dashRemaining / dashDuration);
            dashRemaining -= dt;
            if (dashRemaining < 0.00001f) dashRemaining = 0f;
            float after = RemainingFraction(dashRemaining / dashDuration);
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
            ClearDartLock();
            if (Celebrating) return;
            if (ShotgunRecoil)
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
                if (contact.thisCollider != HeadCollider) continue;
                StartRecoil(Track.Center - body.position, tuning.ragePerWallHit);
                WallHit?.Invoke(contact.point);
                return;
            }
        }

        public void BeginTaunt(Vector3 target) => tauntTarget = target;

        internal void RushCape(Vector3 owner, Vector3 target, Vector3 direction, bool allowCounter)
        {
            BeginTaunt(target);
            float step = Time.fixedDeltaTime;
            float duration = Mathf.Max(1, Mathf.RoundToInt(tuning.dashSeconds / step)) * step;
            CapeRushSpeed = CapeRushScale * NextDashDistance / duration;
            counterAllowed = allowCounter;
            capeOwner = owner;
            capeDirection = direction;
            dashRemaining = recoilRemaining = 0f;
            DashStep = launchPending = false;
        }

        internal bool PassedCape => RushingCape && Vector3.Dot(Position - tauntTarget.Value, capeDirection) >= 0.4f;

        public void EndTaunt()
        {
            if (!Provoked) return;
            capeDirection = Vector3.zero;
            tauntTarget = null;
            AimDirection = Vector3.zero;
        }

        internal void ClearMatadorEffects()
        {
            EndTaunt();
            ClearDartLock();
            Bucking = false;
            if (!Circling) return;
            Circling = false;
            leavingCircle = false;
            commandedVelocity = body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        internal void ApplyShotgunHit(Vector3 direction, int rageGain)
        {
            StartRecoil(direction, rageGain, fromShotgun: true);
        }

        void StartRecoil(Vector3 direction, float rageGain, bool fromShotgun = false)
        {
            dashRemaining = 0f;
            shotgunRecoil = fromShotgun;
            float speed = Mathf.Max(tuning.minimumReboundSpeed, commandedVelocity.magnitude * tuning.reboundRatio);
            if (fromShotgun) speed = Mathf.Max(speed, tuning.launchSpeed);
            // Preserve the old 2 s travel at the 1.5 s default, including the first full-speed step.
            float dt = Time.fixedDeltaTime;
            float distanceScale = (2f + dt) / (1.5f + dt);
            direction.y = 0f;
            recoilVelocity = direction.normalized * (Mathf.Min(speed, MaxSpeed) * distanceScale);
            recoilDuration = recoilRemaining = tuning.recoilSeconds;
            AddRage(rageGain);
        }

        internal void ApplyDartLock(Vector3 contactOffset, Vector3 incoming, float seconds)
        {
            Vector3 right = body.rotation * Vector3.right;
            float side = Vector3.Dot(right, contactOffset);
            if (Mathf.Abs(side) < 0.001f) side = Vector3.Dot(right, -incoming);
            blockedTurnSide = side < -0.0001f ? -1 : 1;
            turnLockedUntil = Time.fixedTime + seconds;
            if (body.angularVelocity.y * BlockedTurnSide > 0f) body.angularVelocity = Vector3.zero;
        }

        internal void ClearDartLock() => turnLockedUntil = 0f;

        public void ResetBull(Vector3? startPosition = null)
        {
            CancelDashHold();
            ClearMatadorEffects();
            finalTarget = null;
            DefeatContact = GameOver = false;
            brakeHeld = false;
            launchPending = true;
            rage = Mathf.Min(tuning.startingRage, tuning.maxRage);
            DashStep = false;
            dashRemaining = 0f;
            nextDashTime = 0f;
            recoilRemaining = 0f;
            commandedVelocity = Vector3.zero;
            AimDirection = Vector3.zero;
            body.position = startPosition ?? spawn;
            lastPosition = body.position;
            body.rotation = spawnRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        void OnDisable() => CancelDashHold();

        void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            if (!focused) CancelDashHold();
        }
    }
}
