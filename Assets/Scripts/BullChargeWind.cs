using UnityEngine;
using UnityEngine.Rendering;

namespace BullFighting
{
    sealed class BullChargeWind
    {
        readonly LineRenderer[] lines = new LineRenderer[6];
        readonly Vector3[] points = new Vector3[18];
        float strength, elapsed;

        public BullChargeWind(Transform head, Transform chest, Material material)
        {
            var taper = new AnimationCurve(new Keyframe(0f, 0f, 7f, 7f),
                new Keyframe(0.24f, 1f), new Keyframe(1f, 0f, -0.6f, -0.6f));
            for (int i = 0; i < lines.Length; i++)
            {
                var line = new GameObject(i < 2 ? "Brow wind" : "Shoulder wind").AddComponent<LineRenderer>();
                line.transform.SetParent(i < 2 ? head : chest, false);
                line.enabled = false;
                line.useWorldSpace = false;
                line.sharedMaterial = material;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.positionCount = points.Length;
                line.widthCurve = taper;
                line.startColor = new Color(1f, 1f, 1f, 0.9f);
                line.endColor = new Color(0.76f, 0.91f, 1f, 0f);
                lines[i] = line;
            }
        }

        public void Tick(float targetStrength, float dt)
        {
            if (targetStrength == 0f && strength == 0f) return;
            strength = Mathf.MoveTowards(strength, targetStrength, dt * (targetStrength > 0f ? 24f : 12f));
            if (strength == 0f)
            {
                Clear();
                return;
            }

            elapsed += dt;
            for (int i = 0; i < lines.Length; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                bool brow = i < 2, streak = i >= 4;
                float phase = Mathf.Repeat(elapsed * 5f + (side > 0f ? 0.42f : 0f), 1f);
                float pulse = Mathf.Sin(phase * 2f * Mathf.PI);
                var line = lines[i];
                if (streak || !line.enabled) SetCurve(line, side, brow, streak, phase);
                line.widthMultiplier = strength * (streak ? 0.05f * Mathf.Sin(phase * Mathf.PI)
                    : (brow ? 0.065f : 0.085f) * (1f + 0.14f * pulse));
                line.enabled = true;
            }
        }

        // Only the short streaks travel along the curve. The main arcs follow their parent.
        void SetCurve(LineRenderer line, float side, bool brow, bool streak, float phase)
        {
            for (int j = 0; j < points.Length; j++)
            {
                float t = j / (points.Length - 1f);
                if (streak) t = phase * 0.68f + t * 0.32f;
                float spread = 1f - (1f - t) * (1f - t);
                if (brow)
                    points[j] = new Vector3(side * (0.025f + 0.83f * spread),
                        -0.04f + 0.24f * spread, 0.63f - t * (0.55f + 0.9f * t));
                else
                    points[j] = new Vector3(side * (0.45f + 0.58f * spread + (streak ? 0.16f : 0f)),
                        (streak ? 0.08f : 0.37f) + t * 0.18f, 1.24f - t * (1.55f + 1.55f * t));
            }
            line.SetPositions(points);
        }

        public void Clear()
        {
            strength = elapsed = 0f;
            foreach (var line in lines) line.enabled = false;
        }
    }
}
