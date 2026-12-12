using UnityEngine;

namespace BullFighting
{
    public sealed partial class MatadorEnemy
    {
        enum GiantState { Guard, Grip, Rest, Taunt }
        GiantState giantState;
        float giantDeadline;
        Quaternion backFacing;
        bool IsGiant => Kind == Variant.Giant;
        internal float RestRemaining => IsGiant && giantState == GiantState.Rest
            ? Mathf.Max(0f, giantDeadline - Time.fixedTime) : 0f;

        void ResetGiant()
        {
            giantState = GiantState.Guard;
            nextTaunt = Time.fixedTime + settings.giantTauntInterval;
            model.ReleaseHorns();
            model.Cape.SetActive(false);
            TauntZone.SetActive(false);
            TauntZone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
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
            }

            body.MoveRotation(Facing(body.position));
            if (Time.fixedTime >= nextTaunt && !bull.Celebrating) StartGiantTaunt();
        }

        void TryGiantContact()
        {
            if (bull.RageFull || bull.Celebrating || bull.Recoiling || giantState == GiantState.Grip) return;
            if (!bull.DashStep && !bull.RushingCape) return;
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
            giantState = GiantState.Grip;
            giantDeadline = Time.fixedTime + settings.giantClashSeconds;
            body.rotation = Quaternion.LookRotation(-outward);
            bull.CatchHorns(body.position, outward, 1.25f + BodyRadius * BodyScale);
        }

        void StartGiantTaunt()
        {
            giantState = GiantState.Taunt;
            nextTaunt = Time.fixedTime + settings.giantTauntInterval;
            giantDeadline = Time.fixedTime + settings.tauntDuration;
            model.Cape.SetActive(true);
            model.Pose(0f, 1f);
            TauntZone.transform.localScale = Vector3.zero;
            TauntZone.SetActive(true);
        }

        void TickGiantTaunt()
        {
            if (TauntZone.activeSelf)
            {
                float t = Mathf.Clamp01(1f - (giantDeadline - Time.fixedTime) / settings.tauntDuration);
                var axes = bull.Track.MarkingRadii * t;
                TauntZone.transform.localScale = new Vector3(axes.x, axes.y, 1f) * (2f / BodyScale);
                if (!bull.TauntLap && bull.TouchesOval(body.position, axes))
                    bull.BeginTauntLap(body.position, hitSettings.lapSeconds);
                if (t < 1f) return;
                TauntZone.SetActive(false);
            }
            // Let the forced lap finish and catch the incoming charge instead of dodging.
            if (bull.TauntLap) return;
            EndTaunt();
            giantState = GiantState.Guard;
        }
    }
}
