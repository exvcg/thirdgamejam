using UnityEngine;
using UnityEngine.Rendering;

namespace BullFighting
{
    sealed class BullFaceEffects
    {
        readonly Transform head;
        readonly EyeTrail left, right;
        readonly BullChargeWind wind;
        readonly ParticleSystem breath;
        readonly Material beamMaterial;
        internal Material MistMaterial { get; }
        readonly Texture2D mist;
        float nextBreath;
        bool angry;

        public BullFaceEffects(Transform head, Vector3 leftEye, Vector3 rightEye)
        {
            this.head = head;
            var dust = Resources.Load<ParticleSystem>("HoofDust/HoofDustWeak");
            var transparent = dust.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            beamMaterial = new Material(transparent) { name = "Eye beam", mainTexture = Texture2D.whiteTexture };
            left = new EyeTrail(head, leftEye, beamMaterial);
            right = new EyeTrail(head, rightEye, beamMaterial);
            wind = new BullChargeWind(head, head.parent, beamMaterial);

            mist = new Texture2D(32, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float radius = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f;
                mist.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, radius)));
            }
            mist.Apply(true, true);
            MistMaterial = new Material(transparent) { name = "Soft mist", mainTexture = mist };
            breath = new GameObject("Nostril puffs").AddComponent<ParticleSystem>();
            breath.transform.SetParent(head, false);
            breath.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = breath.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 32;
            var shape = breath.shape;
            shape.enabled = false;
            var emission = breath.emission;
            emission.enabled = false;
            var growth = breath.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1f));
            var fade = breath.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.6f, 0.35f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            breath.GetComponent<ParticleSystemRenderer>().sharedMaterial = MistMaterial;
            breath.Play();
        }

        public void Tick(bool redEyes, float windStrength, float dt, bool emitBreath = true)
        {
            wind.Tick(windStrength, dt);
            if (redEyes != angry)
            {
                angry = redEyes;
                if (angry) nextBreath = 0f;
                else left.line.enabled = right.line.enabled = false;
            }
            if (dt <= 0f) return;
            if (angry)
            {
                left.Tick(head, dt);
                right.Tick(head, dt);
            }

            if (!emitBreath) return;
            nextBreath -= dt;
            if (nextBreath > 0f) return;
            nextBreath = angry ? 0.72f : 1.65f;
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                breath.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(side * 0.065f, -0.32f, 0.39f),
                    velocity = new Vector3(side * (0.45f + t * 0.6f), 0.12f + 0.46f * t, 1f + t)
                        * (angry ? 1.25f : 0.85f),
                    startLifetime = 0.35f + t * 0.16f,
                    startSize = (angry ? 0.65f : 0.43f) * (0.6f + t * 0.4f),
                    startColor = Color.white
                }, 1);
            }
        }

        sealed class EyeTrail
        {
            public readonly LineRenderer line;
            readonly Vector3 eye;
            readonly Vector3[] path = new Vector3[12];
            readonly Vector3[] points = new Vector3[12];

            public EyeTrail(Transform head, Vector3 eye, Material material)
            {
                this.eye = eye;
                line = new GameObject("Red eye streak").AddComponent<LineRenderer>();
                line.transform.SetParent(head, false);
                line.useWorldSpace = true;
                line.positionCount = path.Length;
                line.sharedMaterial = material;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.startWidth = 0.075f;
                line.endWidth = 0f;
                line.startColor = new Color(1f, 0.04f, 0.015f);
                line.endColor = new Color(1f, 0f, 0f, 0f);
                line.enabled = false;
            }

            public void Tick(Transform head, float dt)
            {
                path[0] = head.TransformPoint(eye);
                if (!line.enabled)
                {
                    System.Array.Fill(path, path[0]);
                    line.enabled = true;
                }
                // Keep the motion history separate from the outward flare over the shoulders.
                const float trailDuration = 0.19f;
                float follow = dt / (dt + trailDuration / (path.Length - 1));
                var flare = head.right * (Mathf.Sign(eye.x) * 0.52f) + head.up * 0.26f;
                points[0] = path[0];
                for (int i = 1; i < path.Length; i++)
                {
                    path[i] = Vector3.Lerp(path[i], path[i - 1], follow);
                    points[i] = path[i] + flare * Mathf.Clamp01(Vector3.Distance(path[i], path[0]) / 0.75f);
                }
                line.SetPositions(points);
            }
        }

        public void Clear()
        {
            wind.Clear();
            left.line.enabled = right.line.enabled = false;
            breath.Clear();
            nextBreath = 0f;
        }

        public void Dispose()
        {
            Object.Destroy(beamMaterial);
            Object.Destroy(MistMaterial);
            Object.Destroy(mist);
        }
    }
}
