using System.Collections.Generic;
using UnityEngine;

namespace BullFighting
{
    sealed class MatadorModel
    {
        // The face points along local -Z. Ignore height during jumps.
        internal static Quaternion FacingBull(Vector3 position, Vector3 bull, Quaternion fallback)
        {
            var away = position - bull;
            away.y = 0f;
            return away.sqrMagnitude > 0.001f ? Quaternion.LookRotation(away) : fallback;
        }

        public Transform Root { get; }
        public GameObject Cape { get; }

        const int Columns = 24, Rows = 16;
        const int FaceSize = (Columns + 1) * (Rows + 1);
        readonly Mesh cloth = new Mesh { name = "Matador cape" };
        readonly Vector3[] vertices = new Vector3[2 * FaceSize];
        readonly Transform[] arms = new Transform[2], legs = new Transform[2];
        readonly Transform[] hands = new Transform[2];
        readonly Transform hat, hunterHat, witch, cloak;
        readonly Material velvet;
        readonly List<Mesh> costumeMeshes = new();
        internal Transform Hunter { get; }
        readonly Material coat, uniform;
        Vector3 flightOrigin, flightVelocity;
        Quaternion flightRotation;
        float flightTime;
        Transform flyingAccessory;

        public MatadorModel(BullArenaPrototype arena, Transform parent, Material ivory, Material dark, Material red)
        {
            var skin = arena.Material("Matador skin", new Color(0.92f, 0.60f, 0.39f));
            var gold = arena.Material("Embroidery", new Color(1f, 0.67f, 0.15f));
            Root = Joint("Matador model", parent, Vector3.zero);
            uniform = red;
            coat = arena.Material("Forest coat", new Color(.19f, .36f, .18f));
            var leather = arena.Material("Chestnut leather", new Color(.39f, .18f, .075f));
            var orange = arena.Material("Hunter orange", new Color(1f, .32f, .035f));
            Hunter = Joint("Hunter", Root, Vector3.zero);
            Hunter.gameObject.SetActive(false);

            Transform Oval(string name, Transform joint, Material material, Vector3 position, Vector3 size) =>
                BullArenaPrototype.Shape(name, PrimitiveType.Sphere, joint, position, size, material).transform;
            void Detail(string name, Material material, Vector3 position, Vector3 size, float tilt = 0f)
            {
                var part = BullArenaPrototype.Shape(name, PrimitiveType.Cube, Root, position, size, material);
                part.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }

            Oval("Jacket", Root, red, new Vector3(0f, -0.04f, 0f), new Vector3(0.52f, 0.61f, 0.4f));
            Oval("Shirt", Root, ivory, new Vector3(0f, 0.057f, -0.145f), new Vector3(0.22f, 0.37f, 0.14f));
            Detail("Tie", dark, new Vector3(0f, 0.09f, -0.21f), new Vector3(0.063f, 0.063f, 0.04f), 45f);
            BullArenaPrototype.Shape("Sash", PrimitiveType.Cylinder, Root, new Vector3(0f, -0.22f, 0f),
                new Vector3(0.49f, 0.056f, 0.38f), dark);
            Detail("Buckle", gold, new Vector3(0f, -0.22f, -0.19f), new Vector3(0.067f, 0.067f, 0.024f), 45f);
            Oval("Face", Root, skin, new Vector3(0f, 0.45f, -0.025f), new Vector3(0.68f, 0.61f, 0.6f));
            Oval("Hair", Root, dark, new Vector3(0f, 0.51f, 0.05f), new Vector3(0.71f, 0.59f, 0.57f));
            Oval("Smile", Root, dark, new Vector3(0.017f, 0.316f, -0.296f),
                new Vector3(0.106f, 0.021f, 0.024f)).localRotation = Quaternion.Euler(0f, 0f, 10f);
            hat = Joint("Montera", Root, Vector3.up * .759f);
            Oval("Crown", hat, dark, Vector3.zero, new(.74f, .34f, .65f));
            BullArenaPrototype.Shape("Cockade", PrimitiveType.Cube, hat, new(0, -.019f, -.323f),
                Vector3.one * .061f, gold).transform.localRotation = Quaternion.Euler(0, 0, 45);

            Oval("Field coat", Hunter, coat, new(0, -.035f, 0), new(.61f, .64f, .5f));
            Oval("Neckerchief", Hunter, orange, new(0, .185f, -.025f), new(.55f, .14f, .49f));
            hunterHat = Joint("Hunter hat", Hunter, Vector3.up * .77f);
            Oval("Felt crown", hunterHat, coat, Vector3.zero, new(.76f, .44f, .7f));
            BullArenaPrototype.Shape("Wide brim", PrimitiveType.Cylinder, hunterHat, new(0, -.106f, 0),
                new(1.12f, .028f, 1.02f), leather);
            BullArenaPrototype.Shape("Hat band", PrimitiveType.Cylinder, hunterHat, new(0, -.044f, 0),
                new(.78f, .04f, .72f), orange);
            Oval("Feather", hunterHat, ivory, new(.37f, .102f, -.1f), new(.11f, .42f, .07f))
                .localRotation = Quaternion.Euler(0, 0, -29);
            BullArenaPrototype.Shape("Shoulder strap", PrimitiveType.Cube, Hunter, new(0, -.02f, .235f),
                new(.087f, .54f, .045f), leather).transform.localRotation = Quaternion.Euler(0, 0, -40);
            BullArenaPrototype.Shape("Satchel", PrimitiveType.Cube, Hunter, new(-.21f, -.17f, .19f),
                new(.25f, .21f, .17f), leather);

            for (int i = 0; i < 2; i++)
            {
                int s = i * 2 - 1;
                Oval("Hat lobe", hat, dark, new(s * .353f, -.001f, 0), new(.235f, .25f, .35f));
                Oval("Moustache", Hunter, leather, new(s * .083f, .322f, -.307f), new(.21f, .085f, .08f))
                    .localRotation = Quaternion.Euler(0, 0, -s * 17);
                Oval("Ear", Root, skin, new Vector3(s * 0.328f, 0.431f, -0.01f), new Vector3(0.103f, 0.14f, 0.1f));
                Oval("Eye", Root, dark, new Vector3(s * 0.117f, 0.445f, -0.302f), new Vector3(0.061f, 0.096f, 0.046f));
                Detail("Brow", dark, new Vector3(s * 0.118f, 0.53f, -0.289f), new Vector3(0.133f, 0.035f, 0.053f), s * 16f);
                Detail("Braid", gold, new Vector3(s * 0.115f, 0f, -0.178f), new Vector3(0.041f, 0.349f, 0.047f), -s * 22f);

                var arm = arms[i] = Joint("Shoulder", Root, new Vector3(s * 0.227f, 0.096f, 0f));
                Oval("Sleeve", arm, red, new Vector3(0f, -0.132f, -0.036f),
                    new Vector3(0.164f, 0.353f, 0.175f)).localRotation = Quaternion.Euler(19f, 0f, 0f);
                Oval("Epaulette", arm, gold, Vector3.zero, new Vector3(0.212f, 0.148f, 0.225f));
                Oval("Cuff", arm, gold, new Vector3(0f, -0.25f, -0.081f), new Vector3(0.152f, 0.086f, 0.154f));
                hands[i] = Oval("Hand", arm, skin, new Vector3(0f, -0.31f, -0.105f), Vector3.one * 0.148f);

                var leg = legs[i] = Joint("Hip", Root, new Vector3(s * 0.11f, -0.262f, 0f));
                Oval("Breeches", leg, dark, new Vector3(0f, -0.135f, 0f), new Vector3(0.214f, 0.421f, 0.253f));
                Oval("Stocking", leg, ivory, new Vector3(0f, -0.419f, 0f), new Vector3(0.136f, 0.35f, 0.152f));
                Oval("Garland", leg, gold, new Vector3(0f, -0.298f, 0f), new Vector3(0.175f, 0.084f, 0.188f));
                Oval("Shoe", leg, dark, new Vector3(0f, -0.576f, -0.051f), new Vector3(0.175f, 0.148f, 0.285f));
            }

            witch = Joint("Witch", Root, Vector3.zero);
            witch.gameObject.SetActive(false);
            velvet = arena.Material("Midnight velvet", new Color(.105f, .04f, .19f));
            var violet = arena.Material("Amethyst", new Color(.50f, .105f, .83f));
            var jade = arena.Material("Spellstone", new Color(.12f, 1f, .46f));
            var silver = arena.Material("Moonlit hair", new Color(.82f, .71f, 1f));
            // Offset the upper rings to curl the point of the hat.
            Tailor("Crooked hat", witch, velvet, 0f,
                (.65f, .29f, 0), (.67f, .66f, 0), (.71f, .66f, 0),
                (.74f, .38f, 0), (.92f, .30f, 0), (1.18f, .18f, .04f),
                (1.37f, .10f, .17f), (1.41f, .055f, .32f), (1.32f, .004f, .46f));
            Tailor("Hat ribbon", witch, violet, 0f, (.745f, .39f, 0), (.89f, .325f, 0));
            Tailor("Brim trim", witch, gold, 0f, (.68f, .666f, 0), (.705f, .666f, 0));
            Oval("Charm", witch, gold, new(.46f, 1.29f, 0), Vector3.one * .092f);
            Oval("Setting", witch, gold, new(0, .82f, -.34f), new(.18f, .20f, .09f));
            Oval("Emerald", witch, jade, new(0, .82f, -.38f), new(.11f, .14f, .07f));
            for (int side = -1; side <= 1; side += 2)
                Oval("Silver lock", witch, silver, new(side * .31f, .36f, -.095f),
                    new(.15f, .58f, .23f)).localRotation = Quaternion.Euler(0, 0, side * 9);
            Tailor("Skirt", witch, velvet, 0f, (-.23f, .22f, 0), (-.49f, .34f, 0));

            cloak = Joint("Witch cloak", witch, Vector3.zero);
            Tailor("Pleated mantle", cloak, violet, .032f,
                (.24f, .22f, 0), (.12f, .42f, 0), (-.22f, .49f, 0), (-.66f, .64f, 0));
            Tailor("Mantle trim", cloak, gold, .032f, (-.66f, .64f, 0), (-.70f, .65f, 0));
            Oval("Clasp", cloak, jade, new(0, .12f, -.41f), new(.15f, .15f, .08f));

            Cape = Joint("Raised cape", Root, Vector3.zero).gameObject;
            cloth.MarkDynamic();
            StitchCape();
            Pose(0f, 0f);
            Cape.AddComponent<MeshFilter>().sharedMesh = cloth;
            Cape.AddComponent<MeshRenderer>().sharedMaterials = new[] { red, gold };
        }

        // Join circular rows from the inside of the brim outward, or from collar to hem.
        void Tailor(string name, Transform parent, Material fabric, float pleat,
            params (float height, float radius, float offset)[] rows)
        {
            const int sides = 48;
            var points = new Vector3[rows.Length * sides];
            var indices = new List<int>();
            for (int row = 0; row < rows.Length; row++)
            for (int j = 0; j < sides; j++)
            {
                float angle = j * 2f * Mathf.PI / sides;
                var (height, radius, offset) = rows[row];
                radius += pleat * Mathf.Cos(8 * angle);
                int a = row * sides + j, b = row * sides + (j + 1) % sides;
                points[a] = new Vector3(offset + radius * Mathf.Sin(angle), height, radius * Mathf.Cos(angle));
                if (row == 0) continue;
                indices.Add(a - sides); indices.Add(a); indices.Add(b);
                indices.Add(a - sides); indices.Add(b); indices.Add(b - sides);
            }
            if (rows[1].height > rows[0].height) indices.Reverse();
            // The inside of the cloak is visible as it tumbles.
            if (parent == cloak)
            {
                int count = points.Length;
                System.Array.Resize(ref points, count * 2);
                System.Array.Copy(points, 0, points, count, count);
                for (int i = indices.Count - 1; i >= 0; i--) indices.Add(indices[i] + count);
            }
            var mesh = new Mesh { name = name, vertices = points, triangles = indices.ToArray() };
            mesh.RecalculateNormals();
            costumeMeshes.Add(mesh);
            var part = Joint(name, parent, Vector3.zero).gameObject;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = fabric;
        }

        internal void SetCostume(MatadorEnemy.Variant variant)
        {
            bool hunter = variant == MatadorEnemy.Variant.Shotgun;
            bool magic = variant == MatadorEnemy.Variant.Witch;
            flyingAccessory = null;
            witch.gameObject.SetActive(magic);
            cloak.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            cloak.gameObject.SetActive(magic);
            hat.SetLocalPositionAndRotation(Vector3.up * .759f, Quaternion.identity);
            hat.gameObject.SetActive(!hunter && !magic);
            hunterHat.SetLocalPositionAndRotation(Vector3.up * .77f, Quaternion.identity);
            hunterHat.gameObject.SetActive(hunter);
            Hunter.gameObject.SetActive(hunter);
            foreach (Transform part in Root)
                if (part.name is "Braid" or "Shirt" or "Tie" or "Smile")
                    part.gameObject.SetActive(!hunter && !magic);
            foreach (var arm in arms)
            {
                arm.Find("Sleeve").GetComponent<Renderer>().sharedMaterial = hunter ? coat : magic ? velvet : uniform;
                arm.Find("Epaulette").gameObject.SetActive(!hunter && !magic);
            }
        }

        internal void LaunchAccessory(Vector3 direction)
        {
            flyingAccessory = witch.gameObject.activeSelf ? cloak : Hunter.gameObject.activeSelf ? hunterHat : hat;
            flightTime = Time.time;
            flightOrigin = flyingAccessory.position;
            flightRotation = flyingAccessory.rotation;
            var side = Vector3.Cross(Vector3.up, direction).normalized;
            flightVelocity = Vector3.up * 8f + side * 5f - direction * 2f;
        }

        internal void TickCostume()
        {
            if (!flyingAccessory) return;
            float t = Time.time - flightTime;
            // World-space arc independent of the tumbling character.
            flyingAccessory.SetPositionAndRotation(flightOrigin + flightVelocity * t + Vector3.down * (9f * t * t),
                Quaternion.Euler(520f * t, 180f * t, 310f * t) * flightRotation);
            if (t < 1.4f) return;
            flyingAccessory.gameObject.SetActive(false);
            flyingAccessory = null;
        }

        static Transform Joint(string name, Transform parent, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        // Keep both sides lit without modifying the shared arena materials.
        void StitchCape()
        {
            static void Triangle(List<int> indices, int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
                indices.Add(a + FaceSize);
                indices.Add(c + FaceSize);
                indices.Add(b + FaceSize);
            }

            var field = new List<int>(12 * Rows * Columns);
            var border = new List<int>(12 * (2 * Columns + Rows));
            for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++)
            {
                var indices = y == 0 || y == Rows - 2 || x == Columns - 2 ? border : field;
                int a = y * (Columns + 1) + x, b = a + Columns + 1;
                Triangle(indices, a, b, a + 1);
                Triangle(indices, a + 1, b, b + 1);
            }
            cloth.vertices = vertices;
            cloth.subMeshCount = 2;
            cloth.SetTriangles(field, 0, false);
            cloth.SetTriangles(border, 1, false);
        }

        public void Pose(float leap, float flourish)
        {
            Stride(leap);
            arms[0].localRotation = Quaternion.Euler(0f, 0f, -99f + 29f * leap - 23f * flourish);
            PoseRightArm(Quaternion.Euler(0f, 43f, 25f + 71f * leap + 12f * flourish));
            DrapeCape(leap, flourish);
        }

        void Stride(float leap)
        {
            legs[0].localRotation = Quaternion.Euler(-48f * leap, -14f, -12f);
            legs[1].localRotation = Quaternion.Euler(37f * leap, 12f, 10f);
        }

        internal Vector3 EntrancePose(float stride, float left, float right)
        {
            Stride(stride);
            arms[0].localRotation = Quaternion.Euler(0f, 0f, -left);
            PoseRightArm(Quaternion.Euler(0f, 0f, right));
            return hands[0].position;
        }

        internal void UnfurlCape(bool right, float open, float phase)
        {
            Cape.SetActive(open > 0f);
            if (open <= 0f) return;
            DrapeCape(0f, open, true, phase);
            if (!right) Cape.transform.position = hands[0].position;
            Cape.transform.localScale = new Vector3(right ? open : -open, open, open);
        }

        internal void Brace(float strength)
        {
            // Rehearse the giant's horn catch with a wide stance and both fists out.
            for (int i = 0; i < arms.Length; i++)
            {
                int side = i * 2 - 1;
                legs[i].localRotation *= Quaternion.Euler(0f, 0f, side * 20f * strength);
                arms[i].localRotation = Quaternion.Slerp(arms[i].localRotation,
                    Quaternion.Euler(88f, -side * 14f, 0f), strength);
            }
        }

        void PoseRightArm(Quaternion rotation)
        {
            arms[1].localRotation = Hunter.gameObject.activeSelf
                ? Quaternion.FromToRotation(hands[1].localPosition, new Vector3(-.047f, -.15f, -.286f))
                : rotation;
        }

        internal void GripHorns(Transform head)
        {
            float strain = Mathf.Sin(Time.time * 43f);
            Root.localRotation = Quaternion.Euler(-28f + 2f * strain, 0f, 0f);
            Root.localPosition = new Vector3(0f, -0.11f, -0.18f);
            for (int i = 0; i < 2; i++)
            {
                int side = i * 2 - 1;
                legs[i].localRotation = Quaternion.Euler(18f, 0f, side * 20f);
                var grip = head.TransformPoint(side * .56f, .06f, .02f);
                var reach = Root.InverseTransformPoint(grip) - arms[i].localPosition;
                var hand = hands[i].localPosition;
                arms[i].localRotation = Quaternion.FromToRotation(hand, reach);
                arms[i].localScale = Vector3.one * (reach.magnitude / hand.magnitude);
            }
        }

        internal void ReleaseHorns()
        {
            Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var arm in arms) arm.localScale = Vector3.one;
            Pose(0f, 0f);
        }

        public Vector3 StrikePose(float lift, float thrust)
        {
            legs[0].localRotation = Quaternion.Euler(-25f * thrust, 0f, -24f);
            legs[1].localRotation = Quaternion.Euler(16f * thrust, 0f, 20f);
            arms[0].localRotation = Quaternion.Euler(0f, 0f, -110f - 34f * lift + 52f * thrust);
            PoseRightArm(Quaternion.Euler(0f, 0f, 45f + 42f * thrust));
            return hands[0].position;
        }

        public void WaveCape(float time, float raise)
        {
            float phase = time * 5.6f;
            if (Hunter.gameObject.activeSelf)
            {
                Pose(0f, raise * (1f + .4f * Mathf.Sin(phase)));
                return;
            }
            legs[0].localRotation = Quaternion.Euler(0f, -14f, -15f);
            legs[1].localRotation = Quaternion.Euler(0f, 12f, 10f);
            arms[0].localRotation = Quaternion.Euler(0f, 0f, -76f + 51f * raise);
            arms[1].localRotation = Quaternion.Euler(0f, 0f, 35f + raise * (82f + 18f * Mathf.Sin(phase)));
            DrapeCape(0f, raise, true, phase);
        }

        void DrapeCape(float leap, float flourish, bool waving = false, float phase = 0f)
        {
            Cape.transform.position = hands[waving ? 1 : 0].position;

            // The outer edge lags the grip in flight, then fans out as the matador lands.
            float trail = leap * (1f - 0.6f * flourish);
            for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Columns; x++)
            {
                float u = (float)x / Columns, v = (float)y / Rows;
                float wave = Mathf.Sin(5f * Mathf.PI * u - 1.3f * v - 2.3f * flourish) * (u + v) * 0.055f;
                float sway = waving ? Mathf.Sin(phase - 3.5f * u - 1.6f * v) * (u + v) * 0.5f : 0f;
                float span = u * (1.03f + 0.1f * flourish - 0.45f * trail) - 0.11f * v;
                int i = y * (Columns + 1) + x;
                vertices[i] = vertices[i + FaceSize] = new Vector3(
                    waving ? span + 0.12f * sway : -span,
                    0.36f * u - v * (0.83f + 0.18f * flourish - 0.2f * trail) + wave * v + 0.34f * sway,
                    0.12f * u - 0.51f * v + trail * (u + 0.38f * v) + wave + 0.32f * sway);
            }
            cloth.vertices = vertices;
            cloth.RecalculateNormals();
            cloth.RecalculateBounds();
        }

        public void Dispose()
        {
            Object.Destroy(cloth);
            foreach (var mesh in costumeMeshes) Object.Destroy(mesh);
        }
    }
}
