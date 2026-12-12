using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BullMotor : MonoBehaviour
    {
        public enum ControlMode { Mouse, Keyboard }
        public ControlMode mode;
        public bool controlsEnabled = true;
        public BullTuning tuning;
        Vector3 commandedVelocity;
        Vector3 recoilVelocity;
        float recoilDuration;
        float recoilRemaining;
        public Rect panelRect;
        public bool panelVisible;
        public Camera viewCamera;

        public Vector3 Velocity => body == null ? Vector3.zero : body.linearVelocity;
        public float Speed => Velocity.magnitude;
        public bool Recoiling => recoilRemaining > 0f;
        public bool Dashing => dashRemaining > 0f;
        // Trigger callbacks run after FixedUpdate consumes the last dash step.
        public bool DashStep { get; private set; }
        public Vector3 DashDirection => dashDirection;
        public bool Circling => lap != null;
        MatadorFlight lap;
        Vector3 circleCenter, circleStart;
        float dashRemaining;
        Vector3 dashDirection;
        Transform tauntTarget;
        int pendingRage;
        public int Rage { get; private set; }
        public bool Provoked => tauntTarget != null;
        public Vector3 AimDirection { get; private set; }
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
            if (Provoked) return;
            AimDirection = Vector3.zero;
            if (Dashing || Circling || !controlsEnabled || !focused) return;
            var keyboard = Keyboard.current;
            if (!Recoiling && keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                dashDirection = body.rotation * Vector3.forward;
                dashRemaining = tuning.dashSeconds;
                return;
            }
            if (mode == ControlMode.Mouse)
            {
                var mouse = Mouse.current;
                if (mouse == null || viewCamera == null) return;
                var cursor = mouse.position.ReadValue();
                if (panelVisible && panelRect.Contains(new Vector2(cursor.x, Screen.height - cursor.y))) return;
                var ray = viewCamera.ScreenPointToRay(cursor);
                if (new Plane(Vector3.up, transform.position).Raycast(ray, out float distance))
                {
                    var delta = ray.GetPoint(distance) - transform.position;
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
                commandedVelocity = Vector3.ClampMagnitude(direction / dt, tuning.maxSpeed);
            }
            else if (Dashing)
            {
                body.angularVelocity = Vector3.zero;
                commandedVelocity = dashDirection * tuning.DashSpeed;
                dashRemaining -= dt;
                if (dashRemaining < 0.00001f) dashRemaining = 0f;
            }
            else
            {
                Vector3 forward = body.rotation * Vector3.forward;
                StepSteering(forward, dt);
                commandedVelocity = Recoiling ? StepRecoil(dt) : StepDrive(forward, dt);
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

        void StepSteering(Vector3 forward, float dt)
        {
            body.maxAngularVelocity = tuning.maxAngularSpeed;
            float angularSpeed = body.angularVelocity.y;
            if (controlsEnabled && focused && AimDirection.sqrMagnitude > 0f)
            {
                float error = Vector3.SignedAngle(forward, AimDirection, Vector3.up) * Mathf.Deg2Rad;
                // Turning becomes heavier at speed; angular velocity survives direction changes.
                float speedPenalty = Mathf.Lerp(1f, tuning.steeringAtMaxSpeed, Mathf.Clamp01(Speed / tuning.maxSpeed));
                angularSpeed += Mathf.Clamp(error * 2f, -1f, 1f) * tuning.turnAcceleration * speedPenalty * dt;
            }
            angularSpeed *= Mathf.Exp(-tuning.angularFriction * dt);
            body.angularVelocity = Vector3.up * Mathf.Clamp(angularSpeed, -tuning.maxAngularSpeed, tuning.maxAngularSpeed);

        }

        Vector3 StepRecoil(float dt)
        {
            Vector3 velocity = recoilVelocity * (recoilRemaining / recoilDuration);
            recoilRemaining = Mathf.Max(0f, recoilRemaining - dt);
            if (recoilRemaining < 0.00001f) recoilRemaining = 0f;
            return velocity;
        }

        Vector3 StepDrive(Vector3 forward, float dt)
        {
            Vector3 velocity = body.linearVelocity;
            Vector3 right = body.rotation * Vector3.right;
            float forwardSpeed = Vector3.Dot(velocity, forward) * Mathf.Exp(-tuning.forwardFriction * dt);
            float sideSpeed = Vector3.Dot(velocity, right) * Mathf.Exp(-tuning.lateralFriction * dt);
            if (controlsEnabled && focused) forwardSpeed += tuning.acceleration * dt;
            return Vector3.ClampMagnitude(forward * forwardSpeed + right * sideSpeed, tuning.maxSpeed);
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
                recoilVelocity = -commandedVelocity.normalized * Mathf.Min(speed, tuning.maxSpeed);
                recoilDuration = recoilRemaining = tuning.recoilSeconds;
                return;
            }
        }

        public void BeginTaunt(Transform target, int rageGain)
        {
            tauntTarget = target;
            pendingRage = rageGain;
            dashRemaining = recoilRemaining = 0f;
        }

        public void EndTaunt()
        {
            if (!Provoked) return;
            Rage += pendingRage;
            pendingRage = 0;
            tauntTarget = null;
            AimDirection = Vector3.zero;
        }

        public void ResetBull()
        {
            tauntTarget = null;
            pendingRage = Rage = 0;
            lap = null;
            DashStep = false;
            dashRemaining = 0f;
            recoilRemaining = 0f;
            commandedVelocity = Vector3.zero;
            AimDirection = Vector3.zero;
            body.position = new Vector3(-6f, 0.7f, 0f);
            body.rotation = Quaternion.Euler(0f, 90f, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        void OnApplicationFocus(bool hasFocus) { focused = hasFocus; }
    }
}
