using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace BullFighting
{
    sealed class BullDashFocus : ScriptableRenderPass, System.IDisposable
    {
        readonly Camera view;
        readonly Transform bull;
        readonly Material effect;
        readonly List<(MeshRenderer part, int count)> opponents = new();
        readonly AudioSource heartbeat;
        float amount;
        bool holding;

        internal float Strength => Mathf.SmoothStep(0f, 1f, amount);

        internal BullDashFocus(Camera camera, Transform model)
        {
            view = camera;
            bull = model;
            heartbeat = model.gameObject.AddComponent<AudioSource>();
            heartbeat.playOnAwake = false;
            heartbeat.clip = CreateHeartbeat();
            heartbeat.volume = 0.55f;
            effect = new Material(Resources.Load<Shader>("BullDashFocus"));
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            RenderPipelineManager.beginCameraRendering += Enqueue;
        }

        internal void Tick(bool active, float dimmingMultiplier = 1f)
        {
            if (active) effect.SetFloat("_Dimming", 0.54f * dimmingMultiplier);
            if (active && !holding) heartbeat.Play();
            holding = active;
            amount = Mathf.MoveTowards(amount, active ? 1f : 0f,
                Time.unscaledDeltaTime / (active ? 0.12f : 0.08f));
        }

        internal void Reset()
        {
            amount = 0f;
            holding = false;
            if (heartbeat) heartbeat.Stop();
        }

        internal void AddOpponent(Transform model)
        {
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true))
                opponents.Add((part, part.GetComponent<MeshFilter>().sharedMesh.subMeshCount));
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || amount <= 0f || !bull) return;
            var center = view.WorldToViewportPoint(bull.position);
            effect.SetVector("_Focus", new Vector4(center.x, center.y, view.aspect, Strength));
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        sealed class HighlightData
        {
            public Material material;
            public List<(MeshRenderer part, int count)> parts;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var source = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(source);
            desc.name = "Dash focus color";
            desc.clearBuffer = false;
            var output = graph.CreateTexture(desc);
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, output, effect, 0),
                passName: "Dash focus");
            // Reuse scene depth so walls and the bull still occlude the opponent.
            using var pass = graph.AddRasterRenderPass<HighlightData>("Dash opponent", out var data);
            data.material = effect;
            data.parts = opponents;
            pass.SetRenderAttachment(output, 0, AccessFlags.ReadWrite);
            pass.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
            pass.SetRenderFunc(static (HighlightData draw, RasterGraphContext context) =>
            {
                foreach (var (part, count) in draw.parts)
                    if (part && part.enabled && part.gameObject.activeInHierarchy)
                        for (int i = 0; i < count; i++)
                            context.cmd.DrawRenderer(part, draw.material, i, 1);
            });
            resources.cameraColor = output;
        }

        static AudioClip CreateHeartbeat()
        {
            const int rate = 44100;
            var samples = new float[rate * 2 / 5];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                samples[i] = Beat(t, 67f) + 0.58f * Beat(t - 0.155f, 82f);
            }
            var clip = AudioClip.Create("Dash heartbeat", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static float Beat(float t, float hz)
        {
            if (t < 0f || t >= 0.22f) return 0f;
            float phase = 2f * Mathf.PI * hz * t * (1f - 1.15f * t);
            float envelope = Mathf.Min(1f, t * 100f) * Mathf.Exp(-24f * t);
            return envelope * (Mathf.Sin(phase) + 0.24f * Mathf.Sin(2f * phase));
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            if (heartbeat)
            {
                Object.Destroy(heartbeat.clip);
                Object.Destroy(heartbeat);
            }
            Object.Destroy(effect);
        }
    }
}
