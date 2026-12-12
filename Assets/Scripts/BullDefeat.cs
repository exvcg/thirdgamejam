using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BullFighting
{
    // Physics stays at the point of contact. Only the two visual rigs move to the close-up.
    sealed class BullDefeat : System.IDisposable
    {
        const float Strike = 0.64f, Reveal = 1.1f, ColorRestored = 1.37f, Land = 1.87f, Title = 2.14f;
        readonly Vector3 center;
        readonly Camera camera;
        readonly Transform bull, head;
        readonly List<Transform> legs;
        readonly MatadorModel matador;
        readonly int originalMask;
        readonly Material ink, screen;
        readonly CommandBuffer projection = new CommandBuffer { name = "Shadow play" };
        readonly List<MeshFilter> casters = new();
        readonly RenderTexture shadowMap;
        readonly Transform blade;
        readonly Canvas overlay;
        readonly RawImage curtain;
        readonly Image strip;
        readonly Text title, prompt;
        readonly AudioSource sound;
        readonly AudioClip hoof = Resources.Load<AudioClip>("EntranceAudio/Hoof");
        readonly AudioClip cloth = Resources.Load<AudioClip>("EntranceAudio/Cloth");
        readonly Font font = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Arial" }, 96);
        float time;

        public BullDefeat(Vector3 center, Camera camera, Transform bull, Transform head,
            List<Transform> legs, MatadorModel matador)
        {
            this.center = center;
            this.camera = camera;
            this.bull = bull;
            this.head = head;
            this.legs = legs;
            this.matador = matador;
            originalMask = camera.cullingMask;
            sound = bull.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            overlay = new GameObject("Defeat titles", typeof(Canvas)).GetComponent<Canvas>();
            overlay.gameObject.layer = LayerMask.NameToLayer("UI");
            overlay.renderMode = RenderMode.ScreenSpaceCamera;
            overlay.worldCamera = camera;
            overlay.planeDistance = camera.nearClipPlane + 0.1f;
            curtain = AddGraphic<RawImage>("Shadow screen");
            screen = new Material(Resources.Load<Shader>("DefeatShadow"));
            shadowMap = new RenderTexture(1024, 576, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Actor shadows", useMipMap = true, autoGenerateMips = false,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            shadowMap.Create();
            curtain.texture = shadowMap;
            curtain.material = screen;
            curtain.rectTransform.anchorMin = Vector2.zero;
            curtain.rectTransform.anchorMax = Vector2.one;
            curtain.rectTransform.sizeDelta = Vector2.zero;
            title = AddGraphic<Text>("Game over");
            title.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title.text = "GAME OVER";
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(1f, 0.87f, 0.55f, 0.95f);
            shadow.effectDistance = new Vector2(0f, -2f);
            strip = AddGraphic<Image>("Restart strip");
            prompt = AddGraphic<Text>("Restart");
            prompt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            prompt.text = "Press R to restart";
            foreach (var label in new[] { title, prompt })
            {
                label.fontStyle = FontStyle.Bold;
                label.alignment = TextAnchor.MiddleCenter;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
            }

            // The camera sees only the curtain. The rigs cast into a separate mask.
            camera.cullingMask = 1 << overlay.gameObject.layer;
            ink = new Material(Graphic.defaultGraphicMaterial) { color = Color.black };
            matador.Cape.SetActive(false);
            blade = BullArenaPrototype.Shape("Finale", PrimitiveType.Cube, matador.Root,
                Vector3.zero, Vector3.one, ink).transform;
            BullArenaPrototype.Shape("Hilt", PrimitiveType.Cube, blade,
                new Vector3(0f, 0.42f, 0f), new Vector3(5.5f, 0.043f, 1.2f), ink);
            casters.AddRange(bull.GetComponentsInChildren<MeshFilter>());
            casters.AddRange(matador.Root.GetComponentsInChildren<MeshFilter>());
        }

        T AddGraphic<T>(string name) where T : Graphic
        {
            var part = new GameObject(name, typeof(RectTransform)).AddComponent<T>();
            part.transform.SetParent(overlay.transform, false);
            part.gameObject.layer = overlay.gameObject.layer;
            part.raycastTarget = false;
            return part;
        }

        void ProjectShadows()
        {
            projection.Clear();
            projection.SetRenderTarget(shadowMap);
            projection.ClearRenderTarget(false, true, Color.white);
            projection.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
            foreach (var caster in casters)
            {
                if (!caster.gameObject.activeInHierarchy) continue;
                var mesh = caster.sharedMesh;
                for (int i = 0; i < mesh.subMeshCount; i++)
                    projection.DrawMesh(mesh, caster.transform.localToWorldMatrix, ink, i);
            }
            projection.GenerateMips(shadowMap);
            Graphics.ExecuteCommandBuffer(projection);
            screen.SetFloat("_Beat", Ease(0.56f, Strike) - Ease(Strike, 0.89f));
        }

        float Ease(float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, time));

        public bool Tick(float dt)
        {
            float before = time;
            time += Mathf.Min(dt, 0.06f);
            if (before < Reveal && time >= Reveal)
            {
                camera.cullingMask = originalMask;
                blade.gameObject.SetActive(false);
            }
            if (before < Strike && time >= Strike) Play(hoof, 0.68f);
            if (before < Land && time >= Land) Play(hoof, 0.48f);
            if (before < 1.98f && time >= 1.98f) Play(cloth, 1f);

            float thrust = Ease(0.46f, Strike);
            float recoil = Ease(Strike, 0.74f) - Ease(0.8f, 1.16f);
            float fall = Ease(1.29f, Land);
            float settle = Ease(Land, 1.96f) - Ease(1.96f, 2.09f);
            float widen = Ease(0.98f, 2.13f);
            PoseBull(recoil, fall, settle);
            PoseMatador(thrust);

            float shake = (thrust - Ease(Strike, 0.85f)) * 0.055f + settle * 0.025f;
            var focus = center + new Vector3(-0.46f + 0.51f * widen,
                1.03f + 0.19f * widen + shake * Mathf.Sin(86f * time), 0f);
            var angle = Quaternion.Euler(6f + 15f * widen, 0f, 0f);
            camera.orthographicSize = Mathf.Max(1.45f + 0.4f * widen,
                (3.17f + 0.45f * widen) / camera.aspect);
            camera.transform.SetPositionAndRotation(focus - angle * Vector3.forward * 4.5f, angle);
            // Keep the projection in sync with the live poses throughout the dissolve.
            if (time < ColorRestored) ProjectShadows();
            UpdateOverlay();
            return time >= Title;
        }

        void Play(AudioClip clip, float pitch)
        {
            if (!clip) return;
            sound.pitch = pitch;
            sound.PlayOneShot(clip);
        }

        void PoseBull(float recoil, float fall, float settle)
        {
            float advance = Ease(0f, Strike);
            float kneel = Ease(1.04f, 1.48f);
            float pitch = 5f + 11f * kneel - 12f * fall - 6f * recoil;
            var position = new Vector3(-1.49f + 0.2f * advance - 0.21f * recoil + 0.23f * fall,
                0.77f - 0.15f * kneel + 0.09f * recoil - 0.09f * settle, 0.1f);
            bull.SetPositionAndRotation(center + position, Quaternion.Euler(pitch, 107f, -91f * fall - 5f * settle));
            head.localRotation = Quaternion.Euler(-3f + 37f * kneel - 11f * recoil, 32f - 14f * kneel, 0f);
            for (int i = 0; i < legs.Count; i++)
            {
                bool front = i % 2 == 1;
                float stride = (i == 0 || i == 3 ? -1f : 1f) * (1f - fall);
                float bend = front ? kneel : fall;
                var foot = legs[i].localPosition;
                foot.y = -0.43f + 0.14f * bend;
                foot.z = (front ? 0.65f : -0.65f) + stride * 0.13f;
                legs[i].SetLocalPositionAndRotation(foot,
                    Quaternion.Euler(-stride * 24f + (front ? 61f : -34f) * bend, 0f, 0f));
            }
        }

        void PoseMatador(float thrust)
        {
            float recover = Ease(0.94f, 1.68f);
            float lean = thrust - recover;
            matador.Root.SetPositionAndRotation(center + new Vector3(1.43f - 0.27f * lean - 0.39f * recover,
                0.89f - 0.055f * lean, -0.54f + 0.47f * recover),
                Quaternion.Euler(0f, 32f - 39f * recover, 5f + 15f * lean - 5f * recover));
            if (time >= Reveal)
            {
                float raise = Ease(1.65f, 2.23f);
                matador.Cape.SetActive(true);
                matador.Cape.transform.localScale = Vector3.one * Ease(1.54f, 1.96f);
                matador.WaveCape(time - 1.65f, raise);
                return;
            }
            var hand = matador.StrikePose(Ease(0f, 0.44f), lean);
            var chest = bull.TransformPoint(0.6f, 0.02f, 0.53f);
            var tip = Vector3.Lerp(hand + new Vector3(-1.08f, 0.68f + 0.39f * Ease(0f, 0.45f), 0f),
                chest, thrust - Ease(0.91f, 1.23f));
            blade.SetPositionAndRotation((hand + tip) * 0.5f, Quaternion.FromToRotation(Vector3.up, hand - tip));
            blade.localScale = new Vector3(0.042f, Vector3.Distance(hand, tip), 0.042f);
        }

        void UpdateOverlay()
        {
            float w = camera.pixelWidth, h = camera.pixelHeight;
            curtain.color = new Color(1f, 1f, 1f, 1f - Ease(Reveal, ColorRestored));
            if (time >= ColorRestored && curtain.enabled) curtain.enabled = false;
            float scale = Mathf.Min(h, w * 0.95f);
            float fade = Ease(Title, Title + 0.32f);
            title.fontSize = Mathf.RoundToInt(scale * 0.103f);
            title.color = new Color(0.25f, 0.035f, 0.045f, fade);
            title.rectTransform.anchoredPosition = Vector2.up * (h * (0.39f - 0.025f * fade));
            strip.color = new Color(0.11f, 0.025f, 0.02f, 0.92f * fade);
            strip.rectTransform.sizeDelta = new Vector2(w, h * 0.1f);
            strip.rectTransform.anchoredPosition = Vector2.down * (h * 0.45f);
            prompt.fontSize = Mathf.RoundToInt(scale * 0.03f);
            prompt.color = new Color(1f, 0.86f, 0.58f, fade);
            prompt.rectTransform.anchoredPosition = strip.rectTransform.anchoredPosition;
        }

        public void Dispose()
        {
            if (camera) camera.cullingMask = originalMask;
            if (bull) bull.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (head) head.localRotation = Quaternion.identity;
            if (matador.Root)
            {
                matador.Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                matador.Cape.SetActive(false);
                matador.Cape.transform.localScale = Vector3.one;
                matador.Pose(0f, 0f);
            }
            if (blade) Object.Destroy(blade.gameObject);
            if (sound) Object.Destroy(sound);
            if (font) Object.Destroy(font);
            if (overlay) Object.Destroy(overlay.gameObject);
            projection.Release();
            shadowMap.Release();
            Object.Destroy(shadowMap);
            Object.Destroy(screen);
            Object.Destroy(ink);
        }
    }
}
