using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    public sealed class BullArenaPrototype : MonoBehaviour
    {
        readonly List<Material> materials = new List<Material>();
        BullMotor motor;
        Camera arenaCamera;
        bool showPanel;
        Rect panel = new Rect(18f, 80f, 330f, 520f);
        LineRenderer heading;
        float lastAspect;

        void Start()
        {
            arenaCamera = Camera.main;
            if (arenaCamera == null) arenaCamera = new GameObject("Arena Camera", typeof(Camera)).GetComponent<Camera>();
            arenaCamera.transform.SetPositionAndRotation(new Vector3(0f, 27f, -12f), Quaternion.Euler(66f, 0f, 0f));
            arenaCamera.orthographic = true;
            arenaCamera.clearFlags = CameraClearFlags.SolidColor;
            arenaCamera.backgroundColor = new Color(0.12f, 0.15f, 0.18f);
            FitCamera();

            var sand = Material("Sand", new Color(0.72f, 0.48f, 0.25f));
            var wall = Material("Terracotta", new Color(0.46f, 0.16f, 0.1f));
            var ivory = Material("Ivory", new Color(0.96f, 0.87f, 0.64f));
            var dark = Material("Bull charcoal", new Color(0.1f, 0.075f, 0.065f));
            var red = Material("Cape", new Color(0.75f, 0.025f, 0.04f));
            Shape("Sand oval", PrimitiveType.Cylinder, transform, new Vector3(0f, -0.22f, 0f), new Vector3(32f, 0.2f, 21f), sand);
            Shape("Outer stand", PrimitiveType.Cylinder, transform, new Vector3(0f, -0.65f, 0f), new Vector3(36f, 0.35f, 25f), wall);

            const int segments = 80;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float b = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 p = new Vector3(Mathf.Cos(a) * 16f, 0.55f, Mathf.Sin(a) * 10.5f);
                Vector3 q = new Vector3(Mathf.Cos(b) * 16f, 0.55f, Mathf.Sin(b) * 10.5f);
                var barrier = Shape("Arena barrier", PrimitiveType.Cube, transform, (p + q) * 0.5f,
                    new Vector3(0.45f, 1.4f, Vector3.Distance(p, q) + 0.12f), i % 5 == 0 ? ivory : wall, true);
                barrier.transform.rotation = Quaternion.LookRotation(q - p);
            }

            var bull = new GameObject("Bull - inertial controller");
            bull.transform.SetParent(transform);
            bull.transform.position = new Vector3(-6f, 0.7f, 0f);
            var collider = bull.AddComponent<SphereCollider>();
            collider.radius = 0.85f;
            bull.AddComponent<Rigidbody>();
            motor = bull.AddComponent<BullMotor>();
            motor.viewCamera = arenaCamera;
            Shape("Body", PrimitiveType.Sphere, bull.transform, Vector3.zero, new Vector3(1.35f, 1.15f, 2.1f), dark);
            Shape("Head", PrimitiveType.Sphere, bull.transform, new Vector3(0f, 0.12f, 1f), new Vector3(1.1f, 0.9f, 0.95f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                var horn = Shape("Horn", PrimitiveType.Capsule, bull.transform, new Vector3(side * 0.66f, 0.4f, 1.18f), new Vector3(0.18f, 0.44f, 0.18f), ivory);
                horn.transform.localRotation = Quaternion.Euler(35f, 0f, side * -32f);
                for (int leg = -1; leg <= 1; leg += 2)
                    Shape("Leg", PrimitiveType.Cube, bull.transform, new Vector3(side * 0.43f, -0.43f, leg * 0.65f), new Vector3(0.28f, 0.65f, 0.3f), dark);
            }
            var tail = Shape("Tail", PrimitiveType.Capsule, bull.transform, new Vector3(0f, 0.05f, -1.3f), new Vector3(0.12f, 0.4f, 0.12f), dark);
            tail.transform.localRotation = Quaternion.Euler(65f, 0f, 0f);
            motor.ResetBull();

            // A stationary reference makes wide turns and near misses easy to judge.
            Shape("Practice matador", PrimitiveType.Capsule, transform, new Vector3(6f, 0.9f, 0f), new Vector3(0.55f, 0.9f, 0.55f), ivory);
            Shape("Practice cape", PrimitiveType.Cube, transform, new Vector3(7f, 0.65f, -0.2f), new Vector3(1.5f, 1.2f, 0.12f), red);
            heading = new GameObject("Desired heading").AddComponent<LineRenderer>();
            heading.transform.SetParent(transform);
            heading.sharedMaterial = Material("Heading", new Color(1f, 0.72f, 0.2f));
            heading.positionCount = 2;
            heading.startWidth = 0.07f;
            heading.endWidth = 0.025f;
        }

        void FitCamera()
        {
            lastAspect = arenaCamera.aspect;
            arenaCamera.orthographicSize = Mathf.Max(13f, 19f / Mathf.Max(lastAspect, 0.1f));
        }

        void Update()
        {
            if (motor == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) showPanel = !showPanel;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) motor.ResetBull();
            motor.panelVisible = showPanel;
            motor.panelRect = panel;
            if (!Mathf.Approximately(lastAspect, arenaCamera.aspect)) FitCamera();
        }

        void LateUpdate()
        {
            if (motor == null) return;
            heading.enabled = motor.Charging && motor.AimDirection.sqrMagnitude > 0f;
            var origin = motor.transform.position + Vector3.up * 0.8f;
            heading.SetPosition(0, origin);
            heading.SetPosition(1, origin + motor.AimDirection * 3f);
        }

        void OnGUI()
        {
            if (motor == null) return;
            GUI.Box(new Rect(18f, 14f, Mathf.Min(670f, Screen.width - 36f), 54f),
                $"BULL / {motor.mode.ToString().ToUpperInvariant()}   |   Speed {motor.Speed:0.0} m/s\nF1: tuning   |   LMB: charge   |   WASD / arrows: direction   |   Space: brake   |   R: reset");
            if (showPanel) panel = GUI.Window(72401, panel, DrawPanel, "BULL / CONTROL LAB");
        }

        void DrawPanel(int id)
        {
            GUILayout.Label("Select one input. Both use the same motor.");
            bool wasMouse = motor.mode == BullMotor.ControlMode.Mouse;
            bool mouse = GUILayout.Toggle(wasMouse, "Mouse control");
            if (mouse != wasMouse) motor.mode = mouse ? BullMotor.ControlMode.Mouse : BullMotor.ControlMode.Keyboard;
            bool wasKeyboard = motor.mode == BullMotor.ControlMode.Keyboard;
            bool keyboard = GUILayout.Toggle(wasKeyboard, "Keyboard control");
            if (keyboard != wasKeyboard) motor.mode = keyboard ? BullMotor.ControlMode.Keyboard : BullMotor.ControlMode.Mouse;
            motor.controlsEnabled = GUILayout.Toggle(motor.controlsEnabled, "Input enabled (OFF = coast)");
            GUILayout.Label("Mouse: hold LMB, steer toward cursor.\nKeyboard: hold WASD / arrows to charge.\nRelease: coast. Space: hard brake.");
            Slider("Acceleration", ref motor.acceleration, 5f, 40f);
            Slider("Maximum speed", ref motor.maxSpeed, 4f, 22f);
            Slider("Turn acceleration", ref motor.turnAcceleration, 2f, 30f);
            Slider("Angular friction", ref motor.angularFriction, 0.5f, 10f);
            Slider("Forward friction", ref motor.forwardFriction, 0.1f, 4f);
            Slider("Lateral grip", ref motor.lateralFriction, 0.2f, 12f);
            GUILayout.Label("Low angular friction = longer rotation.\nLow lateral grip = wider drifting turns.");
            if (GUILayout.Button("Reset bull position / velocity (R)")) motor.ResetBull();
            if (GUILayout.Button("Restore default tuning"))
            {
                motor.acceleration = 22f; motor.maxSpeed = 13f; motor.turnAcceleration = 13f;
                motor.angularFriction = 3f; motor.forwardFriction = 0.8f; motor.lateralFriction = 2.5f;
            }
        }

        static void Slider(string label, ref float value, float min, float max)
        {
            GUILayout.Label($"{label}: {value:0.0}");
            value = GUILayout.HorizontalSlider(value, min, max);
        }

        Material Material(string label, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = label, color = color };
            materials.Add(material);
            return material;
        }

        static GameObject Shape(string label, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool solid = false)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = label;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid)
            {
                var collider = shape.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
            }
            return shape;
        }

        void OnDestroy()
        {
            foreach (var material in materials) if (material != null) Destroy(material);
        }
    }
}
