using UnityEngine;
using UnityEngine.Rendering;

namespace BullFighting
{
    sealed class MatadorZone
    {
        internal const float EntranceRelease = 1.28f, EntranceImpact = 1.84f;
        readonly BullMotor bull;
        readonly Transform arena, orb;
        readonly LineRenderer boundary, pulse;
        readonly Material activeColor, warningColor, bullCoat;
        readonly Color normalCoat;
        readonly ParticleSystem smoke;
        Vector3 origin, target;
        float launchedAt, flightSeconds, radius, expiresAt;

        internal bool Busy => boundary.gameObject.activeSelf;

        internal MatadorZone(Transform arena, BullMotor bull, Material activeColor, Material warningColor,
            Material bullCoat, Material mist)
        {
            this.arena = arena;
            this.bull = bull;
            this.activeColor = activeColor;
            this.warningColor = warningColor;
            this.bullCoat = bullCoat;
            normalCoat = bullCoat.color;
            orb = BullArenaPrototype.Shape("Zone orb", PrimitiveType.Sphere, arena, Vector3.zero,
                Vector3.one * 0.6f, activeColor).transform;
            smoke = CreateSmoke(mist);
            boundary = Ring("Zone boundary");
            pulse = Ring("Zone pulse");
            Clear();
        }

        ParticleSystem CreateSmoke(Material mist)
        {
            var system = new GameObject("Witch smoke").AddComponent<ParticleSystem>();
            system.transform.SetParent(arena, false);
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSpeed = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.04f, 0.44f, 0.46f), new Color(1f, 0.45f, 0.79f, 0.4f));
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.radiusThickness = 1f;
            var emission = system.emission;
            emission.rateOverTime = 65f;
            var drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.y = 0.32f;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.85f;
            noise.scrollSpeed = 0.45f;
            var growth = system.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1f));
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mist;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }

        LineRenderer Ring(string label)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(arena, false);
            line.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            line.alignment = LineAlignment.TransformZ;
            line.useWorldSpace = false;
            line.loop = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.positionCount = 80;
            return line;
        }

        static void SetRadius(LineRenderer line, float size)
        {
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / line.positionCount;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * size);
            }
        }

        internal void PoseEntrance(float before, float time, Vector3 hand, Vector3 landing)
        {
            const float conjure = 0.9f;
            if (time < conjure || before >= EntranceImpact) return;
            landing.y = arena.position.y + 0.035f;
            if (time >= EntranceImpact)
            {
                orb.gameObject.SetActive(false);
                EmitSmoke(landing, 1f);
                return;
            }

            // Follow the hand until release. Only a combat throw creates targeting rings.
            if (before < EntranceRelease) origin = hand + Vector3.up * 0.28f;
            float size = Mathf.SmoothStep(0f, 0.46f, Mathf.InverseLerp(conjure, EntranceRelease, time));
            float t = Mathf.InverseLerp(EntranceRelease, EntranceImpact, time);
            orb.localScale = Vector3.one * size;
            orb.position = Vector3.Lerp(origin, landing, t) + Vector3.up * (5f * t * (1f - t));
            orb.gameObject.SetActive(true);
        }

        internal void EndEntrance()
        {
            orb.localScale = Vector3.one * 0.6f;
            orb.gameObject.SetActive(false);
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        internal void Throw(Vector3 start, Vector2 radii, MatadorTuning settings)
        {
            origin = start;
            launchedAt = Time.fixedTime;
            flightSeconds = settings.zoneFlightSeconds;
            expiresAt = launchedAt + flightSeconds + settings.zoneDuration;
            radius = settings.zoneRadius;

            // Lock in the predicted landing point at release. The bull can still dodge.
            Vector3 lead = bull.Position + bull.Velocity * flightSeconds - arena.position;
            var normalized = Vector2.ClampMagnitude(new Vector2(lead.x / radii.x, lead.z / radii.y), 1f);
            target = arena.position + new Vector3(normalized.x * radii.x, 0.035f, normalized.y * radii.y);
            orb.position = start;
            orb.gameObject.SetActive(true);
            boundary.transform.position = target;
            pulse.transform.position = target + Vector3.up * 0.01f;
            pulse.transform.localScale = Vector3.one;
            boundary.sharedMaterial = pulse.sharedMaterial = warningColor;
            boundary.widthMultiplier = 0.075f;
            pulse.widthMultiplier = 0.05f;
            SetRadius(boundary, radius);
            SetRadius(pulse, radius);
            boundary.gameObject.SetActive(true);
            pulse.gameObject.SetActive(true);
        }

        void EmitSmoke(Vector3 point, float size)
        {
            smoke.transform.position = point + Vector3.up * 0.15f;
            var shape = smoke.shape;
            shape.radius = size * 0.83f;
            var main = smoke.main;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.42f, size * 0.78f);
            smoke.Play();
            smoke.Emit(55);
        }

        internal void Tick()
        {
            if (!Busy) return;
            if (Time.fixedTime >= expiresAt)
            {
                Clear();
                return;
            }

            float age = Time.fixedTime - launchedAt;
            if (age < flightSeconds)
            {
                float t = age / flightSeconds;
                orb.position = Vector3.Lerp(origin, target, t) + Vector3.up * (12f * t * (1f - t));
                pulse.transform.localScale = Vector3.one * (1f - t);
                return;
            }

            if (orb.gameObject.activeSelf)
            {
                orb.gameObject.SetActive(false);
                pulse.gameObject.SetActive(false);
                boundary.sharedMaterial = activeColor;
                EmitSmoke(target, radius);
            }
            Vector3 offset = bull.Position - target;
            offset.y = 0f;
            bool inside = offset.sqrMagnitude <= radius * radius;
            bull.SetZoneLock(inside);
            bullCoat.color = inside
                ? Color.Lerp(new Color(0.55f, 0.01f, 0.01f), Color.red, 0.5f + 0.5f * Mathf.Sin(age * 4f * Mathf.PI))
                : normalCoat;
        }

        internal void Clear()
        {
            orb.gameObject.SetActive(false);
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            boundary.gameObject.SetActive(false);
            pulse.gameObject.SetActive(false);
            bull.SetZoneLock(false);
            bullCoat.color = normalCoat;
        }
    }
}
