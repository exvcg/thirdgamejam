using System.Collections.Generic;
using UnityEngine;

namespace BullFighting
{
    sealed class MatadorNinja
    {
        readonly Transform model, costume, straw, stars, chest, rump, arena;
        readonly Material silver, red;
        readonly List<Transform> embedded = new();
        Transform projectile;
        Vector3 heading;

        public MatadorNinja(BullArenaPrototype owner, Transform model, Material indigo, Material red,
            Material ivory, Transform chest, Transform rump)
        {
            this.model = model;
            this.chest = chest;
            this.rump = rump;
            this.red = red;
            arena = owner.transform;
            silver = owner.Material("Shuriken silver", new Color(0.72f, 0.92f, 1f));
            var gold = owner.Material("Rice straw", new Color(1f, 0.65f, 0.12f));
            costume = Group("Ninja hood", model);
            Part(costume, "Hood", indigo, new(0, .55f, .03f), new(.83f, .8f, .77f), PrimitiveType.Sphere);
            Part(costume, "Mask", indigo, new(0, .32f, -.21f), new(.66f, .24f, .34f), PrimitiveType.Sphere);
            Part(costume, "Headband", red, new(0, .68f, 0), new(.86f, .055f, .8f), PrimitiveType.Cylinder);
            for (int i = -1; i <= 1; i += 2)
            {
                Part(costume, "Eye", ivory, new(i * .13f, .5f, -.348f), new(.14f, .048f, .04f))
                    .localRotation = Quaternion.Euler(0, 0, i * 17);
                Part(costume, "Ribbon", red, new(i * .18f, .63f, .62f), new(.12f, .045f, .86f))
                    .localRotation = Quaternion.Euler(9, i * 25, 0);
            }
            straw = Group("Straw decoy", arena);
            for (int i = 0; i < 14; i++)
            {
                var rotation = Quaternion.Euler(0, i * 360f / 14, 0);
                Part(straw, "Straw", i % 3 == 0 ? ivory : gold, rotation * Vector3.forward * .22f,
                    new(.115f, 1.34f + .18f * Mathf.Sin(i * 3.7f), .12f)).localRotation =
                    rotation * Quaternion.Euler(6, 0, 0);
            }
            foreach (float y in new[] { -.24f, .23f })
                Part(straw, "Binding", red, Vector3.up * y, new(.68f, .052f, .68f), PrimitiveType.Cylinder);
            stars = Group("Dizzy", model);
            for (int i = 0; i < 3; i++)
                Part(stars, "Spark", gold, Quaternion.Euler(0, i * 120, 0) * Vector3.right * .52f,
                    Vector3.one * .19f).localRotation = Quaternion.Euler(45, 45, 0);
            Hide();
        }

        static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        static Transform Part(Transform parent, string name, Material color, Vector3 position, Vector3 size,
            PrimitiveType type = PrimitiveType.Cube) =>
            BullArenaPrototype.Shape(name, type, parent, position, size, color).transform;

        void Dress(bool enabled)
        {
            costume.gameObject.SetActive(enabled);
            foreach (Transform part in model)
                if (part.name is "Montera" or "Smile")
                    part.gameObject.SetActive(!enabled);
        }

        public void Show() => Dress(true);
        public void Hide()
        {
            Dress(false);
            EndPattern();
        }

        public void LeaveStraw(Vector3 position)
        {
            position.y = arena.position.y + .76f;
            straw.position = position;
            straw.gameObject.SetActive(true);
        }

        public void Stun(float remaining)
        {
            stars.gameObject.SetActive(true);
            stars.localPosition = Vector3.up * (1.18f + .08f * Mathf.Sin(remaining * 8f));
            stars.localRotation = Quaternion.Euler(0, 230f * remaining, 0);
            Sway(remaining);
        }

        internal void Sway(float remaining)
        {
            model.localRotation = Quaternion.Euler(-22f, 0, 8f * Mathf.Sin(remaining * 6f));
        }

        public void Recover()
        {
            model.localRotation = Quaternion.identity;
            stars.gameObject.SetActive(false);
            straw.gameObject.SetActive(false);
        }

        public void EndPattern()
        {
            Recover();
            HideStar();
        }

        internal void HideStar()
        {
            if (projectile) projectile.gameObject.SetActive(false);
        }

        public void ClearHits()
        {
            foreach (var star in embedded) Object.Destroy(star.gameObject);
            embedded.Clear();
        }

        internal void ShowStar(Vector3 position, Quaternion rotation)
        {
            if (!projectile)
            {
                projectile = Group("Shuriken", arena);
                for (int i = 0; i < 4; i++)
                {
                    var turn = Quaternion.Euler(0, i * 90, 0);
                    Part(projectile, "Point", silver, turn * Vector3.forward * .19f,
                        new(.19f, .07f, .36f)).localRotation = turn * Quaternion.Euler(0, 28, 0);
                }
                Part(projectile, "Hub", red, Vector3.zero, new(.28f, .065f, .28f), PrimitiveType.Cylinder);
            }
            projectile.SetPositionAndRotation(position, rotation);
            projectile.gameObject.SetActive(true);
        }

        public void Throw(Vector3 origin, Vector3 target)
        {
            origin.y = target.y;
            heading = (target - origin).normalized;
            if (heading == Vector3.zero) heading = Vector3.forward;
            ShowStar(origin, Quaternion.identity);
        }

        public void Travel(BullMotor bull, MatadorTuning settings, Vector2 radii)
        {
            if (!projectile || !projectile.gameObject.activeSelf) return;
            float distance = settings.shurikenSpeed * Time.fixedDeltaTime;
            var delta = projectile.position - bull.Position;
            var nearest = bull.Forward * Mathf.Clamp(Vector3.Dot(delta, bull.Forward), -.45f, .85f);
            var gap = delta - nearest;
            var closest = gap + heading * Mathf.Clamp(-Vector3.Dot(gap, heading), 0, distance);
            if (closest.sqrMagnitude <= .8f * .8f)
            {
                Embed(bull, delta);
                bull.ApplyShurikenHit(settings.ragePerShurikenHit * embedded.Count);
                return;
            }
            projectile.position += heading * distance;
            projectile.Rotate(Vector3.up, 1080f * Time.fixedDeltaTime);
            var p = projectile.position - arena.position;
            if (new Vector2(p.x / radii.x, p.z / radii.y).sqrMagnitude >= 1f)
                projectile.gameObject.SetActive(false);
        }

        void Embed(BullMotor bull, Vector3 delta)
        {
            // Anchor to the animated half of the bull that was struck.
            float z = Vector3.Dot(delta, bull.Forward);
            bool front = z >= .1f;
            float side = Mathf.Sign(Vector3.Dot(delta, Vector3.Cross(Vector3.up, bull.Forward)));
            int slot = embedded.Count % 4;
            projectile.SetParent(front ? chest : rump, false);
            projectile.localPosition = new Vector3(side * (front ? .52f : .37f),
                (front ? .51f : .33f) + .04f * (slot % 2),
                Mathf.Clamp(z, front ? .24f : -.96f, front ? .88f : -.08f) + (slot - 1.5f) * .11f);
            projectile.localRotation = Quaternion.Euler(0, slot * 27, side * 38);
            projectile.localScale = Vector3.one * .74f;
            embedded.Add(projectile);
            projectile = null;
        }
    }
}
