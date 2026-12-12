using UnityEngine;

namespace BullFighting
{
    [DefaultExecutionOrder(-10)] // Set the steering target before BullMotor's physics step.
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class MatadorEnemy : MonoBehaviour
    {
        public event System.Action Hit;
        public event System.Action Dodged;
        public bool InMotion => flight != null || flipping;
        bool flipping;
        Quaternion flipFacing;
        float tauntEnds;
        MatadorFlight flight;
        BullHitTuning hitSettings;
        const float BodyHeight = 0.9f;
        const float BodyRadius = 0.35f;

        BullMotor bull;
        MatadorTuning settings;
        Rigidbody body;
        CapsuleCollider hitbox;
        MatadorModel model;
        MatadorDashStreaks streaks;
        Vector2 arenaRadii;
        Vector3 spawn, from, to;
        float nextTaunt, nextHop, moveStarted;
        int hopsInPattern;
        public int Health { get; private set; }
        public int MaxHealth { get; private set; }
        public Vector3 HeadPosition => transform.position + Vector3.up * BodyHeight;

        internal void Initialize(MatadorTuning tuning, BullMotor player, MatadorModel visual, Vector2 radii, BullHitTuning hit)
        {
            settings = tuning;
            hitSettings = hit;
            bull = player;
            model = visual;
            arenaRadii = radii;
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            hitbox = GetComponent<CapsuleCollider>();
            hitbox.isTrigger = true;
            hitbox.radius = BodyRadius;
            hitbox.height = 2f * BodyHeight;
            spawn = body.position;
            streaks = new MatadorDashStreaks(transform);
            ResetEnemy();
        }

        public void ResetEnemy()
        {
            streaks.Stop();
            gameObject.SetActive(true);
            MaxHealth = Random.Range(settings.minimumHealth, Mathf.Max(settings.minimumHealth, settings.maximumHealth) + 1);
            Health = MaxHealth;
            body.position = spawn;
            body.rotation = Quaternion.identity;
            bull.EndTaunt();
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            BeginFight();
        }

        internal void BeginFight()
        {
            nextTaunt = Time.fixedTime + settings.tauntInterval;
            StartHopping(spawn);
        }

        void StartHopping(Vector3 position)
        {
            flight = null;
            flipping = false;
            hitbox.enabled = true;
            from = to = position;
            hopsInPattern = 0;
            moveStarted = Time.fixedTime - settings.hopInterval;
            nextHop = Time.fixedTime + settings.hopInterval;
        }

        void FixedUpdate()
        {
            if (flipping)
            {
                float t = MoveInArc(0.65f, 2.8f);
                float spin = Mathf.SmoothStep(0f, 360f, t);
                body.MoveRotation(flipFacing * Quaternion.AngleAxis(-spin, Vector3.right));
                if (t >= 1f) StartHopping(to);
                return;
            }
            if (flight != null)
            {
                body.MovePosition(flight.Position);
                if (Health == 0)
                    body.MoveRotation(Quaternion.AngleAxis(1080f * flight.Progress, flight.tumbleAxis));
                if (flight.Progress >= 1f)
                {
                    if (Health == 0)
                    {
                        flight = null;
                        gameObject.SetActive(false);
                    }
                    else StartHopping(flight.Position);
                }
                return;
            }
            if (bull.Provoked)
            {
                if (Time.fixedTime >= tauntEnds)
                {
                    EndTaunt();
                    StartHopping(body.position);
                }
                else FaceBull();
                return;
            }
            if (Time.fixedTime >= nextTaunt)
            {
                streaks.Stop();
                var mark = body.position;
                mark.y = spawn.y;
                body.MovePosition(mark);
                FaceBull();
                model.Cape.SetActive(true);
                model.Pose(0f, 1f);
                bull.BeginTaunt(mark);
                tauntEnds = Time.fixedTime + settings.tauntDuration;
                nextTaunt = Time.fixedTime + settings.tauntInterval;
                return;
            }
            Hop();
        }

        void FaceBull()
        {
            // The model faces local -Z.
            var away = body.position - bull.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f) body.MoveRotation(Quaternion.LookRotation(away));
        }

        void EndTaunt(int rageGain = 0)
        {
            model.Cape.SetActive(false);
            model.Pose(0f, 0f);
            bull.EndTaunt(rageGain);
        }

        void FlipOverBull()
        {
            flipping = true;
            hitbox.enabled = false;
            moveStarted = Time.fixedTime;
            from = body.position;
            flipFacing = Quaternion.LookRotation(bull.DashDirection);
            to = from - bull.DashDirection * 4f;
            var offset = to - transform.parent.position;
            float scale = new Vector2(offset.x / (arenaRadii.x - 1f), offset.z / (arenaRadii.y - 1f)).magnitude;
            if (scale > 1f)
            {
                to = transform.parent.position + offset / scale;
                to.y = spawn.y;
            }
            EndTaunt(settings.ragePerTaunt);
            Dodged?.Invoke();
        }

        void Hop()
        {
            if (Time.fixedTime >= nextHop)
            {
                from = to;
                float distance = settings.stepDistance;
                bool largeStep = hopsInPattern == 2;
                if (largeStep) distance *= settings.largeStepMultiplier;
                hopsInPattern = (hopsInPattern + 1) % 3;
                float angle = Random.value * Mathf.PI * 2f;
                var step = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                // Keep the entire hitbox inside the oval, including near the wall.
                var offset = from - transform.parent.position;
                Vector3 candidate = offset + step;
                float x = candidate.x / (arenaRadii.x - 1f);
                float z = candidate.z / (arenaRadii.y - 1f);
                if (x * x + z * z > 1f)
                    step = Vector3.ClampMagnitude(new Vector3(-offset.x, 0f, -offset.z), distance);
                to = from + step;
                if (largeStep) streaks.Play(step, settings.hopInterval * 0.7f);
                moveStarted = Time.fixedTime;
                nextHop = moveStarted + settings.hopInterval;
            }
            MoveInArc(settings.hopInterval * 0.7f, settings.hopHeight);
        }

        void LateUpdate() => streaks?.Tick(Time.deltaTime);

        float MoveInArc(float duration, float height)
        {
            float t = Mathf.Clamp01((Time.fixedTime - moveStarted) / duration);
            Vector3 position = Vector3.Lerp(from, to, t);
            position.y += 4f * height * t * (1f - t);
            body.MovePosition(position);
            return t;
        }

        void OnTriggerEnter(Collider other) => TryHit(other);
        void OnTriggerStay(Collider other) => TryHit(other);

        void TryHit(Collider other)
        {
            if (InMotion || !other.attachedRigidbody || other.attachedRigidbody.gameObject != bull.gameObject) return;
            if (!bull.DashStep) return;
            if (bull.Provoked)
            {
                FlipOverBull();
                return;
            }
            streaks.Stop();
            Health--;
            hitbox.enabled = false;
            var center = transform.parent.position + Vector3.up * BodyHeight;
            flight = new MatadorFlight(hitSettings, body.position, center, bull.DashDirection, arenaRadii,
                BodyRadius, knockout: Health == 0);
            bull.BeginCircle(flight);
            Hit?.Invoke();
        }
    }
}
