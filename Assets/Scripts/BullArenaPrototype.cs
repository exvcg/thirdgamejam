using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    public sealed class BullArenaPrototype : MonoBehaviour
    {
        static readonly string[] CelebrationLabels = { "Buck in place", "Return to center" };
        static readonly string[] MatadorLabels = { "Basic", "Shotgun", "Rear", "Counter", "Dart" };
        readonly List<Material> materials = new List<Material>();
        const int Segments = 120;
        const float PracticeRadius = 25f;
        const float CounterRadius = 15f;
        sealed class Arena
        {
            public Transform root;
            public ArenaGates gates;
            public float depth;
            public BullTrack track;
            public readonly List<Spectator> spectators = new List<Spectator>();
        }

        Arena standardArena, practiceArena, counterArena, activeArena;
        Material wall, ivory, red;
        readonly System.Random cheerRandom = new System.Random(73);
        bool crowdMoving;
        readonly List<FleeingSpectator> runners = new();
        Material spectatorFade;
        Material[] crowdColors;
        [SerializeField] BullTuning tuning = null;
        [SerializeField] Material arenaMaterial;
        enum MatadorMode { AI, PracticeDummy }
        [SerializeField, Tooltip("Select before entering Play Mode.")] MatadorMode matadorMode = MatadorMode.AI;
        [SerializeField] MatadorTuning matadorTuning;
        [SerializeField] bool playEntrance = true;
        [SerializeField] string bossName = "엘 디에스트로!";
        ArenaEntrance entrance;
        MatadorTuning fallbackMatadorTuning;
        MatadorEnemy matador;
        MatadorModel matadorModel, dummyDefeatModel;
        Renderer matadorBody;
        Material[] matadorColors;
        MatadorEnemy.Variant? selectedMatador;
        bool matadorSpawnPending;
        BullTuning runtimeTuning;
        BullMotor motor;
        BullHoofDust dust;
        readonly List<Transform> legs = new List<Transform>();
        float walkPhase;
        float walkWeight;
        Transform bullVisual, torso, hindquarters;
        bool airborne;
        Mesh headMesh;
        PhysicsMaterial bullSlide;
        Material eyeMaterial;
        BullFaceEffects faceEffects;
        bool redEyes;
        Vector3 previousPosition;
        float previousYaw, rearOffset;
        float brakePose;
        BullTauntMark tauntMark;
        Vector2 scroll;
        Camera arenaCamera;
        float originalFov, originalNearClip, headYaw;
        bool showPanel;
        Rect panel = new Rect(18f, 80f, 330f, 520f);
        LineRenderer heading;
        [SerializeField] BullCameraTuning cameraTuning = null;
        [SerializeField] BullHitTuning hitTuning = null;
        BullHitTuning activeHitTuning;
        bool ownsHitTuning;
        DummyMatador practiceDummy;
        bool DummyActive => practiceDummy && practiceDummy.isActiveAndEnabled;
        float framing;
        enum Impact { None, Hit, DashDodge }
        Impact pendingImpact, currentImpact;
        float impactAge = float.PositiveInfinity;
        // Only a damaging hit animates the health and rage bars.
        float hitAge => currentImpact == Impact.Hit ? impactAge : float.PositiveInfinity;
        float rageBeforeHit;
        BullRageVignette rageVignette;
        BullDashFocus dashFocus;
        BullDefeat defeat;
        float? chargeStarted;
        float? previousTimeScale;
        [SerializeField, Min(16f)] float arenaWidth = 32f;
        [SerializeField, Min(12f)] float arenaDepth = 64f / 3f;
        Vector3 focusOffset;
        Vector3 focusVelocity;
        const float FocusZoomReduction = 0.10f;
        float dashZoom, focusZoom = 1f;

        void Start()
        {
            ownsHitTuning = !hitTuning;
            activeHitTuning = ownsHitTuning ? ScriptableObject.CreateInstance<BullHitTuning>() : hitTuning;

            arenaCamera = Camera.main;
            if (arenaCamera == null) arenaCamera = new GameObject("Arena Camera", typeof(Camera)).GetComponent<Camera>();
            arenaCamera.orthographic = true;
            originalFov = arenaCamera.fieldOfView;
            originalNearClip = arenaCamera.nearClipPlane;
            arenaCamera.clearFlags = CameraClearFlags.SolidColor;
            arenaCamera.backgroundColor = new Color(0.12f, 0.15f, 0.18f);

            wall = Material("Terracotta", new Color(0.46f, 0.16f, 0.1f));
            ivory = Material("Ivory", new Color(0.96f, 0.87f, 0.64f));
            var dark = Material("Bull charcoal", new Color(0.1f, 0.075f, 0.065f));
            red = Material("Cape", new Color(0.75f, 0.025f, 0.04f));
            crowdColors = new[]
            {
                ivory,
                Material("Crowd teal", new Color(0.16f, 0.48f, 0.47f)),
                Material("Crowd ochre", new Color(0.88f, 0.56f, 0.19f)),
                Material("Crowd blue", new Color(0.24f, 0.34f, 0.54f)),
                Material("Crowd rose", new Color(0.69f, 0.32f, 0.31f))
            };
            bool duel = matadorMode == MatadorMode.AI;
            var radii = new Vector2(arenaWidth, arenaDepth) * 0.5f;
            float gateWidth = duel ? ArenaGates.OpeningRadius(radii.x, Segments) : 0f;
            activeArena = standardArena = BuildArena(radii, gateWidth, false);
            var bull = new GameObject("Bull - inertial controller");
            bull.transform.SetParent(transform);
            bull.transform.localPosition = duel ? new Vector3(0f, 0.7f, 2.5f - radii.y) : new Vector3(-6f, 0.7f, 0f);
            bull.transform.localRotation = duel ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            var torsoCollider = bull.AddComponent<CapsuleCollider>();
            torsoCollider.direction = 2; // Local Z, from rump to shoulders.
            torsoCollider.height = 2.1f;
            torsoCollider.radius = 0.6f;
            // Keep the impact volume on the rigidbody, independent of visual head yaw.
            var headCollider = bull.AddComponent<SphereCollider>();
            headCollider.center = new Vector3(0f, 0.32f, 1.22f);
            headCollider.radius = 0.36f;
            // Let the solver remove inward speed while keeping motion along the wall.
            bullSlide = new PhysicsMaterial("Bull wall slide")
            {
                staticFriction = 0f,
                dynamicFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f
            };
            torsoCollider.sharedMaterial = headCollider.sharedMaterial = bullSlide;
            bull.AddComponent<Rigidbody>();
            motor = bull.AddComponent<BullMotor>();
            motor.HeadCollider = headCollider;
            motor.WallHit += OnWallHit;
            motor.RageChanged += ShowRageChange;
            runtimeTuning = tuning ? Instantiate(tuning) : ScriptableObject.CreateInstance<BullTuning>();
            motor.tuning = runtimeTuning;
            motor.Track = activeArena.track;
            motor.viewCamera = arenaCamera;
            dust = new BullHoofDust(motor);
            bullVisual = new GameObject("Bull model").transform;
            bullVisual.SetParent(bull.transform, false);
            var front = new GameObject("Forequarters").transform;
            front.SetParent(bullVisual, false);
            hindquarters = new GameObject("Hindquarters").transform;
            hindquarters.SetParent(bullVisual, false);
            torso = new GameObject("Chest").transform;
            torso.SetParent(front, false);
            // Keep the rear slightly inside the chest so turns don't expose a gap.
            Shape("Shoulders", PrimitiveType.Cube, torso, new Vector3(0f, 0.1f, 0.56f), new Vector3(1.2f, 0.86f, 0.91f), dark);
            Shape("Rump", PrimitiveType.Cube, hindquarters, new Vector3(0f, 0.02f, -0.375f), new Vector3(0.79f, 0.64f, 1.35f), dark);
            var gold = Material("Heading", new Color(1f, 0.72f, 0.2f));
            motor.head = CreateHead(torso, dark);
            tauntMark = Instantiate(Resources.Load<BullTauntMark>("BullTauntMark"), bullVisual);
            tauntMark.gameObject.SetActive(false);
            for (int side = -1; side <= 1; side += 2)
            {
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
            rageHorn = Resources.Load<Texture2D>("RageHorn");
            rageMuzzle = Resources.Load<Texture2D>("RageMuzzle");
            ragePuff = Resources.Load<Texture2D>("RagePuff");
            rageVignette = new BullRageVignette(motor.RageStage);
            dashFocus = new BullDashFocus(arenaCamera, bullVisual);
            ResetRearHeading();
            FollowBull(true);

            void CreateMatador()
            {
                var enemy = new GameObject("Matador");
                enemy.transform.SetParent(transform, false);
                enemy.transform.localPosition = new Vector3(0f, 0.9f, radii.y - 2.5f);
                matadorModel = new MatadorModel(this, enemy.transform, ivory, dark, red);
                matadorColors = new[]
                {
                    red,
                    Material("Shotgun amber", new Color(1f, 0.61f, 0.12f)),
                    Material("Rear teal", new Color(0.12f, 0.73f, 0.67f)),
                    Material("Counter violet", new Color(0.62f, 0.24f, 0.95f)),
                    Material("Dart green", new Color(0.44f, 0.85f, 0.16f))
                };
                matadorBody = matadorModel.Root.Find("Jacket").GetComponent<Renderer>();
                var dart = new GameObject("Matador dart").AddComponent<MatadorDart>();
                dart.transform.SetParent(transform, false);
                var dartColor = matadorColors[(int)MatadorEnemy.Variant.Dart];
                var shaft = Shape("Dart", PrimitiveType.Capsule, dart.transform, Vector3.back * 0.2f,
                    new Vector3(0.09f, 0.27f, 0.09f), dartColor);
                shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                dart.gameObject.SetActive(false);
                var aim = new GameObject("Dart aim").AddComponent<LineRenderer>();
                aim.transform.SetParent(transform, false);
                aim.sharedMaterial = dartColor;
                aim.widthMultiplier = 0.08f;
                aim.positionCount = 2;
                aim.enabled = false;
                matador = enemy.AddComponent<MatadorEnemy>();
                if (!matadorTuning) fallbackMatadorTuning = ScriptableObject.CreateInstance<MatadorTuning>();
                matador.Initialize(matadorTuning ? matadorTuning : fallbackMatadorTuning, motor, matadorModel, radii, activeHitTuning, new MatadorShotgun(enemy.transform, dark, matadorColors[1]), dart, aim);
                matador.Hit += OnMatadorHit;
                matador.Dodged += Cheer;
                matador.DashDodged += OnDashDodged;
            }

            CreateMatador();
            dashFocus.AddOpponent(matadorModel.Root);
            if (duel)
            {
                var gates = standardArena.gates = new ArenaGates(this, standardArena.root, radii.y, gateWidth, wall, ivory);
                SelectMatador(MatadorEnemy.Variant.Basic);
                if (playEntrance)
                {
                    // Only the visual children move. Physics stays at the two starting marks.
                    motor.enabled = matador.enabled = false;
                    entrance = new ArenaEntrance(gates, arenaCamera, cameraTuning, radii, matadorModel, bullVisual, motor.head, tail.transform, legs, dust);
                }
            }
            else
            {
                matador.Despawn();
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
                dashFocus.AddOpponent(model);
                practiceDummy.Initialize(activeHitTuning, model, shadow.transform, new Vector2(arenaWidth, arenaDepth) * 0.5f);
                practiceDummy.Hit += OnMatadorHit;
                dummyDefeatModel = new MatadorModel(this, transform, ivory, dark, red);
                dummyDefeatModel.Root.gameObject.SetActive(false);
            }

            heading = new GameObject("Desired heading").AddComponent<LineRenderer>();
            heading.transform.SetParent(transform);
            heading.sharedMaterial = gold;
            heading.positionCount = 2;
            heading.enabled = false;
            heading.startWidth = 0.07f;
            heading.endWidth = 0.025f;
        }

        Vector3 LookAhead()
        {
            if (motor.Celebrating) return Vector3.zero;
            if (motor.RageFull || motor.Provoked || motor.Dashing || motor.mode == BullMotor.ControlMode.Keyboard)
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
            rageBeforeHit = motor.Rage;
            motor.OnDashHit();
            if (isActiveAndEnabled) pendingImpact = Impact.Hit;
        }

        void OnDashDodged()
        {
            if (isActiveAndEnabled) pendingImpact = Impact.DashDodge;
        }

        void Cheer()
        {
            foreach (var spectator in activeArena.spectators) spectator.Cheer(cheerRandom);
            crowdMoving = true;
        }

        void TickHit()
        {
            var hit = activeHitTuning;
            if (pendingImpact != Impact.None && hit)
            {
                currentImpact = pendingImpact;
                pendingImpact = Impact.None;
                impactAge = 0f;
                Cheer();
                if (hit.hitStopSeconds > 0f)
                {
                    PauseTime();
                }
            }
            else
            {
                impactAge += Time.unscaledDeltaTime;
            }
            if (!hit || impactAge >= hit.hitStopSeconds) ResumeTime();
        }

        void PauseTime()
        {
            if (motor) motor.CancelDashHold();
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
            foreach (var runner in runners)
                if (runner) runner.Remove();
            runners.Clear();
            activeArena?.gates?.Swing(0f);
            if (crowdMoving)
            {
                foreach (var spectator in activeArena.spectators) spectator.Rest();
                crowdMoving = false;
            }
            pendingImpact = currentImpact = Impact.None;
            impactAge = float.PositiveInfinity;
            ResumeTime();
        }

        void OnDisable()
        {
            if (motor) motor.CancelDashHold();
            dashFocus?.Reset();
            FinishEntrance();
            EndDefeat();
            ClearHit();
            if (motor && arenaCamera)
            {
                SetShoulderView(false);
                FollowBull(true);
            }
        }

        void SetShoulderView(bool enabled)
        {
            motor.ShoulderView = enabled;
            arenaCamera.orthographic = !enabled;
            arenaCamera.fieldOfView = enabled ? 65f : originalFov;
            arenaCamera.nearClipPlane = enabled ? 0.05f : originalNearClip;
            headYaw = 0f;
        }

        void FollowShoulder()
        {
            arenaCamera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(
                Mathf.Tan(32.5f * Mathf.Deg2Rad) * (1f - FocusZoomReduction * dashFocus.Strength));
            // Follow the interpolated body so head turns and braking don't shake the view.
            var bull = motor.transform;
            var position = bull.TransformPoint(1.05f, 1.85f, -3.2f);
            var local = transform.InverseTransformPoint(position);
            float radius = new Vector2(local.x, local.z).magnitude;
            // Lift over the crowd when the bull turns away from the perimeter.
            float lift = Mathf.SmoothStep(0f, 1.6f, Mathf.InverseLerp(PracticeRadius - 0.5f, PracticeRadius + 3f, radius));
            position.y += lift;
            var focus = bull.TransformPoint(0.42f, 0.4f, 3.2f);
            arenaCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        }

        void FollowBull(bool snap)
        {
            if (motor.ShoulderView)
            {
                FollowShoulder();
                return;
            }
            var hit = activeHitTuning;
            var target = motor.transform.position;
            float zoomTarget = motor.RushingCape ? BullMotor.CapeRushScale : motor.Dashing ? 1f : 0f;
            // Restore the base view on contact, even while hit stop freezes scaled time.
            dashZoom = snap || motor.Celebrating || motor.Recoiling || cameraTuning.dashZoomSeconds <= 0f
                ? zoomTarget
                : Mathf.MoveTowards(dashZoom, zoomTarget, Time.deltaTime / cameraTuning.dashZoomSeconds);
            // Carry the focus framing into the dash without zooming back out on release.
            if (!motor.Dashing || snap || cameraTuning.dashZoomMultiplier >= 1f)
                focusZoom = 1f - FocusZoomReduction * dashFocus.Strength;
            float zoom = Mathf.SmoothStep(0f, 1f, dashZoom);
            if (currentImpact == Impact.DashDodge && hit)
            {
                float release = (impactAge - hit.hitStopSeconds) / Mathf.Max(0.01f, cameraTuning.dashZoomSeconds);
                zoom = Mathf.Max(zoom, Mathf.SmoothStep(BullMotor.CapeRushScale, 0f, release));
            }
            float size = cameraTuning.orthographicSize * Mathf.Lerp(focusZoom, cameraTuning.dashZoomMultiplier, zoom);
            if (matador && matador.CounterHit && hitAge < 0.5f)
                size *= Mathf.SmoothStep(0.68f, 1f, hitAge / 0.5f);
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
            if (snap || activeArena != standardArena || (!DummyActive && matador && matador.Health == 0)) framing = 0f;
            else if (motor.Celebrating || motor.RageFull) framing = Mathf.MoveTowards(framing, 1f, Time.deltaTime * 8f);
            else framing = Mathf.MoveTowards(framing, 0f, Time.deltaTime * 2f);
            if (motor.RageFull && framing > 0f)
            {
                var opponent = DummyActive ? practiceDummy.transform.position + Vector3.up * 0.9f : matador.transform.position;
                var halfGap = (opponent - target) * 0.5f;
                var offset = Quaternion.Inverse(rotation) * halfGap;
                float fit = Mathf.Max(Mathf.Abs(offset.y) + 2f, (Mathf.Abs(offset.x) + 2f) / arenaCamera.aspect);
                size = Mathf.Lerp(size, Mathf.Max(size, fit), framing);
                cameraFocus = Vector3.Lerp(cameraFocus, target + halfGap, Mathf.SmoothStep(0f, 1f, framing));
            }
            else if (framing > 0f)
            {
                float blend = Mathf.SmoothStep(0f, 1f, framing);
                var center = motor.Track.Center;
                center.y = target.y;
                cameraFocus = Vector3.Lerp(cameraFocus, center, blend);
                float fit = Mathf.Max((arenaWidth * 0.5f + 1f) / arenaCamera.aspect,
                    arenaDepth * 0.5f * Mathf.Sin(cameraTuning.pitch * Mathf.Deg2Rad) + 1f);
                size = Mathf.Lerp(size, Mathf.Max(size, fit), blend);
            }
            arenaCamera.orthographicSize = size;
            if (hit && impactAge < hit.shakeSeconds)
            {
                float phase = impactAge * hit.shakeFrequency * 2f * Mathf.PI;
                float fade = 1f - impactAge / hit.shakeSeconds;
                var shake = new Vector3(0.8f * Mathf.Cos(phase), 0.6f * Mathf.Sin(phase * 1.37f), 0f);
                cameraFocus += rotation * shake * (hit.shakeAmplitude * fade * fade);
            }
            arenaCamera.transform.SetPositionAndRotation(cameraFocus - rotation * Vector3.forward * 30f, rotation);
        }

        void Update()
        {
            if (motor == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit0Key.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame)
                    StartTest(null);
                else if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
                    StartTest(MatadorEnemy.Variant.Basic);
                else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
                    StartTest(MatadorEnemy.Variant.Shotgun);
                else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame)
                    StartTest(MatadorEnemy.Variant.Rear);
                else if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame)
                    StartTest(MatadorEnemy.Variant.Counter);
                else if (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame)
                    StartTest(MatadorEnemy.Variant.Dart);
            }
            if (entrance != null)
            {
                if (keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame))
                    entrance.Skip();
                return;
            }
            if (motor.RageFull)
            {
                if (motor.GameOver && keyboard != null && keyboard.rKey.wasPressedThisFrame) ResetRun();
                return;
            }
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) showPanel = !showPanel;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) ResetRun();
            if (matadorSpawnPending) TrySpawnSelectedMatador();
            motor.panelVisible = showPanel;
            motor.panelRect = panel;
        }

        void FinishEntrance()
        {
            if (entrance == null) return;
            entrance.Dispose();
            entrance = null;
            if (motor) motor.enabled = true;
            if (matador)
            {
                matador.BeginFight();
                matador.enabled = true;
            }
        }

        void StartTest(MatadorEnemy.Variant? variant)
        {
            FinishEntrance();
            selectedMatador = variant;
            if (practiceDummy)
            {
                practiceDummy.gameObject.SetActive(false);
                practiceDummy = null;
            }
            ResetRun();
        }

        void ResetRun()
        {
            EndDefeat();
            ClearHit();
            bool practice = !DummyActive && !selectedMatador.HasValue;
            bool counter = selectedMatador == MatadorEnemy.Variant.Counter;
            SetShoulderView(practice);
            if (practice) practiceArena ??= BuildArena(Vector2.one * PracticeRadius, 0f, true);
            if (counter) counterArena ??= BuildArena(Vector2.one * CounterRadius, 0f, true);
            var nextArena = practice ? practiceArena : counter ? counterArena : standardArena;
            if (activeArena != nextArena)
            {
                activeArena.root.gameObject.SetActive(false);
                activeArena = nextArena;
                activeArena.root.gameObject.SetActive(true);
                motor.Track = activeArena.track;
            }
            if (DummyActive) practiceDummy.ResetDummy();
            brakePose = 0f;
            airborne = false;
            walkPhase = walkWeight = 0f;
            if (practice || counter) motor.ResetBull(transform.TransformPoint(Vector3.up * 0.7f));
            else motor.ResetBull();
            motor.head.localRotation = Quaternion.identity;
            ragePopups.Clear();
            rageVignette.Reset(motor.RageStage);
            dashFocus.Reset();
            ResetRearHeading();
            tauntMark.gameObject.SetActive(false);
            SelectMatador(selectedMatador);
            dust.Clear();
            faceEffects.Clear();
            FollowBull(true);
        }

        void BeginFinalCharge()
        {
            ClearHit();
            showPanel = motor.panelVisible = matadorSpawnPending = false;
            heading.enabled = false;
            tauntMark.gameObject.SetActive(false);
            chargeStarted = Time.unscaledTime;
            motor.BeginFinalCharge(DummyActive ? practiceDummy.StandForFinalCharge() : matador.StandForFinalCharge());
        }

        void EndDefeat()
        {
            chargeStarted = null;
            if (defeat == null) return;
            defeat.Dispose();
            defeat = null;
            if (dummyDefeatModel != null && dummyDefeatModel.Root) dummyDefeatModel.Root.gameObject.SetActive(false);
            if (practiceDummy) practiceDummy.gameObject.SetActive(true);
        }

        void SelectMatador(MatadorEnemy.Variant? variant)
        {
            selectedMatador = variant;
            ClearHit();
            framing = 0f;
            motor.ClearMatadorEffects();
            matador.Despawn();
            matadorSpawnPending = variant.HasValue;
            if (matadorSpawnPending) TrySpawnSelectedMatador();
        }

        void TrySpawnSelectedMatador()
        {
            if (!selectedMatador.HasValue || !matador.TrySpawn(selectedMatador.Value,
                activeArena == counterArena ? CounterRadius : 0f)) return;
            matadorSpawnPending = false;
            matadorBody.sharedMaterial = matadorColors[(int)selectedMatador.Value];
            matador.gameObject.name = $"{selectedMatador} Matador";
        }

        void LateUpdate()
        {
            if (motor == null) return;
            bool angry = motor.Rage > 50f;
            if (redEyes != angry)
            {
                redEyes = angry;
                eyeMaterial.color = angry ? Color.red : Color.white;
            }
            if (entrance != null)
            {
                if (entrance.Tick(Time.deltaTime, bossName)) return;
                FinishEntrance();
                FollowBull(true);
            }
            if (motor.RageFull && !motor.ShotgunRecoil && !chargeStarted.HasValue) BeginFinalCharge();
            if (motor.DefeatContact)
            {
                dashFocus.Reset();
                PauseTime();
                // Keep the red warning readable even if the bodies already overlapped.
                if (Time.unscaledTime - chargeStarted.Value < 0.2f) return;
                if (defeat == null)
                {
                    if (motor.ShoulderView) SetShoulderView(false);
                    dust.Clear();
                    faceEffects.Clear();
                    ResetRearHeading();
                    torso.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    if (practiceDummy)
                    {
                        practiceDummy.gameObject.SetActive(false);
                        dummyDefeatModel.Root.gameObject.SetActive(true);
                    }
                    defeat = new BullDefeat(transform.position, arenaCamera, bullVisual, motor.head, legs, practiceDummy ? dummyDefeatModel : matadorModel);
                }
                motor.GameOver = defeat.Tick(Time.unscaledDeltaTime);
                return;
            }
            rageVignette.Tick(motor.RageStage, Time.deltaTime);
            TickHit();
            dashFocus.Tick(motor.HoldingDash);
            if (runners.Count > 0 && Time.deltaTime > 0f)
            {
                float opening = 0f;
                for (int i = runners.Count - 1; i >= 0; --i)
                {
                    var runner = runners[i];
                    if (runner.Tick(Time.deltaTime))
                        opening = Mathf.Max(opening, runner.GateOpening);
                    else
                    {
                        runner.Remove();
                        runners.RemoveAt(i);
                    }
                }
                activeArena.gates?.Swing(95f * opening);
            }
            if (crowdMoving && Time.deltaTime > 0f)
            {
                crowdMoving = false;
                foreach (var spectator in activeArena.spectators) crowdMoving |= spectator.Tick(Time.deltaTime);
            }
            UpdateRearHeading();
            AnimateWalk();
            // Limit only the model. Steering and the guide keep the full input angle.
            const float maxHeadYaw = 60f;
            float yaw = Vector3.SignedAngle(motor.transform.forward, motor.HeadDirection, Vector3.up);
            headYaw = motor.ShoulderView
                ? Mathf.Lerp(headYaw, Mathf.Clamp(yaw, -12f, 12f), 1f - Mathf.Exp(-9f * Time.deltaTime))
                : Mathf.Clamp(yaw, -maxHeadYaw, maxHeadYaw);
            if (motor.Bucking) motor.head.localRotation = Quaternion.identity;
            else motor.head.rotation = Quaternion.AngleAxis(headYaw, Vector3.up) * motor.transform.rotation;
            bool charging = !motor.Recoiling && (motor.Dashing || motor.DashStep ||
                ((motor.RushingCape || motor.RageFull) && motor.Speed > 1f));
            float windStrength = motor.RushingCape ? BullMotor.CapeRushScale : 1f;
            faceEffects.Tick(redEyes, charging ? windStrength : 0f, Time.deltaTime);
            FollowBull(false);
            tauntMark.Follow(motor.Provoked, motor.head, arenaCamera.transform);
            heading.enabled = !motor.ShoulderView && !motor.RageFull && motor.AimDirection.sqrMagnitude > 0f;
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
            float jump = motor.JumpProgress;
            float liftOff = 4f * jump * (1f - jump);
            float rock = 0f;
            Vector3 offset = Vector3.up * (0.95f * liftOff);
            Quaternion pose = Quaternion.Euler(-12f * Mathf.Sin(2f * Mathf.PI * jump), 0f, 0f);
            if (motor.Bucking)
            {
                // Positive rock lifts the left shoulder and turns the muzzle left.
                float wave = Mathf.Sin(3f * Mathf.PI * motor.BuckProgress);
                rock = wave * Mathf.Abs(wave);
                pose = Quaternion.Euler(-17f * Mathf.Abs(rock), -35f * rock, -18f * rock);
                // Pivot between the rear hooves so the chest and horns sweep to the side.
                var rearPivot = new Vector3(0f, -0.7f, -0.65f);
                offset = rearPivot - pose * rearPivot;
            }
            bool landed = airborne && liftOff <= 0f;
            airborne = liftOff > 0f;
            bullVisual.localPosition = offset;
            bullVisual.localRotation = pose;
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
                float stride = swing * sign * (1f - liftOff);
                var leg = legs[i];
                var position = leg.localPosition;
                position.z = (i % 2 == 0 ? -0.65f : 0.65f) + stride * Mathf.Lerp(0.12f, 0.19f, run);
                position.y = -0.43f + Mathf.Lerp(Mathf.Max(0f, lift * sign) * Mathf.Lerp(0.15f, 0.23f, run), 0.16f, liftOff);
                float raisedSide = Mathf.Max(0f, -Mathf.Sign(position.x) * rock);
                if (position.z > 0f) position.y += 0.22f * raisedSide;
                leg.localPosition = position;
                float braceAngle = position.z > 0f ? -26f : 12f;
                float tuck = (i % 2 == 0 ? -28f : 28f) * liftOff;
                leg.localRotation = Quaternion.Euler(-Mathf.Lerp(18f, 29f, run) * stride + braceAngle * brakePose + tuck, 0f, 16f * rock);
            }
            int pair = (int)walkPhase;
            dust.Tick(Time.deltaTime, landed || (pair != previousPair && speed > 0f) ? pair : -1, airborne);
        }


        static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        const float PopupSeconds = 0.9f;
        readonly List<(float start, string text, Color color)> ragePopups = new();
        GUIStyle popupStyle;

        void ShowRageChange(int delta)
        {
            if (entrance != null || !isActiveAndEnabled) return;
            ragePopups.Add((Time.unscaledTime, delta.ToString("+0;-0"),
                delta > 0 ? new Color(1f, 0.16f, 0.12f) : Color.white));
        }

        void DrawRageChanges()
        {
            if (Event.current.type != EventType.Repaint || ragePopups.Count == 0) return;
            float now = Time.unscaledTime;
            while (ragePopups.Count > 0 && now - ragePopups[0].start >= PopupSeconds)
                ragePopups.RemoveAt(0);
            if (ragePopups.Count == 0) return;

            var anchor = motor.ShoulderView
                ? new Vector3(Screen.width * 0.75f, Screen.height * 0.3f, 1f)
                : arenaCamera.WorldToScreenPoint(bullVisual.position + Vector3.up * 0.6f);
            if (anchor.z <= 0f) return;
            float scale = Mathf.Clamp(Screen.height / 900f, 0.75f, 1.5f);
            popupStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }, padding = new RectOffset()
            };
            float offset = Screen.height * 0.85f / (2f * arenaCamera.orthographicSize);
            float x = Mathf.Min(anchor.x + offset, Screen.width - 110f - 80f * scale);
            float baseline = Screen.height - anchor.y;
            float nextY = Screen.height;
            Color previous = GUI.color;
            for (int i = ragePopups.Count - 1; i >= 0; i--)
            {
                var popup = ragePopups[i];
                float t = (now - popup.start) / PopupSeconds;
                float alpha = Mathf.Clamp01((1f - t) * 3f);
                float y = Mathf.Min(nextY, baseline - scale * (32f + 60f * t));
                nextY = y - 32f * scale;
                popupStyle.fontSize = Mathf.RoundToInt(scale * (26f + 6f * Mathf.Max(0f, 1f - t * 5f)));
                var rect = new Rect(x, y, 80f * scale, 40f * scale);
                GUI.color = new Color(0f, 0f, 0f, 0.9f * alpha);
                GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), popup.text, popupStyle);
                GUI.color = new Color(popup.color.r, popup.color.g, popup.color.b, alpha);
                GUI.Label(rect, popup.text, popupStyle);
            }
            GUI.color = previous;
        }

        Texture2D rageHorn, rageMuzzle, ragePuff;
        float? snortStarted;

        void DrawRage()
        {
            DrawRageChanges();
            if (Event.current.type != EventType.Repaint) return;
            float capacity = motor.tuning.maxRage;
            float fraction = Mathf.Clamp01(motor.Rage / capacity);
            Color accent = motor.RageStage switch
            {
                3 => new Color32(245, 45, 36, 255),
                2 => new Color32(255, 133, 15, 255),
                _ => new Color32(255, 226, 46, 255)
            };
            Color ink = new Color32(33, 15, 25, 255);
            float scale = Mathf.Min(Screen.width / 600f, Mathf.Clamp(Screen.height / 900f, 0.65f, 1.6f));
            float center = Screen.width * 0.5f;
            float top = Screen.height - 98f * scale;
            Rect Box(float x, float y, float w, float h) =>
                new Rect(center + x * scale, top + y * scale, w * scale, h * scale);

            const float width = 420f, left = -width / 2;
            Fill(Box(left - 6, -6, width + 12, 38), ink);
            Fill(Box(left, 0, width, 26), new Color32(82, 47, 46, 255));
            // Keep the live value visible while the lost portion drains during hit stop.
            const float drainSeconds = 0.55f;
            if (hitAge < drainSeconds && rageBeforeHit > motor.Rage)
            {
                float remaining = 1f - hitAge / drainSeconds;
                float trail = Mathf.Lerp(fraction, Mathf.Clamp01(rageBeforeHit / capacity), remaining * remaining);
                Fill(Box(left + width * fraction, 0, width * (trail - fraction), 26), new Color(1f, 0.87f, 0.58f));
            }
            Fill(Box(left, 0, width * fraction, 26), accent);
            Fill(Box(left, 1, width * fraction, 4), new Color(1, 1, 1, 0.28f));
            Fill(Box(left, 21, width * fraction, 5), new Color(0.3f, 0, 0, 0.24f));
            if (motor.Rage <= motor.tuning.stage3Rage)
            {
                snortStarted = null;
                return;
            }
            snortStarted ??= Time.unscaledTime;
            float age = Time.unscaledTime - snortStarted.Value;
            float size = Mathf.SmoothStep(0.6f, 1f, age / 0.16f);
            float breath = Mathf.Clamp01(Mathf.Repeat(age, 1.15f) / 0.68f);
            float spread = 1f - (1f - breath) * (1f - breath);
            const float muzzleTop = 20f;
            GUI.DrawTexture(Box(-32, muzzleTop, 64, 32), rageMuzzle);
            var previous = GUI.color;
            for (int side = -1; side <= 1; side += 2)
            {
                var uv = side < 0 ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
                float hornWidth = 68 * size;
                float root = width / 2 + 2;
                GUI.DrawTextureWithTexCoords(Box(side < 0 ? -root - hornWidth : root,
                    32 - 72 * size, hornWidth, 72 * size), rageHorn, uv);
                if (breath >= 1f) continue;
                float puffWidth = 12 + 64 * spread;
                float offset = 14 + 32 * breath * breath;
                GUI.color = new Color(1, 1, 1, 1f - breath * breath);
                GUI.DrawTextureWithTexCoords(Box(side < 0 ? -offset - puffWidth : offset,
                    muzzleTop + 17 + 9 * breath, puffWidth, puffWidth / 2), ragePuff, uv);
                GUI.color = previous;
            }
        }

        void DrawMatadorHealth()
        {
            if (!matador || !matador.isActiveAndEnabled || Event.current.type != EventType.Repaint) return;
            const float blinkSeconds = 0.45f;
            if (matador.Health == 0 && hitAge >= blinkSeconds) return;

            var head = arenaCamera.WorldToScreenPoint(matador.HeadPosition);
            if (head.z <= 0f) return;

            const int border = 2, cellWidth = 16, cellHeight = 8;
            int width = border + matador.MaxHealth * (cellWidth + border);
            int height = cellHeight + 2 * border;
            float x = Mathf.Round(head.x - width * 0.5f);
            float y = Mathf.Round(Screen.height - head.y) - height - 10;
            if (matador.AimingShotgun)
            {
                float center = Mathf.Round(head.x);
                float top = Mathf.Max(2f, y - 43f);
                Fill(new Rect(center - 7, top, 14, 25), Color.black);
                Fill(new Rect(center - 7, top + 26, 14, 13), Color.black);
                Fill(new Rect(center - 5, top + 2, 10, 21), Color.yellow);
                Fill(new Rect(center - 5, top + 28, 10, 9), Color.yellow);
            }
            Fill(new Rect(x, y, width, height), Color.black);
            for (int i = 0; i < matador.MaxHealth; i++)
            {
                float left = x + border + i * (cellWidth + border);
                Color empty = new Color32(55, 55, 55, 255);
                Color color = i < matador.Health ? new Color32(65, 230, 83, 255) : empty;
                if (i == matador.Health && hitAge < blinkSeconds)
                {
                    float t = hitAge / blinkSeconds;
                    float pulse = 0.5f + 0.5f * Mathf.Cos(t * 6f * Mathf.PI);
                    color = Color.Lerp(empty, Color.white, pulse * (1f - t));
                }
                Fill(new Rect(left, y + border, cellWidth, cellHeight), color);
            }
        }

        void OnGUI()
        {
            if (motor == null) return;
            if (entrance != null) return;
            if (defeat != null) return;
            rageVignette.Draw(1f - dashFocus.Strength);
            if (motor.RageFull)
            {
                float tint = Mathf.SmoothStep(0.22f, 0.54f, (Time.unscaledTime - chargeStarted.GetValueOrDefault()) / 0.5f);
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.95f, 0f, 0.015f, tint));
                DrawRage();
                return;
            }
            DrawMatadorHealth();
            if (matador && matador.CounterHit && hitAge < 0.75f)
            {
                float fade = Mathf.Clamp01(1f - hitAge / 0.75f);
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(1f, 0.8f, 0.3f, 0.32f * Mathf.Clamp01(1f - hitAge / 0.18f)));
                var banner = new Rect(Screen.width * 0.5f - 130f, Screen.height * 0.24f - 24f * hitAge, 260f, 48f);
                Fill(banner, new Color(0.12f, 0.03f, 0.07f, fade));
                var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 32, fontStyle = FontStyle.BoldAndItalic };
                style.normal.textColor = new Color(1f, 0.85f, 0.24f, fade);
                GUI.Label(banner, "COUNTER!", style);
            }
            DrawRage();
            string opponent = DummyActive ? "Practice Dummy" : "No opponent";
            if (selectedMatador.HasValue)
            {
                if (matador.gameObject.activeSelf) opponent = $"{matador.Kind} HP {matador.Health}";
                else if (matadorSpawnPending) opponent = $"Waiting to spawn {selectedMatador}";
                else opponent = $"{selectedMatador} defeated";
            }
            string bullStatus = motor.Provoked ? "   |   TAUNT" :
                motor.Braking ? "   |   BRAKE" : motor.Dashing ? "   |   DASH" : "";
            if (motor.BlockedTurnSide != 0) bullStatus += motor.BlockedTurnSide < 0 ? "   |   LEFT TURN LOCKED" : "   |   RIGHT TURN LOCKED";
            string steeringKeys = motor.mode == BullMotor.ControlMode.Keyboard
                ? (motor.ShoulderView ? "A/D or Left/Right" : "WASD / arrows") : "Cursor";
            string panelContents = DummyActive ? "tuning" : "matador / tuning";
            GUI.Box(new Rect(18f, 14f, Mathf.Min(820f, Screen.width - 36f), 54f),
                $"BULL / {motor.mode.ToString().ToUpperInvariant()}   |   Speed {motor.Speed:0.0} m/s   |   {opponent}{bullStatus}\nF1: {panelContents}   |   {steeringKeys}: steer   |   Space: hold to slow, release to dash   |   Shift: brake   |   R: reset");
            panel.height = Mathf.Clamp(Screen.height - panel.y - 10f, 100f, 610f);
            if (showPanel) panel = GUI.Window(72401, panel, DrawPanel, "BULL / CONTROL LAB");
        }

        void DrawPanel(int id)
        {
            GUILayout.Label("0: Shoulder   1: Basic   2: Shotgun   3: Rear   4: Counter   5: Dart");
            if (!DummyActive)
            {
                GUILayout.Label("Matador");
                int current = selectedMatador.HasValue ? (int)selectedMatador.Value : -1;
                int choice = GUILayout.Toolbar(current, MatadorLabels);
                if (choice >= 0 && choice != current)
                {
                    if (activeArena != standardArena || choice == (int)MatadorEnemy.Variant.Counter) StartTest((MatadorEnemy.Variant)choice);
                    else SelectMatador((MatadorEnemy.Variant)choice);
                }
                if (selectedMatador.HasValue && GUILayout.Button("Respawn selected matador")) SelectMatador(selectedMatador);
            }

            var settings = motor.tuning;
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Hit celebration");
            motor.HitCelebration = (BullMotor.Celebration)GUILayout.Toolbar((int)motor.HitCelebration, CelebrationLabels);
            GUILayout.Label("Select one input. Both use the same motor.");
            int selection = GUILayout.Toolbar(motor.mode == BullMotor.ControlMode.Keyboard ? 0 : 1,
                new[] { "Keyboard (default)", "Mouse" });
            motor.mode = selection == 0 ? BullMotor.ControlMode.Keyboard : BullMotor.ControlMode.Mouse;
            motor.controlsEnabled = GUILayout.Toggle(motor.controlsEnabled, "Auto-charge + steering (OFF = coast)");
            GUILayout.Label(motor.ShoulderView
                ? "Keyboard: turn with A/D or Left/Right.\nMouse: move left/right of center to turn."
                : "Keyboard: steer with WASD / arrows.\nMouse: move cursor to steer.");
            GUILayout.Label($"Hold Space: 70% speed. Release: dash for {settings.dashSeconds:0.##} s.");
            Slider("Launch speed (m/s)", ref settings.launchSpeed, 0f, 13f);
            Slider("Acceleration", ref settings.acceleration, 5f, 40f);
            Slider("Brake deceleration (m/s짼)", ref settings.brakeDeceleration, 10f, 80f);
            Slider("Base maximum speed", ref settings.maxSpeed, 4f, 22f);
            Slider("Base dash distance (m)", ref settings.baseDashDistance, 1f, 15f);
            Slider("Max dash distance (m)", ref settings.maxDashDistance, settings.baseDashDistance, 30f);
            GUILayout.Label($"Current limit: {motor.MaxSpeed:0.##} m/s   Dash target: {motor.NextDashDistance:0.##} m");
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

        void OnWallHit(Vector3 point)
        {
            if (!isActiveAndEnabled || entrance != null) return;
            Vector3 local = transform.InverseTransformPoint(point);
            Spectator closest = null;
            float nearest = float.PositiveInfinity;
            foreach (var spectator in activeArena.spectators)
            {
                float distance = spectator.SeatDistanceSquared(local);
                if (distance >= nearest) continue;
                nearest = distance;
                closest = spectator;
            }
            foreach (var spectator in activeArena.spectators)
            {
                bool inward = spectator == closest;
                if (inward)
                    runners.Add(spectator.EnterArena(activeArena.depth, activeArena.gates != null, motor));
                crowdMoving |= spectator.TryLaunch(local, cheerRandom, crowdColors, spectatorFade, inward);
            }
        }

        sealed class Spectator
        {
            readonly Transform body;
            readonly Vector3 seat;
            readonly Renderer mesh;
            readonly int row;
            MaterialPropertyBlock tint;
            Material replacement;
            Color departingColor;
            Vector3 start, flight, entry, spinAxis;
            Quaternion startRotation;
            float spin, arrival;
            float elapsed, duration, height, tilt;
            int jumps;

            public Spectator(Transform body, int row)
            {
                this.body = body;
                this.row = row;
                mesh = body.GetComponent<Renderer>();
                seat = body.localPosition;
            }

            public float SeatDistanceSquared(Vector3 impact)
            {
                return replacement ? float.PositiveInfinity : Vector3.ProjectOnPlane(seat - impact, Vector3.up).sqrMagnitude;
            }

            public FleeingSpectator EnterArena(float depth, bool hasGate, BullMotor bull)
            {
                var runner = Shape("Fleeing spectator", PrimitiveType.Capsule, body.parent,
                    body.localPosition, body.localScale, mesh.sharedMaterial, true);
                return runner.AddComponent<FleeingSpectator>().Launch(depth, hasGate, bull);
            }

            public bool TryLaunch(Vector3 impact, System.Random random, Material[] colors, Material fade, bool inward)
            {
                const float radius = 3.6f;
                Vector3 away = seat - impact;
                away.y = 0f;
                if (replacement || (!inward && away.sqrMagnitude > radius * radius)) return false;

                jumps = 0;
                elapsed = 0f;
                start = body.localPosition;
                startRotation = body.localRotation;
                float force = Mathf.Clamp01(1f - away.magnitude / radius);
                Vector3 outward = new Vector3(seat.x, 0f, seat.z).normalized;
                flight = (outward + away.normalized).normalized * (2.5f + 3f * force);
                spinAxis = Vector3.Cross(Vector3.up, flight).normalized;
                spin = random.Next(240, 520);
                height = 1.5f + 2.6f * force + (float)random.NextDouble() * 0.6f;
                duration = Mathf.Sqrt(8f * height / 32f);
                // Let the front row pass through the empty rear row first.
                arrival = 1.05f + row * 0.35f + 0.15f * (float)random.NextDouble();
                entry = seat + outward * (2.1f - row * 0.75f);
                var original = mesh.sharedMaterial;
                departingColor = original.color;
                int index = System.Array.IndexOf(colors, original);
                replacement = colors[(index + random.Next(1, colors.Length)) % colors.Length];
                mesh.sharedMaterial = fade;
                tint ??= new MaterialPropertyBlock();
                // The runner carries this seat's colour until a replacement walks in.
                mesh.enabled = !inward;
                Fade(departingColor, 1f);
                return true;
            }

            void Fade(Color color, float alpha)
            {
                color.a = alpha;
                tint.SetColor("_BaseColor", color);
                mesh.SetPropertyBlock(tint);
            }

            bool TickReplacement()
            {
                if (elapsed < arrival)
                {
                    if (!mesh.enabled) return true;
                    float t = Mathf.Clamp01(elapsed / duration);
                    body.localPosition = start + flight * t + Vector3.up * (4f * height * t * (1f - t));
                    body.localRotation = Quaternion.AngleAxis(spin * t, spinAxis) * startRotation;
                    Fade(departingColor, Mathf.SmoothStep(1f, 0f, (t - 0.55f) / 0.45f));
                    return true;
                }

                // Reuse the invisible capsule as the new spectator.
                mesh.enabled = true;
                float progress = (elapsed - arrival) / 0.72f;
                if (progress >= 1f)
                {
                    Rest();
                    return false;
                }
                float step = Mathf.Sin(progress * 4f * Mathf.PI);
                body.localPosition = Vector3.Lerp(entry, seat, Mathf.SmoothStep(0f, 1f, progress))
                    + Vector3.up * (0.1f * Mathf.Abs(step));
                body.localRotation = Quaternion.Euler(0f, 0f, step * 5f);
                Fade(replacement.color, Mathf.SmoothStep(0f, 1f, progress / 0.8f));
                return true;
            }

            public void Cheer(System.Random random)
            {
                if (replacement) return;
                // Finish an airborne jump before joining a new cheer.
                if (jumps > 0 && elapsed >= 0f)
                {
                    jumps = random.Next(3, 5);
                    return;
                }
                elapsed = -0.32f * (float)random.NextDouble();
                height = 0.35f + 0.75f * (float)random.NextDouble();
                duration = Mathf.Sqrt(8f * height / 26f);
                tilt = random.Next(2) == 0 ? -10f : 10f;
                jumps = random.Next(2, 5);
            }

            public bool Tick(float dt)
            {
                if (replacement)
                {
                    elapsed += dt;
                    return TickReplacement();
                }
                if (jumps == 0) return false;
                elapsed += dt;
                if (elapsed < 0f) return true;
                while (elapsed >= duration)
                {
                    elapsed -= duration;
                    if (--jumps == 0)
                    {
                        Rest();
                        return false;
                    }
                    height *= 0.81f;
                    duration *= 0.9f;
                    tilt = -tilt;
                }
                float t = elapsed / duration;
                float arc = 4f * t * (1f - t);
                body.localPosition = seat + Vector3.up * (height * arc);
                body.localRotation = Quaternion.Euler(0f, 0f, tilt * arc);
                return true;
            }

            public void Rest()
            {
                jumps = 0;
                if (!body) return;
                if (replacement)
                {
                    mesh.enabled = true;
                    mesh.SetPropertyBlock(null);
                    mesh.sharedMaterial = replacement;
                    replacement = null;
                }
                body.localPosition = seat;
                body.localRotation = Quaternion.identity;
            }
        }

        Arena BuildArena(Vector2 radii, float gateWidth, bool circular)
        {
            var arena = new Arena { root = new GameObject(circular ? $"{2f * radii.x}m circular arena" : "Duel arena").transform };
            arena.root.SetParent(transform, false);
            arena.depth = radii.y;
            var sand = new Material(Resources.Load<Material>("ArenaSand"));
            materials.Add(sand);
            // Scale each axis separately so the oval doesn't stretch the grains.
            const float sandTileMeters = 10f;
            sand.SetTextureScale("_BaseMap", radii * (2f / sandTileMeters));
            Shape("Sand oval", PrimitiveType.Cylinder, arena.root, new Vector3(0f, -0.22f, 0f), new Vector3(radii.x * 2f, 0.2f, radii.y * 2f), sand);
            Shape("Outer stand", PrimitiveType.Cylinder, arena.root, new Vector3(0f, -0.65f, 0f), new Vector3(radii.x * 2f + 4f, 0.35f, radii.y * 2f + 4f), wall);

            // Align the inner wall face with the circular floor.
            const float thickness = 0.45f;
            float wallScale = circular ? (radii.x + thickness / 2f) / (radii.x * Mathf.Cos(Mathf.PI / Segments)) : 1f;
            Vector3 Rim(float angle) => new Vector3(Mathf.Cos(angle) * radii.x, 0f, Mathf.Sin(angle) * radii.y);
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                float b = (i + 1) * Mathf.PI * 2f / Segments;
                Vector3 p = Rim(a) * wallScale + Vector3.up * 0.55f;
                Vector3 q = Rim(b) * wallScale + Vector3.up * 0.55f;
                var barrier = Shape("Arena barrier", PrimitiveType.Cube, arena.root, (p + q) * 0.5f,
                    new Vector3(thickness, 1.4f, Vector3.Distance(p, q) + 0.12f), i % 5 == 0 ? ivory : wall, true);
                barrier.transform.rotation = Quaternion.LookRotation(q - p);
                // Keep the entire collision ring, including the sections behind the gates.
                if (Mathf.Abs(barrier.transform.localPosition.x) < gateWidth)
                    barrier.GetComponent<Renderer>().enabled = false;
            }

            CreateSpectators(arena, radii, gateWidth);

            // Ground markings give a sense of speed when the walls are off screen.
            // Keep the automatic lap at least one marking inside the wall.
            float trackScale = circular ? Mathf.Min(15f, radii.x - 5f) / radii.x : 0.6f;
            var track = new Vector3[Segments];
            var scales = new List<float>();
            if (circular)
            {
                for (float distance = 5f; distance < radii.x; distance += 5f)
                    scales.Add(distance / radii.x);
                scales.Add(1f);
            }
            else scales.AddRange(new[] { 0.25f, trackScale, 0.88f });
            foreach (float scale in scales)
            {
                var ring = new GameObject("Sand marking").AddComponent<LineRenderer>();
                ring.transform.SetParent(arena.root, false);
                ring.useWorldSpace = false;
                ring.sharedMaterial = scale == trackScale ? red : ivory;
                ring.widthMultiplier = 0.065f;
                ring.loop = true;
                ring.positionCount = Segments;
                for (int i = 0; i < Segments; i++)
                {
                    Vector3 point = Rim(i * Mathf.PI * 2f / Segments) * scale;
                    ring.SetPosition(i, point);
                    if (scale == trackScale) track[i] = transform.TransformPoint(point);
                }
            }

            arena.track = new BullTrack(transform.position, track);
            return arena;
        }

        void CreateSpectators(Arena arena, Vector2 radii, float gateWidth)
        {
            var crowd = new GameObject("Temporary spectators").transform;
            crowd.SetParent(arena.root, false);
            spectatorFade = Resources.Load<Material>("SpectatorFade");
            var random = new System.Random(42);
            float narrowRadius = Mathf.Min(radii.x, radii.y);
            int seats = Mathf.FloorToInt(2f * Mathf.PI * (narrowRadius + 0.75f) / 0.68f);
            for (int row = 0; row < 2; row++)
            {
                float offset = 0.75f + row * 0.75f;
                for (int i = 0; i < seats; i++)
                {
                    float angle = (i + row * 0.5f) * 2f * Mathf.PI / seats;
                    float halfHeight = 0.79f + 0.13f * (float)random.NextDouble() + row * 0.1f;
                    // Rest both rows on the outer stand's top surface.
                    var position = new Vector3(Mathf.Cos(angle) * (radii.x + offset),
                        halfHeight - 0.3f, Mathf.Sin(angle) * (radii.y + offset));
                    if (gateWidth > 0f && Mathf.Abs(position.x) < gateWidth + 0.9f) continue;
                    var body = Shape("Spectator", PrimitiveType.Capsule, crowd, position,
                        new Vector3(0.56f, halfHeight, 0.56f), crowdColors[random.Next(crowdColors.Length)]);
                    arena.spectators.Add(new Spectator(body.transform, row));
                }
            }
        }

        internal Material Material(string label, Color color)
        {
            // A serialized template keeps the lit shader in standalone builds.
            var material = arenaMaterial ? new Material(arenaMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = label;
            material.color = color;
            materials.Add(material);
            return material;
        }

        Transform CreateHead(Transform parent, Material material)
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
            var vertices = new List<Vector3>
            {
                left, tip, right, left + down, right + down, tip + down,
                left + down, tip + down, tip, left,
                tip + down, right + down, right, tip,
                right + down, left + down, left, right
            };
            // Keep each eye just above its sloping side, pointing toward the muzzle.
            Vector3 AddEye(Vector3 corner, int side)
            {
                var edge = tip - corner;
                var offset = side * Vector3.Cross(Vector3.up, edge).normalized * 0.004f;
                vertices.Add(corner + edge * 0.43f + down * 0.18f + offset);
                vertices.Add(corner + edge * 0.46f + down * 0.37f + offset);
                vertices.Add(corner + edge * 0.73f + down * 0.36f + offset);
                return (vertices[^3] + vertices[^2] + vertices[^1]) / 3f;
            }
            var leftEye = AddEye(left, -1);
            var rightEye = AddEye(right, 1);
            faceEffects = new BullFaceEffects(head.transform, leftEye, rightEye);
            var horns = new List<int>();
            AddHorn(vertices, horns, -1);
            AddHorn(vertices, horns, 1);
            headMesh.SetVertices(vertices);
            headMesh.subMeshCount = 3;
            headMesh.SetTriangles(new[]
            {
                0, 1, 2, 3, 4, 5,
                6, 7, 8, 6, 8, 9,
                10, 11, 12, 10, 12, 13,
                14, 15, 16, 14, 16, 17
            }, 0);
            headMesh.SetTriangles(new[] { 18, 19, 20, 21, 23, 22 }, 1);
            headMesh.SetTriangles(horns, 2);
            headMesh.RecalculateNormals();
            head.GetComponent<MeshFilter>().sharedMesh = headMesh;
            eyeMaterial = Material("Bull eyes", Color.white);
            head.GetComponent<MeshRenderer>().sharedMaterials = new[] { material, eyeMaterial, ivory };
            return head.transform;
        }

        static void AddHorn(List<Vector3> vertices, List<int> triangles, int side)
        {
            // Two tapered sections and a pointed cone share rings for smooth joins.
            const int slices = 10;
            int start = vertices.Count;
            void Ring(float x, float y, float z, float radius, float tilt)
            {
                float angle = tilt * Mathf.Deg2Rad;
                var radial = new Vector3(-side * Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                var center = new Vector3(side * x, y, z);
                for (int i = 0; i < slices; i++)
                {
                    float t = i * 2f * Mathf.PI / slices;
                    vertices.Add(center + radius * (radial * Mathf.Cos(t) + side * Vector3.forward * Mathf.Sin(t)));
                }
            }
            Ring(0.19f, -0.14f, -0.11f, 0.105f, 5f);
            Ring(0.46f, -0.08f, -0.06f, 0.098f, 30f);
            Ring(0.62f, 0.11f, 0.04f, 0.064f, 68f);
            int point = vertices.Count;
            vertices.Add(new Vector3(side * 0.59f, 0.38f, 0.18f));
            for (int ring = start; ring < point; ring += slices)
            {
                for (int i = 0; i < slices; i++)
                {
                    int a = ring + i, b = ring + (i + 1) % slices;
                    triangles.Add(a);
                    triangles.Add(b);
                    if (ring + slices == point)
                    {
                        triangles.Add(point);
                        continue;
                    }
                    triangles.Add(a + slices);
                    triangles.Add(b);
                    triangles.Add(b + slices);
                    triangles.Add(a + slices);
                }
            }
        }

        internal static GameObject Shape(string label, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool solid = false)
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
            dust?.Dispose();
            faceEffects?.Dispose();
            rageVignette?.Dispose();
            dashFocus?.Dispose();
            if (headMesh) Destroy(headMesh);
            if (bullSlide) Destroy(bullSlide);
            if (motor)
            {
                motor.WallHit -= OnWallHit;
                motor.RageChanged -= ShowRageChange;
            }
            matadorModel?.Dispose();
            dummyDefeatModel?.Dispose();
            if (runtimeTuning) Destroy(runtimeTuning);
            if (fallbackMatadorTuning) Destroy(fallbackMatadorTuning);
            if (ownsHitTuning && activeHitTuning) Destroy(activeHitTuning);
            foreach (var material in materials) if (material != null) Destroy(material);
        }
    }
}
