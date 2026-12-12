using UnityEngine;
using UnityEngine.Rendering;

namespace BullFighting
{
    sealed class BullDashWind
    {
        readonly LineRenderer[] ribbons = new LineRenderer[4];
        readonly Vector3[] points = new Vector3[36];
        float elapsed;

        public BullDashWind(Transform bull)
        {
            var material = Resources.Load<Material>("BullDashWind");
            var taper = new AnimationCurve(new Keyframe(0f, 0f, 6f, 6f),
                new Keyframe(0.28f, 1f), new Keyframe(1f, 0f, -1.4f, -1.4f));
            var colors = new Gradient();
            colors.SetKeys(new[] {
                new GradientColorKey(new Color(1f, 0.38f, 0.2f), 0f),
                new GradientColorKey(new Color(1f, 0.06f, 0.04f), 0.28f),
                new GradientColorKey(new Color(0.85f, 0.01f, 0.08f), 1f)
            }, new[] {
                new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.95f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });

            for (int i = 0; i < ribbons.Length; i++)
            {
                var line = new GameObject(i < 2 ? "Dash wind" : "Dash streak").AddComponent<LineRenderer>();
                line.transform.SetParent(bull, false);
                line.enabled = false;
                line.useWorldSpace = false;
                line.sharedMaterial = material;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.positionCount = points.Length;
                line.widthCurve = taper;
                line.colorGradient = colors;
                ribbons[i] = line;
            }
        }

        public void Tick(bool dashing, float dt)
        {
            if (!dashing)
            {
                if (ribbons[0].enabled)
                    foreach (var line in ribbons) line.enabled = false;
                elapsed = 0f;
                return;
            }

            elapsed += dt;
            for (int i = 0; i < ribbons.Length; i++)
            {
                // Two opposing arcs wrap the bull. Shorter streaks travel along them toward the tail.
                bool streak = i >= 2;
                int side = i % 2;
                float phase = Mathf.Repeat(elapsed * 3.8f + side * 0.5f, 1f);
                float start = streak ? phase * 0.83f : side * 0.13f;
                float length = streak ? 0.35f : 0.94f;
                for (int j = 0; j < points.Length; j++)
                {
                    float t = start + length * j / (points.Length - 1);
                    float angle = side * Mathf.PI + 4.4f * t - elapsed * 6f + (streak ? 0.26f : 0f);
                    float radius = Mathf.SmoothStep(0.42f, 1f, t * 4f) + (streak ? 0.1f : 0f);
                    points[j] = new Vector3(0.98f * radius * Mathf.Cos(angle),
                        0.09f + 0.73f * radius * Mathf.Sin(angle), 1.72f - 4.1f * t);
                }
                var line = ribbons[i];
                line.widthMultiplier = streak ? 0.055f * Mathf.Sin(phase * Mathf.PI) : 0.105f;
                line.SetPositions(points);
                line.enabled = true;
            }
        }
    }
}
