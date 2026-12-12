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
        public float acceleration = 22f;
        public float maxSpeed = 13f;
        public float turnAcceleration = 13f;
        public float angularFriction = 3f;
        public float forwardFriction = 0.8f;
        public float lateralFriction = 2.5f;
        public float braking = 7f;
        public Rect panelRect;
        public bool panelVisible;
        public Camera viewCamera;

        public float Speed => body == null ? 0f : body.linearVelocity.magnitude;
        public bool Charging { get; private set; }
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
            body.maxAngularVelocity = 4f;
        }

        void Update()
        {
            Charging = false;
            AimDirection = Vector3.zero;
            brake = false;
            if (!controlsEnabled || !focused) return;
            var keyboard = Keyboard.current;
            brake = keyboard != null && keyboard.spaceKey.isPressed;
            if (mode == ControlMode.Mouse)
            {
                var mouse = Mouse.current;
                if (mouse == null || viewCamera == null) return;
                var cursor = mouse.position.ReadValue();
                if (panelVisible && panelRect.Contains(new Vector2(cursor.x, Screen.height - cursor.y))) return;
                var ray = viewCamera.ScreenPointToRay(cursor);
                if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance))
                {
                    var delta = ray.GetPoint(distance) - body.position;
                    delta.y = 0f;
                    // The cursor specifies heading only, never a destination or an arrival brake.
                    if (delta.sqrMagnitude > 0.16f) AimDirection = delta.normalized;
                    Charging = mouse.leftButton.isPressed;
                }
            }
            else if (keyboard != null)
            {
                float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0)
                    - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
                float z = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
                AimDirection = new Vector3(x, 0f, z).normalized;
                Charging = AimDirection.sqrMagnitude > 0f;
            }
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 forward = body.rotation * Vector3.forward;
            Vector3 right = body.rotation * Vector3.right;
            float angularSpeed = body.angularVelocity.y;
            if (Charging && AimDirection.sqrMagnitude > 0f && !brake)
            {
                float error = Vector3.SignedAngle(forward, AimDirection, Vector3.up) * Mathf.Deg2Rad;
                // Turning becomes heavier at speed; angular velocity survives direction changes.
                float speedPenalty = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(Speed / maxSpeed));
                angularSpeed += Mathf.Clamp(error * 2f, -1f, 1f) * turnAcceleration * speedPenalty * dt;
            }
            angularSpeed *= Mathf.Exp(-angularFriction * dt);
            body.angularVelocity = Vector3.up * Mathf.Clamp(angularSpeed, -4f, 4f);

            Vector3 velocity = body.linearVelocity;
            float forwardSpeed = Vector3.Dot(velocity, forward) * Mathf.Exp(-(forwardFriction + (brake ? braking : 0f)) * dt);
            float sideSpeed = Vector3.Dot(velocity, right) * Mathf.Exp(-(lateralFriction + (brake ? braking : 0f)) * dt);
            if (Charging && !brake) forwardSpeed += acceleration * dt;
            body.linearVelocity = Vector3.ClampMagnitude(forward * forwardSpeed + right * sideSpeed, maxSpeed);
        }

        public void ResetBull()
        {
            body.position = new Vector3(-6f, 0.7f, 0f);
            body.rotation = Quaternion.Euler(0f, 90f, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Charging = false;
        }

        void OnApplicationFocus(bool hasFocus) { focused = hasFocus; }
    }
}
