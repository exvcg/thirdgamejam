using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BullFighting
{
    public sealed partial class BullArenaPrototype
    {
        const float GateX = -7.5f, GateZ = 9f, CageZ = 11.15f;
        readonly Transform[] cageDoors = new Transform[2];
        Transform courtyard, outerTrack;
        float cageTime = -1f;
        const float PullbackSeconds = 1.6f;
        float titleTime = -1f, snortDelay;
        bool openRequested;
        Font titleFont;
        GUIStyle titleStyle;
        static readonly GUIContent[] TitleLetters = { new("성"), new("난"), new("황"), new("소") };
        BoxCollider cageBarrier;
        float doorClosure;
        readonly List<(float distance, Transform root)> crateStacks = new();
        int nextStack;
        enum TrackMotion { Cruise, Dash, Blocked }
        TrackMotion trackMotion;
        float gateAge, contactTime, recoilAge;
        const float CruiseSpeed = 8f, Pushback = 0.85f, PushbackSeconds = 0.22f;
        const float Radius = 17.8f, JoinAngle = 1.47f, ExitAngle = 2f * Mathf.PI;
        const float ExitLength = 8f, RunwayLength = 30f, CratePitch = 1.22f;
        const float LaneWidth = 2*CratePitch + 0.6f;
        Mesh trackSand, crateMesh;
        float trackSpeed, trackZoom;
        const float AccelerationSeconds = 1.6f;
        const float RunSpeed = 21f, JoinTime = 0.63f, FadeIn = 0.45f;
        const float ArcLength = (ExitAngle - JoinAngle) * Radius;
        const float ExitTime = JoinTime + ArcLength / RunSpeed;
        const float FinishTime = ExitTime + ExitLength / RunSpeed;
        Rigidbody entryBody;
        Vector3 impactPosition, impactForward, impactCamera;
        float impactSize;
        Transform entryField;
        readonly List<Transform> gatePieces = new();
        Vector3 tunnelPosition, stageSpawn;
        float breakTime, savedCameraSize;

        void BeginEntryField()
        {
            entryField = new GameObject("Entry courtyard").transform;
            entryField.SetParent(transform, false);
            entryField.position = Vector3.forward * 2000f;
            courtyard = new GameObject("Inner pen").transform;
            courtyard.SetParent(entryField,false);
            tunnelPosition = bullVisual.localPosition;
            stageSpawn = motor.transform.position;
            savedCameraSize = arenaCamera.orthographicSize;
            breakTime = -1f;
            var size = new Vector2(22.5f, 18.75f);
            var sand = Box("Sand", 0,-0.22f,0, size.x,0.4f,size.y, CreateArenaSand(size));
            BuildCrateMesh(sand.GetComponent<MeshFilter>().sharedMesh);
            DrawChalkGuide();
            var mask = new Material(Resources.Load<Shader>("EntryBackdrop")) { color = arenaCamera.backgroundColor };
            materials.Add(mask);
            BuildOuterTrack(mask);
            BuildCourtyardWalls(mask);
            BuildCage(mask);
            BuildExitGate();
            motor.ResetBull(entryField.TransformPoint(0,0.7f,CageZ));
            entryBody = motor.GetComponent<Rigidbody>();
            entryBody.interpolation = RigidbodyInterpolation.None;
            entryBody.detectCollisions = false;
            entryBody.rotation = Quaternion.LookRotation(Vector3.back);
            RestBullModel();
            motor.enabled = false;
            arenaCamera.orthographic = true;
            FollowBull(true);
            titleFont = EntranceBanners.CreateNameFont(96);
            eyeMaterial.color = Color.red;
            FrameTitle(0);
        }

        Transform Box(string label, float x, float y, float z, float w, float h, float d, Material mat, bool solid = false)
            => Shape(label, PrimitiveType.Cube, courtyard, new Vector3(x,y,z), new Vector3(w,h,d), mat, solid).transform;

        void BuildCourtyardWalls(Material mask)
        {
            foreach (int side in new[]{-1,1})
            {
                Box("Side wall",side*11,0.8f,0,0.5f,1.6f,18,mask,true);
                Box("Coping",side*11,1.62f,0,0.54f,0.09f,18,ivory);
            }
            Box("Bottom wall",0,0.8f,-9,22.5f,1.6f,0.5f,mask,true);
            Box("Coping",0,1.62f,-9,22.5f,0.09f,0.54f,ivory);
            void Top(float left, float right)
            {
                Box("Top wall",(left+right)/2,0.8f,9,right-left,1.6f,0.5f,mask,true);
                Box("Coping",(left+right)/2,1.62f,9,right-left,0.09f,0.54f,ivory);
            }
            Top(-11.25f,GateX-2.4f);
            Top(GateX+2.4f,-2);
            Top(2,11.25f);
        }

        void BuildCage(Material mask)
        {
            var iron = crowdColors[6];
            Box("Cage floor",0,-0.23f,11.1f,4,0.4f,4.4f,CreateArenaSand(new Vector2(4,4.4f)));
            Box("Cage back",0,0.85f,14,4,1.7f,1.6f,mask,true);
            for (int i = 0; i < 2; i++)
            {
                int side = i*2-1;
                var sideWall = new GameObject("Cage side").AddComponent<BoxCollider>();
                sideWall.transform.SetParent(courtyard,false);
                sideWall.center = new Vector3(side*2,0.9f,11.1f);
                sideWall.size = new Vector3(0.15f,1.8f,4.4f);
                Box("Cage rail",side*2,1.8f,11.1f,0.22f,0.2f,4.4f,iron);
                for (int j=0; j<=7; j++)
                    Box("Cage bar",side*2,0.92f,9+j*0.6f,0.14f,1.84f,0.14f,iron);
                var hinge = new GameObject("Cage hinge").transform;
                cageDoors[i] = hinge;
                hinge.SetParent(courtyard,false);
                hinge.localPosition = new Vector3(side*2,0,GateZ);
                void Bar(float x,float y,float w,float h,Material mat)
                    => Shape("Door bar",PrimitiveType.Cube,hinge,new Vector3(-side*x,y,0),new Vector3(w,h,0.16f),mat);
                for (int j=0; j<5; j++) Bar(0.32f+j*0.39f,0.91f,0.1f,1.82f,iron);
                Bar(1,0.19f,2,0.18f,iron);
                Bar(1,1.75f,2,0.18f,iron);
                Bar(1.85f,1,0.22f,0.32f,ivory);
            }
            // Keep the opening clear until the bull has passed both swinging doors.
            cageBarrier = new GameObject("Closed cage").AddComponent<BoxCollider>();
            cageBarrier.enabled = false;
            cageBarrier.transform.SetParent(courtyard,false);
            cageBarrier.transform.localPosition = new Vector3(0,0.9f,GateZ);
            cageBarrier.size = new Vector3(4,1.8f,0.3f);
        }

        void FrameTitle(float t)
        {
            // Rise inside the closed doors before moving back over the top rail.
            var view = arenaCamera.transform;
            const float faceZ = CageZ - 1.08f;
            const float muzzleZ = faceZ - 0.5f;
            float startZ = Mathf.Lerp(GateZ+0.16f,muzzleZ,0.3f);
            var start = entryField.TransformPoint(0,1.08f,startZ);
            var face = entryField.TransformPoint(0,1.08f,faceZ);
            var endFocus = entryField.TransformPoint(0,0.9f,2.6f);
            var end = endFocus - Quaternion.Euler(cameraTuning.pitch,0,0)*Vector3.forward*30;
            float back = t*t*t;
            var eye = Vector3.Lerp(start,end,back);
            eye.y = Mathf.Lerp(start.y,end.y,t*t);
            var aim = Vector3.Lerp(face,endFocus,back) - eye;
            view.SetPositionAndRotation(eye,Quaternion.LookRotation(aim));
            arenaCamera.orthographic = false;
            arenaCamera.nearClipPlane = 0.035f;
            float aspect = arenaCamera.aspect;
            const float titleZoom = 1.43f;
            float halfHeight = Mathf.Lerp(Mathf.Max(0.92f,0.88f/aspect)/titleZoom,
                Mathf.Max(12.8f,12f/aspect),t*t);
            float fov = 2*Mathf.Rad2Deg*Mathf.Atan(halfHeight/aim.magnitude);
            arenaCamera.fieldOfView = fov;
            // Match the two projections at the focus plane, including homogeneous scale.
            float near = arenaCamera.nearClipPlane, far = arenaCamera.farClipPlane;
            var projection = Matrix4x4.Perspective(fov,aspect,near,far);
            var ortho = Matrix4x4.Ortho(-halfHeight*aspect,halfHeight*aspect,-halfHeight,halfHeight,near,far);
            float blend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.55f,1,t));
            for (int i=0; i<16; i++)
                projection[i] = Mathf.Lerp(projection[i],ortho[i]*aim.magnitude,blend);
            arenaCamera.projectionMatrix = projection;
        }

        void EndTitle()
        {
            arenaCamera.ResetProjectionMatrix();
            arenaCamera.nearClipPlane = originalNearClip;
            arenaCamera.fieldOfView = originalFov;
            arenaCamera.orthographic = true;
            eyeMaterial.color = Color.white;
            faceEffects.Clear();
            if (titleFont) Destroy(titleFont);
            titleStyle = null;
        }

        void TickCage(float dt)
        {
            if (cageTime < 0)
            {
                var k = Keyboard.current;
                openRequested |= k != null && (k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame ||
                    k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame ||
                    k.wKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame ||
                    k.sKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame);
                if (titleTime < 0)
                {
                    FrameTitle(0);
                    faceEffects.Tick(true,0,dt);
                    snortDelay -= dt;
                    if (snortDelay <= 0)
                    {
                        sound.Play(ArenaCue.Snort,0.55f);
                        snortDelay = 1.44f;
                    }
                    if (!openRequested && k?.anyKey.wasPressedThisFrame != true &&
                        Mouse.current?.leftButton.wasPressedThisFrame != true &&
                        Touchscreen.current?.primaryTouch.press.wasPressedThisFrame != true &&
                        Gamepad.current?.buttonSouth.wasPressedThisFrame != true) return;
                    titleTime = 0;
                }
                if (titleTime < PullbackSeconds)
                {
                    titleTime += dt;
                    if (titleTime < PullbackSeconds)
                    {
                        FrameTitle(Mathf.SmoothStep(0,1,titleTime/PullbackSeconds));
                        return;
                    }
                    EndTitle();
                    FollowBull(true);
                }
                if (!openRequested) return;
                cageTime = 0;
                sound.Play(ArenaCue.GateOpen);
                entryBody.detectCollisions = true;
                entryBody.interpolation = RigidbodyInterpolation.Interpolate;
                ResetRearHeading();
                motor.InStartingCage = true;
                motor.enabled = true;
            }
            cageTime += dt;
            float z = entryBody.position.z - entryField.position.z;
            if (z < GateZ) motor.InStartingCage = false;
            if (z < GateZ-3.6f) cageBarrier.enabled = true;
            if (cageBarrier.enabled) doorClosure = Mathf.Min(1,doorClosure+dt/0.45f);
            float open = Mathf.SmoothStep(0,1,cageTime/0.35f) * Mathf.SmoothStep(1,0,doorClosure);
            for (int i=0; i<2; i++)
                cageDoors[i].localRotation = Quaternion.Euler(0,(1-2*i)*100*open,0);
        }

        void BuildExitGate()
        {
            var trim = crowdColors[6];
            foreach (int side in new[]{-1,1})
            {
                float post = GateX+side*2.4f;
                Box("Gatepost",post,1.55f,GateZ,0.44f,3.1f,0.72f,trim,true);
                Box("Finial",post,3.12f,GateZ,0.56f,0.16f,0.8f,ivory);
                for (int i=0; i<4; i++)
                    gatePieces.Add(Box("Plank",GateX+side*(0.29f+i*0.54f),1.32f,GateZ,
                        0.515f,2.64f,0.25f,i%2==0 ? crowdColors[5] : crowdColors[4]));
                for (int i=0; i<2; i++)
                    gatePieces.Add(Box("Brace",GateX+side*1.1f,0.54f+i*1.52f,GateZ-0.2f,2.1f,0.22f,0.16f,trim));
            }
            var gate = new GameObject("Breakable gate").AddComponent<BoxCollider>();
            gate.transform.SetParent(courtyard,false);
            gate.transform.localPosition = new Vector3(GateX,1.32f,GateZ);
            gate.size = new Vector3(4.36f,2.64f,0.4f);
            motor.EntryGate = gate;
        }

        void DrawChalkGuide()
        {
            // Same grain, tile density and ground plane as the arena ring.
            Vector2 offset = Vector2.zero;
            void Stroke(params Vector2[] points)
            {
                var line = CreateChalkLine(courtyard, "Chalk stroke", 0.22f);
                line.numCapVertices = 3;
                line.numCornerVertices = 3;
                line.positionCount = points.Length;
                for (int i = 0; i < points.Length; i++)
                    line.SetPosition(i, new Vector3(points[i].x + offset.x,-points[i].y - offset.y,0));
            }
            void Arrow(Vector2 start, Vector2 direction, bool shaft = true)
            {
                var tip = start + direction * 1.4f;
                var wing = Vector2.Perpendicular(direction) * 0.48f;
                var back = tip - direction * 0.58f;

                if (shaft) Stroke(start,tip);
                Stroke(back + wing, tip, back - wing);
            }
            foreach (var dir in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                Arrow(dir * 1.85f, dir);

            offset = new Vector2(GateX,0.55f);
            // Hand-drawn SPACE with a separate arrow pointing into the gate.
            Stroke(new(-1.95f,5.4f), new(-2.72f,5.48f), new(-2.8f,4.9f), new(-2,4.7f), new(-2.04f,4.12f), new(-2.88f,4.16f));
            Stroke(new(-1.61f,4.08f), new(-1.55f,5.46f), new(-0.85f,5.43f), new(-0.79f,4.9f), new(-1.55f,4.78f));
            Stroke(new(-0.56f,4.1f), new(-0.04f,5.52f), new(0.49f,4.1f));
            Stroke(new(-0.35f,4.59f), new(0.31f,4.62f));
            Stroke(new(1.57f,5.36f), new(1.13f,5.48f), new(0.79f,5.22f), new(0.76f,4.4f), new(1.04f,4.1f), new(1.61f,4.18f));
            Stroke(new(2.84f,5.46f), new(2.02f,5.43f), new(1.97f,4.08f), new(2.9f,4.12f));
            Stroke(new(2,4.8f), new(2.68f,4.83f));
            offset = Vector2.zero;
            Arrow(new Vector2(GateX,6.25f), Vector2.up, shaft: false);
        }

        void RestoreStageBull()
        {
            motor.enabled = false;
            entryBody.detectCollisions = true;
            entryBody.interpolation = RigidbodyInterpolation.Interpolate;
            motor.InStartingCage = false;
            motor.EntryGate = null;
            motor.ResetBull(stageSpawn);
            RestBullModel();
            bullVisual.localPosition = tunnelPosition;
            wasDashing = false;
            walkPhase = walkWeight = 0;
            heading.enabled = false;
            dust.Clear();
            faceEffects.Clear();
            dashFocus.Reset();
            arenaCamera.orthographicSize = savedCameraSize;
        }

        void ClearEntryField()
        {
            if (titleTime < PullbackSeconds && arenaCamera) EndTitle();
            if (motor && motor.EntryGate) RestoreStageBull();
            Destroy(trackSand);
            Destroy(crateMesh);
            Destroy(entryField.gameObject);
            entryField = null;
            gatePieces.Clear();
            crateStacks.Clear();
        }

        // Clockwise from the leftmost point, where the tangent points straight upfield.
        static Vector3 Radial(float angle) => new Vector3(-Mathf.Cos(angle),0,Mathf.Sin(angle));
        static Vector3 Tangent(float angle) => new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));

        void BuildOuterTrack(Material mask)
        {
            outerTrack = new GameObject("Outer track").transform;
            outerTrack.SetParent(entryField,false);
            outerTrack.gameObject.SetActive(false);
            const float outer = Radius + LaneWidth/2, inner = Radius - LaneWidth/2;
            const float entranceLeft = GateX-2.5f;
            float opening = Mathf.Acos(-entranceLeft/outer);
            float turnZ = Mathf.Sin(opening)*outer;
            BuildTrackSand(opening);
            // Stop the sand at the gate approach rather than closing the loop over the exit.
            var approach = new Vector2(5.5f,turnZ-GateZ);
            Shape("Track entrance",PrimitiveType.Cube,outerTrack,
                new Vector3(entranceLeft+approach.x/2,-0.23f,GateZ+approach.y/2),
                new Vector3(approach.x,0.4f,approach.y),CreateArenaSand(approach));
            const float dividerWidth = inner-11.25f;
            Shape("Exit divider",PrimitiveType.Cube,outerTrack,
                new Vector3(-inner+dividerWidth/2,0.78f,turnZ/2),
                new Vector3(dividerWidth,1.56f,turnZ),mask);

            var edge = CreateChalkLine(outerTrack,"Track rim",0.14f);
            edge.sharedMaterial = wall;
            edge.transform.localPosition = Vector3.down*0.02f;
            const float runway = RunwayLength;
            edge.positionCount = Segments + 3;
            edge.SetPosition(0,new Vector3(entranceLeft,-GateZ,0));
            for (int i=0; i<=Segments; i++)
            {
                Vector3 point = Radial(Mathf.Lerp(opening,ExitAngle,(float)i/Segments))*outer;
                edge.SetPosition(i+1,new Vector3(point.x,-point.z,0));
            }
            edge.SetPosition(Segments+2,new Vector3(-outer,-runway,0));
            var inside = CreateChalkLine(outerTrack,"Exit rim",edge.widthMultiplier);
            inside.sharedMaterial = wall;
            inside.transform.localPosition = edge.transform.localPosition;
            inside.positionCount = 2;
            inside.SetPosition(0,new Vector3(-inner,0,0));
            inside.SetPosition(1,new Vector3(-inner,-runway,0));
            Shape("Exit lane",PrimitiveType.Cube,outerTrack,new Vector3(-Radius,-0.225f,runway/2),
                new Vector3(LaneWidth,0.4f,runway),CreateArenaSand(new Vector2(LaneWidth,runway)));
            Shape("Stage finish",PrimitiveType.Cube,outerTrack,new Vector3(-Radius,0,ExitLength),
                new Vector3(LaneWidth,0.04f,0.56f),red);
            // Continue the same spacing through the tangent and leave the stripe visible.
            const float pitch = ArcLength/64f;
            for (int i=2; i<=64; i++) BuildCrates(i*pitch);
            const float clearance = 0.95f;
            int rows = Mathf.RoundToInt((ExitLength-clearance)/pitch);
            for (int i=1; i<=rows; i++)
                BuildCrates(ArcLength+(ExitLength-clearance)*i/rows);
            for (float z=ExitLength+clearance; z<=runway-CratePitch/2; z+=pitch)
                BuildCrates(ArcLength+z);
        }

        void BuildTrackSand(float opening)
        {
            // Both edges follow the running line, so the clearance stays constant on bends.
            var vertices = new Vector3[(Segments+1)*2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[Segments*6];
            for (int i=0; i<=Segments; i++)
            {
                Vector3 radial = Radial(Mathf.Lerp(opening,ExitAngle,(float)i/Segments));
                int a = i*2, b = a+2;
                for (int side=0; side<2; side++)
                {
                    Vector3 point = radial*(Radius+(side-0.5f)*LaneWidth);
                    vertices[a+side] = point;
                    uv[a+side] = new Vector2(point.x,point.z);
                }
                if (i == Segments) break;
                int k = i*6;
                triangles[k] = a;
                triangles[k+1] = a+1;
                triangles[k+2] = b;
                triangles[k+3] = b;
                triangles[k+4] = a+1;
                triangles[k+5] = b+1;
            }
            trackSand = new Mesh { name="Entry sand ring", vertices=vertices, uv=uv, triangles=triangles };
            trackSand.RecalculateNormals();
            trackSand.RecalculateTangents();
            var ring = new GameObject("Outer sand",typeof(MeshFilter),typeof(MeshRenderer));
            ring.transform.SetParent(outerTrack,false);
            ring.transform.localPosition = Vector3.down*0.035f;
            ring.GetComponent<MeshFilter>().sharedMesh = trackSand;
            ring.GetComponent<MeshRenderer>().sharedMaterial = CreateArenaSand(Vector2.one);
        }

        void BuildCrates(float distance)
        {
            var stack = new GameObject("Crate stack").transform;
            stack.SetParent(outerTrack,false);
            if (distance < ArcLength)
            {
                float angle = JoinAngle + distance/Radius;
                stack.localPosition = Radial(angle)*Radius;
                stack.localRotation = Quaternion.LookRotation(Tangent(angle));
            }
            else stack.localPosition = new Vector3(-Radius,0,distance-ArcLength);
            // The stacks beyond the line are scenery, never an obstacle to finishing.
            if (distance < ArcLength+ExitLength) crateStacks.Add((distance,stack));
            for (int row=0; row<2; row++)
            for (int column=0; column<2; column++)
            {
                var crate = new GameObject("Wooden crate").transform;
                crate.SetParent(stack,false);
                crate.localPosition = new Vector3((column-0.5f)*CratePitch,0.56f+row*CratePitch,0);
                crate.gameObject.AddComponent<MeshFilter>().sharedMesh = crateMesh;
                crate.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                    new[] { crowdColors[5], crowdColors[3], crowdColors[4] };
            }
        }

        // Share the board geometry across all stacks instead of creating a renderer per board.
        void BuildCrateMesh(Mesh cube)
        {
            var boards = new List<CombineInstance>();
            var woods = new List<int>();
            void Board(Vector3 center, Vector3 scale, int wood, float tilt=0)
            {
                boards.Add(new CombineInstance
                {
                    mesh = cube, transform = Matrix4x4.TRS(center,Quaternion.Euler(0,tilt,0),scale)
                });
                woods.Add(wood);
            }
            Board(Vector3.zero,Vector3.one*1.1f,0);
            foreach (int side in new[]{-1,1})
            {
                Board(new Vector3(side*0.51f,0,0),new Vector3(0.14f,1.18f,1.16f),1);
                Board(new Vector3(0,0,side*0.51f),new Vector3(0.92f,1.18f,0.14f),1);
                Board(new Vector3(0,side*0.51f,0),new Vector3(1.16f,0.14f,1.18f),2);
            }
            Board(Vector3.up*0.59f,new Vector3(1.3f,0.05f,0.14f),1,45);
            crateMesh = new Mesh { name = "Entry crate" };
            crateMesh.CombineMeshes(boards.ToArray(),false);
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int i=0; i<woods.Count; i++) faces[woods[i]].AddRange(crateMesh.GetTriangles(i));
            crateMesh.subMeshCount = faces.Length;
            for (int i=0; i<faces.Length; i++) crateMesh.SetTriangles(faces[i],i);
        }

        // Path time advances at 1x at base dash speed. Integrate the ramp up to its cap.
        void AdvanceOnTrack(float dt)
        {
            bool dash = Keyboard.current?.spaceKey.isPressed == true;
            if (dash)
            {
                if (trackMotion != TrackMotion.Dash) sound.Play(ArenaCue.Dash);
                trackMotion = TrackMotion.Dash;
            }
            else if (trackMotion == TrackMotion.Blocked)
            {
                recoilAge += dt;
                float remaining = 1f - Mathf.Clamp01(recoilAge / PushbackSeconds);
                breakTime = contactTime - Pushback * (1f - remaining*remaining) / RunSpeed;
                return;
            }
            else trackMotion = TrackMotion.Cruise;

            float distanceMoved;
            if (dash)
            {
                const float cap = 3f*RunSpeed, acceleration = (cap-RunSpeed)/AccelerationSeconds;
                float start = Mathf.Max(RunSpeed,trackSpeed);
                float ramp = Mathf.Min(dt,(cap-start)/acceleration);
                trackSpeed = Mathf.Min(cap,start+acceleration*dt);
                distanceMoved = (start+trackSpeed)*0.5f*ramp + trackSpeed*(dt-ramp);
            }
            else
            {
                trackSpeed = CruiseSpeed;
                distanceMoved = trackSpeed*dt;
            }
            breakTime = Mathf.Min(FinishTime,breakTime+distanceMoved/RunSpeed);
            const float reach = 1.58f + 0.58f; // Head reach plus half the crate depth.
            while (nextStack < crateStacks.Count)
            {
                float distance = crateStacks[nextStack].distance - reach;
                float hitTime = JoinTime + distance/RunSpeed;
                if (breakTime < hitTime) break;
                if (!dash)
                {
                    breakTime = contactTime = hitTime;
                    trackMotion = TrackMotion.Blocked;
                    trackSpeed = 0;
                    recoilAge = 0;
                    sound.Play(ArenaCue.Wall,0.65f);
                    return;
                }
                var stack = crateStacks[nextStack++].root;
                sound.Play(ArenaCue.Debris,0.8f);
                for (int i=0; i<stack.childCount; i++)
                {
                    var crate = stack.GetChild(i);
                    float side = Mathf.Sign(crate.localPosition.x);
                    bool upper = crate.localPosition.y > CratePitch;
                    var body = crate.gameObject.AddComponent<Rigidbody>();
                    body.linearVelocity = stack.right*(side*(upper ? 5 : 8)) +
                        stack.forward*(upper ? 12 : 9) + Vector3.up*(upper ? 11 : 7);
                    body.maxAngularVelocity = 15;
                    body.angularVelocity = new Vector3(7+i,4*side,side*(upper ? 8 : 5));
                }
                Destroy(stack.gameObject,2.3f);
            }
        }

        void StartRingRun()
        {
            breakTime = 0;
            trackMotion = TrackMotion.Dash;
            trackSpeed = RunSpeed;
            trackZoom = dashZoom;
            foreach (var piece in gatePieces) piece.SetParent(entryField,false);
            impactPosition = entryBody.position;
            impactForward = entryBody.rotation * Vector3.forward;
            impactCamera = arenaCamera.transform.position;
            impactSize = arenaCamera.orthographicSize;
            motor.enabled = false;
            entryBody.linearVelocity = entryBody.angularVelocity = Vector3.zero;
            entryBody.detectCollisions = false;
            entryBody.interpolation = RigidbodyInterpolation.None;
            motor.head.localRotation = Quaternion.identity;
            heading.enabled = false;
            sound.Play(ArenaCue.Fence);
            sound.Play(ArenaCue.Debris);
        }

        Vector3 RunPosition(float elapsed)
        {
            Vector3 center = entryField.position + Vector3.up * 0.7f;
            if (elapsed >= ExitTime)
                return center + new Vector3(-Radius,0,Mathf.Min(ExitLength,(elapsed-ExitTime)*RunSpeed));
            if (elapsed >= JoinTime)
            {
                float angle = JoinAngle + (elapsed-JoinTime) * RunSpeed / Radius;
                return center + Radial(angle) * Radius;
            }
            // Match the impact heading and the tangent of the circular lane.
            float t = elapsed / JoinTime, u = 1-t;
            Vector3 end = center + Radial(JoinAngle) * Radius;
            Vector3 first = impactPosition + Vector3.forward*4f;
            first.x = Mathf.Clamp(impactPosition.x+impactForward.x,GateX-1.4f,GateX+1.4f);
            Vector3 last = end - Tangent(JoinAngle) * (RunSpeed * JoinTime / 3f);
            return u*u*u*impactPosition + 3*u*u*t*first + 3*u*t*t*last + t*t*t*end;
        }

        void TickEntryField(float dt)
        {
            if (doorClosure < 1 && breakTime < 0)
            {
                TickCage(dt);
                if (cageTime < 0) return;
            }
            if (breakTime < 0)
            {
                TickBullPresentation();
                if (motor.EntryGate.enabled) return;
                StartRingRun();
            }
            if (breakTime >= FinishTime)
            {
                if (entryField.gameObject.activeSelf)
                {
                    RestoreStageBull();
                    entryField.gameObject.SetActive(false);
                    arenaCamera.orthographic = false;
                    entrance.Tick(0, string.Empty);
                }
                breakTime += dt;
                if (breakTime >= FinishTime + FadeIn) ClearEntryField();
                return;
            }

            gateAge += dt;
            AdvanceOnTrack(dt);
            Vector3 position = RunPosition(breakTime);
            Vector3 forward = RunPosition(breakTime+0.01f) - RunPosition(Mathf.Max(0,breakTime-0.01f));
            if (!outerTrack.gameObject.activeSelf && position.z >= entryField.position.z+GateZ)
            {
                courtyard.gameObject.SetActive(false);
                dust.Clear();
                outerTrack.gameObject.SetActive(true);
            }
            entryBody.position = position;
            entryBody.rotation = Quaternion.LookRotation(forward);
            UpdateRearHeading();
            bool dashing = trackMotion == TrackMotion.Dash;
            dashFocus.Tick(dashing, dimmingMultiplier: 1.3f);
            AnimateWalk(trackSpeed);
            faceEffects.Tick(false,dashing ? 1f : 0f,dt);

            float blend = Mathf.SmoothStep(0,1,breakTime/JoinTime);
            var focus = Vector3.Lerp(entryField.position,position,0.88f);
            float straight = Mathf.SmoothStep(0,1,(breakTime-ExitTime)/(FinishTime-ExitTime));
            focus = Vector3.Lerp(focus,position+Vector3.forward*3f,straight);
            var view = arenaCamera.transform;
            view.position = Vector3.Lerp(impactCamera,focus-view.forward*30,blend);
            trackZoom = Mathf.MoveTowards(trackZoom,dashing ? 1f : 0f,dt/Mathf.Max(0.01f,cameraTuning.dashZoomSeconds));
            const float reduction = 0.4f;
            float zoom = 1f - reduction * Mathf.SmoothStep(0,1,trackZoom);
            arenaCamera.orthographicSize = Mathf.Lerp(impactSize,Mathf.Max(12f,10f/arenaCamera.aspect)*zoom,blend);

            for (int i = 0; i < gatePieces.Count; i++)
            {
                var piece = gatePieces[i];
                if (!piece.gameObject.activeSelf) continue;
                float side = Mathf.Sign(piece.localPosition.x-GateX);
                piece.localPosition += dt * new Vector3(side*(6+i%4),5+i%3-19*(gateAge-dt/2),3+i%5);
                piece.Rotate(230*dt,side*170*dt,side*340*dt);
                if (piece.localPosition.y < -1.5f) piece.gameObject.SetActive(false);
            }
        }

        float EntryFade()
        {
            if (breakTime >= FinishTime)
                return 1f - Mathf.SmoothStep(0,1,(breakTime-FinishTime)/FadeIn);
            float remaining = (FinishTime-breakTime)*RunSpeed;
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(ExitLength+6f,0,remaining));
        }

        void DrawEntryField()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (titleTime < 0.48f)
            {
                titleStyle ??= new GUIStyle(GUI.skin.label)
                {
                    font = titleFont ? titleFont : GUI.skin.font,
                    alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                    padding = new RectOffset()
                };
                float size = Mathf.Min(Screen.width*0.17f,Screen.height*0.135f)*1.38f;
                titleStyle.fontSize = Mathf.RoundToInt(size);
                float alpha = 1f-Mathf.SmoothStep(0,1,titleTime/0.48f);
                titleStyle.normal.textColor = new Color(245f/255f,45f/255f,36f/255f,alpha);
                float width = titleStyle.CalcSize(TitleLetters[0]).x;
                float step = Mathf.Min(width*1.15f,(Screen.width-width)/(TitleLetters.Length-1));
                var rect = new Rect(0,Screen.height*0.70f-size*0.8f,size*1.6f,size*1.6f);
                for (int i=0; i<TitleLetters.Length; i++)
                {
                    rect.x = (Screen.width-rect.width)*0.5f + (i-(TitleLetters.Length-1)*0.5f)*step;
                    GUI.Label(rect,TitleLetters[i],titleStyle);
                }
            }
            if (breakTime < 0) return;
            Fill(new Rect(0,0,Screen.width,Screen.height), new Color(0,0,0,EntryFade()));
        }
    }
}
