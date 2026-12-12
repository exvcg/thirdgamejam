using UnityEngine;

namespace BullFighting
{
    sealed class MatadorHoop
    {
        const float Radius = 0.78f * 1.65f;
        const float Speed = 12.6f;
        readonly Transform ring, arena;
        readonly Vector2 limits;
        Vector3 direction;
        int bounces;
        public bool Active => ring.gameObject.activeSelf;

        public MatadorHoop(Transform arena, Vector2 radii, Material color)
        {
            this.arena = arena;
            limits = radii - Vector2.one * (Radius + 0.12f);
            var line = new GameObject("Hula hoop").AddComponent<LineRenderer>();
            ring = line.transform;
            ring.SetParent(arena, false);
            line.useWorldSpace = false;
            line.loop = true;
            line.generateLightingData = true;
            line.positionCount = 48;
            line.widthMultiplier = 0.14f;
            line.sharedMaterial = color;
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / line.positionCount;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Radius);
            }
        }

        public void Hide() => ring.gameObject.SetActive(false);

        public void Wind(Vector3 position, float remaining)
        {
            ring.gameObject.SetActive(true);
            ring.rotation = Quaternion.Euler(12f, -remaining * 540f, 0f);
            ring.position = position + Vector3.up * 0.8f + ring.right * 0.24f;
        }

        public void Throw(Vector3 position, Vector3 target)
        {
            direction = Vector3.ProjectOnPlane(target - position, Vector3.up).normalized;
            if (direction == Vector3.zero) direction = Vector3.forward;
            bounces = 0;
            ring.position = position;
            ring.rotation = Quaternion.identity;
        }

        public void Travel(BullMotor bull)
        {
            // Reflect about the ellipse gradient, preserving the remaining travel on impact.
            Vector3 p = ring.position - arena.position;
            float distance = Speed * Time.fixedDeltaTime;
            float wall = MatadorFlight.DistanceToEdge(p, direction, limits);
            if (wall <= distance)
            {
                p += direction * wall;
                if (++bounces == 3)
                {
                    Hide();
                    return;
                }
                var normal = new Vector3(p.x / (limits.x * limits.x), 0f, p.z / (limits.y * limits.y));
                direction = Vector3.Reflect(direction, normal.normalized);
                distance -= wall;
            }
            ring.position = arena.position + p + direction * distance;
            ring.Rotate(Vector3.up, 640f * Time.fixedDeltaTime);
            var offset = ring.position - bull.Position;
            var nearest = bull.Forward * Mathf.Clamp(Vector3.Dot(offset, bull.Forward), -0.45f, 0.85f);
            if ((offset - nearest).sqrMagnitude > (Radius + 0.6f) * (Radius + 0.6f)) return;
            Hide();
            bull.ApplyHoopHit(direction);
        }
    }
}
