using UnityEngine;

namespace BullFighting
{
    sealed class MatadorDart : MonoBehaviour
    {
        MatadorTuning settings;
        Vector3 direction;
        float distanceLeft;

        public void Launch(MatadorTuning tuning, Vector3 origin, Vector3 heading, float range)
        {
            settings = tuning;
            direction = heading;
            distanceLeft = range;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            gameObject.SetActive(true);
        }

        void FixedUpdate()
        {
            float distance = Mathf.Min(distanceLeft, settings.dartSpeed * Time.fixedDeltaTime);
            // Sweep the whole step so the projectile can hit a moving bull or a thin wall.
            if (Physics.SphereCast(transform.position, 0.12f, direction, out RaycastHit hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody != null && hit.rigidbody.TryGetComponent(out BullMotor bull))
                    bull.ApplyDartLock(hit.point - hit.collider.bounds.center, direction, settings.dartTurnLockSeconds);
                gameObject.SetActive(false);
                return;
            }

            transform.position += direction * distance;
            distanceLeft -= distance;
            if (distanceLeft <= 0f) gameObject.SetActive(false);
        }
    }
}
