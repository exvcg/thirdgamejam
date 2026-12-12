using UnityEngine;

namespace BullFighting
{
    public sealed partial class BullArenaPrototype
    {
        // Like the entrance, this sequence moves the rig independently of the physics body.
        sealed class BullVictory
        {
            const float TurnSeconds = 0.52f, RunUpSeconds = 0.68f, JumpSeconds = 1.2f;
            const float TitleDelay = 0.08f, TitleSeconds = 1.05f;
            const float TopPitch = 76f, Crouch = 0.14f;
            readonly BullArenaPrototype arena;
            readonly Camera camera;
            readonly Rigidbody body;
            readonly Transform bull;
            readonly Vector3 center, start, contact, control, finish;
            readonly Quaternion facing, tailRest;
            readonly Collider wall;
            readonly Color eyeColor;
            readonly float lapSeconds;
            readonly Vector2 radii;
            VictoryCrowd crowd;
            readonly EntranceBanners banners;
            readonly AudioSource sound;
            readonly AudioClip hoof = Resources.Load<AudioClip>("EntranceAudio/Hoof");
            readonly AudioClip crash = Resources.Load<AudioClip>("EntranceAudio/Gate");
            readonly AudioClip cloth = Resources.Load<AudioClip>("EntranceAudio/Cloth");
            float stride;
            Vector2Int titleSize;

            internal float TimeElapsed { get; private set; }
            internal float ImpactTime { get; }
            internal float LapTime => ImpactTime + 1.62f;
            internal float ChargeTime => LapTime + lapSeconds + TurnSeconds;
            internal float JumpTime => ChargeTime + RunUpSeconds;
            internal float FreezeTime => JumpTime + JumpSeconds;
            internal bool Complete => TimeElapsed >= FreezeTime + TitleDelay + TitleSeconds;
            internal float Radius { get; }

            public BullVictory(BullArenaPrototype arena)
            {
                this.arena = arena;
                camera = arena.arenaCamera;
                bull = arena.bullVisual;
                tailRest = arena.tail.localRotation;
                eyeColor = arena.eyeMaterial.color;
                start = bull.position;
                facing = bull.rotation;
                center = arena.transform.position + Vector3.up * 0.7f;
                radii = arena.activeArena.gates?.Radii ?? arena.DuelRadii;
                Radius = Mathf.Min(radii.x, radii.y) - StandingDepth - 1.35f;
                lapSeconds = arena.sequence ? Mathf.Max(1f, arena.sequence.victorySeconds) : 2.5f;

                // The gate occupies due north. Prefer intact brickwork beside either jamb.
                foreach (var panel in arena.activeArena.wallFaces.Keys)
                {
                    var p = panel.transform.localPosition;
                    if (p.z < radii.y * 0.9f) continue;
                    if (!wall || p.z > wall.transform.localPosition.z + 0.01f ||
                        (Mathf.Abs(p.z - wall.transform.localPosition.z) < 0.01f && arena.activeArena.rubble.ContainsKey(wall)))
                        wall = panel;
                }
                var face = wall.ClosestPoint(wall.transform.position - wall.transform.right);
                contact = new Vector3(face.x, center.y, face.z - 1.54f);
                control = contact - Vector3.forward * Mathf.Max(4.5f, (contact - start).magnitude * 0.38f);
                ImpactTime = 0.25f + Mathf.Clamp(((control - start).magnitude + (contact - control).magnitude) / 17f, 0.7f, 1.5f);

                body = arena.motor.GetComponent<Rigidbody>();
                body.detectCollisions = false;
                arena.motor.ResetBull(start, keepRage: true);

                // Frame the arena once. Perspective alone enlarges the bull as it reaches the lens.
                const float halfFov = 31f;
                float slope = Mathf.Tan(halfFov * Mathf.Deg2Rad);
                float extent = Mathf.Max(radii.y + 3.5f, (radii.x + 4.5f) / Mathf.Max(1.28f, camera.aspect));
                var view = Quaternion.Euler(TopPitch, 0f, 0f);
                var focus = center - Vector3.forward * 1.25f;
                camera.orthographic = false;
                camera.nearClipPlane = 0.05f;
                camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(slope * Mathf.Max(1f, 1.28f / camera.aspect));
                camera.transform.SetPositionAndRotation(focus - view * Vector3.forward * (extent / slope + 2.45f), view);
                // The head is above and ahead of the rig pivot. Leave room for the horns.
                finish = camera.transform.TransformPoint(0f, -0.46f, 2.27f);
                banners = new EntranceBanners(camera);
                sound = bull.gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
            }

            public void Tick(float dt)
            {
                var size = new Vector2Int(camera.pixelWidth, camera.pixelHeight);
                if (Complete && size == titleSize) return;
                float before = TimeElapsed;
                TimeElapsed = Mathf.Min(before + Mathf.Min(dt, 0.06f), FreezeTime + TitleDelay + TitleSeconds);
                if (before < FreezeTime)
                {
                    // Always render contact and the final close-up, even on a slow frame.
                    if (before < ImpactTime && TimeElapsed >= ImpactTime)
                    {
                        TimeElapsed = ImpactTime;
                        arena.BreakWall(wall);
                        crowd = new VictoryCrowd(arena.activeArena, radii, contact - center);
                        arena.dust.Burst(contact + Vector3.forward * 1.3f, Vector3.forward);
                        Play(crash, 0.68f, 1f);
                    }

                    if (TimeElapsed < ImpactTime) Approach();
                    else if (TimeElapsed < LapTime) Rebound();
                    else if (TimeElapsed < ChargeTime) Lap();
                    else if (TimeElapsed < JumpTime) RunUp();
                    else
                    {
                        if (before < JumpTime)
                        {
                            arena.dust.Burst(center + Vector3.forward * 0.65f, Vector3.back);
                            Play(hoof, 0.72f, 1f);
                        }
                        Jump();
                    }

                    crowd?.Tick(TimeElapsed - ImpactTime, TimeElapsed - before, bull.position - center);

                    if (TimeElapsed >= FreezeTime)
                    {
                        Play(hoof, 0.58f, 0.95f);
                        arena.PauseTime();
                    }
                    return;
                }

                float reveal = FreezeTime + TitleDelay;
                if (TimeElapsed < reveal) return;
                if (before < reveal) Play(cloth, 1f, 0.8f);
                titleSize = size;
                banners.DrawVictory(arena.sequence ? arena.sequence.victoryTitle : null,
                    Mathf.InverseLerp(reveal, reveal + TitleSeconds, TimeElapsed));
            }

            void Approach()
            {
                float turn = Ease(0f, 0.24f);
                float t = Mathf.InverseLerp(0.18f, ImpactTime, TimeElapsed);
                t *= 0.45f + 0.55f * t;
                var a = Vector3.Lerp(start, control, t);
                var b = Vector3.Lerp(control, contact, t);
                var point = Vector3.Lerp(a, b, t);
                var tangent = b - a;
                float yaw = Mathf.LerpAngle(facing.eulerAngles.y, Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg, turn);
                Pose(point, yaw, 0f, 10f * turn, Ease(0.18f, 0.4f));
                // Trigger colliders are off during the shot. Clear the panels in the bull's path.
                var head = arena.motor.head.position;
                foreach (var panel in arena.activeArena.fence)
                    if (panel.gameObject.activeSelf && (panel.ClosestPoint(head) - head).sqrMagnitude < 0.7f)
                        panel.gameObject.SetActive(false);
            }

            void Rebound()
            {
                float age = TimeElapsed - ImpactTime;
                float recoil = Mathf.Clamp01((age - 0.09f) / 0.5f);
                float hop = 4f * recoil * (1f - recoil);
                float turn = Ease(ImpactTime + 0.18f, ImpactTime + 0.78f);
                var point = Vector3.Lerp(contact, center + Vector3.forward * Radius, 1f - (1f - recoil) * (1f - recoil));
                point.y += 0.64f * hop;
                float brace = Ease(LapTime - 0.42f, LapTime);
                Pose(point, 90f * turn, 0f, 10f - 32f * hop + 9f * brace, 0f);
            }

            void Lap()
            {
                // Ramp speed at both ends, keeping the middle of the lap at a steady gallop.
                float t = Mathf.Clamp01((TimeElapsed - LapTime) / lapSeconds);
                const float ramp = 0.12f;
                float edge = Mathf.Min(t, 1f - t);
                float travel = edge < ramp ? edge * edge / (2f * ramp) : edge - ramp * 0.5f;
                float fraction = travel / (1f - ramp);
                float angle = 360f * (t < 0.5f ? fraction : 1f - fraction);
                var radial = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                float run = Mathf.Clamp01(edge / ramp);
                float pivot = Ease(ChargeTime - TurnSeconds, ChargeTime - 0.14f);
                Pose(center + radial * Radius, 90f + angle + 90f * pivot, -13f * run,
                    19f - 15f * run, run);
            }

            void RunUp()
            {
                float t = Mathf.InverseLerp(ChargeTime, JumpTime, TimeElapsed);
                float travel = t * t * (2.5f - 1.5f * t);
                float brace = Ease(JumpTime - 0.18f, JumpTime - 0.035f);
                var point = center + Vector3.forward * (Radius * (1f - travel));
                Pose(point, 180f, 0f, 19f - 35f * brace, Ease(ChargeTime, ChargeTime + 0.09f) * (1f - brace), brace);
                arena.eyeMaterial.color = Color.Lerp(eyeColor, new Color(3f, 1.25f, 0.4f), Ease(ChargeTime, ChargeTime + 0.35f));
            }

            void Jump()
            {
                float t = Mathf.InverseLerp(JumpTime, FreezeTime, TimeElapsed);
                // Stretch the last metre of the rising arc so the face stays readable at the lens.
                float flight = t + 0.48f * t * t * (1f - t);
                var point = Vector3.Lerp(center - Vector3.up * Crouch, finish, flight);
                const float gravity = 20f;
                point.y += 0.5f * gravity * JumpSeconds * JumpSeconds * flight * (1f - flight);
                float rise = Mathf.SmoothStep(0f, 1f, t / 0.38f);
                float thrust = Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.5f);
                bull.SetPositionAndRotation(point, Quaternion.Euler((3f - TopPitch) * rise, 180f, -3f * thrust));
                arena.motor.head.localRotation = Quaternion.Euler(-16f + 19f * rise, 1.5f * thrust, 1.2f * thrust);
                arena.tail.localRotation = tailRest * Quaternion.Euler(28f * rise, 0f, 0f);
                for (int i = 0; i < arena.legs.Count; i++)
                {
                    var leg = arena.legs[i];
                    bool front = i % 2 == 1;
                    float kick = front ? rise : -Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.65f));
                    float tuck = front ? 0.17f * rise * (1f - thrust) : 0f;
                    leg.SetLocalPositionAndRotation(new Vector3(leg.localPosition.x,
                        -0.43f + Crouch * (1f - rise) + tuck, (front ? 0.65f : -0.65f) + 0.25f * kick),
                        Quaternion.Euler(-42f * kick, 0f, 0f));
                }
                arena.faceEffects.Tick(false, 1f - thrust, Time.unscaledDeltaTime, emitBreath: false);
                banners.DrawRush(t);
            }

            void Pose(Vector3 point, float yaw, float bank, float neck, float run, float brace = 0f)
            {
                float distance = Vector3.ProjectOnPlane(point - bull.position, Vector3.up).magnitude;
                int beat = Mathf.FloorToInt(stride);
                stride += distance * run / 2.9f;
                float phase = stride * Mathf.PI;
                float lift = 0.08f * Mathf.Abs(Mathf.Sin(phase)) * run - Crouch * brace;
                bull.SetPositionAndRotation(point + Vector3.up * lift, Quaternion.Euler(0f, yaw, bank));
                arena.motor.head.localRotation = Quaternion.Euler(neck, -bank * 0.5f, -bank * 0.4f);
                arena.tail.localRotation = tailRest * Quaternion.Euler(0f, 0f, 30f * Mathf.Sin(phase - 0.6f) * run);
                for (int i = 0; i < arena.legs.Count; i++)
                {
                    var leg = arena.legs[i];
                    float side = i == 0 || i == 3 ? 1f : -1f;
                    float step = side * Mathf.Cos(phase) * run;
                    float rise = Mathf.Max(0f, -side * Mathf.Sin(phase)) * run;
                    var foot = new Vector3(leg.localPosition.x, -0.43f + 0.27f * rise - lift,
                        (i % 2 == 0 ? -0.65f : 0.65f) + step * 0.24f);
                    leg.SetLocalPositionAndRotation(foot, Quaternion.Euler(-35f * step, 0f, 0f));
                }
                if (beat != Mathf.FloorToInt(stride)) Play(hoof, 1.03f + 0.08f * (beat % 2), 0.48f);
                arena.dust.TickDash(run > 0.4f, bull);
                arena.faceEffects.Tick(arena.redEyes && TimeElapsed < ChargeTime, run, Time.unscaledDeltaTime, emitBreath: false);
            }

            float Ease(float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, TimeElapsed));

            void Play(AudioClip clip, float pitch, float volume)
            {
                if (!clip) return;
                sound.pitch = pitch;
                sound.PlayOneShot(clip, volume);
            }

            public void Dispose()
            {
                if (crowd != null)
                    foreach (var spectator in arena.activeArena.spectators) spectator.Rest();
                banners.Dispose();
                if (sound) Destroy(sound);
                if (body) body.detectCollisions = true;
                if (!bull) return;
                arena.eyeMaterial.color = eyeColor;
                arena.tail.localRotation = tailRest;
                arena.RestBullModel();
                arena.dust.Clear();
                arena.faceEffects.Clear();
            }
        }
    }
}
