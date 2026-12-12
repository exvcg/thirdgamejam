using System.Collections.Generic;
using UnityEngine;

namespace BullFighting
{
    sealed class ArenaEntrance
    {
        const float DoorTime = 0.32f, NameTime = 0.72f, BullTime = 2.54f;
        const int Steps = 8;
        const float Beat = 0.42f;
        const float WalkDistance = 6.5f;
        const float WideTime = BullTime + Steps * Beat + 0.18f;
        const float StartTime = WideTime + 0.32f, StartDuration = 1.45f;
        const float EndTime = StartTime + StartDuration + 0.34f;

        readonly ArenaGates gates;
        readonly Camera camera;
        readonly BullCameraTuning tuning;
        readonly float originalFov;
        readonly Vector2 radii;
        readonly MatadorModel matador, twin;
        readonly Transform bull, neck, tail;
        readonly Quaternion tailRest;
        readonly List<Transform> legs;
        readonly Vector3[] rest;
        readonly BullHoofDust dust;
        readonly EntranceBanners banners;
        readonly GameObject tunnel;
        readonly ArenaAudio sound;
        readonly bool walkBull;
        float time;

        public ArenaEntrance(ArenaGates gates, Camera camera, BullCameraTuning tuning, Vector2 radii,
            MatadorModel matador, Transform bull, Transform neck, Transform tail, List<Transform> legs,
            BullHoofDust dust, ArenaAudio sound, bool walkBull, MatadorModel twin = null)
        {
            this.gates = gates;
            this.camera = camera;
            this.tuning = tuning;
            this.radii = radii;
            this.matador = matador;
            this.twin = twin;
            this.bull = bull;
            this.neck = neck;
            this.tail = tail;
            tailRest = tail.localRotation;
            this.legs = legs;
            this.dust = dust;
            this.sound = sound;
            rest = legs.ConvertAll(leg => leg.localPosition).ToArray();
            originalFov = camera.fieldOfView;
            banners = new EntranceBanners(camera);
            this.walkBull = walkBull;
            if (walkBull) tunnel = gates.OpenTunnel();
            matador.Cape.SetActive(true);
            twin?.Cape.SetActive(true);
            if (walkBull) bull.localPosition = Vector3.back * WalkDistance;
            camera.orthographic = false;
            RevealMatador();
        }

        public bool Tick(float dt, string bossName)
        {
            float before = time;
            time += dt;
            // Later rounds cut straight from the gate reveal to the wide shot.
            if (!walkBull && before < BullTime && time >= BullTime) time += WideTime - BullTime;
            if (time >= EndTime) return false;
            if (before < DoorTime && time >= DoorTime) sound.Play(ArenaCue.GateOpen);
            if (before < NameTime && time >= NameTime) sound.Play(ArenaCue.Cheer, 0.45f);
            if (before < BullTime && time >= BullTime)
            {
                if (walkBull) sound.Play(ArenaCue.Snort);
                banners.Hide();
                gates.Swing(0f);
                RestMatadors();
            }
            if (before < WideTime && time >= WideTime)
            {
                RestBull();
                if (tunnel) tunnel.SetActive(false);
                gates.Close();
                camera.orthographic = true;
            }
            if (before < StartTime && time >= StartTime) sound.Play(ArenaCue.Cape);

            if (time < BullTime) RevealMatador();
            else if (time < WideTime) WalkOut(before);
            else FrameDuel();

            if (time >= NameTime && time < BullTime)
                banners.DrawName(bossName, Mathf.InverseLerp(NameTime, BullTime, time));
            if (time >= StartTime && time < StartTime + StartDuration)
                banners.DrawStart((time - StartTime) / StartDuration);
            if (before < StartTime + StartDuration && time >= StartTime + StartDuration)
                banners.Hide();
            return true;
        }

        static float Ease(float from, float to, float value)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        void RevealMatador()
        {
            float swing = Ease(DoorTime, DoorTime + 0.3f, time);
            gates.Swing(108f * swing - 14f * Ease(0.62f, 0.81f, time));

            float leap = Mathf.InverseLerp(0.45f, 1.02f, time);
            float arc = 4f * leap * (1f - leap);
            float land = Mathf.InverseLerp(1.02f, 1.21f, time);
            float flourish = Ease(0.72f, 1.22f, time) * (0.94f + 0.06f * Mathf.Sin(time * 7f));
            var position = new Vector3(0f, 0.83f * arc - 0.09f * Mathf.Sin(land * Mathf.PI), 3.4f * (1f - leap));
            // The giant's combat root stays on the inner oval. Stage the reveal at the gate
            // before the camera cuts to the arena-wide view.
            float scale = matador.Root.parent.localScale.y;
            var start = matador.Root.parent.localPosition;
            bool innerStart = Mathf.Abs(start.z - (radii.y - 2.5f)) > 0.01f;
            if (innerStart)
            {
                position.x = -start.x / scale;
                position.z = (radii.y - 2.5f + position.z - start.z) / scale;
            }
            matador.Root.SetLocalPositionAndRotation(position, Quaternion.Euler(-13f * arc, -24f * arc, 8f * arc));
            matador.Pose(arc, flourish);
            if (twin != null)
            {
                twin.Root.SetLocalPositionAndRotation(position, Quaternion.Euler(-13f * arc, 24f * arc, -8f * arc));
                twin.Pose(arc, flourish);
            }

            float push = Ease(0f, BullTime, time);
            float frame = Ease(0.4f, 1.35f, time);
            float halfAngle = Mathf.Lerp(39f, 34f, push) * 0.5f * Mathf.Deg2Rad;
            camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(halfAngle) * Mathf.Max(1f, 1.72f / camera.aspect));
            var eye = new Vector3(-0.6f * frame, 2.05f - 0.42f * push, radii.y - 8f + 0.8f * push);
            var target = new Vector3(0.54f * frame, 1.38f - 0.38f * frame + 0.32f * arc, radii.y - 2.5f * frame);
            if (innerStart)
            {
                target.y *= scale;
                eye.y *= scale;
                eye.z -= 4f * (scale - 1f);
            }
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
        }

        void WalkOut(float before)
        {
            float steps = Mathf.Clamp((time - BullTime) / Beat, 0f, Steps);
            float progress = steps / Steps;
            float phase = steps * Mathf.PI;
            float weight = Ease(0f, 0.6f, steps) * (1f - Ease(Steps - 0.8f, Steps, steps));
            float sway = Mathf.Sin(phase) * weight;
            float lift = Mathf.Abs(sway);
            var position = new Vector3(0.064f * sway, 0.078f * lift, -WalkDistance * (1f - progress));
            bull.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, 2f * sway, -3f * sway));
            neck.localRotation = Quaternion.Euler(9f * weight - 14f * lift, -5f * sway, 0f);
            tail.localRotation = tailRest * Quaternion.Euler(0f, 0f, Mathf.Sin(phase - 0.7f) * 28f * weight);

            // Opposite feet travel together. The planted pair moves back against the body's advance.
            for (int i = 0; i < legs.Count; i++)
            {
                float foot = Mathf.Repeat(steps + (i == 0 || i == 3 ? 0f : 1f), 2f);
                float stride = (0.5f - Mathf.Abs(1f - foot)) * weight;
                float rise = Mathf.Max(0f, Mathf.Sin(foot * Mathf.PI)) * weight;
                legs[i].localPosition = rest[i] + new Vector3(0f, 0.2f * rise - position.y, 0.65f * stride);
                legs[i].localRotation = Quaternion.Euler(-32f * stride, 0f, 0f);
            }
            int step = Mathf.FloorToInt(steps);
            if (step > 0 && before < BullTime + step * Beat)
            {
                sound.Play(ArenaCue.Hoof, Mathf.Lerp(0.55f, 1f, progress), step % 2 == 0 ? 0.96f : 1.03f);
                if (bull.position.z > -radii.y) dust.Stamp((step - 1) % 2);
            }

            // Follow from inside the passage. The low ceiling frames the sunlit sand ahead.
            float riseUp = Ease(0.36f, 1f, progress);
            float impact = step > 0 ? Mathf.Max(0f, 1f - (time - BullTime - step * Beat) / 0.14f) : 0f;
            float z = bull.position.z;
            camera.fieldOfView = Mathf.Lerp(46f, 54f, riseUp);
            var eye = new Vector3(0f, 2.15f + 1.04f * riseUp - 0.045f * impact, z - 4.36f - 0.4f * progress);
            var target = new Vector3(0f, 0.77f, z + 1.05f + 0.7f * riseUp);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
        }

        void FrameDuel()
        {
            float settle = Ease(WideTime, StartTime + 0.5f, time);
            float follow = Ease(StartTime + 1.13f, EndTime, time);
            float pitch = Mathf.Lerp(67f, tuning.pitch, follow);
            float wide = Mathf.Max((radii.x + 2.4f) / camera.aspect, radii.y * 0.94f + 3.1f);
            camera.orthographicSize = Mathf.Lerp(wide * (1.05f - 0.05f * settle), tuning.orthographicSize, follow);
            var focus = Vector3.Lerp(Vector3.up * 0.7f, bull.parent.position, follow);
            var rotation = Quaternion.Euler(pitch, 0f, 0f);
            camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * 30f, rotation);
        }

        void RestMatadors()
        {
            matador.Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            matador.Pose(0f, 0f);
            if (twin == null) return;
            twin.Cape.SetActive(false);
            twin.Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            twin.Pose(0f, 0f);
        }

        void RestBull()
        {
            bull.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            neck.localRotation = Quaternion.identity;
            tail.localRotation = tailRest;
            for (int i = 0; i < legs.Count; i++)
                legs[i].SetLocalPositionAndRotation(rest[i], Quaternion.identity);
        }

        public void Dispose()
        {
            banners.Dispose();
            if (tunnel) Object.Destroy(tunnel);
            if (camera)
            {
                camera.orthographic = true;
                camera.fieldOfView = originalFov;
            }
            if (!bull || !matador.Root) return;
            gates.Close();
            matador.Cape.SetActive(false);
            RestMatadors();
            RestBull();
            dust.Clear();
        }
    }
}
