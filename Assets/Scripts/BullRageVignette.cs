using UnityEngine;

namespace BullFighting
{
    sealed class BullRageVignette : System.IDisposable
    {
        readonly Texture2D mask;
        float stage;
        float phase;

        public BullRageVignette(int initialStage)
        {
            Reset(initialStage);
            // Build the soft border once. Overlapping edges deepen the corners.
            const int width = 256, height = 144;
            mask = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Rage vignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float side = Edge(Mathf.Min(x, width - 1 - x));
                float end = Edge(Mathf.Min(y, height - 1 - y));
                float alpha = 1f - (1f - side) * (1f - end);
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
            mask.SetPixels32(pixels);
            mask.Apply(false, true);
        }

        static float Edge(int distance)
        {
            float weight = Mathf.Clamp01(1f - distance / 32f);
            return 0.82f * weight * weight;
        }

        public void Reset(int initialStage)
        {
            stage = initialStage;
            phase = 0f;
        }

        public void Tick(int rageStage, float dt)
        {
            // Preserve the beat across stage changes, including rage lost on a hit.
            stage = Mathf.MoveTowards(stage, rageStage, dt * 4f);
            float beatsPerSecond = 0.65f + 0.45f * (stage - 1f);
            phase = Mathf.Repeat(phase + dt * beatsPerSecond, 1f);
        }

        public void Draw(float visibility)
        {
            if (visibility <= 0f || Event.current.type != EventType.Repaint) return;
            float pulse = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            float intensity = Mathf.InverseLerp(1f, 3f, stage);
            float opacity = Mathf.Lerp(0.04f, 0.34f, intensity)
                          + Mathf.Lerp(0.07f, 0.32f, intensity) * pulse * pulse;
            var previous = GUI.color;
            GUI.color = new Color(1f, 0.025f, 0.045f, opacity * visibility);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), mask);
            GUI.color = previous;
        }

        public void Dispose() => Object.Destroy(mask);
    }
}
