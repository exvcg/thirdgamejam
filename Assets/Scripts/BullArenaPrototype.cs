using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    public sealed class BullArenaPrototype : MonoBehaviour
    {
        static readonly string[] CelebrationLabels = { "Return to center", "Buck in place" };
        static readonly string[] MatadorLabels = { "Basic", "Shotgun", "Rear", "Counter", "Dart", "Troupe" };
        readonly List<Material> materials = new List<Material>();
        const int Segments = 120;
        internal const float StandingDepth = 2.1f;
        const int StandingRows = 2;
        const int UpperRows = 3;
        const float StepDepth = 1.05f;
        Vector2 DuelRadii => new Vector2(arenaWidth, arenaDepth) * 0.5f + Vector2.one * StandingDepth;
        const float PracticeRadius = 25f + StandingDepth;
        const float CounterRadius = 15f + StandingDepth;
        sealed class Arena
        {
            public Transform root;
            public ArenaGates gates;
            public float depth;
            public Mesh grandstand;
            public Vector3[] intactStand;
            public readonly Dictionary<Collider, int> wallFaces = new();
            public readonly Dictionary<Collider, GameObject> rubble = new();
            public readonly Dictionary<Collider, Spectator> standing = new();
            public readonly HashSet<Collider> fence = new();
            public BullTrack track;
            public readonly List<Spectator> spectators = new List<Spectator>();
        }

        Arena standardArena, practiceArena, counterArena, activeArena;
        Material wall, ivory, red;
        Material chalk;
        Texture2D chalkTexture;
        readonly System.Random cheerRandom = new System.Random(73);
        bool crowdMoving;
        readonly List<FleeingSpectator> runners = new();
        Material[] crowdColors;
        [SerializeField] BullTuning tuning = null;
        [SerializeField] Material arenaMaterial;
        enum MatadorMode { AI, PracticeDummy }
        [SerializeField, Tooltip("Select before entering Play Mode.")] MatadorMode matadorMode = MatadorMode.AI;
        [SerializeField] MatadorTuning matadorTuning;
        [SerializeField] Texture2D lobbyArtwork;
        [SerializeField] bool playEntrance = true;
        bool inLobby;
        Font lobbyFont;
        GUIStyle startStyle;
        [SerializeField] MatadorSequence sequence;
        int stageIndex = -1;
        MatadorDefinition Stage => sequence && stageIndex >= 0 && stageIndex < sequence.stages.Length
            ? sequence.stages[stageIndex] : null;
        EntranceBanners victory;
        float victoryTime;
        Transform tail;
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
        int tuningTab;
        static readonly string[] TuningTabs = { "Controls", "Rage" };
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
                Material("Crowd porcelain", new Color32(255, 245, 235, 255)),
                Material("Crowd peach", new Color32(255, 210, 177, 255)),
                Material("Crowd apricot", new Color32(240, 178, 137, 255)),
                Material("Crowd tan", new Color32(207, 143, 95, 255)),
                Material("Crowd bronze", new Color32(170, 105, 70, 255)),
                Material("Crowd brown", new Color32(125, 75, 53, 255)),
                Material("Crowd deep brown", new Color32(80, 47, 37, 255))
            };
            bool duel = matadorMode == MatadorMode.AI;
            var radii = DuelRadii;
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
            motor.WallHit += OnBullWallHit;
            motor.WallBreak += BreakWall;
            motor.TriggerEntered += OnBullTrigger;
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
            tail = Shape("Tail", PrimitiveType.Capsule, hindquarters, new Vector3(0f, 0.05f, -1.3f), new Vector3(0.12f, 0.4f, 0.12f), dark).transform;
            tail.localRotation = Quaternion.Euler(65f, 0f, 0f);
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
                    Material("Dart green", new Color(0.44f, 0.85f, 0.16f)),
                    Material("Troupe turquoise", new Color(0.02f, 0.84f, 0.88f))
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
                matador.ConfigureTroupe(this, dashFocus, matadorColors[(int)MatadorEnemy.Variant.Troupe]);
                matador.Hit += OnMatadorHit;
                matador.WallHit += OnMatadorWallHit;
                matador.Dodged += Cheer;
                matador.DashDodged += OnDashDodged;
            }

            CreateMatador();
            dashFocus.AddOpponent(matadorModel.Root);
            if (duel)
            {
                standardArena.gates = new ArenaGates(this, standardArena.root, radii, gateWidth, wall, ivory);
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
                practiceDummy.Initialize(activeHitTuning, model, shadow.transform, radii);
                practiceDummy.Hit += OnMatadorHit;
                practiceDummy.WallHit += OnMatadorWallHit;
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
            if (duel)
            {
                StartStage(sequence ? sequence.FindStage(0) : -1, true);
                inLobby = entrance != null && lobbyArtwork != null;
                if (inLobby)
                    lobbyFont = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Arial" }, 84);
            }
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

        void StartCrowdWave()
        {
            var root = activeArena.root;
            Vector3 origin = root.InverseTransformPoint(motor.transform.position);
            if (origin.x * origin.x + origin.z * origin.z < 0.25f)
                origin = root.InverseTransformDirection(motor.transform.forward);
            float startAngle = Mathf.Atan2(origin.z, origin.x);
            float seconds = motor.CelebrationDuration;
            float jumpSeconds = Mathf.Min(0.46f, seconds * 0.34f);
            foreach (var spectator in activeArena.spectators)
                spectator.Wave(startAngle, seconds - jumpSeconds, jumpSeconds);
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
                if (currentImpact == Impact.Hit) StartCrowdWave();
                else Cheer();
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
            if (motor) motor.CancelDash();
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
            activeArena?.gates?.ApplyRunnerRequests();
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
            if (motor) motor.CancelDash();
            dashFocus?.Reset();
            FinishEntrance();
            EndVictory();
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
            float lift = Mathf.SmoothStep(0f, 4.2f, Mathf.InverseLerp(PracticeRadius - StandingDepth - 1f, PracticeRadius + 2.5f, radius));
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
            // Keep the dash zoom stable while focus fades on release.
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
            else if (motor.Circling && !motor.RageFull)
                framing = Mathf.MoveTowards(framing, 1f - 0.4f * motor.TurnProgress, Time.deltaTime * 8f);
            else if (motor.Bucking || motor.RageFull) framing = Mathf.MoveTowards(framing, 1f, Time.deltaTime * 8f);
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
                float fit = Mathf.Max((DuelRadii.x + 1f) / arenaCamera.aspect,
                    DuelRadii.y * Mathf.Sin(cameraTuning.pitch * Mathf.Deg2Rad) + 1f);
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
                else if (keyboard.digit6Key.wasPressedThisFrame || keyboard.numpad6Key.wasPressedThisFrame)
                    StartTest(MatadorEnemy.Variant.Troupe);
            }
            if (entrance != null)
            {
                if (keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame))
                {
                    FinishEntrance();
                    FollowBull(true);
                }
                return;
            }
            if (victory != null)
            {
                if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                    StartStage(sequence.FindStage(0), true);
                return;
            }
            if (motor.RageFull)
            {
                if (motor.GameOver && keyboard != null && keyboard.rKey.wasPressedThisFrame) ResetRun();
                return;
            }
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) showPanel = !showPanel;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) ResetRun();
            if (Stage && matador.Health == 0 && !matador.gameObject.activeSelf && !motor.Celebrating && !matadorSpawnPending)
            {
                int next = sequence.FindStage(stageIndex + 1);
                if (next >= 0) StartStage(next, false);
                else BeginVictory();
                return;
            }
            if (matadorSpawnPending) TrySpawnSelectedMatador();
            motor.panelVisible = showPanel;
            motor.panelRect = panel;
        }

        void StartStage(int index, bool opening)
        {
            stageIndex = index;
            selectedMatador = Stage ? Stage.variant : MatadorEnemy.Variant.Basic;
            ResetRun(keepRage: !opening, atGate: true);
            if (!playEntrance || activeArena.gates == null) return;
            matador.PrepareEntrance();
            motor.enabled = matador.enabled = false;
            entrance = new ArenaEntrance(activeArena.gates, arenaCamera, cameraTuning, activeArena.gates.Radii,
                matadorModel, bullVisual, motor.head, tail, legs, dust, opening);
        }

        void RestBullModel()
        {
            bullVisual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            torso.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (int i = 0; i < legs.Count; i++)
                legs[i].SetLocalPositionAndRotation(new Vector3(legs[i].localPosition.x, -0.43f, i % 2 == 0 ? -0.65f : 0.65f), Quaternion.identity);
            motor.head.localRotation = Quaternion.identity;
            ResetRearHeading();
        }

        void BeginVictory()
        {
            ClearHit();
            showPanel = motor.panelVisible = heading.enabled = false;
            motor.ResetBull(transform.TransformPoint(Vector3.up * 0.7f), keepRage: true);
            RestBullModel();
            tauntMark.gameObject.SetActive(false);
            motor.enabled = false;
            dashFocus.Reset();
            faceEffects.Clear();
            dust.Clear();
            victoryTime = 0f;
            victory = new EntranceBanners(arenaCamera);
            Cheer();
        }

        void TickVictory()
        {
            victoryTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(victoryTime / Mathf.Max(0.1f, sequence.victorySeconds));
            float ease = Mathf.SmoothStep(0f, 1f, t);
            var rotation = Quaternion.Euler(Mathf.Lerp(cameraTuning.pitch, 25f, ease), 155f * ease, 0f);
            var focus = motor.Position + Vector3.up * (0.85f * ease);
            arenaCamera.orthographicSize = Mathf.Lerp(cameraTuning.orthographicSize, 3.2f, ease);
            arenaCamera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * 30f, rotation);
            motor.head.localRotation = Quaternion.Euler(-14f * ease + 2f * Mathf.Sin(victoryTime * 3f), 0f, 0f);
            victory.DrawVictory(sequence.victoryTitle, t);
            TickCrowd();
        }

        void EndVictory()
        {
            if (victory == null) return;
            victory.Dispose();
            victory = null;
            if (motor) motor.enabled = true;
        }

        void FinishEntrance()
        {
            if (entrance == null) return;
            inLobby = false;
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
            stageIndex = StageForTest(variant);
            selectedMatador = variant;
            if (practiceDummy)
            {
                practiceDummy.gameObject.SetActive(false);
                practiceDummy = null;
            }
            ResetRun();
        }

        int StageForTest(MatadorEnemy.Variant? variant)
            => sequence && variant.HasValue && standardArena.gates != null ? sequence.FindStage(0, variant) : -1;

        void ResetRun(bool keepRage = false, bool atGate = false)
        {
            EndVictory();
            EndDefeat();
            ClearHit();
            bool practice = !DummyActive && !selectedMatador.HasValue;
            bool counter = selectedMatador == MatadorEnemy.Variant.Counter;
            SetShoulderView(practice);
            if (practice) practiceArena ??= BuildArena(Vector2.one * PracticeRadius, 0f, true);
            if (counter && counterArena == null)
            {
                var radii = Vector2.one * CounterRadius;
                float width = ArenaGates.OpeningRadius(CounterRadius, Segments);
                counterArena = BuildArena(radii, width, true);
                counterArena.gates = new ArenaGates(this, counterArena.root, radii, width, wall, ivory);
            }
            var nextArena = practice ? practiceArena : counter ? counterArena : standardArena;
            if (activeArena != nextArena)
            {
                activeArena.root.gameObject.SetActive(false);
                activeArena = nextArena;
                activeArena.root.gameObject.SetActive(true);
                motor.Track = activeArena.track;
            }
            foreach (var spectator in activeArena.spectators) spectator.ResetSeat();
            foreach (var panel in activeArena.fence) panel.gameObject.SetActive(true);
            RestoreWalls();
            if (DummyActive) practiceDummy.ResetDummy();
            brakePose = 0f;
            airborne = false;
            walkPhase = walkWeight = 0f;
            Vector3? start = null;
            if (practice || counter) start = transform.TransformPoint(Vector3.up * 0.7f);
            if (atGate) start = transform.TransformPoint(new Vector3(0f, 0.7f, 2.5f - activeArena.depth));
            motor.ResetBull(start, keepRage);
            heading.enabled = false;
            RestBullModel();
            ragePopups.Clear();
            rageVignette.Reset(motor.RageStage);
            dashFocus.Reset();
            tauntMark.gameObject.SetActive(false);
            SelectMatador(selectedMatador, atGate);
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

        void SelectMatador(MatadorEnemy.Variant? variant, bool atGate = false)
        {
            if (variant != selectedMatador) stageIndex = StageForTest(variant);
            selectedMatador = variant;
            ClearHit();
            framing = 0f;
            motor.ClearMatadorEffects();
            matador.Despawn();
            matadorSpawnPending = variant.HasValue;
            if (matadorSpawnPending) TrySpawnSelectedMatador(atGate);
        }

        void TrySpawnSelectedMatador(bool atGate = false)
        {
            var settings = Stage && Stage.tuning ? Stage.tuning : matadorTuning;
            if (!selectedMatador.HasValue || !matador.TrySpawn(selectedMatador.Value,
                activeArena == counterArena ? CounterRadius : 0f, atGate, settings ? settings : fallbackMatadorTuning)) return;
            matadorSpawnPending = false;
            matadorBody.sharedMaterial = matadorColors[(int)selectedMatador.Value];
            matador.gameObject.name = $"{selectedMatador} Matador";
        }

        static bool StartRequested()
        {
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                mouse.middleButton.wasPressedThisFrame || mouse.forwardButton.wasPressedThisFrame ||
                mouse.backButton.wasPressedThisFrame || mouse.scroll.ReadValue() != Vector2.zero ||
                mouse.delta.ReadValue().sqrMagnitude >= 4f)) return true;
            if (Keyboard.current?.anyKey.wasPressedThisFrame == true ||
                Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true ||
                Pen.current?.tip.wasPressedThisFrame == true) return true;
            foreach (var pad in Gamepad.all)
            {
                if (pad.leftStick.ReadValue().sqrMagnitude > 0.09f || pad.rightStick.ReadValue().sqrMagnitude > 0.09f)
                    return true;
                foreach (var control in pad.allControls)
                    if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.wasPressedThisFrame)
                        return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if (motor == null) return;
            // Keep the entrance clock and audio at frame zero until the first input.
            if (inLobby)
            {
                if (!StartRequested()) return;
                inLobby = false;
            }
            if (victory != null)
            {
                TickVictory();
                return;
            }
            bool angry = motor.Rage > 50f;
            if (redEyes != angry)
            {
                redEyes = angry;
                eyeMaterial.color = angry ? Color.red : Color.white;
            }
            if (entrance != null)
            {
                string title = Stage ? Stage.displayName : "엘 디에스트로!";
                if (entrance.Tick(Time.deltaTime, title)) return;
                FinishEntrance();
                FollowBull(true);
            }
            if (motor.RageFull && !motor.ProjectileRecoil && !chargeStarted.HasValue) BeginFinalCharge();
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
            UpdateRearHeading();
            AnimateWalk();
            // Limit only the model. Steering and the guide keep the full input angle.
            const float maxHeadYaw = 60f;
            float yaw = Vector3.SignedAngle(motor.transform.forward, motor.HeadDirection, Vector3.up);
            headYaw = motor.ShoulderView
                ? Mathf.Lerp(headYaw, Mathf.Clamp(yaw, -12f, 12f), 1f - Mathf.Exp(-9f * Time.deltaTime))
                : Mathf.Clamp(yaw, -maxHeadYaw, maxHeadYaw);
            if (motor.Celebrating) motor.head.localRotation = Quaternion.identity;
            else motor.head.rotation = Quaternion.AngleAxis(headYaw, Vector3.up) * motor.transform.rotation;
            bool charging = !motor.Recoiling && (motor.Dashing || motor.DashStep ||
                ((motor.RushingCape || motor.RageFull) && motor.Speed > 1f));
            float windStrength = motor.RushingCape ? BullMotor.CapeRushScale : 1f;
            faceEffects.Tick(redEyes, charging ? windStrength : 0f, Time.deltaTime);
            FollowBull(false);
            if (runners.Count > 0 && Time.deltaTime > 0f)
            {
                for (int i = runners.Count - 1; i >= 0; --i)
                {
                    var runner = runners[i];
                    if (!runner.Tick(Time.deltaTime))
                    {
                        runner.Remove();
                        runners.RemoveAt(i);
                    }
                }
                activeArena.gates?.ApplyRunnerRequests();
            }
            TickCrowd();
            tauntMark.Follow(motor.Provoked, motor.head, arenaCamera.transform);
            heading.enabled = !motor.ShoulderView && !motor.RageFull && motor.AimDirection.sqrMagnitude > 0f;
            var origin = motor.head.position + Vector3.up * 0.02f + motor.head.forward * 0.5f;
            heading.SetPosition(0, origin);
            heading.SetPosition(1, origin + motor.AimDirection * 1.5f);
        }

        void TickCrowd()
        {
            if (!crowdMoving || Time.deltaTime <= 0f) return;
            crowdMoving = false;
            foreach (var spectator in activeArena.spectators) crowdMoving |= spectator.Tick(Time.deltaTime);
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
            hindquarters.localRotation = Quaternion.Euler(0f, Mathf.Lerp(rearOffset, limit * 0.7f, motor.Drift), 0f);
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
            if (motor.HoopFlip > 0f)
            {
                float t = motor.HoopFlip;
                offset = Vector3.up * (1.4f * 4f * t * (1f - t));
                pose = Quaternion.Euler(-360f * Mathf.SmoothStep(0f, 1f, t), 0f, 0f);
            }
            bool landed = airborne && liftOff <= 0f;
            airborne = liftOff > 0f;
            bullVisual.localPosition = offset;
            bullVisual.localRotation = pose;
            float brace = motor.Braking ? Mathf.Clamp01(motor.Speed / 5f) : 0f;
            float drift = motor.Drift;
            brakePose = Mathf.MoveTowards(brakePose, brace, Time.deltaTime * (brace > brakePose ? 14f : 4f));
            // Straighten the shoulders as the bull turns to face the center.
            float groundTime = motor.TimeSinceLanding;
            float compression = Mathf.Sin(Mathf.PI * Mathf.Clamp01(groundTime / 0.16f));
            float bank = Mathf.SmoothStep(0f, 1f, groundTime / 0.13f) * (1f - motor.TurnProgress);
            float braceWeight = Mathf.Max(brakePose, drift);
            torso.localRotation = Quaternion.Euler(10f * braceWeight + 8f * compression, 0f, -12f * bank);
            torso.localPosition = new Vector3(0.12f * bank, -0.065f * braceWeight - 0.09f * compression, 0.08f * braceWeight);
            float speed = motor.Braking || motor.Recoiling ? 0f : motor.Speed;
            float run = Mathf.InverseLerp(0f, 13f, speed);
            float target = Mathf.InverseLerp(0.15f, 1.2f, speed);
            walkWeight = Mathf.MoveTowards(walkWeight, target, Time.deltaTime * 10f);

            // Each half-cycle starts with one diagonal pair touching down.
            int previousPair = (int)walkPhase;
            float cadence = Mathf.Min(4.5f, speed / Mathf.Lerp(1.3f, 2.2f, run));
            walkPhase = walkWeight == 0f ? 0f : Mathf.Repeat(walkPhase + 2f * cadence * Time.deltaTime, 2f);
            float strideWeight = walkWeight * (1f - drift);
            float swing = Mathf.Cos(walkPhase * Mathf.PI) * strideWeight;
            float lift = -Mathf.Sin(walkPhase * Mathf.PI) * strideWeight;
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
                leg.localRotation = Quaternion.Euler(-Mathf.Lerp(18f, 29f, run) * stride + braceAngle * braceWeight + tuck, 0f, 16f * rock);
            }
            int pair = (int)walkPhase;
            if (landed) dust.Stamp(1 - pair);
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

            if (matador.Kind == MatadorEnemy.Variant.Troupe) return;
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

        void DrawLobby()
        {
            if (Event.current.type != EventType.Repaint) return;
            float scale = Mathf.Min((float)Screen.width / lobbyArtwork.width, (float)Screen.height / lobbyArtwork.height);
            float w = lobbyArtwork.width * scale, h = lobbyArtwork.height * scale;
            var art = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color32(34, 13, 28, 255));
            GUI.DrawTexture(art, lobbyArtwork);

            startStyle ??= new GUIStyle(GUI.skin.label)
            {
                font = lobbyFont ? lobbyFont : GUI.skin.font,
                fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset()
            };
            startStyle.fontSize = Mathf.RoundToInt(w * 0.065f);
            var title = new Rect(art.x + w * 0.025f, art.y + h * 0.4f, w * 0.3f, h * 0.2f);
            startStyle.normal.textColor = new Color32(50, 10, 24, 255);
            title.y += h * 0.009f;
            GUI.Label(title, "START", startStyle);
            title.y -= h * 0.009f;
            startStyle.normal.textColor = Color.Lerp(new Color32(255, 190, 75, 255), new Color32(255, 244, 200, 255),
                0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
            GUI.Label(title, "START", startStyle);
        }

        void OnGUI()
        {
            if (motor == null) return;
            if (inLobby)
            {
                DrawLobby();
                return;
            }
            if (entrance != null) return;
            if (defeat != null) return;
            if (victory != null)
            {
                if (victoryTime >= sequence.victorySeconds)
                    GUI.Box(new Rect(Screen.width * 0.5f - 100f, Screen.height * 0.84f, 200f, 32f), "R   /   PLAY AGAIN");
                return;
            }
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
                if (matador.gameObject.activeSelf) opponent = matador.Kind == MatadorEnemy.Variant.Troupe
                    ? $"Troupe x{matador.MembersLeft}" : $"{matador.Kind} HP {matador.Health}";
                else if (matadorSpawnPending) opponent = $"Waiting to spawn {selectedMatador}";
                else opponent = $"{selectedMatador} defeated";
            }
            if (Stage) opponent = $"Stage {stageIndex + 1}/{sequence.stages.Length}   |   {opponent}";
            string bullStatus = motor.Provoked ? "   |   TAUNT" :
                motor.Braking ? "   |   BRAKE" : motor.Dashing ? "   |   DASH" : "";
            if (motor.BlockedTurnSide != 0) bullStatus += motor.BlockedTurnSide < 0 ? "   |   LEFT TURN LOCKED" : "   |   RIGHT TURN LOCKED";
            string steeringKeys = motor.mode == BullMotor.ControlMode.Keyboard
                ? (motor.ShoulderView ? "A/D or Left/Right" : "WASD / arrows") : "Cursor";
            string panelContents = DummyActive ? "tuning" : "matador / tuning";
            GUI.Box(new Rect(18f, 14f, Mathf.Min(820f, Screen.width - 36f), 54f),
                $"BULL / {motor.mode.ToString().ToUpperInvariant()}   |   Speed {motor.Speed:0.0} m/s   |   {opponent}{bullStatus}\nF1: {panelContents}   |   {steeringKeys}: steer   |   Space: hold to dash (+{BullMotor.DashReleaseSeconds}s on release)   |   Shift: brake   |   R: reset");
            panel.height = Mathf.Clamp(Screen.height - panel.y - 10f, 100f, 610f);
            if (showPanel) panel = GUI.Window(72401, panel, DrawPanel, "BULL / CONTROL LAB");
        }

        void DrawPanel(int id)
        {
            GUILayout.Label("0: Shoulder   1: Basic   2: Shotgun   3: Rear   4: Counter   5: Dart   6: Troupe");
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
            tuningTab = GUILayout.Toolbar(tuningTab, TuningTabs);
            if (tuningTab == 1)
            {
                Slider("Rage reduction per spectator", ref settings.rageReductionPerSpectator,
                    0f, Mathf.Max(settings.maxRage, settings.rageReductionPerSpectator));
                GUILayout.Label("Applies once per standing or fleeing spectator hit.");
                if (GUILayout.Button("Reload tuning asset") && tuning)
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(tuning), settings);
                return;
            }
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
            GUILayout.Label($"Hold Space to dash. Dash ends {BullMotor.DashReleaseSeconds}s after release.");
            Slider("Launch speed (m/s)", ref settings.launchSpeed, 0f, 13f);
            Slider("Acceleration", ref settings.acceleration, 5f, 40f);
            Slider("Brake deceleration (m/s짼)", ref settings.brakeDeceleration, 10f, 80f);
            Slider("Base maximum speed", ref settings.maxSpeed, 4f, 22f);
            Slider("Base dash distance (m)", ref settings.baseDashDistance, 1f, 15f);
            Slider("Max dash distance (m)", ref settings.maxDashDistance, settings.baseDashDistance, 30f);
            GUILayout.Label($"Current limit: {motor.MaxSpeed:0.##} m/s   Dash ramp distance: {motor.NextDashDistance:0.##} m");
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

        void OnBullTrigger(Collider other)
        {
            if (!isActiveAndEnabled || entrance != null || motor.RageFull || motor.GameOver) return;
            if (activeArena.fence.Contains(other))
            {
                other.gameObject.SetActive(false);
                return;
            }
            if (!activeArena.standing.TryGetValue(other, out var spectator) || spectator.Removed) return;
            var direction = motor.DashStep ? motor.DashDirection : motor.Velocity;
            direction.y = 0f;
            var launched = spectator.LeaveSeat(motor);
            runners.Add(launched);
            launched.KnockAway(direction.sqrMagnitude > 0.001f ? direction : motor.Forward);
        }

        void BreakWall(Collider hit)
        {
            var arena = activeArena;
            if (!isActiveAndEnabled || entrance != null || !arena.wallFaces.ContainsKey(hit) || arena.rubble.ContainsKey(hit)) return;

            var vertices = arena.grandstand.vertices;
            foreach (var (panel, first) in arena.wallFaces)
            {
                if (arena.rubble.ContainsKey(panel) ||
                    (panel.transform.position - hit.transform.position).sqrMagnitude > 1.6f * 1.6f) continue;

                // Recess the brickwork under the seating, keeping the upper deck and collision ring intact.
                Vector3 outward = panel.transform.localRotation * Vector3.right;
                for (int i = first; i < first + 6; i++) vertices[i] += outward * 0.42f;
                var debris = new GameObject("Broken wall");
                debris.transform.SetParent(panel.transform, false);
                arena.rubble.Add(panel, debris);
                StartCoroutine(ScatterBricks(debris.transform, first, Vector3.Distance(vertices[first], vertices[first + 1])));
            }
            arena.grandstand.vertices = vertices;
            arena.grandstand.RecalculateNormals();
        }

        System.Collections.IEnumerator ScatterBricks(Transform parent, int seed, float width)
        {
            var random = new System.Random(seed);
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            const int rows = 4, columns = 3;
            var pieces = new (Transform part, Vector3 start, Vector3 end, Vector3 spin)[rows * columns];
            for (int i = 0; i < pieces.Length; i++)
            {
                int row = i / columns;
                float along = ((i % columns + 0.5f) / columns - 0.5f) * width;
                var start = new Vector3(-0.22f, 0.15f + row * 0.3f, along);
                var size = new Vector3(Range(0.22f, 0.38f), Range(0.14f, 0.28f), width * Range(0.25f, 0.34f));
                var part = Shape("Wall fragment", PrimitiveType.Cube, parent, start, size, row == rows - 1 ? ivory : wall);
                float spread = Range(0.15f, 0.6f + row * 0.45f);
                var end = new Vector3(-spread, size.y * 0.45f + Mathf.Max(0f, 0.5f - spread), along + Range(-0.28f, 0.28f));
                var spin = new Vector3(180f + Range(-15f, 15f), Range(-240f, 240f), 180f + Range(-18f, 18f));
                pieces[i] = (part.transform, start, end, spin);
            }

            for (float age = 0f; parent; age += Time.deltaTime)
            {
                float t = Mathf.Clamp01(age / 0.55f);
                foreach (var (part, start, end, spin) in pieces)
                {
                    part.localPosition = Vector3.Lerp(start, end, t) + Vector3.up * (3f * t * (1f - t));
                    part.localRotation = Quaternion.Euler(spin * t);
                }
                if (t >= 1f) yield break;
                yield return null;
            }
        }

        void RestoreWalls()
        {
            if (activeArena.rubble.Count == 0) return;
            foreach (var debris in activeArena.rubble.Values) Destroy(debris);
            activeArena.rubble.Clear();
            activeArena.grandstand.vertices = activeArena.intactStand;
            activeArena.grandstand.RecalculateNormals();
        }

        void OnBullWallHit(Vector3 point) => DropSpectators(point, 3);
        void OnMatadorWallHit(Vector3 point) => DropSpectators(point, 5);

        void DropSpectators(Vector3 point, int count)
        {
            if (!isActiveAndEnabled || entrance != null) return;
            Vector3 local = transform.InverseTransformPoint(point);
            for (int i = 0; i < count; ++i)
            {
                Spectator closest = null;
                float nearest = float.PositiveInfinity;
                foreach (var spectator in activeArena.spectators)
                {
                    float distance = spectator.SeatDistanceSquared(local);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    closest = spectator;
                }
                if (closest == null) break;
                var runner = closest.LeaveSeat(motor);
                runner.Launch(activeArena.depth, activeArena.gates);
                runners.Add(runner);
            }
        }

        sealed class Spectator
        {
            readonly Transform body;
            readonly Vector3 seat;
            readonly float seatAngle;
            readonly int row;
            readonly bool standing;
            public bool Removed { get; private set; }
            float elapsed, duration, height, tilt;
            int jumps;

            public Spectator(Transform body, int row)
            {
                this.body = body;
                this.row = row;
                standing = row < StandingRows;
                seat = body.localPosition;
                seatAngle = Mathf.Atan2(seat.z, seat.x);
            }

            public float SeatDistanceSquared(Vector3 impact)
            {
                return standing || Removed ? float.PositiveInfinity : Vector3.ProjectOnPlane(seat - impact, Vector3.up).sqrMagnitude;
            }

            public FleeingSpectator LeaveSeat(BullMotor bull)
            {
                var runner = Instantiate(body.gameObject, body.parent, false);
                runner.name = "Fleeing spectator";
                runner.transform.localRotation = Quaternion.identity;
                if (!standing) runner.AddComponent<CapsuleCollider>();
                Removed = true;
                jumps = 0;
                body.gameObject.SetActive(false);
                return runner.AddComponent<FleeingSpectator>().Initialize(bull);
            }

            public void Wave(float startAngle, float sweepSeconds, float jumpSeconds)
            {
                if (Removed) return;
                if (jumps > 0) Rest();
                // Clockwise around the ring, with the back rows following the front.
                float turn = Mathf.Repeat((startAngle - seatAngle) / (2f * Mathf.PI), 1f);
                float depth = (float)row / (StandingRows + UpperRows - 1);
                elapsed = -sweepSeconds * (0.92f * turn + 0.08f * depth);
                duration = jumpSeconds;
                height = Mathf.Lerp(1.1f, 1.45f, depth);
                tilt = 12f * Mathf.Sin(seatAngle);
                jumps = 1;
            }

            public void Cheer(System.Random random)
            {
                if (Removed) return;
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

            public void ResetSeat()
            {
                if (!Removed) return;
                Removed = false;
                Rest();
                body.gameObject.SetActive(true);
            }

            public void Rest()
            {
                jumps = 0;
                if (!body) return;
                if (Removed)
                {
                    body.gameObject.SetActive(false);
                    return;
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
            // Extend the coarse cylinder's edges under the finer wall segments.
            Vector2 sandSize = radii * (2f / Mathf.Cos(Mathf.PI / 20f));
            sand.SetTextureScale("_BaseMap", sandSize / sandTileMeters);
            Shape("Sand oval", PrimitiveType.Cylinder, arena.root, new Vector3(0f, -0.22f, 0f), new Vector3(sandSize.x, 0.2f, sandSize.y), sand);
            Vector3 Rim(float angle) => new Vector3(Mathf.Cos(angle) * radii.x, 0f, Mathf.Sin(angle) * radii.y);
            BuildGrandstand(arena, radii, gateWidth);
            BuildFence(arena, radii - Vector2.one * StandingDepth, gateWidth);
            CreateSpectators(arena, radii, gateWidth);

            // BullTrack offsets the running lane from this fixed chalk ring.
            float trackScale = circular ? Mathf.Min(15f, radii.x - 5f) / radii.x : 0.6f;
            var track = new Vector3[Segments];
            var ring = new GameObject("Sand marking").AddComponent<LineRenderer>();
            ring.transform.SetParent(arena.root, false);
            ring.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ring.transform.localPosition = Vector3.down * 0.015f;
            ring.useWorldSpace = false;
            ring.alignment = LineAlignment.TransformZ;
            ring.textureMode = LineTextureMode.Tile;
            ring.sharedMaterial = chalk ? chalk : CreateChalk();
            ring.widthMultiplier = 0.19f;
            ring.loop = true;
            ring.positionCount = Segments;
            for (int i = 0; i < Segments; i++)
            {
                Vector3 point = Rim(i * Mathf.PI * 2f / Segments) * trackScale;
                ring.SetPosition(i, new Vector3(point.x, -point.z, 0f));
                track[i] = transform.TransformPoint(point);
            }
            arena.track = new BullTrack(transform.position, track);
            return arena;
        }

        Material CreateChalk()
        {
            // Dense white core with loose grains along both edges.
            const int width = 512, height = 48;
            var pixels = new Color32[width * height];
            var random = new System.Random(73);
            for (int x = 0; x < width; x++)
            {
                float drift = (Mathf.PerlinNoise(x * 0.035f, 1.7f) - 0.5f) * 0.22f;
                for (int y = 0; y < height; y++)
                {
                    float edge = Mathf.Abs((y + 0.5f) * 2f / height - 1f + drift);
                    float grain = (float)random.NextDouble();
                    float clumps = Mathf.PerlinNoise(x * 0.13f, y * 0.17f);
                    float coverage = Mathf.InverseLerp(0.92f, 0.24f, edge + (grain - 0.5f) * 0.42f);
                    float alpha = coverage * (0.42f + 0.55f * clumps + 0.35f * grain);
                    pixels[y * width + x] = new Color(1f, 0.99f, 0.96f, Mathf.Clamp01(alpha));
                }
            }
            chalkTexture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Chalk powder", wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            chalkTexture.SetPixels32(pixels);
            chalkTexture.Apply(true, true);
            var dust = Resources.Load<ParticleSystem>("HoofDust/HoofDustMedium");
            chalk = new Material(dust.GetComponent<ParticleSystemRenderer>().sharedMaterial)
            {
                name = "White chalk", mainTexture = chalkTexture, mainTextureScale = new Vector2(0.4f, 1f)
            };
            materials.Add(chalk);
            return chalk;
        }

        static float TierHeight(int tier) => 1.25f + tier * 0.7f;

        void BuildGrandstand(Arena arena, Vector2 radii, float gateWidth)
        {
            // Shared rim coordinates keep the stairs flush with the collision ring.
            Vector3 Point(int i, int step, float y)
            {
                float angle = (i % Segments) * (2f * Mathf.PI / Segments);
                return new Vector3(Mathf.Cos(angle) * (radii.x + step * StepDepth), y,
                    Mathf.Sin(angle) * (radii.y + step * StepDepth));
            }

            bool Opening(int i)
            {
                var midpoint = (Point(i, 0, 0f) + Point(i + 1, 0, 0f)) * 0.5f;
                return Mathf.Min(Mathf.Abs(midpoint.x), Mathf.Abs(midpoint.z)) < gateWidth;
            }
            var vertices = new List<Vector3>();
            var brick = new List<int>();
            var trim = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, List<int> faces)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                faces.Add(n); faces.Add(n + 1); faces.Add(n + 2);
                faces.Add(n); faces.Add(n + 2); faces.Add(n + 3);
            }

            const float bottom = -0.4f;
            const float thickness = 0.45f;
            for (int i = 0; i < Segments; i++)
            {
                var p = Point(i, 0, 0f);
                var q = Point(i + 1, 0, 0f);
                var barrier = new GameObject("Arena barrier").transform;
                barrier.SetParent(arena.root, false);
                barrier.localRotation = Quaternion.LookRotation(q - p);
                barrier.localPosition = (p + q) * 0.5f + barrier.localRotation * Vector3.right * (thickness / 2f)
                    + Vector3.up * 0.55f;
                var collider = barrier.gameObject.AddComponent<BoxCollider>();
                collider.size = new Vector3(thickness, 1.4f, (q - p).magnitude + 0.12f);
                // Keep collision behind the doors while leaving the entrance tunnel clear.
                if (Opening(i)) continue;
                // The first two quads are the ground-level wall and its trim.
                arena.wallFaces.Add(collider, vertices.Count);
                for (int tier = 0; tier < UpperRows; tier++)
                {
                    float low = tier == 0 ? bottom : TierHeight(tier - 1);
                    float high = TierHeight(tier);
                    var a = Point(i, tier, high);
                    var b = Point(i + 1, tier, high);
                    var c = Point(i + 1, tier + 1, high);
                    var d = Point(i, tier + 1, high);
                    var lip = Vector3.up * 0.09f;
                    Quad(Point(i, tier, low), Point(i + 1, tier, low), b - lip, a - lip,
                        tier == 0 && i % 5 == 0 ? trim : brick);
                    Quad(a - lip, b - lip, b, a, trim);
                    Quad(a, b, c, d, brick);
                    if (Opening(i - 1))
                        Quad(Point(i, tier, bottom), a, d, Point(i, tier + 1, bottom), brick);
                    if (Opening(i + 1))
                        Quad(Point(i + 1, tier, bottom), Point(i + 1, tier + 1, bottom), c, b, brick);
                    if (tier == UpperRows - 1)
                        Quad(d, c, Point(i + 1, UpperRows, bottom), Point(i, UpperRows, bottom), brick);
                }
            }
            var stand = new GameObject("Upper grandstand");
            stand.transform.SetParent(arena.root, false);
            var mesh = arena.grandstand = new Mesh { name = "Stepped grandstand", subMeshCount = 2 };
            arena.intactStand = vertices.ToArray();
            mesh.vertices = arena.intactStand;
            mesh.SetTriangles(brick, 0);
            mesh.SetTriangles(trim, 1);
            mesh.RecalculateNormals();
            stand.AddComponent<MeshFilter>().sharedMesh = mesh;
            stand.AddComponent<MeshRenderer>().sharedMaterials = new[] { wall, ivory };
        }

        void BuildFence(Arena arena, Vector2 radii, float gateWidth)
        {
            var fence = new GameObject("Standing area fence").transform;
            fence.SetParent(arena.root, false);
            Material Steel(string name, Color color, float metallic)
            {
                var steel = Material(name, color);
                steel.SetFloat("_Metallic", metallic);
                steel.SetFloat("_Smoothness", 0.54f);
                return steel;
            }
            var post = Steel("Gunmetal uprights", new Color(0.28f, 0.31f, 0.34f), 0.72f);
            var rail = Steel("Galvanized steel", new Color(0.68f, 0.71f, 0.74f), 0.68f);
            var top = Steel("Red enamel steel", new Color(0.62f, 0.15f, 0.13f), 0.32f);
            const float height = 1.55f;
            int panels = 4 * Mathf.CeilToInt(Mathf.PI * (radii.x + radii.y) / 8f);
            Vector3 Point(int i)
            {
                float angle = i * 2f * Mathf.PI / panels;
                return new Vector3(Mathf.Cos(angle) * radii.x, 0f, Mathf.Sin(angle) * radii.y);
            }
            for (int i = 0; i < panels; i++)
            {
                var p = Point(i);
                var q = Point(i + 1);
                if (gateWidth > 0f && (Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(q.x)) < gateWidth + 0.25f
                    || Mathf.Min(Mathf.Abs(p.z), Mathf.Abs(q.z)) < gateWidth + 0.25f)) continue;
                float length = (q - p).magnitude;
                var panel = new GameObject("Fence panel").transform;
                panel.SetParent(fence, false);
                panel.localPosition = (p + q) * 0.5f;
                panel.localRotation = Quaternion.LookRotation(q - p);
                var trigger = panel.gameObject.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.center = Vector3.up * (height * 0.5f - 0.02f);
                trigger.size = new Vector3(0.22f, height, length);
                arena.fence.Add(trigger);
                // Each section keeps both supports when an adjacent section breaks.
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * (length * 0.5f - 0.15f);
                    Shape("Steel upright", PrimitiveType.Cube, panel, new Vector3(0f, 0.73f, z),
                        new Vector3(0.18f, 1.5f, 0.16f), post);
                    Shape("Anchor shoe", PrimitiveType.Cube, panel, new Vector3(0f, 0.105f, z),
                        new Vector3(0.28f, 0.25f, 0.26f), rail);
                }
                for (int j = 0; j < 3; j++)
                {
                    float diameter = j == 2 ? 0.18f : 0.135f;
                    var pipe = Shape("Steel pipe", PrimitiveType.Cylinder, panel,
                        new Vector3(0f, 0.36f + j * 0.54f, 0f),
                        new Vector3(diameter, length * 0.5f, diameter), j == 2 ? top : rail);
                    pipe.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
            }
        }

        void CreateSpectators(Arena arena, Vector2 radii, float gateWidth)
        {
            const float width = 0.56f;
            const float headRatio = 0.7f;
            var crowd = new GameObject("Temporary spectators").transform;
            crowd.SetParent(arena.root, false);
            var random = new System.Random(42);
            float narrowRadius = Mathf.Min(radii.x, radii.y);
            for (int row = 0; row < StandingRows + UpperRows; row++)
            {
                int tier = row - StandingRows;
                float offset = tier < 0 ? (row + 1) * 0.75f - StandingDepth : (tier + 0.5f) * StepDepth;
                float floor = tier < 0 ? -0.02f : TierHeight(tier);
                float seatRadius = narrowRadius + (tier < 0 ? 0.75f - StandingDepth : offset);
                int seats = Mathf.FloorToInt(2f * Mathf.PI * seatRadius / 0.68f);
                for (int i = 0; i < seats; i++)
                {
                    float angle = (i + row * 0.5f) * 2f * Mathf.PI / seats;
                    float halfHeight = 0.79f + 0.13f * (float)random.NextDouble() + (row % 2) * 0.1f;
                    var position = new Vector3(Mathf.Cos(angle) * (radii.x + offset),
                        halfHeight + floor, Mathf.Sin(angle) * (radii.y + offset));
                    if (gateWidth > 0f && Mathf.Min(Mathf.Abs(position.x), Mathf.Abs(position.z)) < gateWidth + 0.9f) continue;
                    var skin = crowdColors[random.Next(crowdColors.Length)];
                    var body = new GameObject("Spectator").transform;
                    body.SetParent(crowd, false);
                    body.localPosition = position;
                    body.localScale = new Vector3(width, halfHeight, width);
                    Shape("Torso", PrimitiveType.Capsule, body, Vector3.zero, Vector3.one, skin);
                    // Keep the head round and overlap the capsule tip slightly.
                    float headHeight = width * headRatio / halfHeight;
                    Shape("Head", PrimitiveType.Sphere, body, Vector3.up * (1f + headHeight * 0.35f),
                        new Vector3(headRatio, headHeight, headRatio), skin);
                    var spectator = new Spectator(body, row);
                    arena.spectators.Add(spectator);
                    if (tier < 0)
                    {
                        var trigger = body.gameObject.AddComponent<CapsuleCollider>();
                        trigger.isTrigger = true;
                        arena.standing.Add(trigger, spectator);
                    }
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
            if (lobbyFont) Destroy(lobbyFont);
            dust?.Dispose();
            faceEffects?.Dispose();
            rageVignette?.Dispose();
            dashFocus?.Dispose();
            if (standardArena?.grandstand) Destroy(standardArena.grandstand);
            if (practiceArena?.grandstand) Destroy(practiceArena.grandstand);
            if (counterArena?.grandstand) Destroy(counterArena.grandstand);
            if (headMesh) Destroy(headMesh);
            if (chalkTexture) Destroy(chalkTexture);
            if (bullSlide) Destroy(bullSlide);
            if (motor)
            {
                motor.WallHit -= OnBullWallHit;
                motor.WallBreak -= BreakWall;
                motor.TriggerEntered -= OnBullTrigger;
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
