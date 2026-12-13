using System.Collections.Generic;
using UnityEngine;
using Variant = BullFighting.MatadorEnemy.Variant;

namespace BullFighting
{
    sealed class ArenaEntrance
    {
        const float DoorTime = 0.32f, NameTime = 0.72f;
        internal const float BullTime = 2.54f;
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
        readonly MatadorEnemy matador, twin;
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
            MatadorEnemy matador, Transform bull, Transform neck, Transform tail, List<Transform> legs,
            BullHoofDust dust, ArenaAudio sound, bool walkBull, MatadorEnemy twin = null)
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
            if (walkBull)
            {
                tunnel = gates.OpenTunnel();
                bull.localPosition = Vector3.back * WalkDistance;
            }
            camera.orthographic = false;
            RevealMatador(0f);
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

            if (time < BullTime) RevealMatador(before);
            else if (time < WideTime) WalkOut(before);
            else FrameDuel();

            if (time >= NameTime && time < BullTime)
                banners.DrawName(bossName, Mathf.InverseLerp(NameTime, BullTime, time), twin);
            if (time >= StartTime && time < StartTime + StartDuration)
                banners.DrawStart((time - StartTime) / StartDuration);
            if (before < StartTime + StartDuration && time >= StartTime + StartDuration)
                banners.Hide();
            return true;
        }

        static float Ease(float from, float to, float value)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        void RevealMatador(float before)
        {
            float swing = Ease(DoorTime, DoorTime + 0.3f, time);
            gates.Swing(108f * swing - 14f * Ease(0.62f, 0.81f, time));
            matador.PoseEntrance(before, time, sound, dust);
            if (twin) twin.PoseEntrance(before, time, sound, dust);

            // Frame the full trick to the left of the diagonal name sash. Heights are
            // measured at the landing mark, so the lens can also follow custom giant sizes.
            float reveal = Ease(0.33f, 1.02f, time);
            float push = Ease(1.05f, BullTime, time);
            float scale = matador.transform.localScale.y;
            float height = (3.1f - 0.2f * push) * scale;
            float focus = scale;
            float pitch = 10f;
            float shake = 0f;
            switch (matador.Kind)
            {
                case Variant.Basic when twin:
                    height = 4.45f - 0.23f * push;
                    focus = 1.12f;
                    pitch = 14f;
                    break;
                case Variant.Ninja:
                    height = 3.65f - 0.48f * Ease(1.65f, 2.45f, time);
                    focus = 1.26f + 0.32f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(1.2f, 1.85f, time));
                    break;
                case Variant.Shotgun:
                    pitch = 14f + 5f * push;
                    shake = Impact(MatadorEnemy.HunterFlash, 0.16f) * 0.07f;
                    break;
                case Variant.Witch:
                    height = 4.1f;
                    focus = 1.2f;
                    pitch = 9f + 6f * push;
                    break;
                case Variant.Troupe:
                    height = 4.8f - 0.5f * push;
                    focus = 1.42f + 0.46f * Ease(0.85f, 1.4f, time);
                    pitch = 4f;
                    break;
                case Variant.Giant:
                    // The captain starts on the roof, above the normal door shot.
                    reveal = 1f;
                    float drop = 1f - Ease(0.79f, 1.26f, time);
                    height += 1.9f * drop;
                    focus += 3.05f * drop;
                    pitch = -6f + 14f * push;
                    shake = Impact(MatadorEnemy.GiantLanding, 0.34f) * 0.22f;
                    break;
                case Variant.Large:
                    float vault = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(1.22f, 2.04f, time));
                    height += 0.5f * vault;
                    focus += 1.08f * vault;
                    break;
            }

            float slope = Mathf.Tan(18f * Mathf.Deg2Rad);
            camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(slope * Mathf.Max(1f, 1.68f / camera.aspect));
            var gate = new Vector3(0f, 1.38f, radii.y);
            var mark = new Vector3(height * 0.17f, focus + shake, radii.y - 2.5f);
            var target = Vector3.Lerp(gate, mark, reveal);
            var view = Quaternion.Euler(pitch, 6f, 0f);
            var eye = Vector3.Lerp(gate + new Vector3(0f, 0.67f, -8f),
                mark - view * Vector3.forward * (height / (2f * slope)), reveal);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
        }

        float Impact(float at, float duration)
        {
            float t = Mathf.InverseLerp(at, at + duration, time);
            return -Mathf.Sin(t * Mathf.PI * 4f) * (1f - t) * (1f - t);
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
            matador.EndEntrance();
            if (twin) twin.EndEntrance();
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
            if (!bull || !matador) return;
            gates.Close();
            RestMatadors();
            RestBull();
            dust.Clear();
        }
    }
}
