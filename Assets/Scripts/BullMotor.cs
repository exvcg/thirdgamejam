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
        float recoilRemaining;
        public Rect panelRect;
        public bool panelVisible;
        public Camera viewCamera;

        public float Speed => body == null ? 0f : body.linearVelocity.magnitude;
        public bool Charging => controlsEnabled && focused && !brake && recoilRemaining <= 0f;
        public Vector3 AimDirection { get; private set; }
        Rigidbody body;
        bool brake;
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
            AimDirection = Vector3.zero;
            brake = false;
            if (!controlsEnabled || !focused) return;
            var keyboard = Keyboard.current;
            brake = keyboard != null && keyboard.spaceKey.isPressed;
            if (mode == ControlMode.Mouse)
            {
                var mouse = Mouse.current;
                if (mouse == null || !mouse.leftButton.isPressed || viewCamera == null) return;
                var cursor = mouse.position.ReadValue();
                if (panelVisible && panelRect.Contains(new Vector2(cursor.x, Screen.height - cursor.y))) return;
                var ray = viewCamera.ScreenPointToRay(cursor);
                if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance))
                {
                    var delta = ray.GetPoint(distance) - body.position;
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
            body.maxAngularVelocity = tuning.maxAngularSpeed;
            Vector3 forward = body.rotation * Vector3.forward;
            Vector3 right = body.rotation * Vector3.right;
            float angularSpeed = body.angularVelocity.y;
            if (controlsEnabled && focused && !brake && AimDirection.sqrMagnitude > 0f)
            {
                float error = Vector3.SignedAngle(forward, AimDirection, Vector3.up) * Mathf.Deg2Rad;
                // Turning becomes heavier at speed; angular velocity survives direction changes.
                float speedPenalty = Mathf.Lerp(1f, tuning.steeringAtMaxSpeed, Mathf.Clamp01(Speed / tuning.maxSpeed));
                angularSpeed += Mathf.Clamp(error * 2f, -1f, 1f) * tuning.turnAcceleration * speedPenalty * dt;
            }
            angularSpeed *= Mathf.Exp(-tuning.angularFriction * dt);
            body.angularVelocity = Vector3.up * Mathf.Clamp(angularSpeed, -tuning.maxAngularSpeed, tuning.maxAngularSpeed);

            Vector3 velocity = body.linearVelocity;
            float forwardSpeed = Vector3.Dot(velocity, forward) * Mathf.Exp(-(tuning.forwardFriction + (brake ? tuning.braking : 0f)) * dt);
            float sideSpeed = Vector3.Dot(velocity, right) * Mathf.Exp(-(tuning.lateralFriction + (brake ? tuning.braking : 0f)) * dt);
            if (Charging) forwardSpeed += tuning.acceleration * dt;
            recoilRemaining = Mathf.Max(0f, recoilRemaining - dt);
            body.linearVelocity = Vector3.ClampMagnitude(forward * forwardSpeed + right * sideSpeed, tuning.maxSpeed);
        }

        void OnCollisionEnter(Collision collision)
        {
            // Adjacent wall segments can report the same impact.
            if (collision.rigidbody != null || collision.contactCount == 0 || recoilRemaining > 0f) return;
            Vector3 normal = collision.GetContact(0).normal;
            normal.y = 0f;
            normal.Normalize();
            float impact = -Vector3.Dot(collision.relativeVelocity, normal);
            if (impact <= 0f) return;

            // Keep sliding along the wall while replacing the resolved normal speed.
            float rebound = Mathf.Max(tuning.minimumReboundSpeed, impact * tuning.reboundRatio);
            Vector3 slide = Vector3.ProjectOnPlane(body.linearVelocity, normal);
            body.linearVelocity = Vector3.ClampMagnitude(slide + normal * rebound, tuning.maxSpeed);
            recoilRemaining = tuning.recoilSeconds;
        }

        public void ResetBull()
        {
            recoilRemaining = 0f;
            AimDirection = Vector3.zero;
            body.position = new Vector3(-6f, 0.7f, 0f);
            body.rotation = Quaternion.Euler(0f, 90f, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        void OnApplicationFocus(bool hasFocus) { focused = hasFocus; }
    }
}
