using UnityEngine;

namespace BullFighting
{
    public sealed partial class MatadorEnemy
    {
        internal const float GiantLanding = 1.22f, HunterFlash = 1.83f;

        static float Rise(float start, float end, float time) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        static float Arc(float t) => 4f * t * (1f - t);

        // The entrance clock controls only visuals. The rigidbody stays at the gate
        // and BeginFight starts the real pattern clocks after START or a skip.
        internal void PoseEntrance(float before, float time, ArenaAudio sound, BullHoofDust dust)
        {
            bool Crossed(float beat) => before < beat && time >= beat;
            void Cue(float beat, ArenaCue cue, float volume, float pitch)
            {
                if (Crossed(beat)) sound.Play(cue, volume, pitch);
            }

            switch (Kind)
            {
                case Variant.Basic:
                    float flourish = twinSide > 0 ? 1.54f : 1.04f;
                    EnterWithCape(time, flourish);
                    Cue(flourish, ArenaCue.Cape, 0.85f, twinSide > 0 ? 1.2f : 1f);
                    break;
                case Variant.Ninja:
                    EnterNinja(time);
                    Cue(0.95f, ArenaCue.Cape, 0.6f, 1.6f);
                    if (Crossed(1.25f))
                    {
                        ninja.HideStar();
                        dust.Burst(transform.position + Vector3.left * 0.94f, Vector3.back);
                        sound.Play(ArenaCue.Dash, 0.7f, 1.4f);
                    }
                    break;
                case Variant.Shotgun:
                    EnterHunter(time);
                    Cue(1.14f, ArenaCue.Fence, 0.42f, 1.4f);
                    if (Crossed(HunterFlash))
                    {
                        dust.Sparks(model.Root.TransformPoint(0.18f, 0.04f, -1.16f));
                        sound.Play(ArenaCue.DashBoom, 1f, 1.12f);
                    }
                    break;
                case Variant.Witch:
                    EnterWitch(before, time);
                    Cue(MatadorZone.EntranceRelease, ArenaCue.Cape, 0.55f, 1.4f);
                    Cue(MatadorZone.EntranceImpact, ArenaCue.Dash, 0.58f, 0.78f);
                    break;
                case Variant.Troupe:
                    troupe.PoseEntrance(time);
                    for (int row = 0; row < 3; row++)
                        Cue(MatadorTroupe.EntranceLanding(row), ArenaCue.Hoof, 0.6f, 1.05f + row * 0.23f);
                    Cue(1.7f, ArenaCue.Cape, 0.6f, 1.24f);
                    break;
                case Variant.Giant:
                    EnterGiant(time);
                    if (Crossed(GiantLanding))
                    {
                        dust.Burst(transform.position, Vector3.back);
                        sound.Play(ArenaCue.DashBoom, 1f, 0.72f);
                    }
                    Cue(1.64f, ArenaCue.Cape, 1f, 0.75f);
                    break;
                case Variant.Large:
                    EnterLarge(time);
                    for (int step = 0; step < 3; step++)
                        Cue(0.72f + 0.25f * step, ArenaCue.Hoof, 0.45f, 1.13f);
                    Cue(1.23f, ArenaCue.Dash, 0.68f, 0.9f);
                    Cue(2.04f, ArenaCue.Fall, 0.6f, 1f);
                    break;
            }
        }

        void EnterWithCape(float time, float flourish)
        {
            float leap = Mathf.InverseLerp(0.48f, 1.02f, time - (twinSide > 0 ? 0.14f : 0f));
            float lift = Arc(leap);
            float side = twinSide > 0 ? 1f : -1f;
            float open = Rise(flourish, flourish + 0.29f, time);
            float phase = (time - flourish) * 7.6f;
            float flick = open * Mathf.Sin(phase);
            // Start close together in the doorway, then peel apart and answer each other.
            var p = new Vector3(twinSide * (-0.46f * (1f - Rise(0.34f, 0.75f, leap)) + 0.10f * lift),
                0.68f * lift - 0.09f * Arc(Mathf.InverseLerp(flourish - 0.05f, flourish + 0.16f, time)),
                3.4f * (1f - leap));
            model.Root.SetLocalPositionAndRotation(p, Quaternion.Euler(-14f * lift,
                side * (26f * lift + 15f * flick), side * (-12f * lift + 5f * flick)));
            float arm = 28f + 55f * lift + 88f * open + 15f * flick;
            float free = 35f + 60f * lift + 27f * open;
            model.EntrancePose(side * lift, side < 0 ? arm : free, side > 0 ? arm : free);
            model.UnfurlCape(side > 0, open, phase);
        }

        void EnterNinja(float time)
        {
            float run = Mathf.InverseLerp(0.48f, 0.9f, time);
            float swap = Mathf.InverseLerp(1.25f, 1.85f, time);
            float lift = Arc(swap);
            var p = new Vector3(-0.94f * Rise(0.6f, 0.9f, time) + 1.38f * swap,
                0.28f * Arc(run) + 1.15f * lift, 3.4f * (1f - run));
            model.Root.SetLocalPositionAndRotation(p, Quaternion.Euler(-27f * Arc(run),
                360f * Mathf.SmoothStep(0f, 1f, swap), -27f * lift));
            var hand = model.EntrancePose(Arc(run) - lift, 82f + 46f * lift, 35f + 90f * lift);
            if (time >= 0.83f && time < 1.25f)
            {
                float t = Mathf.InverseLerp(0.95f, 1.25f, time);
                ninja.ShowStar(hand + new Vector3(-0.08f + 1.9f * t, 0.1f + 0.72f * t, -0.21f - 5f * t),
                    Quaternion.Euler(62f, 0f, 0f) * Quaternion.Euler(0f, 1080f * t, 0f));
            }
            if (time < 1.25f) return;
            ninja.LeaveStraw(transform.position + Vector3.left * 0.94f);
            if (swap >= 1f) ninja.Sway(ArenaEntrance.BullTime - time);
        }

        void EnterHunter(float time)
        {
            float step = Mathf.InverseLerp(0.49f, 1.08f, time);
            float aim = Rise(0.88f, 1.25f, time);
            float kick = Rise(HunterFlash, HunterFlash + 0.08f, time) - Rise(HunterFlash + 0.08f, 2.23f, time);
            float stride = Mathf.Sin(2f * Mathf.PI * step);
            var p = new Vector3(0f, 0.13f * Mathf.Abs(stride), 3.4f * (1f - step) / BodyScale + 0.18f * kick);
            model.Root.SetLocalPositionAndRotation(p, Quaternion.Euler(13f * kick, 32f * (1f - aim), 4f * stride));
            model.EntrancePose(stride, 27f + aim * 30f + kick * 60f, 0f);
        }

        void EnterWitch(float before, float time)
        {
            float glide = Rise(0.45f, 1.1f, time);
            float cast = Rise(1.31f, 1.58f, time);
            float hover = (0.31f + 0.08f * Mathf.Sin(6f * time)) * glide;
            model.Root.SetLocalPositionAndRotation(new Vector3(0f, hover, 3.4f * (1f - glide)),
                Quaternion.Euler(-9f * cast, 21f * Arc(glide) - 10f * cast, 6f * Mathf.Sin(5f * time)));
            var hand = model.EntrancePose(0.3f * glide, 32f + 78f * glide - 50f * cast, 26f + 52f * glide);
            zone.PoseEntrance(before, time, hand, transform.position + new Vector3(-1f, 0f, -0.46f));
        }

        void EnterGiant(float time)
        {
            // Vault over the lintel. Landing compresses the stance before the cape opens.
            float leap = Mathf.InverseLerp(0.35f, GiantLanding, time);
            float brace = 0.48f * Arc(Mathf.InverseLerp(0f, 0.35f, time))
                + Arc(Mathf.InverseLerp(GiantLanding, 1.66f, time));
            float open = Rise(1.64f, 1.98f, time);
            float phase = (time - 1.64f) * 6f;
            float lift = 3.27f * (1f - leap) + 2.3f * Arc(leap);
            var p = new Vector3(0f, lift / BodyScale - 0.09f * brace, 2.5f * (1f - leap) / BodyScale);
            model.Root.SetLocalPositionAndRotation(p, Quaternion.Euler(-20f * brace, 15f * Arc(leap) - 10f * open, 0f));
            float reach = 60f + 73f * Arc(leap) - 40f * brace;
            model.EntrancePose(Arc(leap), reach + open * (60f + 12f * Mathf.Sin(phase)), reach);
            if (brace > 0f) model.Brace(brace);
            model.UnfurlCape(false, open, phase);
        }

        void EnterLarge(float time)
        {
            float steps = 3f * Mathf.InverseLerp(0.47f, 1.22f, time);
            float stride = Mathf.Sin(steps * Mathf.PI);
            float vault = Mathf.InverseLerp(1.22f, 2.04f, time);
            float lift = Arc(vault);
            float land = Arc(Mathf.InverseLerp(2.04f, 2.24f, time));
            var p = new Vector3(-0.8f * Rise(0.65f, 1.22f, time) + 1.16f * vault,
                0.14f * Mathf.Abs(stride) + 1.43f * lift - 0.08f * land, 3.4f * (1f - steps / 3f) / BodyScale);
            model.Root.SetLocalPositionAndRotation(p, Quaternion.Euler(-360f * Mathf.SmoothStep(0f, 1f, vault),
                0f, 7f * stride - 12f * lift));
            model.EntrancePose(stride + lift, 60f + 64f * lift, 60f + 64f * lift);
        }

        internal void EndEntrance()
        {
            if (IsTroupe) troupe.EndEntrance();
            if (IsNinja) ninja.EndPattern();
            if (Kind == Variant.Witch) zone.EndEntrance();
            model.Cape.SetActive(false);
            model.Cape.transform.localScale = Vector3.one;
            model.Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.Pose(0f, 0f);
        }
    }
}
