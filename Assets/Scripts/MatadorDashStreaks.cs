using UnityEngine;
using UnityEngine.Rendering;

namespace BullFighting
{
    sealed class MatadorDashStreaks
    {
        readonly LineRenderer[] lines = new LineRenderer[3];
        readonly Transform owner;
        Vector3 back, spacing;
        float length, duration, elapsed;

        public MatadorDashStreaks(Transform owner)
        {
            this.owner = owner;
            var material = Resources.Load<Material>("MatadorDashStreak");
            var taper = AnimationCurve.Linear(0f, 0.15f, 1f, 0f);
            taper.AddKey(new Keyframe(0.22f, 1f));
            for (int i = 0; i < lines.Length; i++)
            {
                var line = new GameObject("Dodge streak").AddComponent<LineRenderer>();
                line.transform.SetParent(owner, false);
                line.useWorldSpace = false;
                line.sharedMaterial = material;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.positionCount = 7;
                line.widthCurve = taper;
                line.enabled = false;
                lines[i] = line;
            }
        }

        public void Play(Vector3 step, float hopDuration)
        {
            back = owner.InverseTransformDirection(-step.normalized);
            // Spread the lines sideways when the camera sees the hop nearly end-on.
            var lateral = Vector3.Cross(Vector3.up, back);
            spacing = Vector3.up * 0.56f - lateral * (Mathf.Sign(back.x) * Mathf.Abs(back.z) * 0.2f);
            length = Mathf.Min(2.25f, step.magnitude * 0.5f);
            duration = Mathf.Min(0.24f, hopDuration);
            elapsed = 0f;
        }

        public void Tick(float dt)
        {
            if (duration <= 0f) return;
            elapsed += dt;
            if (elapsed >= duration)
            {
                Stop();
                return;
            }

            float t = elapsed / duration;
            float stretch = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.36f), 2f);
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 1f, t));
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                float scale = i == 0 ? 0.54f : i == 1 ? 1f : 0.78f;
                var start = spacing * (1 - i) + back * (0.23f + fade * length * scale);
                var end = spacing * (1 - i) + back * (0.23f + stretch * length * scale);
                for (int j = 0; j < line.positionCount; j++)
                    line.SetPosition(j, Vector3.Lerp(start, end, j / (line.positionCount - 1f)));
                line.widthMultiplier = (i == 1 ? 0.085f : 0.06f) * (1f - fade);
                line.startColor = new Color(1f, 1f, 1f, 1f - fade);
                line.endColor = new Color(1f, 1f, 1f, 0.45f * (1f - fade));
                line.enabled = true;
            }
        }

        public void Stop()
        {
            duration = 0f;
            foreach (var line in lines) line.enabled = false;
        }
    }
}
