using System.Collections.Generic;
using UnityEngine;

namespace BullFighting
{
    sealed class BullHoofDust
    {
        readonly BullMotor motor;
        const float MarkLifetime = 10f;
        const float GrainGravity = 1.5f;
        readonly ParticleSystem weak, medium, strong, prints, grains;
        readonly System.Random scatterRandom = new(42);
        Vector3 lastDashPoint;
        bool scattering;
        readonly Transform[,] feet = new Transform[2, 2];
        readonly LineRenderer[,] grooves = new LineRenderer[2, 2];
        readonly Stack<LineRenderer> freeLines = new();
        readonly Queue<(LineRenderer line, float expires)> fading = new();
        readonly Texture2D soil, hoof;
        readonly Material grooveMaterial, printMaterial, grainMaterial;
        bool scraping;
        float dustDistance;
        Vector3 lastPosition;

        public BullHoofDust(BullMotor motor)
        {
            this.motor = motor;
            weak = Create("Weak");
            medium = Create("Medium");
            strong = Create("Strong");
            grains = Create("Strong");
            grains.name = "Dash sand grains";
            var sheet = grains.textureSheetAnimation;
            sheet.enabled = false;
            var main = grains.main;
            main.gravityModifier = GrainGravity;
            main.maxParticles = 256;
            var renderer = grains.GetComponent<ParticleSystemRenderer>();
            grainMaterial = new Material(renderer.sharedMaterial)
            {
                name = "Sand grains", mainTexture = Texture2D.whiteTexture
            };
            renderer.sharedMaterial = grainMaterial;
            soil = MakeSoilTexture();
            grooveMaterial = new Material(medium.GetComponent<ParticleSystemRenderer>().sharedMaterial)
            {
                name = "Scraped sand", mainTexture = soil
            };
            hoof = MakeHoofTexture();
            printMaterial = new Material(grooveMaterial) { name = "Hoof print", mainTexture = hoof };
            prints = CreatePrints();
        }

        static Texture2D MakeHoofTexture()
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, true)
            {
                name = "Square hoof", wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float edge = Mathf.Max(Mathf.Abs(x - 31.5f), Mathf.Abs(y - 31.5f));
                float alpha = 0.5f * Mathf.InverseLerp(26f, 23f, edge);
                texture.SetPixel(x, y, new Color(0.32f, 0.17f, 0.07f, alpha));
            }
            texture.Apply(true, true);
            return texture;
        }

        ParticleSystem CreatePrints()
        {
            var system = new GameObject("Hoof prints").AddComponent<ParticleSystem>();
            system.transform.SetParent(motor.transform.parent, false);
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startLifetime = MarkLifetime;
            main.startSpeed = 0f;
            main.maxParticles = 256; // Up to 9 diagonal pairs per second.
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.9f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = printMaterial;
            system.Play();
            return system;
        }

        static Texture2D MakeSoilTexture()
        {
            // One repeating metre across the length, with a shadowed cut and uneven banks.
            var texture = new Texture2D(128, 32, TextureFormat.RGBA32, true)
            {
                name = "Hoof furrow", wrapModeV = TextureWrapMode.Clamp
            };
            var random = new System.Random(73);
            for (int x = 0; x < texture.width; x++)
            {
                float phase = x * 2f * Mathf.PI / texture.width;
                float offset = 0.04f * Mathf.Sin(phase * 3f) + 0.025f * Mathf.Sin(phase * 11f);
                for (int y = 0; y < texture.height; y++)
                {
                    float grain = (float)random.NextDouble();
                    float edge = Mathf.Abs((y + 0.5f) / 16f - 1f + offset) + grain * 0.12f;
                    var color = edge < 0.53f ? new Color(0.32f, 0.17f, 0.07f)
                        : edge < 0.69f ? new Color(0.51f, 0.29f, 0.12f) : new Color(0.98f, 0.71f, 0.39f);
                    color *= 0.78f + grain * 0.3f;
                    color.a = 0.62f * Mathf.InverseLerp(1f, 0.76f, edge);
                    texture.SetPixel(x, y, color);
                }
            }
            texture.Apply(true, true);
            return texture;
        }

        ParticleSystem Create(string strength)
        {
            var prefab = Resources.Load<ParticleSystem>("HoofDust/HoofDust" + strength);
            var system = Object.Instantiate(prefab, motor.transform);
            // Reuse one world-space emitter per strength. Footfalls trigger the prefab's burst manually.
            var emission = system.emission;
            emission.enabled = false;
            var main = system.main;
            main.loop = true;
            system.Play();
            return system;
        }

        public void RegisterFoot(Transform foot, int side, int leg)
        {
            int pair = side == leg ? 0 : 1, index = side < 0 ? 0 : 1;
            feet[pair, index] = foot;
        }

        LineRenderer GetLine()
        {
            if (freeLines.Count > 0) return freeLines.Pop();
            var line = new GameObject("Hoof furrow").AddComponent<LineRenderer>();
            line.transform.SetParent(motor.transform.parent, false);
            line.transform.forward = Vector3.up;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Tile;
            line.sharedMaterial = grooveMaterial;
            line.positionCount = 0;
            return line;
        }

        void ReleaseLine(LineRenderer line)
        {
            line.positionCount = 0;
            freeLines.Push(line);
        }

        void TickGrooves(bool sliding)
        {
            // Completed skids retain their own lifetime even if another wall is hit.
            if (scraping && !sliding)
            {
                foreach (var line in grooves) fading.Enqueue((line, Time.time + MarkLifetime));
                scraping = false;
            }
            while (fading.Count > 0 && fading.Peek().expires <= Time.time)
                ReleaseLine(fading.Dequeue().line);
            foreach (var (line, expires) in fading)
            {
                float remaining = expires - Time.time;
                if (remaining > 1f) break;
                line.startColor = line.endColor = new Color(1f, 1f, 1f, remaining);
            }
            if (!sliding) return;

            Vector3 current = motor.transform.position;
            if (!scraping)
            {
                for (int pair = 0; pair < 2; pair++)
                for (int side = 0; side < 2; side++)
                {
                    var line = grooves[pair, side] = GetLine();
                    line.startColor = line.endColor = Color.white;
                    line.widthMultiplier = pair != side ? 0.39f : 0.34f;
                }
                lastPosition = current;
                dustDistance = 0f;
                scraping = true;
            }
            Vector3 travel = current - lastPosition;
            lastPosition = current;
            dustDistance += travel.magnitude;
            bool scatter = dustDistance >= 0.38f;
            if (scatter) dustDistance %= 0.38f;
            for (int pair = 0; pair < 2; pair++)
            for (int side = 0; side < 2; side++)
            {
                var point = feet[pair, side].TransformPoint(Vector3.down * 0.5f);
                // The sand cylinder's top is 2 cm below the arena origin.
                point.y = motor.Track.Center.y - 0.012f;
                var line = grooves[pair, side];
                int n = line.positionCount;
                if (n == 0 || (point - line.GetPosition(n - 1)).sqrMagnitude >= 0.08f * 0.08f)
                {
                    line.positionCount = n + 1;
                    line.SetPosition(n, point);
                }
                if (!scatter) continue;
                var outward = motor.transform.right * (side == 0 ? -1f : 1f);
                medium.transform.SetPositionAndRotation(point, Quaternion.LookRotation(outward + travel.normalized * 0.65f));
                medium.Emit(2);
            }
        }

        public void TickDash(bool active, Transform runner)
        {
            if (!active)
            {
                scattering = false;
                return;
            }

            var forward = motor.DashStep ? motor.DashDirection : runner.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            var point = runner.position - forward * 0.65f;
            point.y = motor.Track.Center.y + 0.06f;
            if (!scattering)
            {
                scattering = true;
                lastDashPoint = point;
                ScatterSand(point, forward, right, true);
                return;
            }

            // Sample by distance so the plume stays continuous across physics steps.
            const float spacing = 0.32f;
            var travel = point - lastDashPoint;
            float distance = travel.magnitude;
            var step = travel.normalized * spacing;
            for (; distance >= spacing; distance -= spacing)
            {
                lastDashPoint += step;
                ScatterSand(lastDashPoint, forward, right, false);
            }
        }

        public void Burst(Vector3 point, Vector3 forward)
        {
            point.y = motor.Track.Center.y + 0.06f;
            ScatterSand(point, forward, Vector3.Cross(Vector3.up, forward), true);
        }

        public void Sparks(Vector3 point)
        {
            // Use the existing world-space particles so skipping the entrance clears the flash too.
            for (int i = 0; i < 18; i++)
            {
                float angle = i * 2.4f;
                var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), -0.6f);
                grains.Emit(new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = radial * (2f + i % 5),
                    startSize = i < 5 ? 0.18f : 0.055f,
                    startLifetime = i < 5 ? 0.09f : 0.19f,
                    rotation = angle * Mathf.Rad2Deg,
                    startColor = i < 5 ? new Color(1f, 0.96f, 0.68f) : new Color(1f, 0.55f, 0.08f)
                }, 1);
            }
        }

        void ScatterSand(Vector3 point, Vector3 forward, Vector3 right, bool launch)
        {
            float Sample() => (float)scatterRandom.NextDouble();
            float gravity = Mathf.Max(0.01f, -Physics.gravity.y * GrainGravity);
            for (int side = -1; side <= 1; side += 2)
            {
                var outward = right * side;
                var origin = point + outward * 0.26f;
                for (int i = 0; i < (launch ? 5 : 1); i++)
                {
                    strong.Emit(new ParticleSystem.EmitParams
                    {
                        position = origin,
                        velocity = outward * (1f + Sample() * 1.8f) - forward * (1f + Sample() * 2f)
                            + Vector3.up * (0.65f + Sample() * 0.95f),
                        startSize = (launch ? 1.55f : 1.1f) * (0.8f + Sample() * 0.4f),
                        startLifetime = 0.48f + Sample() * 0.24f,
                        startColor = new Color(1f, 1f, 1f, 0.78f)
                    }, 1);
                }
                for (int i = 0; i < (launch ? 12 : 4); i++)
                {
                    float lift = 1.4f + Sample() * 2.3f;
                    grains.Emit(new ParticleSystem.EmitParams
                    {
                        position = origin,
                        velocity = outward * (1.2f + Sample() * 3f) - forward * (2f + Sample() * 3f)
                            + Vector3.up * lift,
                        startLifetime = Mathf.Min(0.6f, 2f * lift / gravity),
                        startSize = 0.035f + Sample() * 0.06f,
                        rotation = Sample() * 180f,
                        startColor = Color.Lerp(new Color32(163, 82, 28, 255), new Color32(255, 218, 143, 255), Sample())
                    }, 1);
                }
            }
        }

        public void Tick(float dt, int landedPair, bool airborne)
        {
            bool sliding = motor.Recoiling || motor.Drift > 0.35f;
            TickGrooves(sliding && !airborne);
            if (dt > 0f) TickDash((motor.Dashing || motor.DashStep) && !airborne && !motor.Recoiling, motor.transform);
            if (airborne || sliding) return;
            float speed = motor.Speed;
            if (dt <= 0f || speed < 0.35f || landedPair < 0) return;

            float ratio = speed / Mathf.Max(0.1f, motor.MaxSpeed);
            var system = motor.Dashing || ratio >= 0.8f ? strong : ratio >= 0.3f ? medium : weak;
            int count = Mathf.RoundToInt(system.emission.GetBurst(0).count.constantMax);
            for (int i = 0; i < 2; i++)
            {
                var foot = feet[landedPair, i];
                var position = foot.TransformPoint(new Vector3(0f, -0.5f, 0f));
                var point = position;
                point.y = motor.Track.Center.y - 0.012f;
                prints.Emit(new ParticleSystem.EmitParams
                {
                    position = point,
                    rotation = foot.eulerAngles.y,
                    startSize = landedPair != i ? 0.42f : 0.37f
                }, 1);
                var outward = motor.transform.right * (i == 0 ? -1f : 1f);
                var direction = outward - motor.Velocity.normalized * 0.75f;
                system.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
                system.Emit(count);
            }
        }

        public void Stamp(int pair) => EmitStep(medium, pair, motor.transform.forward);

        void EmitStep(ParticleSystem system, int pair, Vector3 forward)
        {
            int count = Mathf.RoundToInt(system.emission.GetBurst(0).count.constantMax);
            for (int i = 0; i < 2; i++)
            {
                var foot = feet[pair, i];
                var position = foot.TransformPoint(new Vector3(0f, -0.5f, 0f));
                var outward = motor.transform.right * (i == 0 ? -1f : 1f);
                var direction = outward - forward * 0.75f;
                system.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
                system.Emit(count);
            }
        }

        public void Clear()
        {
            if (scraping) foreach (var line in grooves) ReleaseLine(line);
            scraping = false;
            while (fading.Count > 0) ReleaseLine(fading.Dequeue().line);
            prints.Clear();
            weak.Clear();
            medium.Clear();
            strong.Clear();
            grains.Clear();
            scattering = false;
        }

        public void Dispose()
        {
            if (scraping) foreach (var line in grooves) if (line) Object.Destroy(line.gameObject);
            foreach (var (line, _) in fading) if (line) Object.Destroy(line.gameObject);
            foreach (var line in freeLines) if (line) Object.Destroy(line.gameObject);
            if (prints) Object.Destroy(prints.gameObject);
            Object.Destroy(printMaterial);
            Object.Destroy(grainMaterial);
            Object.Destroy(hoof);
            Object.Destroy(grooveMaterial);
            Object.Destroy(soil);
        }
    }
}
