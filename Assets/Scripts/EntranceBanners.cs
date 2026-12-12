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
            nameFont = Font.CreateDynamicFontFromOSFont(new[]
            {
                "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR",
                "Noto Sans KR", "NanumGothic", "Arial"
            }, 64);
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

        public void DrawName(string bossName, float progress)
        {
            string name = string.IsNullOrWhiteSpace(bossName) ? "EL DIESTRO!" : bossName;
            foreach (char c in name)
            {
                if (c < '가' || c > '힣' || (nameFont && nameFont.HasCharacter(c))) continue;
                name = "EL DIESTRO!";
                break;
            }
            float width = canvas.worldCamera.pixelWidth;
            float height = canvas.worldCamera.pixelHeight;
            float length = Mathf.Min(height * 1.08f, width * 0.71f);
            var center = new Vector2(Mathf.Min(width * 0.23f, width * 0.5f - length * 0.44f), -height * 0.03f);
            Draw(name, nameFont, center, length, length * 0.2f, 45f, progress);
        }

        public void DrawVictory(string title, float progress)
        {
            float width = canvas.worldCamera.pixelWidth;
            float height = canvas.worldCamera.pixelHeight;
            Draw(string.IsNullOrWhiteSpace(title) ? "VICTORY!" : title, nameFont,
                Vector2.up * (height * 0.27f), width * 1.12f, Mathf.Min(height * 0.24f, width * 0.2f),
                0f, Mathf.Clamp01((progress - 0.2f) * 2f) * 0.6f);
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
            if (sash) Object.Destroy(sash.texture);
            if (canvas) Object.Destroy(canvas.gameObject);
            if (nameFont) Object.Destroy(nameFont);
            if (startFont) Object.Destroy(startFont);
        }
    }
}
