using System.Collections.Generic;
using UnityEngine;

namespace BullFighting
{
    public sealed partial class BullArenaPrototype
    {
        sealed class VictoryCrowd
        {
            sealed class Runner
            {
                public Transform body;
                public Vector2 position, direction, avoidance;
                public float start, speed, stride, turnAt, ground;
                public Runner next;
            }

            readonly List<Runner> runners = new();
            readonly Dictionary<Vector2Int, Runner> cells = new();
            readonly System.Random random = new();
            readonly Vector2 radii;
            Vector2 lastBull;

            float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

            public VictoryCrowd(Arena arena, Vector2 radii, Vector3 contact)
            {
                this.radii = radii;
                lastBull = new Vector2(contact.x, contact.z);
                foreach (var panel in arena.fence) panel.gameObject.SetActive(false);
                foreach (var spectator in arena.spectators)
                {
                    if (spectator.Removed) continue;
                    spectator.Rest();
                    Transform body = spectator.Body;
                    Vector3 seat = body.localPosition;
                    Vector2 position = new(seat.x, seat.z);
                    float start = Range(0f, 0.48f) + 0.22f * Mathf.InverseLerp(radii.y, -radii.y, seat.z);
                    runners.Add(new Runner
                    {
                        body = body, position = position, start = start,
                        ground = seat.y - body.localScale.y,
                        direction = Turn(-position.normalized, Range(-0.95f, 0.95f)),
                        speed = Range(4.3f, 8.2f), stride = Range(0f, 6.28f),
                        turnAt = start + Range(0.65f, 1.6f)
                    });
                }
            }

            static Vector2 Turn(Vector2 heading, float radians)
            {
                return heading * Mathf.Cos(radians) + Vector2.Perpendicular(heading) * Mathf.Sin(radians);
            }

            // Compare neighbours in adjacent metre squares before moving anyone.
            void Separate()
            {
                cells.Clear();
                foreach (var runner in runners) runner.avoidance = Vector2.zero;
                foreach (var runner in runners)
                {
                    var cell = Vector2Int.FloorToInt(runner.position);
                    for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                    {
                        cells.TryGetValue(cell + new Vector2Int(x, y), out var other);
                        for (; other != null; other = other.next)
                        {
                            Vector2 gap = runner.position - other.position;
                            if (gap.sqrMagnitude >= 0.85f * 0.85f) continue;
                            Vector2 push = gap.normalized * (0.85f - gap.magnitude);
                            runner.avoidance += push;
                            other.avoidance -= push;
                        }
                    }
                    cells.TryGetValue(cell, out runner.next);
                    cells[cell] = runner;
                }
            }

            public void Tick(float elapsed, float dt, Vector3 bullPosition)
            {
                Vector2 bull = new(bullPosition.x, bullPosition.z);
                Vector2 ahead = Vector2.ClampMagnitude((bull - lastBull) * (0.14f / Mathf.Max(dt, 0.001f)), 3f);
                lastBull = bull;
                Separate();
                foreach (var runner in runners)
                {
                    if (elapsed <= runner.start) continue;
                    float step = Mathf.Min(dt, elapsed - runner.start);
                    Vector2 p = runner.position;
                    Vector2 normal = new(p.x / (radii.x * radii.x), p.y / (radii.y * radii.y));
                    float edge = (Vector2.Dot(p, normal) - 1f) / (2f * Mathf.Max(0.001f, normal.magnitude));
                    normal.Normalize();

                    if (elapsed >= runner.turnAt)
                    {
                        runner.direction = Turn(runner.direction, Range(-1.65f, 1.65f));
                        runner.turnAt = elapsed + Range(0.4f, 1.15f);
                    }
                    Vector2 away = p - bull - ahead;
                    float panic = Mathf.InverseLerp(5f, 1.5f, away.magnitude);
                    Vector2 heading = runner.direction + away.normalized * (panic * 2.8f);
                    if (edge > -1f && Vector2.Dot(heading, normal) > -0.25f)
                    {
                        heading = Vector2.Reflect(heading, normal) - normal * 0.8f;
                        runner.direction = heading.normalized;
                    }
                    Vector2 velocity = heading.normalized * (runner.speed + panic * 5f) + runner.avoidance * 8f;
                    if (edge > -0.5f) velocity -= normal * Mathf.Max(0f, Vector2.Dot(velocity, normal) + 3f);
                    runner.position += velocity * step;

                    // Run down the tiers and keep the feet close to the sand.
                    float floor = edge > 0f ? TierHeight(Mathf.FloorToInt(edge / StepDepth)) : -0.02f;
                    runner.ground = Mathf.MoveTowards(runner.ground, floor, 12f * step);
                    runner.stride += velocity.magnitude * step * 5f;
                    float stride = Mathf.Sin(runner.stride);
                    float y = runner.ground + runner.body.localScale.y + Mathf.Abs(stride) * 0.14f;
                    var facing = Quaternion.Euler(18f + 12f * panic, Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg, 14f * stride);
                    runner.body.SetLocalPositionAndRotation(new Vector3(runner.position.x, y, runner.position.y), facing);
                }
            }
        }
    }
}
