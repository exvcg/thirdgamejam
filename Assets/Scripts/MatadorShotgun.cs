using UnityEngine;

namespace BullFighting
{
    sealed class MatadorShotgun
    {
        const float KickSeconds = 0.09f;
        const float RecoverSeconds = 0.23f;
        const float TraceSeconds = 0.16f;
        readonly GameObject weapon;
        readonly Transform grip;
        Transform shooter;
        readonly LineRenderer[] rays = new LineRenderer[11];
        Quaternion aimRotation;
        float firedAt;
        public bool Firing { get; private set; }

        public MatadorShotgun(Transform parent, Material dark, Material amber)
        {
            weapon = new GameObject("Shotgun");
            weapon.transform.SetParent(parent, false);
            // Move only the shooter and grip. The spread stays at the firing origin.
            grip = new GameObject("Grip").transform;
            grip.SetParent(weapon.transform, false);
            BullArenaPrototype.Shape("Stock", PrimitiveType.Cube, grip,
                new Vector3(0.18f, 0f, -0.32f), new Vector3(0.23f, 0.2f, 0.52f), amber);
            for (int i = 0; i < 2; i++)
                BullArenaPrototype.Shape("Barrel", PrimitiveType.Cube, grip,
                    new Vector3(0.11f + i * 0.14f, 0.04f, -0.78f), new Vector3(0.13f, 0.14f, 0.72f), dark);

            for (int i = 0; i < rays.Length; i++)
            {
                var ray = rays[i] = new GameObject("Spread").AddComponent<LineRenderer>();
                ray.transform.SetParent(weapon.transform, false);
                ray.useWorldSpace = false;
                ray.sharedMaterial = amber;
                ray.positionCount = 2;
                ray.startWidth = 0.12f;
                ray.endWidth = 0.025f;
            }
            Hide();
        }

        public static bool Contains(Vector3 offset, Vector3 forward, float range, float angle)
        {
            return offset.sqrMagnitude > 0f && offset.sqrMagnitude <= range * range &&
                Vector3.Dot(offset.normalized, forward) >= Mathf.Cos(angle * 0.5f * Mathf.Deg2Rad);
        }

        public void Aim(float range, float angle, Vector3 heading)
        {
            Firing = false;
            aimRotation = Quaternion.LookRotation(-heading);
            weapon.transform.rotation = aimRotation;
            weapon.SetActive(true);
            for (int i = 0; i < rays.Length; i++)
            {
                float yaw = angle * (i / (rays.Length - 1f) - 0.5f);
                Vector3 direction = Quaternion.AngleAxis(yaw, Vector3.up) * Vector3.back;
                rays[i].enabled = i == 0 || i == rays.Length - 1;
                rays[i].SetPosition(0, direction);
                rays[i].SetPosition(1, direction * range);
                rays[i].widthMultiplier = 0.45f;
            }
        }

        public void Fire(Transform model)
        {
            shooter = model;
            Firing = true;
            firedAt = Time.time;
            foreach (var ray in rays) ray.enabled = true;
        }

        public void Tick()
        {
            if (weapon.activeSelf) weapon.transform.rotation = aimRotation;
            if (!Firing) return;
            float age = Time.time - firedAt;
            if (age >= KickSeconds + RecoverSeconds)
            {
                Hide();
                return;
            }

            float kick = age < KickSeconds
                ? 1f - Mathf.Pow(1f - age / KickSeconds, 2f)
                : Mathf.SmoothStep(1f, 0f, (age - KickSeconds) / RecoverSeconds);
            // Local +Z is backward. Lean about the feet as the matador slides.
            Quaternion lean = Quaternion.Euler(8f * kick, 0f, 0f);
            Vector3 pivot = Vector3.up * 0.85f;
            Vector3 slide = Vector3.forward * (0.3f * kick) + lean * pivot - pivot;
            shooter.SetLocalPositionAndRotation(slide, lean);
            grip.SetLocalPositionAndRotation(slide, lean);
            foreach (var ray in rays)
            {
                ray.enabled = age < TraceSeconds;
                if (ray.enabled) ray.widthMultiplier = 1.8f * (1f - age / TraceSeconds);
            }
        }

        public void Hide()
        {
            Firing = false;
            if (shooter)
            {
                shooter.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                grip.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                shooter = null;
            }
            weapon.SetActive(false);
        }
    }
}
