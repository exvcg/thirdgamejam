using System.Collections.Generic;
using UnityEngine;

namespace BullFighting
{
    sealed class MatadorTroupe
    {
        sealed class Member
        {
            public Transform visual;
            public Vector3 start, landing;
            public MatadorFlight knockout;
            public bool alive;
            public float gatherSpeed;
        }

        const int Size = 6;
        const float SpinInterval = 5f;
        const float BaseGatherSpeed = 0.9f;
        readonly Member[] members = new Member[Size];
        readonly List<MatadorHoop> hoops = new();
        readonly BullArenaPrototype arena;
        readonly BullDashFocus focus;
        readonly Material uniform;
        readonly MatadorModel original;
        readonly BullMotor bull;
        readonly BullHitTuning hit;
        readonly Vector2 radii;
        readonly Transform root;
        Material hoopColor;
        MatadorHoop winding;
        float scatteredAt, nextSpin, releaseAt;
        bool landed;
        public bool Scattered { get; private set; }
        public bool Finished { get; private set; }
        public int Count { get; private set; }
        public bool Spinning => winding != null;

        public MatadorTroupe(BullArenaPrototype arena, BullDashFocus focus, Material uniform,
            MatadorModel original, BullMotor bull, BullHitTuning hit, Vector2 radii)
        {
            this.arena = arena;
            this.focus = focus;
            this.uniform = uniform;
            this.original = original;
            this.bull = bull;
            this.hit = hit;
            this.radii = radii;
            root = original.Root.parent;
        }

        public void Spawn(float firstSpinAt)
        {
            Count = members.Length;
            Finished = false;
            for (int i = 0; i < Count; i++)
            {
                if (members[i] == null)
                {
                    var copy = Object.Instantiate(original.Root, root);
                    copy.name = $"Acrobat {i + 1}";
                    copy.Find("Jacket").GetComponent<Renderer>().sharedMaterial = uniform;
                    foreach (Transform part in copy)
                        if (part.name == "Shoulder")
                        {
                            part.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sign(part.localPosition.x) * 128f);
                            part.Find("Sleeve").GetComponent<Renderer>().sharedMaterial = uniform;
                        }
                    focus.AddOpponent(copy);
                    members[i] = new Member { visual = copy };
                }
                members[i].alive = true;
                members[i].visual.gameObject.SetActive(true);
            }
            original.Root.gameObject.SetActive(false);
            Stack(firstSpinAt);
        }

        public void Reset()
        {
            CancelSpin();
            foreach (var hoop in hoops) hoop.Hide();
            foreach (var member in members)
            {
                member.visual.gameObject.SetActive(false);
                member.visual.SetParent(root, false);
                member.knockout = null;
            }
            original.Root.gameObject.SetActive(true);
            Scattered = false;
        }

        void Stack(float spinAt)
        {
            int slot = 0;
            foreach (var member in members)
            {
                if (!member.alive) continue;
                int row = slot < 1 ? 0 : slot < 3 ? 1 : 2;
                int first = row * (row + 1) / 2;
                int width = Mathf.Min(row + 1, Count - first);
                var visual = member.visual;
                visual.SetParent(root, false);
                visual.localScale = Vector3.one * 0.81f;
                visual.localPosition = new Vector3((slot - first - (width - 1) * 0.5f) * 0.93f, row * 1.04f - 0.16f, 0f);
                visual.localRotation = Quaternion.identity;
                slot++;
            }
            Scattered = false;
            nextSpin = spinAt;
        }

        public Vector3 Scatter(Vector3 wall)
        {
            Scattered = true;
            landed = false;
            scatteredAt = Time.fixedTime;
            var center = arena.transform.position + Vector3.up * 0.9f;
            // Keep the entire landing circle clear of the spectators around the oval.
            var meeting = Vector3.Lerp(wall, center, 0.74f);
            float radius = Mathf.Min(6f, 0.65f * (Mathf.Min(radii.x, radii.y) - BullArenaPrototype.StandingDepth - 0.9f));
            float phase = Random.Range(0f, 360f);
            int slot = 0;
            foreach (var member in members)
            {
                if (!member.alive) continue;
                member.start = wall + root.rotation * member.visual.localPosition;
                member.visual.SetParent(arena.transform, true);
                member.visual.position = member.start;
                member.gatherSpeed = BaseGatherSpeed * Random.Range(2f, 3f);
                var radial = Quaternion.Euler(0f, phase + 360f * slot / Count, 0f) * Vector3.forward;
                slot++;
                member.landing = meeting + radial * radius;
            }
            return meeting;
        }

        // Returns true once per successful dash. A lone survivor stays vulnerable.
        public bool Gather(Vector3 meeting)
        {
            float t = Mathf.Clamp01((Time.fixedTime - scatteredAt) / 0.72f);
            bool together = Count > 1;
            bool flying = false, struck = false;
            foreach (var member in members)
            {
                var visual = member.visual;
                if (member.knockout != null)
                {
                    var flight = member.knockout;
                    visual.SetPositionAndRotation(flight.Position, flight.KnockoutRotation);
                    if (flight.Progress >= 1f)
                    {
                        visual.gameObject.SetActive(false);
                        member.knockout = null;
                    }
                    else flying = true;
                    continue;
                }
                if (!member.alive) continue;
                if (t < 1f)
                {
                    var point = Vector3.Lerp(member.start, member.landing, t);
                    point.y += 4f * hit.flightHeight * t * (1f - t);
                    var facing = MatadorModel.FacingBull(point, bull.Position, visual.rotation);
                    visual.SetPositionAndRotation(point, facing * Quaternion.Euler(t * 360f, 0f, 0f));
                    together = false;
                    continue;
                }
                Vector3 position = landed ? visual.position : member.landing;
                if (Count > 1)
                    position = Vector3.MoveTowards(position, meeting, member.gatherSpeed * Time.fixedDeltaTime);
                visual.SetPositionAndRotation(position, MatadorModel.FacingBull(position, bull.Position, visual.rotation));
                if ((position - meeting).sqrMagnitude > 0.01f) together = false;
                if (struck) continue;
                if (!bull.DashTouches(position, 0.4f))
                {
                    // The last acrobat never stacks again, so attack from their landing spot.
                    if (Count == 1 && !bull.Celebrating) Spin(position);
                    continue;
                }
                CancelSpin();
                member.alive = false;
                Count--;
                member.knockout = new MatadorFlight(hit, position, meeting, bull.DashDirection, radii, 0.35f,
                    knockout: true, initialRotation: visual.rotation);
                struck = flying = true;
            }
            landed = t >= 1f;
            if (together && Count > 1 && !flying) Stack(Time.fixedTime + SpinInterval);
            Finished = Count == 0 && !flying;
            return struck;
        }

        public void CancelSpin()
        {
            winding?.Hide();
            winding = null;
        }

        public void TickHoops()
        {
            foreach (var hoop in hoops)
                if (hoop.Active && hoop != winding) hoop.Travel(bull);
        }

        public bool Spin(Vector3 position)
        {
            if (!Spinning)
            {
                if (Time.fixedTime < nextSpin) return false;
                winding = hoops.Find(h => !h.Active);
                if (winding == null)
                {
                    if (!hoopColor)
                    {
                        hoopColor = arena.Material("Sky blue hoop", new Color32(88, 205, 255, 255));
                        hoopColor.EnableKeyword("_EMISSION");
                        hoopColor.SetColor("_EmissionColor", hoopColor.color.linear * 0.65f);
                    }
                    winding = new MatadorHoop(arena.transform, radii, hoopColor);
                    hoops.Add(winding);
                }
                releaseAt = Time.fixedTime + 1f;
                nextSpin = Time.fixedTime + SpinInterval;
            }
            winding.Wind(position, releaseAt - Time.fixedTime);
            if (Time.fixedTime >= releaseAt)
            {
                winding.Throw(position, bull.Position);
                winding = null;
            }
            return true;
        }
    }
}
