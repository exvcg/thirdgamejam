using UnityEngine;

namespace BullFighting
{
    public sealed partial class MatadorEnemy
    {
        enum GiantState { Guard, Grip, Rest, Taunt, Evade }
        GiantState giantState;
        float giantDeadline;
        Quaternion backFacing;
        const float StepPeriod = 0.5f;
        const float EscapeRange = 3.5f;
        Vector2 GuardRadii => bull.Track.MarkingRadii * 0.56f;
        float stepAngle, stepArc, stepTime, stepRadius, stepLift;
        bool escaping;
        Vector3 zoneCenter;
        bool IsGiant => Kind == Variant.Giant;
        internal float RestRemaining => IsGiant && giantState == GiantState.Rest
            ? Mathf.Max(0f, giantDeadline - Time.fixedTime) : 0f;

        void ResetGiant()
        {
            giantState = GiantState.Guard;
            escaping = false;
            stepTime = Time.fixedTime - StepPeriod;
            nextTaunt = Time.fixedTime + settings.giantTauntInterval;
            model.ReleaseHorns();
            model.Cape.SetActive(false);
            TauntZone.SetActive(false);
            TauntZone.transform.localPosition = Vector3.down * BodyHeight;
            TauntZone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        // Measure clockwise from the top of the oval, in normalized arena space.
        float GuardAngle(Vector3 delta)
        {
            var axes = GuardRadii;
            return Mathf.Atan2(delta.x / axes.x, delta.z / axes.y) * Mathf.Rad2Deg;
        }

        Vector3 GuardPoint(float angle, float radius = 1f)
        {
            var axes = GuardRadii;
            float radians = angle * Mathf.Deg2Rad;
            return bull.Track.Center + new Vector3(axes.x * Mathf.Sin(radians) * radius,
                BodyHeight * BodyScale, axes.y * Mathf.Cos(radians) * radius);
        }

        void StepGiant()
        {
            var offset = body.position - bull.Track.Center;
            var target = Vector3.ProjectOnPlane(bull.Track.Center - bull.Position, Vector3.up);
            var gap = Vector3.ProjectOnPlane(bull.Position - body.position, Vector3.up);
            bool close = !bull.Dashing && !bull.DashStep && gap.sqrMagnitude < EscapeRange * EscapeRange;
            float elapsed = Time.fixedTime - stepTime;
            if (elapsed + 0.0001f >= StepPeriod || (close && !escaping))
            {
                float desired = target.sqrMagnitude > 0.01f ? GuardAngle(target) : GuardAngle(offset);
                stepRadius = new Vector2(offset.x / GuardRadii.x, offset.z / GuardRadii.y).magnitude;
                stepAngle = stepRadius < 0.01f ? desired : GuardAngle(offset);
                float error = Mathf.DeltaAngle(stepAngle, desired);
                escaping = close;
                // A small shuffle on either side keeps the feet moving when aligned.
                stepArc = close ? Mathf.Sign(error) * 90f :
                    Mathf.Abs(error) < 7f ? Mathf.Sign(error) * 12f : Mathf.Clamp(error, -22f, 22f);
                stepTime = Time.fixedTime;
                stepLift = offset.y - BodyHeight * BodyScale;
                elapsed = 0f;
            }

            float t = Mathf.Clamp01(elapsed / (escaping ? 0.44f : 0.35f));
            float ease = Mathf.SmoothStep(0f, 1f, t);
            var mark = GuardPoint(stepAngle + stepArc * ease, Mathf.Lerp(stepRadius, 1f, ease));
            float hop = 4f * t * (1f - t);
            mark.y += stepLift * (1f - ease) + hop * (escaping ? 0.85f : 0.25f);
            body.MovePosition(mark);
            body.MoveRotation(Facing(mark));
            model.Pose(hop * Mathf.Sign(stepArc), 0f);
        }

        void TickGiant()
        {
            switch (giantState)
            {
                case GiantState.Grip:
                    if (Time.fixedTime < giantDeadline) return;
                    bull.ReleaseHorns();
                    model.ReleaseHorns();
                    // Freeze the exposed back in the direction of the initial approach.
                    backFacing = body.rotation * Quaternion.Euler(0f, 180f, 0f);
                    giantState = GiantState.Rest;
                    giantDeadline = Time.fixedTime + settings.giantRestSeconds;
                    return;

                case GiantState.Rest:
                    body.MoveRotation(Quaternion.RotateTowards(body.rotation, backFacing, 900f * Time.fixedDeltaTime));
                    model.Root.localRotation = Quaternion.Euler(-18f + 3f * Mathf.Sin(Time.fixedTime * 5f), 0f, 0f);
                    if (Time.fixedTime < giantDeadline) return;
                    model.ReleaseHorns();
                    giantState = GiantState.Guard;
                    break;

                case GiantState.Taunt:
                    body.MoveRotation(Facing(body.position));
                    TickGiantTaunt();
                    return;

                case GiantState.Evade:
                    float jump = MoveInArc(0.44f, 1.35f);
                    model.Pose(4f * jump * (1f - jump), 0f);
                    if (jump < 1f || bull.TauntLap) return;
                    giantState = GiantState.Guard;
                    stepTime = Time.fixedTime - StepPeriod;
                    return;
            }

            if (Time.fixedTime >= nextTaunt && !bull.Celebrating) StartGiantTaunt();
            else StepGiant();
        }

        void TryGiantContact()
        {
            if (bull.RageFull || bull.Celebrating || bull.Recoiling || giantState == GiantState.Grip) return;
            if (bull.TauntLap || giantState == GiantState.Evade) return;
            var outward = Vector3.ProjectOnPlane(bull.Position - body.position, Vector3.up).normalized;
            if (outward == Vector3.zero) outward = -bull.Forward;
            if (Vector3.Dot(bull.Forward, outward) >= 0f) return;

            if (giantState == GiantState.Rest)
            {
                // The character faces local -Z, so local +Z is the back.
                if (bull.DashStep && Vector3.Dot(outward, backFacing * Vector3.forward) > 0f)
                {
                    giantState = GiantState.Guard;
                    model.ReleaseHorns();
                    TakeHit(bull.DashDirection);
                }
                return;
            }

            TauntZone.SetActive(false);
            model.Cape.SetActive(false);
            body.position = new Vector3(body.position.x, spawn.y, body.position.z);
            giantState = GiantState.Grip;
            giantDeadline = Time.fixedTime + settings.giantClashSeconds;
            body.rotation = Quaternion.LookRotation(-outward);
            bull.CatchHorns(body.position, outward, 1.25f + BodyRadius * BodyScale);
        }

        void StartGiantTaunt()
        {
            giantState = GiantState.Taunt;
            body.position = new Vector3(body.position.x, spawn.y, body.position.z);
            zoneCenter = body.position;
            zoneCenter.y = bull.Track.Center.y;
            nextTaunt = Time.fixedTime + settings.giantTauntInterval;
            tauntEnds = Time.fixedTimeAsDouble + settings.tauntDuration;
            model.Cape.SetActive(true);
            model.Pose(0f, 1f);
            TauntZone.transform.localScale = Vector3.zero;
            TauntZone.SetActive(false);
        }

        void TickGiantTaunt()
        {
            if (UpdateTauntZone(out float t))
            {
                if (t <= 0f) return;
                var axes = bull.Track.MarkingRadii * t;
                zoneCenter = Vector3.Lerp(body.position, bull.Track.Center, t);
                zoneCenter.y = bull.Track.Center.y;
                TauntZone.transform.localScale = new Vector3(axes.x, axes.y, 1f) * (2f / BodyScale);
                return;
            }
            if (bull.TauntLap)
            {
                if (!bull.RushingCape) return;
                float gap = Vector3.Dot(body.position - bull.Position, bull.RushDirection);
                if (gap > 1.5f + BodyRadius * BodyScale + bull.CapeRushSpeed * 0.2f) return;

                // The bull keeps its locked heading until the wall ends the rush.
                model.Cape.SetActive(false);
                giantState = GiantState.Evade;
                moveStarted = Time.fixedTime;
                from = body.position;
                var side = Vector3.Cross(Vector3.up, bull.RushDirection) * 4.5f;
                if (Vector3.Dot(from - bull.Track.Center, side) > 0f) side = -side;
                to = from + side;
                Dodged?.Invoke();
                return;
            }
            EndTaunt();
            giantState = GiantState.Guard;
        }
    }
}
