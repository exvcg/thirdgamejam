using System.Collections.Generic;
using UnityEngine;

namespace BullFighting
{
    public sealed partial class BullArenaPrototype
    {
        const float GateX = -11f, SpawnX = 4.6f;
        const float Radius = 17.8f, JoinAngle = 0.26f, FinishAngle = 2f * Mathf.PI - 0.44f;
        const float RunSpeed = 21f, JoinTime = 0.56f, FadeIn = 0.45f;
        const float FinishTime = JoinTime + (FinishAngle - JoinAngle) * Radius / RunSpeed;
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
            tunnelPosition = bullVisual.localPosition;
            stageSpawn = motor.transform.position;
            savedCameraSize = arenaCamera.orthographicSize;
            breakTime = -1f;
            var timber = crowdColors[5];
            var trim = crowdColors[6];
            Transform Box(string label, float x, float y, float z, float w, float h, float d, Material mat, bool solid = false)
                => Shape(label, PrimitiveType.Cube, entryField, new Vector3(x,y,z), new Vector3(w,h,d), mat, solid).transform;

            var size = new Vector2(22.5f, 18.75f);
            Box("Sand", 0,-0.22f,0, size.x,0.4f,size.y, CreateArenaSand(size));
            DrawChalkGuide();
            BuildOuterTrack();
            Box("Right wall", 11,0.6f,0, 0.5f,1.2f,18, wall, true);
            Box("Coping", 11,1.22f,0, 0.54f,0.09f,18, ivory);
            foreach (int side in new[] { -1, 1 })
            {
                Box("End wall", 0,0.6f,side*9, size.x,1.2f,0.5f, wall, true);
                Box("Coping", 0,1.22f,side*9, size.x,0.09f,0.54f, ivory);
                Box("Left wall", GateX,0.75f,side*5.7f, 0.5f,1.5f,6.6f, wall, true);
                Box("Coping", GateX,1.54f,side*5.7f, 0.56f,0.1f,6.6f, ivory);
                Box("Gatepost", GateX,1.55f,side*2.4f, 0.72f,3.1f,0.44f, trim, true);
                Box("Finial", GateX,3.12f,side*2.4f, 0.8f,0.16f,0.56f, ivory);
                Box("Banner", GateX,1.65f,side*3.6f, 0.65f,0.12f,1.1f, red);
                for (int i = 0; i < 4; i++)
                    gatePieces.Add(Box("Plank", GateX,1.32f,side*(0.29f+i*0.54f),
                        0.25f,2.64f,0.515f, i%2 == 0 ? timber : crowdColors[4]));
                for (int i = 0; i < 2; i++)
                    gatePieces.Add(Box("Brace", GateX+0.2f,0.54f+i*1.52f,side*1.1f, 0.16f,0.22f,2.1f, trim));
            }
            var gate = new GameObject("Breakable gate").AddComponent<BoxCollider>();
            gate.transform.SetParent(entryField, false);
            gate.transform.localPosition = new Vector3(GateX,1.32f,0);
            gate.size = new Vector3(0.4f,2.64f,4.36f);
            motor.EntryGate = gate;
            motor.ResetBull(entryField.TransformPoint(SpawnX,0.7f,0));
            entryBody = motor.GetComponent<Rigidbody>();
            entryBody.rotation = Quaternion.LookRotation(Vector3.left);
            RestBullModel();
            motor.enabled = true;
            arenaCamera.orthographic = true;
            FollowBull(true);
        }

        void DrawChalkGuide()
        {
            // Same grain, tile density and ground plane as the arena ring.
            Vector2 offset = Vector2.zero;
            void Stroke(params Vector2[] points)
            {
                var line = CreateChalkLine(entryField, "Chalk stroke", 0.22f);
                line.numCapVertices = 3;
                line.numCornerVertices = 3;
                line.positionCount = points.Length;
                for (int i = 0; i < points.Length; i++)
                    line.SetPosition(i, new Vector3(points[i].x + offset.x,-points[i].y - offset.y,0));
            }
            void Arrow(Vector2 start, Vector2 direction)
            {
                var tip = start + direction * 1.4f;
                var wing = Vector2.Perpendicular(direction) * 0.48f;
                var back = tip - direction * 0.58f;
                Stroke(start, tip);
                Stroke(back + wing, tip, back - wing);
            }
            foreach (var dir in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                Arrow(new Vector2(SpawnX,0) + dir * 1.85f, dir);

            offset = new Vector2(-4.95f,-4.8f);
            // Hand-drawn SPACE with a separate arrow pointing into the gate.
            Stroke(new(-1.95f,5.4f), new(-2.72f,5.48f), new(-2.8f,4.9f), new(-2,4.7f), new(-2.04f,4.12f), new(-2.88f,4.16f));
            Stroke(new(-1.61f,4.08f), new(-1.55f,5.46f), new(-0.85f,5.43f), new(-0.79f,4.9f), new(-1.55f,4.78f));
            Stroke(new(-0.56f,4.1f), new(-0.04f,5.52f), new(0.49f,4.1f));
            Stroke(new(-0.35f,4.59f), new(0.31f,4.62f));
            Stroke(new(1.57f,5.36f), new(1.13f,5.48f), new(0.79f,5.22f), new(0.76f,4.4f), new(1.04f,4.1f), new(1.61f,4.18f));
            Stroke(new(2.84f,5.46f), new(2.02f,5.43f), new(1.97f,4.08f), new(2.9f,4.12f));
            Stroke(new(2,4.8f), new(2.68f,4.83f));
            offset = Vector2.zero;
            Arrow(new Vector2(-8.35f,0), Vector2.left);
        }

        void RestoreStageBull()
        {
            motor.enabled = false;
            entryBody.detectCollisions = true;
            entryBody.interpolation = RigidbodyInterpolation.Interpolate;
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
            if (motor && motor.EntryGate) RestoreStageBull();
            Destroy(entryField.gameObject);
            entryField = null;
            gatePieces.Clear();
        }



        static Vector3 Radial(float angle) => new Vector3(-Mathf.Cos(angle),0,-Mathf.Sin(angle));
        static Vector3 Tangent(float angle) => new Vector3(Mathf.Sin(angle),0,-Mathf.Cos(angle));

        void BuildOuterTrack()
        {
            const float diameter = 42.6f;
            Shape("Outer sand", PrimitiveType.Cylinder, entryField, new Vector3(0,-0.235f,0),
                new Vector3(diameter,0.2f,diameter), CreateArenaSand(Vector2.one * diameter));

            void Rail(float radius, float gap, Material material)
            {
                var rail = CreateChalkLine(entryField, "Ring border", 0.32f);
                rail.sharedMaterial = material;
                rail.transform.localPosition = Vector3.down * 0.02f;
                rail.positionCount = Segments + 1;
                for (int i = 0; i <= Segments; i++)
                {
                    var point = Radial(Mathf.Lerp(gap,2*Mathf.PI-gap,(float)i/Segments)) * radius;
                    rail.SetPosition(i,new Vector3(point.x,-point.z,0));
                }
            }
            Rail(Radius-3,0.29f,ivory);
            Rail(Radius+3,0,wall);
            var stripe = Shape("Stage finish", PrimitiveType.Cube, entryField,
                Radial(FinishAngle)*Radius, new Vector3(6,0.04f,0.56f), red);
            stripe.transform.localRotation = Quaternion.LookRotation(Tangent(FinishAngle));
        }

        void StartRingRun()
        {
            breakTime = 0;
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
            dashFocus.Reset();
            sound.Play(ArenaCue.Fence);
            sound.Play(ArenaCue.Debris);
        }

        Vector3 RunPosition(float elapsed)
        {
            Vector3 center = entryField.position + Vector3.up * 0.7f;
            if (elapsed >= JoinTime)
            {
                float angle = JoinAngle + (elapsed-JoinTime) * RunSpeed / Radius;
                return center + Radial(Mathf.Min(angle,FinishAngle)) * Radius;
            }
            // Match the impact heading and the tangent of the circular lane.
            float t = elapsed / JoinTime, u = 1-t;
            Vector3 end = center + Radial(JoinAngle) * Radius;
            Vector3 first = impactPosition + impactForward * 3f;
            Vector3 last = end - Tangent(JoinAngle) * (RunSpeed * JoinTime / 3f);
            return u*u*u*impactPosition + 3*u*u*t*first + 3*u*t*t*last + t*t*t*end;
        }

        void TickEntryField(float dt)
        {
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

            breakTime = Mathf.Min(FinishTime,breakTime+dt);
            Vector3 position = RunPosition(breakTime);
            Vector3 forward = RunPosition(breakTime+0.01f) - RunPosition(Mathf.Max(0,breakTime-0.01f));
            entryBody.position = position;
            entryBody.rotation = Quaternion.LookRotation(forward);
            UpdateRearHeading();
            AnimateWalk(RunSpeed);
            faceEffects.Tick(false,1,dt);

            float blend = Mathf.SmoothStep(0,1,breakTime/1.1f);
            var focus = Vector3.Lerp(entryField.position,position,0.72f);
            var view = arenaCamera.transform;
            view.position = Vector3.Lerp(impactCamera,focus-view.forward*30,blend);
            arenaCamera.orthographicSize = Mathf.Lerp(impactSize,Mathf.Max(12f,10f/arenaCamera.aspect),blend);

            for (int i = 0; i < gatePieces.Count; i++)
            {
                var piece = gatePieces[i];
                if (!piece.gameObject.activeSelf) continue;
                float side = Mathf.Sign(piece.localPosition.z);
                piece.localPosition += dt * new Vector3(-3-i%5,5+i%3-19*(breakTime-dt/2),side*(6+i%4));
                piece.Rotate(230*dt,side*170*dt,side*340*dt);
                if (piece.localPosition.y < -1.5f) piece.gameObject.SetActive(false);
            }
        }

        float EntryFade()
        {
            if (breakTime >= FinishTime)
                return 1f - Mathf.SmoothStep(0,1,(breakTime-FinishTime)/FadeIn);
            float remaining = (FinishTime-breakTime)*RunSpeed;
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(48f,0,remaining));
        }

        void DrawEntryField()
        {
            if (breakTime < 0 || Event.current.type != EventType.Repaint) return;
            Fill(new Rect(0,0,Screen.width,Screen.height), new Color(0,0,0,EntryFade()));
        }
    }
}
