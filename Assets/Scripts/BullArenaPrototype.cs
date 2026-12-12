using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    public sealed class BullArenaPrototype : MonoBehaviour
    {
        readonly List<Material> materials = new List<Material>();
        [SerializeField] BullTuning tuning = null;
        [SerializeField] MatadorTuning matadorTuning;
        MatadorTuning fallbackMatadorTuning;
        MatadorEnemy matador;
        BullTuning runtimeTuning;
        BullMotor motor;
        BullHoofDust dust;
        Vector2 scroll;
        Camera arenaCamera;
        bool showPanel;
        Rect panel = new Rect(18f, 80f, 330f, 520f);
        LineRenderer heading;
        [SerializeField] BullCameraTuning cameraTuning = null;
        [SerializeField, Min(16f)] float arenaWidth = 48f;
        [SerializeField, Min(12f)] float arenaDepth = 32f;
        Vector3 focusOffset;
        Vector3 focusVelocity;
        float dashZoom;

        void Start()
        {
            arenaCamera = Camera.main;
            if (arenaCamera == null) arenaCamera = new GameObject("Arena Camera", typeof(Camera)).GetComponent<Camera>();
            arenaCamera.orthographic = true;
            arenaCamera.clearFlags = CameraClearFlags.SolidColor;
            arenaCamera.backgroundColor = new Color(0.12f, 0.15f, 0.18f);

            var sand = Material("Sand", new Color(0.72f, 0.48f, 0.25f));
            var wall = Material("Terracotta", new Color(0.46f, 0.16f, 0.1f));
            var ivory = Material("Ivory", new Color(0.96f, 0.87f, 0.64f));
            var dark = Material("Bull charcoal", new Color(0.1f, 0.075f, 0.065f));
            var red = Material("Cape", new Color(0.75f, 0.025f, 0.04f));
            Shape("Sand oval", PrimitiveType.Cylinder, transform, new Vector3(0f, -0.22f, 0f), new Vector3(arenaWidth, 0.2f, arenaDepth), sand);
            Shape("Outer stand", PrimitiveType.Cylinder, transform, new Vector3(0f, -0.65f, 0f), new Vector3(arenaWidth + 4f, 0.35f, arenaDepth + 4f), wall);

            const int segments = 120;
            Vector3 Rim(float angle) => new Vector3(Mathf.Cos(angle) * arenaWidth * 0.5f, 0.55f, Mathf.Sin(angle) * arenaDepth * 0.5f);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float b = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 p = Rim(a);
                Vector3 q = Rim(b);
                var barrier = Shape("Arena barrier", PrimitiveType.Cube, transform, (p + q) * 0.5f,
                    new Vector3(0.45f, 1.4f, Vector3.Distance(p, q) + 0.12f), i % 5 == 0 ? ivory : wall, true);
                barrier.transform.rotation = Quaternion.LookRotation(q - p);
            }

            // Ground markings give a sense of speed when the walls are off screen.
            foreach (float scale in new[] { 0.25f, 0.6f, 0.88f })
            {
                var ring = new GameObject("Sand marking").AddComponent<LineRenderer>();
                ring.transform.SetParent(transform, false);
                ring.useWorldSpace = false;
                ring.sharedMaterial = ivory;
                ring.widthMultiplier = 0.065f;
                ring.loop = true;
                ring.positionCount = segments;
                for (int i = 0; i < segments; i++)
                {
                    Vector3 point = Rim(i * Mathf.PI * 2f / segments) * scale;
                    point.y = 0f;
                    ring.SetPosition(i, point);
                }
            }

            var bull = new GameObject("Bull - inertial controller");
            bull.transform.SetParent(transform);
            bull.transform.position = new Vector3(-6f, 0.7f, 0f);
            var collider = bull.AddComponent<SphereCollider>();
            collider.radius = 0.85f;
            bull.AddComponent<Rigidbody>();
            motor = bull.AddComponent<BullMotor>();
            runtimeTuning = tuning ? Instantiate(tuning) : ScriptableObject.CreateInstance<BullTuning>();
            motor.tuning = runtimeTuning;
            motor.viewCamera = arenaCamera;
            dust = new BullHoofDust(motor);
            Shape("Body", PrimitiveType.Sphere, bull.transform, Vector3.zero, new Vector3(1.35f, 1.15f, 2.1f), dark);
            Shape("Head", PrimitiveType.Sphere, bull.transform, new Vector3(0f, 0.12f, 1f), new Vector3(1.1f, 0.9f, 0.95f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                var horn = Shape("Horn", PrimitiveType.Capsule, bull.transform, new Vector3(side * 0.66f, 0.4f, 1.18f), new Vector3(0.18f, 0.44f, 0.18f), ivory);
                horn.transform.localRotation = Quaternion.Euler(35f, 0f, side * -32f);
                for (int leg = -1; leg <= 1; leg += 2)
                {
                    var foot = Shape("Leg", PrimitiveType.Cube, bull.transform, new Vector3(side * 0.43f, -0.43f, leg * 0.65f), new Vector3(0.28f, 0.65f, 0.3f), dark);
                    dust.RegisterFoot(foot.transform, side, leg);
                }
            }
            var tail = Shape("Tail", PrimitiveType.Capsule, bull.transform, new Vector3(0f, 0.05f, -1.3f), new Vector3(0.12f, 0.4f, 0.12f), dark);
            tail.transform.localRotation = Quaternion.Euler(65f, 0f, 0f);
            motor.ResetBull();
            FollowBull(true);

            var enemy = new GameObject("Matador");
            enemy.transform.SetParent(transform, false);
            enemy.transform.localPosition = new Vector3(6f, 0.9f, 0f);
            Shape("Matador body", PrimitiveType.Capsule, enemy.transform, Vector3.zero, new Vector3(0.65f, 0.9f, 0.65f), ivory);
            var cape = Shape("Raised cape", PrimitiveType.Cube, enemy.transform, new Vector3(0.85f, 0.55f, 0.2f),
                new Vector3(1.4f, 0.9f, 0.12f), red);
            cape.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            matador = enemy.AddComponent<MatadorEnemy>();
            if (!matadorTuning) fallbackMatadorTuning = ScriptableObject.CreateInstance<MatadorTuning>();
            matador.Initialize(matadorTuning ? matadorTuning : fallbackMatadorTuning, motor, cape, new Vector2(arenaWidth, arenaDepth) * 0.5f);
            heading = new GameObject("Desired heading").AddComponent<LineRenderer>();
            heading.transform.SetParent(transform);
            heading.sharedMaterial = Material("Heading", new Color(1f, 0.72f, 0.2f));
            heading.positionCount = 2;
            heading.startWidth = 0.07f;
            heading.endWidth = 0.025f;
        }

        Vector3 LookAhead()
        {
            if (motor.Dashing || motor.mode == BullMotor.ControlMode.Keyboard)
                return Vector3.ClampMagnitude(motor.Velocity * cameraTuning.lookAheadTime, cameraTuning.keyboardLookAhead);

            if (Mouse.current == null || motor.AimDirection == Vector3.zero) return Vector3.zero;
            // Measure from screen center so moving the camera cannot amplify its own offset.
            Vector3 cursor = arenaCamera.ScreenToViewportPoint(Mouse.current.position.ReadValue());
            Vector3 offset = new Vector3((cursor.x - 0.5f) * arenaCamera.aspect, 0f,
                (cursor.y - 0.5f) / Mathf.Sin(cameraTuning.pitch * Mathf.Deg2Rad));
            return Vector3.ClampMagnitude(offset * 2f, 1f) * cameraTuning.mouseLookAhead;
        }

        void FollowBull(bool snap)
        {
            var target = motor.transform.position;
            float zoomTarget = motor.Dashing ? 1f : 0f;
            dashZoom = snap || cameraTuning.dashZoomSeconds <= 0f
                ? zoomTarget
                : Mathf.MoveTowards(dashZoom, zoomTarget, Time.deltaTime / cameraTuning.dashZoomSeconds);
            float size = cameraTuning.orthographicSize * Mathf.SmoothStep(1f, cameraTuning.dashZoomMultiplier, dashZoom);
            arenaCamera.orthographicSize = size;
            float limit = size * Mathf.Min(1f, arenaCamera.aspect) * 0.5f;
            var ahead = Vector3.ClampMagnitude(LookAhead(), limit);
            if (snap || cameraTuning.smoothTime <= 0f)
            {
                focusVelocity = Vector3.zero;
                focusOffset = ahead;
            }
            else
            {
                focusOffset = Vector3.SmoothDamp(focusOffset, ahead, ref focusVelocity, cameraTuning.smoothTime);
            }
            var cameraFocus = target + Vector3.ClampMagnitude(focusOffset, limit);
            var rotation = Quaternion.Euler(cameraTuning.pitch, 0f, 0f);
            arenaCamera.transform.SetPositionAndRotation(cameraFocus - rotation * Vector3.forward * 30f, rotation);
        }

        void Update()
        {
            if (motor == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) showPanel = !showPanel;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) ResetRun();
            motor.panelVisible = showPanel;
            motor.panelRect = panel;
        }

        void ResetRun()
        {
            motor.ResetBull();
            matador.ResetEnemy();
            dust.Clear();
            FollowBull(true);
        }

        void LateUpdate()
        {
            if (motor == null) return;
            FollowBull(false);
            dust.Tick(Time.deltaTime);
            heading.enabled = motor.AimDirection.sqrMagnitude > 0f;
            var origin = motor.transform.position + Vector3.up * 0.8f;
            heading.SetPosition(0, origin);
            heading.SetPosition(1, origin + motor.AimDirection * 3f);
        }

        void OnGUI()
        {
            if (motor == null) return;
            GUI.Box(new Rect(18f, 14f, Mathf.Min(670f, Screen.width - 36f), 54f),
                $"BULL / {motor.mode.ToString().ToUpperInvariant()}   |   Speed {motor.Speed:0.0} m/s   |   Rage {motor.Rage}   |   Matador HP {matador.Health}{(motor.Provoked ? "   |   TAUNT" : motor.Dashing ? "   |   DASH" : "")}\nF1: tuning   |   Cursor / WASD / arrows: steer   |   Space: dash   |   R: reset");
            panel.height = Mathf.Clamp(Screen.height - panel.y - 10f, 100f, 610f);
            if (showPanel) panel = GUI.Window(72401, panel, DrawPanel, "BULL / CONTROL LAB");
        }

        void DrawPanel(int id)
        {
            var settings = motor.tuning;
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Select one input. Both use the same motor.");
            bool wasMouse = motor.mode == BullMotor.ControlMode.Mouse;
            bool mouse = GUILayout.Toggle(wasMouse, "Mouse control");
            if (mouse != wasMouse) motor.mode = mouse ? BullMotor.ControlMode.Mouse : BullMotor.ControlMode.Keyboard;
            bool wasKeyboard = motor.mode == BullMotor.ControlMode.Keyboard;
            bool keyboard = GUILayout.Toggle(wasKeyboard, "Keyboard control");
            if (keyboard != wasKeyboard) motor.mode = keyboard ? BullMotor.ControlMode.Keyboard : BullMotor.ControlMode.Mouse;
            motor.controlsEnabled = GUILayout.Toggle(motor.controlsEnabled, "Auto-charge + steering (OFF = coast)");
            GUILayout.Label($"Mouse: move cursor to steer.\nKeyboard: steer with WASD / arrows.\nSpace: dash straight for {settings.dashSeconds:0.##} s.");
            Slider("Acceleration", ref settings.acceleration, 5f, 40f);
            Slider("Maximum speed", ref settings.maxSpeed, 4f, 22f);
            Slider("Turn acceleration", ref settings.turnAcceleration, 2f, 30f);
            Slider("Angular friction", ref settings.angularFriction, 0.5f, 10f);
            Slider("Forward friction", ref settings.forwardFriction, 0.1f, 4f);
            Slider("Lateral grip", ref settings.lateralFriction, 0.2f, 12f);
            Slider("Wall rebound ratio", ref settings.reboundRatio, 0f, 1f);
            Slider("Recoil seconds", ref settings.recoilSeconds, 0f, 5f);
            GUILayout.Label("Low angular friction = longer rotation.\nLow lateral grip = wider drifting turns.");
            if (GUILayout.Button("Reset bull position / velocity (R)")) ResetRun();
            if (GUILayout.Button("Reload tuning asset") && tuning)
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(tuning), settings);
            GUILayout.EndScrollView();
        }

        static void Slider(string label, ref float value, float min, float max)
        {
            GUILayout.Label($"{label}: {value:0.00}");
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
            if (runtimeTuning) Destroy(runtimeTuning);
            if (fallbackMatadorTuning) Destroy(fallbackMatadorTuning);
            foreach (var material in materials) if (material != null) Destroy(material);
        }
    }
}
