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
        internal Vector3 CapePassPoint => Cape.transform.TransformPoint(vertices[Rows / 2 * (Columns + 1) + Columns / 4]);

        const int Columns = 24, Rows = 16;
        const int FaceSize = (Columns + 1) * (Rows + 1);
        readonly Mesh cloth = new Mesh { name = "Matador cape" };
        readonly Vector3[] vertices = new Vector3[2 * FaceSize];
        readonly Transform[] arms = new Transform[2], legs = new Transform[2];
        readonly Transform[] hands = new Transform[2];

        public MatadorModel(BullArenaPrototype arena, Transform parent, Material ivory, Material dark, Material red)
        {
            var skin = arena.Material("Matador skin", new Color(0.92f, 0.60f, 0.39f));
            var gold = arena.Material("Embroidery", new Color(1f, 0.67f, 0.15f));
            Root = Joint("Matador model", parent, Vector3.zero);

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
            Oval("Montera", Root, dark, new Vector3(0f, 0.759f, 0f), new Vector3(0.74f, 0.34f, 0.65f));
            Detail("Cockade", gold, new Vector3(0f, 0.74f, -0.323f), Vector3.one * 0.061f, 45f);

            for (int i = 0; i < 2; i++)
            {
                int s = i * 2 - 1;
                Oval("Hat lobe", Root, dark, new Vector3(s * 0.353f, 0.758f, 0f), new Vector3(0.235f, 0.25f, 0.35f));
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

            Cape = Joint("Raised cape", Root, Vector3.zero).gameObject;
            cloth.MarkDynamic();
            StitchCape();
            Pose(0f, 0f);
            Cape.AddComponent<MeshFilter>().sharedMesh = cloth;
            Cape.AddComponent<MeshRenderer>().sharedMaterials = new[] { red, gold };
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
            legs[0].localRotation = Quaternion.Euler(-48f * leap, -14f, -12f);
            legs[1].localRotation = Quaternion.Euler(37f * leap, 12f, 10f);
            arms[0].localRotation = Quaternion.Euler(0f, 0f, -99f + 29f * leap - 23f * flourish);
            arms[1].localRotation = Quaternion.Euler(0f, 43f, 25f + 71f * leap + 12f * flourish);
            DrapeCape(leap, flourish);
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
            arms[1].localRotation = Quaternion.Euler(0f, 0f, 45f + 42f * thrust);
            return hands[0].position;
        }

        public void WaveCape(float time, float raise)
        {
            float phase = time * 5.6f;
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

        public void Dispose() => Object.Destroy(cloth);
    }
}
