using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BullMotor : MonoBehaviour
    {
        public enum ControlMode { Mouse, Keyboard }
        public ControlMode mode = ControlMode.Keyboard;
        public bool controlsEnabled = true;
        public BullTuning tuning;
        Vector3 commandedVelocity;
        Vector3 recoilVelocity;
        float recoilDuration;
        float recoilRemaining;
        public Rect panelRect;
        public bool panelVisible;
        public Camera viewCamera;
        public Transform head;

        internal Vector3 Position => body.position;
        internal Vector3 Forward => body.rotation * Vector3.forward;
        public Vector3 Velocity => body == null ? Vector3.zero : body.linearVelocity;
        public float Speed => Velocity.magnitude;
        public bool Recoiling => recoilRemaining > 0f;
        bool brakeHeld;
        bool launchPending;
        public bool Braking => brakeHeld && !Recoiling && !Provoked && !Circling && !GameOver;
        public bool Dashing => dashRemaining > 0f;
        // Trigger callbacks run after FixedUpdate consumes the last dash step.
        public bool DashStep { get; private set; }
        public Vector3 DashDirection => dashDirection;
        public bool Circling => lap != null;
        MatadorFlight lap;
        Vector3 circleCenter, circleStart;
        float dashRemaining;
        float dashDuration;
        float dashDistance;
        Vector3 dashDirection;
        Transform tauntTarget;
        int pendingRage;
        float slowedUntil, slowedSpeedMultiplier;
        Vector3 lastPosition;
        double rage;
        public float Rage => (float)rage;
        public bool GameOver => Rage >= tuning.maxRage;
        public float MaxSpeed => Mathf.Lerp(Mathf.Min(tuning.maxSpeed, tuning.maxRageSpeed),
            tuning.maxRageSpeed, Mathf.InverseLerp(tuning.startingRage, tuning.maxRage, Rage));
        public float NextDashDistance => Mathf.Lerp(tuning.baseDashDistance, tuning.maxDashDistance,
            Mathf.InverseLerp(tuning.startingRage, tuning.maxDashDistanceRage, Rage));

        void AddRage(float amount)
        {
            rage = System.Math.Clamp(rage + amount, 0d, tuning.maxRage);
        }

        public void OnDashHit() => AddRage(-tuning.rageReductionPerHit);
        public bool Provoked => tauntTarget != null;
        public bool Slowed => !Provoked && Time.fixedTime < slowedUntil;
        public Vector3 AimDirection { get; private set; }
        public Vector3 HeadDirection => Dashing ? dashDirection :
            AimDirection != Vector3.zero ? AimDirection : transform.forward;
        Rigidbody body;
        bool focused = true;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            brakeHeld = controlsEnabled && focused && keyboard != null &&
                (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            if (GameOver || Provoked) return;
            AimDirection = Vector3.zero;
            if (Braking)
            {
                dashRemaining = 0f;
                return;
            }
            if (Dashing || Circling || Recoiling || !controlsEnabled || !focused) return;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                // Lock the visible head heading before processing new steering input.
                dashDirection = head ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : transform.forward;
                // Lock distance before the dash adds rage or a hit reduces it.
                int steps = Mathf.Max(1, Mathf.RoundToInt(tuning.dashSeconds / Time.fixedDeltaTime));
                dashDuration = dashRemaining = steps * Time.fixedDeltaTime;
                dashDistance = NextDashDistance;
                launchPending = false;
                AddRage(tuning.ragePerDash);
                return;
            }
            ReadSteering(keyboard);
        }

        void ReadSteering(Keyboard keyboard)
        {
            if (mode == ControlMode.Mouse)
            {
                var mouse = Mouse.current;
                if (mouse == null || viewCamera == null) return;
                var cursor = mouse.position.ReadValue();
                if (panelVisible && panelRect.Contains(new Vector2(cursor.x, Screen.height - cursor.y))) return;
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
                float z = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
                AimDirection = new Vector3(x, 0f, z).normalized;
            }
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            // Measure the completed physics step so pushing against a wall doesn't count.
            Vector3 displacement = body.position - lastPosition;
            if (displacement.sqrMagnitude > 0.0001f * dt * dt)
                AddRage(tuning.ragePerMovingSecond * dt);
            lastPosition = body.position;
            if (GameOver)
            {
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                DashStep = false;
                return;
            }
            DashStep = Dashing;
            if (Circling)
            {
                WalkCircle(dt);
                return;
            }
            if (Provoked)
            {
                Vector3 direction = tauntTarget.position - body.position;
                direction.y = 0f;
                AimDirection = direction.normalized;
                body.angularVelocity = Vector3.zero;
                if (AimDirection != Vector3.zero) body.MoveRotation(Quaternion.LookRotation(AimDirection));
                commandedVelocity = Vector3.ClampMagnitude(direction / dt, MaxSpeed);
            }
            else if (Braking)
            {
                body.angularVelocity = Vector3.zero;
                commandedVelocity = Vector3.MoveTowards(body.linearVelocity, Vector3.zero,
                    tuning.brakeDeceleration * dt);
                launchPending = commandedVelocity.sqrMagnitude < 0.0001f;
            }
            else if (Dashing)
            {
                body.angularVelocity = Vector3.zero;
                body.MoveRotation(Quaternion.LookRotation(dashDirection));
                commandedVelocity = dashDirection * StepDash(dt);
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
                    // Only spend distance actually travelled, and stop turning if drive reverses.
                    float forwardSpeed = Mathf.Min(Vector3.Dot(displacement, forward) / dt,
                        Vector3.Dot(commandedVelocity, forward));
                    StepSteering(forward, forwardSpeed, dt);
                }
            }
            if (Slowed)
            {
                commandedVelocity = DashStep
                    ? commandedVelocity * slowedSpeedMultiplier
                    : Vector3.ClampMagnitude(commandedVelocity, MaxSpeed * slowedSpeedMultiplier);
            }
            body.linearVelocity = commandedVelocity;
        }

        public void BeginCircle(MatadorFlight flight)
        {
            lap = flight;
            var center = flight.circleCenter;
            dashRemaining = recoilRemaining = 0f;
            DashStep = false;
            AimDirection = Vector3.zero;
            commandedVelocity = body.linearVelocity = body.angularVelocity = Vector3.zero;
            circleCenter = new Vector3(center.x, body.position.y, center.z);
            circleStart = body.position - circleCenter;
            if (circleStart.sqrMagnitude < 0.001f) circleStart = -dashDirection;
        }

        void WalkCircle(float dt)
        {
            float progress = lap.Progress;
            var radial = Quaternion.AngleAxis(360f * progress, Vector3.up) * circleStart;
            float radius = Mathf.SmoothStep(circleStart.magnitude, lap.circleRadius, progress * 4f);
            var goal = circleCenter + radial.normalized * radius;
            commandedVelocity = (goal - body.position) / dt;
            if (progress >= 1f) lap = null;
            body.linearVelocity = commandedVelocity;
            body.angularVelocity = Vector3.zero;
            if (commandedVelocity.sqrMagnitude > 0.001f)
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(commandedVelocity), 360f * dt));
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
            if (Circling || Recoiling || collision.rigidbody != null) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                if (Vector3.Dot(commandedVelocity, collision.GetContact(i).normal) >= 0f) continue;
                EndTaunt();
                dashRemaining = 0f;
                float speed = Mathf.Max(tuning.minimumReboundSpeed, commandedVelocity.magnitude * tuning.reboundRatio);
                // StepRecoil samples before decelerating, so travel is speed * (duration + dt) / 2.
                // Preserve the old 2 s travel at the new 1.5 s default, including capped hits.
                float dt = Time.fixedDeltaTime;
                float distanceScale = (2f + dt) / (1.5f + dt);
                recoilVelocity = -commandedVelocity.normalized * (Mathf.Min(speed, MaxSpeed) * distanceScale);
                recoilDuration = recoilRemaining = tuning.recoilSeconds;
                return;
            }
        }

        public void BeginTaunt(Transform target, int rageGain)
        {
            tauntTarget = target;
            launchPending = false;
            pendingRage = rageGain;
            dashRemaining = recoilRemaining = 0f;
            DashStep = false;
        }

        public void EndTaunt()
        {
            if (!Provoked) return;
            AddRage(pendingRage);
            ClearTaunt();
        }

        void ClearTaunt()
        {
            pendingRage = 0;
            tauntTarget = null;
            AimDirection = Vector3.zero;
        }

        internal void ClearMatadorEffects()
        {
            if (Provoked) ClearTaunt();
            slowedUntil = 0f;
            if (!Circling) return;
            lap = null;
            commandedVelocity = body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        public void ApplyHarpoonSlow(float seconds, float speedMultiplier)
        {
            slowedUntil = Time.fixedTime + seconds;
            slowedSpeedMultiplier = speedMultiplier;
        }

        public void ResetBull()
        {
            ClearMatadorEffects();
            launchPending = true;
            rage = Mathf.Min(tuning.startingRage, tuning.maxRage);
            DashStep = false;
            dashRemaining = 0f;
            recoilRemaining = 0f;
            commandedVelocity = Vector3.zero;
            AimDirection = Vector3.zero;
            body.position = new Vector3(-6f, 0.7f, 0f);
            lastPosition = body.position;
            body.rotation = Quaternion.Euler(0f, 90f, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        void OnApplicationFocus(bool hasFocus) { focused = hasFocus; }
    }
}
