using UnityEngine;
using UnityEngine.UI;

namespace BullFighting
{
    sealed class EntranceBanners
    {
        static readonly Color Ink = new Color32(43, 24, 29, 255);
        static readonly Color Crimson = new Color32(158, 28, 42, 255);
        static readonly Color Gold = new Color32(208, 157, 76, 255);
        readonly Canvas canvas;
        readonly RawImage sash;
        readonly Text caption;
        readonly RectTransform[] diamonds = new RectTransform[2];
        readonly Font nameFont, startFont;
        Text replay;
        Material rush;

        public EntranceBanners(Camera camera)
        {
            canvas = new GameObject("Entrance titles", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.1f;
            sash = Graphic<RawImage>("Linen", canvas.transform);
            sash.texture = CreateCloth();
            caption = Graphic<Text>("Lettering", sash.transform);
            caption.alignment = TextAnchor.MiddleCenter;
            caption.fontStyle = FontStyle.Bold;
            caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            caption.verticalOverflow = VerticalWrapMode.Overflow;
            caption.supportRichText = false;
            caption.color = Ink;
            for (int i = 0; i < diamonds.Length; i++)
            {
                var diamond = Graphic<Image>("Diamond", sash.transform);
                diamond.color = Crimson;
                diamonds[i] = diamond.rectTransform;
                diamonds[i].localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            nameFont = CreateNameFont(64);
            startFont = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Arial" }, 84);
            Hide();
        }

        static T Graphic<T>(string name, Transform parent) where T : Graphic
        {
            var element = new GameObject(name, typeof(RectTransform)).AddComponent<T>();
            element.transform.SetParent(parent, false);
            element.raycastTarget = false;
            return element;
        }

        public void Hide() => sash.gameObject.SetActive(false);

        public void DrawRush(float travel)
        {
            if (!rush)
            {
                rush = new Material(Resources.Load<Shader>("VictoryRush"));
                var rays = Graphic<RawImage>("Charge", canvas.transform);
                rays.material = rush;
                rays.rectTransform.SetAsFirstSibling();
                rays.rectTransform.anchorMin = Vector2.zero;
                rays.rectTransform.anchorMax = Vector2.one;
                rays.rectTransform.sizeDelta = Vector2.zero;
            }
            rush.SetFloat("_Travel", travel);
        }

        internal static Font CreateNameFont(int size) => Font.CreateDynamicFontFromOSFont(new[]
            {
                "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR",
                "Noto Sans KR", "NanumGothic", "Arial"
            }, size);

        public void DrawName(string bossName, float progress, bool twins)
        {
            string name = string.IsNullOrWhiteSpace(bossName) ? "엘 노바토" : bossName;
            float width = canvas.worldCamera.pixelWidth;
            float height = canvas.worldCamera.pixelHeight;
            // Steepen the sash on narrow screens to keep the right twin and the hoop visible.
            float angle = Mathf.Lerp(76f, twins ? 64f : 51f, Mathf.InverseLerp(1f, 1.78f, width / height));
            float length = Mathf.Min(height * 0.98f, width * 0.8f);
            float radians = angle * Mathf.Deg2Rad;
            float halfSpan = length * (0.5f * Mathf.Cos(radians) + 0.1f * Mathf.Sin(radians));
            var center = new Vector2(Mathf.Min(width * 0.32f, width * 0.48f - halfSpan), 0f);
            Draw(name, nameFont, center, length, length * 0.2f, angle, progress);
        }

        public void DrawVictory(string title, float progress)
        {
            float width = canvas.worldCamera.pixelWidth;
            float height = canvas.worldCamera.pixelHeight;
            float size = Mathf.Min(height * 0.26f, width * 0.24f);
            if (string.IsNullOrWhiteSpace(title)) title = "CLEAR!";
            Draw(title, title == "CLEAR!" ? startFont : nameFont, Vector2.down * (height * 0.28f),
                width * 1.12f, size * Mathf.SmoothStep(1.14f, 1f, progress * 5f), 0f, 0.27f + progress * 0.19f);

            if (progress < 0.75f) return;
            if (!replay)
            {
                var strip = Graphic<Image>("Restart strip", canvas.transform);
                strip.color = Ink;
                replay = Graphic<Text>("Restart", strip.transform);
                replay.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                replay.fontStyle = FontStyle.Bold;
                replay.alignment = TextAnchor.MiddleCenter;
                replay.color = new Color32(255, 224, 155, 255);
                replay.text = "ENTER  /  PLAY AGAIN";
            }
            var bar = (RectTransform)replay.transform.parent;
            bar.sizeDelta = replay.rectTransform.sizeDelta = new Vector2(size * 1.5f, size * 0.22f);
            replay.fontSize = Mathf.RoundToInt(size * 0.105f);
            bar.anchoredPosition = Vector2.down * Mathf.SmoothStep(height * 0.55f, height * 0.28f + size * 0.56f,
                Mathf.InverseLerp(0.75f, 1f, progress));
        }

        public void DrawStart(float progress)
        {
            float width = canvas.worldCamera.pixelWidth;
            float height = Mathf.Min(canvas.worldCamera.pixelHeight * 0.36f, width * 0.27f);
            Draw("START", startFont, Vector2.zero, width * 1.12f, height, 0f, progress);
        }

        void Draw(string text, Font font, Vector2 center, float length, float height, float angle, float progress)
        {
            sash.gameObject.SetActive(true);
            caption.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            caption.text = text;
            caption.fontSize = Mathf.Max(1, Mathf.RoundToInt(height * (angle == 0f ? 0.46f : 0.38f)));
            if (caption.preferredWidth > length * 0.7f)
                caption.fontSize = Mathf.Max(1, Mathf.FloorToInt(caption.fontSize * length * 0.7f / caption.preferredWidth));

            float enter = 1f - Mathf.Clamp01(progress / 0.27f);
            float exit = Mathf.InverseLerp(0.76f, 1f, progress);
            float travel = (exit * exit * exit - enter * enter * enter) * length * (angle == 0f ? 1f : 1.95f);
            var rotation = Quaternion.Euler(0f, 0f, angle);
            sash.rectTransform.localRotation = rotation;
            sash.rectTransform.anchoredPosition = center + (Vector2)(rotation * Vector3.right) * travel;
            sash.rectTransform.sizeDelta = new Vector2(length, height);

            // Roll the fabric under the lettering as a ripple travels along the hem.
            float offset = -0.56f * progress;
            sash.uvRect = new Rect(offset, 0f, 1f, 1f);
            float y = height * Ripple((offset + 0.5f) * 2f * Mathf.PI);
            caption.rectTransform.sizeDelta = sash.rectTransform.sizeDelta;
            caption.rectTransform.anchoredPosition = new Vector2(0f, y);
            for (int i = 0; i < diamonds.Length; i++)
            {
                float x = (i * 2 - 1) * (caption.preferredWidth * 0.5f + height * 0.24f);
                diamonds[i].sizeDelta = Vector2.one * (height * 0.055f);
                diamonds[i].anchoredPosition = new Vector2(x, y);
            }
        }

        static float Ripple(float phase) => 0.028f * Mathf.Sin(phase) + 0.012f * Mathf.Sin(phase * 3f + 0.4f);

        static Texture2D CreateCloth()
        {
            const int width = 768, height = 192;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Entrance linen", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear
            };
            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float phase = x * 2f * Mathf.PI / width;
                float middle = 0.5f + Ripple(phase);
                float light = 0.965f + 0.042f * Mathf.Cos(3f * phase) + 0.019f * Mathf.Sin(8f * phase);
                for (int y = 0; y < height; y++)
                {
                    float edge = 0.39f - Mathf.Abs(y / (float)height - middle);
                    if (edge < 0f)
                    {
                        pixels[y * width + x] = new Color(Ink.r, Ink.g, Ink.b, 0.35f * Mathf.Clamp01(1f + edge * 16f));
                        continue;
                    }
                    Color thread = new Color(1f, 0.988f, 0.954f);
                    if (edge < 0.012f || (edge > 0.054f && edge < 0.065f)) thread = Gold;
                    else if (edge > 0.023f && edge < 0.045f) thread = Crimson;
                    float shade = light - ((x + y) % 2) * 0.012f;
                    pixels[y * width + x] = new Color(thread.r * shade, thread.g * shade, thread.b * shade);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        public void Dispose()
        {
            if (rush) Object.Destroy(rush);
            if (sash) Object.Destroy(sash.texture);
            if (canvas) Object.Destroy(canvas.gameObject);
            if (nameFont) Object.Destroy(nameFont);
            if (startFont) Object.Destroy(startFont);
        }
    }
}
