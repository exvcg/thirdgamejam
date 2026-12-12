using UnityEngine;

namespace BullFighting
{
    sealed class ArenaGates
    {
        public sealed class Door
        {
            public readonly Vector3 center;
            readonly Transform hinge;

            public Door(Transform frame, Transform hinge)
            {
                center = frame.localPosition;
                this.hinge = hinge;
            }

            float requestedAngle;

            public void RequestOpening(float degrees) => requestedAngle = Mathf.Max(requestedAngle, degrees);

            public void ApplyRequest()
            {
                Swing(requestedAngle);
                requestedAngle = 0f;
            }

            public void Swing(float degrees)
                => hinge.localRotation = Quaternion.Euler(0f, Mathf.Max(0f, degrees), 0f);
        }

        readonly Door[] doors;
        public Vector2 Radii { get; }
        readonly Transform south;
        readonly GameObject rail;
        readonly float width;
        readonly BullArenaPrototype arena;
        readonly Material gold, iron;

        // Align each jamb with a vertex of the original collision ring.
        public static float OpeningRadius(float radius, int segments)
        {
            float angle = 2f * Mathf.PI / segments;
            return radius * Mathf.Sin(Mathf.Ceil(Mathf.Asin(1.6f / radius) / angle) * angle);
        }

        public ArenaGates(BullArenaPrototype arena, Transform root, Vector2 radii, float halfWidth, Material wall, Material ivory)
        {
            this.arena = arena;
            width = halfWidth;
            gold = arena.Material("Brass", new Color32(237, 166, 57, 255));
            iron = arena.Material("Wrought iron", new Color32(39, 29, 41, 255));
            var timber = arena.Material("Lacquer", new Color32(139, 29, 28, 255));
            Radii = radii;
            var steel = arena.Material("Steel", new Color32(143, 154, 165, 255));
            steel.SetFloat("_Metallic", 0.8f);
            steel.SetFloat("_Smoothness", 0.32f);

            Door CreateDoor(string name, Vector3 center)
            {
                var frame = Group(name, root, center);
                frame.localRotation = Quaternion.LookRotation(center);
                float doorWidth = halfWidth;
                float jambWidth = (2f * halfWidth - doorWidth) / 2f + 0.5f;
                Box(frame, iron, 0f, 1.46f, 1.55f, doorWidth, 3.1f, 0.16f);
                Box(frame, iron, 0f, -0.08f, 0.73f, doorWidth, 0.1f, 1.65f);
                Box(frame, wall, 0f, 3.08f, 0.61f, 2f * width + 1f, 0.46f, 2.05f);
                for (int side = -1; side <= 1; side += 2)
                    Box(frame, wall, side * (doorWidth + jambWidth) / 2f, 1.4f, 0.65f, jambWidth, 2.95f, 1.9f);
                var hinge = Group("Hinge", frame, new Vector3(-doorWidth / 2f, 0f, -0.12f));
                Box(hinge, steel, doorWidth / 2f, 1.4f, 0f, doorWidth, 2.9f, 0.14f);
                return new Door(frame, hinge);
            }

            doors = new[]
            {
                CreateDoor("Puerta del matador", Vector3.forward * radii.y),
                CreateDoor("West gate", Vector3.left * radii.x),
                CreateDoor("East gate", Vector3.right * radii.x)
            };
            south = Group("Bull gate", root, Vector3.back * radii.y);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width + 0.25f);
                Box(south, wall, x, 0.6f, 0f, 0.55f, 1.4f, 0.88f);
                Box(south, ivory, x, 1.32f, 0f, 0.62f, 0.12f, 0.96f);
            }
            rail = Box(south, timber, 0f, 0.55f, 0f, width * 2f, 1.4f, 0.42f).gameObject;
            Box(rail.transform, gold, 0f, 0.49f, 0f, 1f, 0.06f, 1.04f);
        }

        public Door NearestDoor(Vector3 position)
        {
            Door nearest = doors[0];
            foreach (var door in doors)
                if ((door.center - position).sqrMagnitude < (nearest.center - position).sqrMagnitude)
                    nearest = door;
            return nearest;
        }

        public void Swing(float degrees) => doors[0].Swing(degrees);

        public void ApplyRunnerRequests()
        {
            foreach (var door in doors) door.ApplyRequest();
        }

        public void Close()
        {
            foreach (var door in doors) door.Swing(0f);
            rail.SetActive(true);
        }

        public GameObject OpenTunnel()
        {
            rail.SetActive(false);
            var tunnel = Group("Paseo", south, Vector3.zero);
            var stone = arena.Material("Tunnel stone", new Color32(33, 29, 43, 255));
            var floor = arena.Material("Worn stone", new Color32(66, 51, 55, 255));
            var lamp = arena.Material("Amber lanterns", new Color32(255, 200, 100, 255));
            Box(tunnel, floor, 0f, -0.096f, -5f, width * 2f, 0.14f, 10.32f);
            Box(tunnel, stone, 0f, 3.92f, -5f, width * 2f + 1f, 0.32f, 10f);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(tunnel, stone, side * (width + 0.28f), 1.85f, -5f, 0.55f, 3.9f, 10f);
                Box(tunnel, iron, side * width, 0.17f, -5f, 0.24f, 0.38f, 10f);
                for (int i = 0; i < 5; i++)
                {
                    float z = -0.58f - 2f * i;
                    Box(tunnel, iron, side * width, 1.86f, z, 0.36f, 3.84f, 0.3f);
                    float x = side * (width - 0.26f);
                    Box(tunnel, gold, x, 1.56f, z, 0.14f, 0.08f, 0.29f);
                    Box(tunnel, lamp, x, 1.81f, z, 0.14f, 0.43f, 0.21f);
                    Box(tunnel, iron, x, 2.06f, z, 0.2f, 0.08f, 0.29f);
                    var light = Group("Warm pool", tunnel, new Vector3(x - side * 0.32f, 1.7f, z)).gameObject.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = 2.9f;
                    light.color = new Color(1f, 0.49f, 0.2f);
                    light.intensity = 3f;
                }
            }
            return tunnel.gameObject;
        }

        static Transform Group(string name, Transform parent, Vector3 offset)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = offset;
            return group;
        }

        static Transform Box(Transform parent, Material material, float x, float y, float z, float w, float h, float d)
            => BullArenaPrototype.Shape(material.name, PrimitiveType.Cube, parent,
                new Vector3(x, y, z), new Vector3(w, h, d), material).transform;
    }
}
