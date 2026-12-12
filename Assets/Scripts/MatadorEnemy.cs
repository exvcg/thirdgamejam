using UnityEngine;

namespace BullFighting
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class MatadorEnemy : MonoBehaviour
    {
        enum Motion { Hopping, Knockback, Airborne }
        const float BodyHeight = 0.9f;
        const float BodyRadius = 0.35f;
        Motion motion;
        BullMotor bull;
        MatadorTuning settings;
        Rigidbody body;
        CapsuleCollider hitbox;
        GameObject cape;
        Vector2 arenaRadii;
        Vector3 spawn, from, to;
        float nextTaunt, nextHop, moveStarted;
        int hopsInPattern;
        public int Health { get; private set; }

        public void Initialize(MatadorTuning tuning, BullMotor player, GameObject redCape, Vector2 radii)
        {
            settings = tuning;
            bull = player;
            cape = redCape;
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
            ResetEnemy();
        }

        public void ResetEnemy()
        {
            gameObject.SetActive(true);
            Health = Random.Range(settings.minimumHealth, Mathf.Max(settings.minimumHealth, settings.maximumHealth) + 1);
            body.position = spawn;
            cape.SetActive(false);
            nextTaunt = Time.fixedTime + settings.tauntInterval;
            StartHopping(spawn);
        }

        void StartHopping(Vector3 position)
        {
            motion = Motion.Hopping;
            hitbox.enabled = true;
            from = to = position;
            hopsInPattern = 0;
            moveStarted = Time.fixedTime - settings.hopInterval;
            nextHop = Time.fixedTime + settings.hopInterval;
        }

        void FixedUpdate()
        {
            switch (motion)
            {
                case Motion.Hopping:
                    if (Time.fixedTime >= nextTaunt)
                    {
                        if (!bull.Provoked) bull.BeginTaunt(transform, settings.ragePerTaunt);
                        nextTaunt = Time.fixedTime + settings.tauntInterval;
                    }
                    cape.SetActive(bull.Provoked);
                    Hop();
                    break;
                case Motion.Knockback:
                    var position = Vector3.MoveTowards(body.position, to, settings.knockbackSpeed * Time.fixedDeltaTime);
                    body.MovePosition(position);
                    if (position == to) BeginFlight();
                    break;
                case Motion.Airborne:
                    float t = MoveInArc(settings.flightSeconds, settings.flightHeight);
                    if (t >= 1f)
                    {
                        if (Health == 0) gameObject.SetActive(false);
                        else StartHopping(to);
                    }
                    break;
            }
        }

        void Hop()
        {
            if (Time.fixedTime >= nextHop)
            {
                from = to;
                float distance = settings.stepDistance;
                if (hopsInPattern == 2) distance *= settings.largeStepMultiplier;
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
                moveStarted = Time.fixedTime;
                nextHop = moveStarted + settings.hopInterval;
            }
            MoveInArc(settings.hopInterval * 0.7f, settings.hopHeight);
        }

        float MoveInArc(float duration, float height)
        {
            float t = Mathf.Clamp01((Time.fixedTime - moveStarted) / duration);
            Vector3 position = Vector3.Lerp(from, to, t);
            position.y += 4f * height * t * (1f - t);
            body.MovePosition(position);
            return t;
        }

        void OnTriggerEnter(Collider other)
        {
            if (motion != Motion.Hopping || other.attachedRigidbody == null ||
                other.attachedRigidbody.gameObject != bull.gameObject) return;

            Vector3 direction = bull.Velocity;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = bull.transform.forward;
            direction.Normalize();
            Health--;
            bull.EndTaunt();
            cape.SetActive(false);
            hitbox.enabled = false;
            motion = Motion.Knockback;
            // Sweep at wall height even if the bull caught the matador mid-hop.
            Vector3 origin = body.position;
            origin.y = spawn.y;
            float distance = 2f * arenaRadii.magnitude;
            foreach (var hit in Physics.SphereCastAll(origin, BodyRadius, direction, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody == null) distance = Mathf.Min(distance, hit.distance);
            }
            to = origin + direction * distance;
        }

        void BeginFlight()
        {
            motion = Motion.Airborne;
            moveStarted = Time.fixedTime;
            from = to;
            float radius = Mathf.Min(settings.landingRadius, Mathf.Min(arenaRadii.x, arenaRadii.y) - 1f);
            Vector2 landing = Random.insideUnitCircle * radius;
            to = transform.parent.position + new Vector3(landing.x, BodyHeight, landing.y);
        }
    }
}
