using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    public sealed class BullArenaPrototype : MonoBehaviour
    {
        static readonly string[] MatadorLabels = { "Basic", "Harpoon", "Rear" };
        readonly List<Material> materials = new List<Material>();
        [SerializeField] BullTuning tuning = null;
        enum MatadorMode { AI, PracticeDummy }
        [SerializeField, Tooltip("Select before entering Play Mode.")] MatadorMode matadorMode = MatadorMode.AI;
        [SerializeField] MatadorTuning matadorTuning;
        MatadorTuning fallbackMatadorTuning;
        MatadorEnemy matador;
        Renderer matadorBody;
        Material[] matadorColors;
        MatadorEnemy.Variant selectedMatador;
        bool matadorSpawnPending;
        BullTuning runtimeTuning;
        BullMotor motor;
        BullHoofDust dust;
        readonly List<Transform> legs = new List<Transform>();
        float walkPhase;
        float walkWeight;
        Transform torso, hindquarters;
        Mesh headMesh;
        Vector3 previousPosition;
        float previousYaw, rearOffset;
        float brakePose;
        BullDashWind dashWind;
        Vector2 scroll;
        Camera arenaCamera;
        bool showPanel;
        Rect panel = new Rect(18f, 80f, 330f, 520f);
        LineRenderer heading;
        [SerializeField] BullCameraTuning cameraTuning = null;
        [SerializeField] BullHitTuning hitTuning = null;
        BullHitTuning activeHitTuning;
        bool ownsHitTuning;
        DummyMatador practiceDummy;
        float framing;
        bool hitPending;
        float hitAge = float.PositiveInfinity;
        float? previousTimeScale;
        [SerializeField, Min(16f)] float arenaWidth = 32f;
        [SerializeField, Min(12f)] float arenaDepth = 64f / 3f;
        Vector3 focusOffset;
        Vector3 focusVelocity;
        float dashZoom;

        void Start()
        {
            ownsHitTuning = !hitTuning;
            activeHitTuning = ownsHitTuning ? ScriptableObject.CreateInstance<BullHitTuning>() : hitTuning;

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
            dashWind = new BullDashWind(bull.transform);
            var front = new GameObject("Forequarters").transform;
            front.SetParent(bull.transform, false);
            hindquarters = new GameObject("Hindquarters").transform;
            hindquarters.SetParent(bull.transform, false);
            torso = new GameObject("Chest").transform;
            torso.SetParent(front, false);
            // Keep the rear slightly inside the chest so turns don't expose a gap.
            Shape("Shoulders", PrimitiveType.Cube, torso, new Vector3(0f, 0.1f, 0.56f), new Vector3(1.2f, 0.86f, 0.91f), dark);
            Shape("Rump", PrimitiveType.Cube, hindquarters, new Vector3(0f, 0.02f, -0.375f), new Vector3(0.79f, 0.64f, 1.35f), dark);
            var gold = Material("Heading", new Color(1f, 0.72f, 0.2f));
            motor.head = CreateHead(torso, dark, gold);
            for (int side = -1; side <= 1; side += 2)
            {
                var horn = Shape("Horn", PrimitiveType.Capsule, motor.head, new Vector3(side * 0.42f, -0.12f, 0.04f), new Vector3(0.16f, 0.36f, 0.16f), ivory);
                horn.transform.localRotation = Quaternion.Euler(35f, 0f, side * -32f);
                for (int leg = -1; leg <= 1; leg += 2)
                {
                    float stance = leg > 0 ? 0.43f : 0.26f;
                    var foot = Shape("Leg", PrimitiveType.Cube, leg > 0 ? front : hindquarters, new Vector3(side * stance, -0.43f, leg * 0.65f), new Vector3(0.28f, 0.65f, 0.3f), dark);
                    dust.RegisterFoot(foot.transform, side, leg);
                    legs.Add(foot.transform);
                }
            }
            var tail = Shape("Tail", PrimitiveType.Capsule, hindquarters, new Vector3(0f, 0.05f, -1.3f), new Vector3(0.12f, 0.4f, 0.12f), dark);
            tail.transform.localRotation = Quaternion.Euler(65f, 0f, 0f);
            motor.ResetBull();
            ResetRearHeading();
            FollowBull(true);

            if (matadorMode == MatadorMode.AI)
            {
                var enemy = new GameObject("Matador");
                enemy.transform.SetParent(transform, false);
                enemy.transform.localPosition = new Vector3(6f, 0.9f, 0f);
                matadorColors = new[]
                {
                    ivory,
                    Material("Harpoon amber", new Color(1f, 0.61f, 0.12f)),
                    Material("Rear teal", new Color(0.12f, 0.73f, 0.67f))
                };
                matadorBody = Shape("Matador body", PrimitiveType.Capsule, enemy.transform, Vector3.zero,
                    new Vector3(0.65f, 0.9f, 0.65f), ivory).GetComponent<Renderer>();
                var cape = Shape("Raised cape", PrimitiveType.Cube, enemy.transform, new Vector3(0.85f, 0.55f, 0.2f),
                    new Vector3(1.4f, 0.9f, 0.12f), red);
                cape.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);

                var projectile = new GameObject("Matador harpoon").AddComponent<MatadorHarpoon>();
                projectile.transform.SetParent(transform, false);
                var shaft = Shape("Harpoon", PrimitiveType.Capsule, projectile.transform, new Vector3(0f, 0f, -0.5f),
                    new Vector3(0.16f, 0.65f, 0.16f), matadorColors[1]);
                shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var aim = new GameObject("Harpoon aim").AddComponent<LineRenderer>();
                aim.transform.SetParent(transform, false);
                aim.sharedMaterial = matadorColors[1];
                aim.widthMultiplier = 0.08f;
                aim.positionCount = 2;

                matador = enemy.AddComponent<MatadorEnemy>();
                if (!matadorTuning) fallbackMatadorTuning = ScriptableObject.CreateInstance<MatadorTuning>();
                matador.Initialize(matadorTuning ? matadorTuning : fallbackMatadorTuning, motor, cape,
                    new Vector2(arenaWidth, arenaDepth) * 0.5f, activeHitTuning, projectile, aim);
                matador.Hit += OnMatadorHit;
                SelectMatador(MatadorEnemy.Variant.Basic);
            }
            else
            {
                var dummy = new GameObject("Dummy matador").transform;
                dummy.SetParent(transform, false);
                dummy.localPosition = new Vector3(6f, 0f, 0f);
                var trigger = dummy.gameObject.AddComponent<CapsuleCollider>();
                trigger.center = Vector3.up * 0.9f;
                trigger.height = 1.8f;
                trigger.radius = 0.3f;
                trigger.isTrigger = true;
                var model = new GameObject("Matador model").transform;
                model.SetParent(dummy, false);
                model.localPosition = trigger.center;
                Shape("Body", PrimitiveType.Capsule, model, Vector3.zero, new Vector3(0.6f, 0.9f, 0.6f), ivory);
                Shape("Hat", PrimitiveType.Cylinder, model, new Vector3(0f, 0.86f, 0f), new Vector3(0.78f, 0.08f, 0.78f), dark);
                Shape("Practice cape", PrimitiveType.Cube, model, new Vector3(1f, -0.25f, -0.2f), new Vector3(1.5f, 1.2f, 0.12f), red);
                var shadow = Shape("Ground shadow", PrimitiveType.Cylinder, dummy, Vector3.zero,
                    new Vector3(0.95f, 0.01f, 0.65f), Material("Shadow", new Color(0.32f, 0.19f, 0.09f)));
                practiceDummy = dummy.gameObject.AddComponent<DummyMatador>();
                practiceDummy.Initialize(activeHitTuning, model, shadow.transform, new Vector2(arenaWidth, arenaDepth) * 0.5f);
                practiceDummy.Hit += OnMatadorHit;
            }

            heading = new GameObject("Desired heading").AddComponent<LineRenderer>();
            heading.transform.SetParent(transform);
            heading.sharedMaterial = gold;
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

        void OnMatadorHit()
        {
            motor.OnDashHit();
            hitPending = isActiveAndEnabled;
        }

        void TickHit()
        {
            var hit = activeHitTuning;
            if (hitPending && hit)
            {
                hitPending = false;
                hitAge = 0f;
                if (hit.hitStopSeconds > 0f)
                {
                    PauseTime();
                }
            }
            else
            {
                hitAge += Time.unscaledDeltaTime;
            }
            if (!hit || hitAge >= hit.hitStopSeconds) ResumeTime();
        }

        void PauseTime()
        {
            previousTimeScale ??= Time.timeScale;
            Time.timeScale = 0f;
        }

        void ResumeTime()
        {
            if (previousTimeScale.HasValue && Time.timeScale == 0f)
                Time.timeScale = previousTimeScale.Value;
            previousTimeScale = null;
        }

        void ClearHit()
        {
            hitPending = false;
            hitAge = float.PositiveInfinity;
            ResumeTime();
        }

        void OnDisable()
        {
            ClearHit();
            if (motor && arenaCamera) FollowBull(true);
        }

        void FollowBull(bool snap)
        {
            var hit = activeHitTuning;
            var target = motor.transform.position;
            float zoomTarget = motor.Dashing ? 1f : 0f;
            dashZoom = snap || cameraTuning.dashZoomSeconds <= 0f
                ? zoomTarget
                : Mathf.MoveTowards(dashZoom, zoomTarget, Time.deltaTime / cameraTuning.dashZoomSeconds);
            float size = cameraTuning.orthographicSize * Mathf.SmoothStep(1f, cameraTuning.dashZoomMultiplier, dashZoom);
            if (hit && hitAge < hit.zoomSeconds)
                size *= 1f - hit.zoomAmount * Mathf.SmoothStep(1f, 0f, hitAge / hit.zoomSeconds);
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
            if (snap) framing = 0f;
            else if (motor.Circling) framing = Mathf.MoveTowards(framing, 1f, Time.deltaTime * 8f);
            else framing = Mathf.MoveTowards(framing, 0f, Time.deltaTime * 2f);
            if (framing > 0f)
            {
                var opponent = practiceDummy ? practiceDummy.transform.position + Vector3.up * 0.9f : matador.transform.position;
                var halfGap = (opponent - target) * 0.5f;
                cameraFocus = Vector3.Lerp(cameraFocus, target + halfGap, Mathf.SmoothStep(0f, 1f, framing));
                var localGap = Quaternion.Inverse(rotation) * halfGap;
                float padding = 2f + hit.flightHeight * Mathf.Cos(cameraTuning.pitch * Mathf.Deg2Rad);
                float fit = Mathf.Max((Mathf.Abs(localGap.x) + 2f) / arenaCamera.aspect, Mathf.Abs(localGap.y) + padding);
                size = Mathf.Lerp(size, Mathf.Max(size, fit), framing);
            }
            arenaCamera.orthographicSize = size;
            if (hit && hitAge < hit.shakeSeconds)
            {
                float phase = hitAge * hit.shakeFrequency * 2f * Mathf.PI;
                float fade = 1f - hitAge / hit.shakeSeconds;
                var shake = new Vector3(0.8f * Mathf.Cos(phase), 0.6f * Mathf.Sin(phase * 1.37f), 0f);
                cameraFocus += rotation * shake * (hit.shakeAmplitude * fade * fade);
            }
            arenaCamera.transform.SetPositionAndRotation(cameraFocus - rotation * Vector3.forward * 30f, rotation);
        }

        void Update()
        {
            if (motor == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) showPanel = !showPanel;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) ResetRun();
            if (matadorSpawnPending) TrySpawnSelectedMatador();
            motor.panelVisible = showPanel;
            motor.panelRect = panel;
        }

        void ResetRun()
        {
            ClearHit();
            if (practiceDummy) practiceDummy.ResetDummy();
            brakePose = 0f;
            walkPhase = walkWeight = 0f;
            motor.ResetBull();
            ResetRearHeading();
            if (matador) SelectMatador(selectedMatador);
            dust.Clear();
            FollowBull(true);
        }

        void SelectMatador(MatadorEnemy.Variant variant)
        {
            selectedMatador = variant;
            ClearHit();
            framing = 0f;
            motor.ClearMatadorEffects();
            matador.Despawn();
            matadorSpawnPending = true;
            TrySpawnSelectedMatador();
        }

        void TrySpawnSelectedMatador()
        {
            if (!matador.TrySpawn(selectedMatador)) return;
            matadorSpawnPending = false;
            matadorBody.sharedMaterial = matadorColors[(int)selectedMatador];
            matador.gameObject.name = $"{selectedMatador} Matador";
        }

        void LateUpdate()
        {
            if (motor == null) return;
            if (motor.GameOver)
            {
                PauseTime();
                return;
            }
            TickHit();
            FollowBull(false);
            UpdateRearHeading();
            AnimateWalk();
            dashWind.Tick(motor.Dashing, Time.deltaTime);
            // Limit only the model. Steering and the guide keep the full input angle.
            const float maxHeadYaw = 60f;
            float yaw = Vector3.SignedAngle(motor.transform.forward, motor.HeadDirection, Vector3.up);
            motor.head.rotation = Quaternion.AngleAxis(Mathf.Clamp(yaw, -maxHeadYaw, maxHeadYaw), Vector3.up)
                * motor.transform.rotation;
            heading.enabled = motor.AimDirection.sqrMagnitude > 0f;
            var origin = motor.head.position + Vector3.up * 0.02f + motor.head.forward * 0.5f;
            heading.SetPosition(0, origin);
            heading.SetPosition(1, origin + motor.AimDirection * 1.5f);
        }

        void ResetRearHeading()
        {
            rearOffset = 0f;
            hindquarters.localRotation = Quaternion.identity;
            previousPosition = motor.transform.position;
            previousYaw = motor.transform.eulerAngles.y;
        }

        void UpdateRearHeading()
        {
            // The front follows the collider. The rear catches up as the bull advances.
            var front = motor.transform;
            float yaw = front.eulerAngles.y;
            float turn = Mathf.DeltaAngle(previousYaw, yaw);
            float advance = Mathf.Max(0f, Vector3.Dot(front.position - previousPosition, front.forward));
            previousPosition = front.position;
            previousYaw = yaw;

            // Integrate a uniform change of heading over this frame's travel.
            float travel = advance / Mathf.Max(0.01f, runtimeTuning.rearFollowDistance);
            float decay = Mathf.Exp(-travel);
            float turnWeight = travel > 0.001f ? (1f - decay) / travel : 1f;
            float limit = runtimeTuning.maxBodyBend;
            rearOffset = Mathf.Clamp(rearOffset * decay - turn * turnWeight, -limit, limit);
            hindquarters.localRotation = Quaternion.Euler(0f, rearOffset, 0f);
        }

        void AnimateWalk()
        {
            float brace = motor.Braking ? Mathf.Clamp01(motor.Speed / 5f) : 0f;
            brakePose = Mathf.MoveTowards(brakePose, brace, Time.deltaTime * (brace > brakePose ? 14f : 4f));
            torso.localRotation = Quaternion.Euler(10f * brakePose, 0f, 0f);
            torso.localPosition = new Vector3(0f, -0.065f, 0.08f) * brakePose;
            float speed = motor.Braking || motor.Recoiling ? 0f : motor.Speed;
            float run = Mathf.InverseLerp(0f, 13f, speed);
            float target = Mathf.InverseLerp(0.15f, 1.2f, speed);
            walkWeight = Mathf.MoveTowards(walkWeight, target, Time.deltaTime * 10f);

            // Each half-cycle starts with one diagonal pair touching down.
            int previousPair = (int)walkPhase;
            float cadence = Mathf.Min(4.5f, speed / Mathf.Lerp(1.3f, 2.2f, run));
            walkPhase = walkWeight == 0f ? 0f : Mathf.Repeat(walkPhase + 2f * cadence * Time.deltaTime, 2f);
            float swing = Mathf.Cos(walkPhase * Mathf.PI) * walkWeight;
            float lift = -Mathf.Sin(walkPhase * Mathf.PI) * walkWeight;
            for (int i = 0; i < legs.Count; i++)
            {
                float sign = i == 0 || i == 3 ? 1f : -1f;
                float stride = swing * sign;
                var leg = legs[i];
                var position = leg.localPosition;
                position.z = (i % 2 == 0 ? -0.65f : 0.65f) + stride * Mathf.Lerp(0.12f, 0.19f, run);
                position.y = -0.43f + Mathf.Max(0f, lift * sign) * Mathf.Lerp(0.15f, 0.23f, run);
                leg.localPosition = position;
                float braceAngle = position.z > 0f ? -26f : 12f;
                leg.localRotation = Quaternion.Euler(-Mathf.Lerp(18f, 29f, run) * stride + braceAngle * brakePose, 0f, 0f);
            }
            int pair = (int)walkPhase;
            dust.Tick(Time.deltaTime, pair != previousPair && speed > 0f ? pair : -1);
        }

        GUIStyle rageLabel, gameOverLabel;

        static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void DrawRage()
        {
            rageLabel ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                fontSize = 13, normal = { textColor = Color.white }
            };
            float capacity = motor.tuning.maxRage;
            float fraction = Mathf.Clamp01(motor.Rage / capacity);
            float height = Mathf.Min(340f, Screen.height * 0.48f);
            float x = Screen.width - 60f;
            float y = (Screen.height - height) * 0.5f;
            var accent = Color.Lerp(new Color(1f, 0.69f, 0.12f), new Color(1f, 0.12f, 0.08f), fraction);
            Fill(new Rect(x - 44, y - 30, 88, height + 60), new Color(0.07f, 0.04f, 0.04f, 0.9f));
            GUI.Label(new Rect(x - 44, y - 27, 88, 24), "RAGE", rageLabel);
            Fill(new Rect(x - 12, y, 24, height), new Color(0.31f, 0.19f, 0.18f));
            Fill(new Rect(x - 12, y + height * (1 - fraction), 24, height * fraction), accent);
            for (int i = 1; i < 10; i++)
                Fill(new Rect(x - 12, y + height * i / 10, 24, 1), new Color(0, 0, 0, 0.48f));
            GUI.Label(new Rect(x - 44, y + height + 3, 88, 24),
                $"{Mathf.FloorToInt(Mathf.Min(motor.Rage, capacity))} / {capacity:0.##}", rageLabel);
        }

        void OnGUI()
        {
            if (motor == null) return;
            if (motor.GameOver)
            {
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.07f, 0.01f, 0, 0.72f));
                DrawRage();
                gameOverLabel ??= new GUIStyle(rageLabel) { fontSize = 36 };
                GUI.Label(new Rect(0, Screen.height * 0.5f - 46, Screen.width, 54), "GAME OVER", gameOverLabel);
                GUI.Label(new Rect(0, Screen.height * 0.5f + 10, Screen.width, 28), "RAGE FULL   /   Press R to restart", rageLabel);
                return;
            }
            DrawRage();
            string opponent = "Practice Dummy";
            if (matador)
            {
                if (matador.gameObject.activeSelf) opponent = $"{matador.Kind} HP {matador.Health}";
                else if (matadorSpawnPending) opponent = $"Waiting to spawn {selectedMatador}";
                else opponent = $"{selectedMatador} defeated";
            }
            string bullStatus = motor.Provoked ? "   |   TAUNT" :
                motor.Braking ? "   |   BRAKE" : motor.Dashing ? "   |   DASH" : "";
            if (motor.Slowed) bullStatus += "   |   SLOWED";
            string steeringKeys = motor.mode == BullMotor.ControlMode.Keyboard ? "WASD / arrows" : "Cursor";
            string panelContents = matador ? "matador / tuning" : "tuning";
            GUI.Box(new Rect(18f, 14f, Mathf.Min(670f, Screen.width - 36f), 54f),
                $"BULL / {motor.mode.ToString().ToUpperInvariant()}   |   Speed {motor.Speed:0.0} m/s   |   {opponent}{bullStatus}\nF1: {panelContents}   |   {steeringKeys}: steer   |   Space: dash   |   Shift: brake   |   R: reset");
            panel.height = Mathf.Clamp(Screen.height - panel.y - 10f, 100f, 610f);
            if (showPanel) panel = GUI.Window(72401, panel, DrawPanel, "BULL / CONTROL LAB");
        }

        void DrawPanel(int id)
        {
            if (matador)
            {
                GUILayout.Label("Matador");
                int choice = GUILayout.Toolbar((int)selectedMatador, MatadorLabels);
                if (choice != (int)selectedMatador) SelectMatador((MatadorEnemy.Variant)choice);
                if (GUILayout.Button("Respawn selected matador")) SelectMatador(selectedMatador);
            }

            var settings = motor.tuning;
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Select one input. Both use the same motor.");
            int selection = GUILayout.Toolbar(motor.mode == BullMotor.ControlMode.Keyboard ? 0 : 1,
                new[] { "Keyboard (default)", "Mouse" });
            motor.mode = selection == 0 ? BullMotor.ControlMode.Keyboard : BullMotor.ControlMode.Mouse;
            motor.controlsEnabled = GUILayout.Toggle(motor.controlsEnabled, "Auto-charge + steering (OFF = coast)");
            GUILayout.Label($"Keyboard: steer with WASD / arrows.\nMouse: move cursor to steer.\nSpace: dash straight for {settings.dashSeconds:0.##} s.");
            Slider("Launch speed (m/s)", ref settings.launchSpeed, 0f, 13f);
            Slider("Acceleration", ref settings.acceleration, 5f, 40f);
            Slider("Brake deceleration (m/s²)", ref settings.brakeDeceleration, 10f, 80f);
            Slider("Base maximum speed", ref settings.maxSpeed, 4f, 22f);
            Slider("Base dash distance (m)", ref settings.baseDashDistance, 1f, 15f);
            Slider("Max dash distance (m)", ref settings.maxDashDistance, settings.baseDashDistance, 30f);
            GUILayout.Label($"Current limit: {motor.MaxSpeed:0.##} m/s   Next dash: {motor.NextDashDistance:0.##} m");
            Slider("Turn acceleration", ref settings.turnAcceleration, 2f, 30f);
            Slider("Minimum turn radius (m)", ref settings.minTurnRadius, 0.5f, 6f);
            Slider("Rear follow distance (m)", ref settings.rearFollowDistance, 0.1f, 1.5f);
            Slider("Max body bend (deg)", ref settings.maxBodyBend, 0f, 35f);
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

        Transform CreateHead(Transform parent, Material material, Material marking)
        {
            // Pivot on the top face so the cursor plane matches the visible triangle.
            var head = new GameObject("Head", typeof(MeshFilter), typeof(MeshRenderer));
            head.transform.SetParent(parent, false);
            head.transform.localPosition = new Vector3(0f, 0.66f, 1.08f);
            var left = new Vector3(-0.38f, 0f, -0.24f);
            var tip = new Vector3(0f, 0f, 0.5f);
            var right = new Vector3(0.38f, 0f, -0.24f);
            var down = Vector3.down * 0.56f;
            // Separate vertices per face keep the edges sharp under directional light.
            headMesh = new Mesh { name = "Triangular bull head" };
            headMesh.vertices = new[]
            {
                left, tip, right, left + down, right + down, tip + down,
                left + down, tip + down, tip, left,
                tip + down, right + down, right, tip,
                right + down, left + down, left, right,
                new Vector3(-0.16f, 0.005f, -0.08f), new Vector3(0f, 0.005f, 0.32f),
                new Vector3(0.16f, 0.005f, -0.08f)
            };
            headMesh.subMeshCount = 2;
            headMesh.SetTriangles(new[]
            {
                0, 1, 2, 3, 4, 5,
                6, 7, 8, 6, 8, 9,
                10, 11, 12, 10, 12, 13,
                14, 15, 16, 14, 16, 17
            }, 0);
            headMesh.SetTriangles(new[] { 18, 19, 20 }, 1);
            headMesh.RecalculateNormals();
            head.GetComponent<MeshFilter>().sharedMesh = headMesh;
            head.GetComponent<MeshRenderer>().sharedMaterials = new[] { material, marking };
            return head.transform;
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
            if (headMesh) Destroy(headMesh);
            if (runtimeTuning) Destroy(runtimeTuning);
            if (fallbackMatadorTuning) Destroy(fallbackMatadorTuning);
            if (ownsHitTuning && activeHitTuning) Destroy(activeHitTuning);
            foreach (var material in materials) if (material != null) Destroy(material);
        }
    }
}
