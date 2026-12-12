using UnityEngine;

namespace BullFighting
{
    sealed class ArenaGates
    {
        readonly Transform[] hinges = new Transform[2];
        readonly Transform south;
        readonly GameObject rail;
        readonly float width;
        readonly BullArenaPrototype arena;
        readonly Material gold, iron, timber;

        // Align each jamb with a vertex of the original collision ring.
        public static float OpeningRadius(float radius, int segments)
        {
            float angle = 2f * Mathf.PI / segments;
            return radius * Mathf.Sin(Mathf.Ceil(Mathf.Asin(1.6f / radius) / angle) * angle);
        }

        public ArenaGates(BullArenaPrototype arena, float depth, float halfWidth, Material wall, Material ivory)
        {
            this.arena = arena;
            width = halfWidth;
            gold = arena.Material("Brass", new Color32(237, 166, 57, 255));
            iron = arena.Material("Wrought iron", new Color32(39, 29, 41, 255));
            timber = arena.Material("Lacquer", new Color32(139, 29, 28, 255));
            var north = Group("Puerta del matador", arena.transform, Vector3.forward * depth);
            south = Group("Bull gate", arena.transform, Vector3.back * depth);
            Box(north, iron, 0f, 1.46f, 1.55f, 2f * width, 3.1f, 0.16f);
            Box(north, iron, 0f, -0.08f, 0.73f, 2f * width, 0.1f, 1.65f);
            Box(north, wall, 0f, 3.08f, 0.61f, 2f * width + 1.2f, 0.46f, 2.05f);
            Box(north, ivory, 0f, 3.34f, 0.61f, 2f * width + 1.36f, 0.12f, 2.18f);
            Box(north, gold, 0f, 3.1f, -0.44f, 0.4f, 0.4f, 0.12f).localRotation = Quaternion.Euler(0, 0, 45);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width + 0.25f);
                Box(north, wall, x, 1.4f, 0.65f, 0.5f, 2.95f, 1.9f);
                Box(north, ivory, x, 1.4f, -0.31f, 0.32f, 2.85f, 0.08f);
                Box(south, wall, x, 0.6f, 0f, 0.55f, 1.4f, 0.88f);
                Box(south, ivory, x, 1.32f, 0f, 0.62f, 0.12f, 0.96f);
                var hinge = Group("Hinge", north, new Vector3(side * width, 0f, -0.12f));
                hinges[(side + 1) / 2] = hinge;
                float center = -side * width * 0.5f;
                Box(hinge, iron, center, 1.4f, 0f, width, 2.9f, 0.14f);
                for (int i = 0; i < 5; i++)
                    Box(hinge, timber, -side * width * (i + 0.5f) / 5f, 1.4f, -0.08f, width / 5f - 0.015f, 2.8f, 0.08f);
                for (int i = 0; i < 2; i++)
                {
                    float y = 0.4f + 2f * i;
                    Box(hinge, iron, center, y, -0.14f, width, 0.16f, 0.08f);
                    for (int j = 1; j <= 3; j++)
                        Box(hinge, gold, center * j / 2f, y, -0.2f, 0.072f, 0.072f, 0.05f);
                }
                Box(hinge, gold, -side * (width - 0.23f), 1.38f, -0.16f, 0.24f, 0.24f, 0.1f)
                    .localRotation = Quaternion.Euler(0, 0, 45);
            }
            rail = Box(south, timber, 0f, 0.55f, 0f, width * 2f, 1.4f, 0.42f).gameObject;
            Box(rail.transform, gold, 0f, 0.49f, 0f, 1f, 0.06f, 1.04f);
        }

        public void Swing(float degrees)
        {
            hinges[0].localRotation = Quaternion.Euler(0f, degrees, 0f);
            hinges[1].localRotation = Quaternion.Euler(0f, -degrees, 0f);
        }

        public void Close()
        {
            Swing(0f);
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
