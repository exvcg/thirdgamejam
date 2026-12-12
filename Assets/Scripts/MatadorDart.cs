using UnityEngine;

namespace BullFighting
{
    sealed class MatadorDart : MonoBehaviour
    {
        const float HitRadius = 0.36f;
        LineRenderer aim;
        MatadorTuning settings;
        Vector3 direction;
        float distanceLeft;

        internal static MatadorDart Create(Transform parent, Material color)
        {
            var dart = new GameObject("Matador dart").AddComponent<MatadorDart>();
            dart.transform.SetParent(parent, false);
            dart.transform.localScale = Vector3.one * 2f;
            var shaft = BullArenaPrototype.Shape("Dart", PrimitiveType.Capsule, dart.transform,
                Vector3.back * 0.2f, new Vector3(0.09f, 0.27f, 0.09f), color);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            dart.gameObject.SetActive(false);
            dart.aim = new GameObject("Dart aim").AddComponent<LineRenderer>();
            dart.aim.transform.SetParent(parent, false);
            dart.aim.sharedMaterial = color;
            dart.aim.widthMultiplier = 0.08f;
            dart.aim.positionCount = 2;
            dart.aim.enabled = false;
            return dart;
        }

        internal void Aim(Vector3 origin, Vector3 offset)
        {
            direction = offset.normalized;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            aim.SetPosition(0, origin);
            aim.SetPosition(1, origin + offset);
            aim.enabled = true;
        }

        internal void HideAim() => aim.enabled = false;

        internal void Launch(MatadorTuning tuning, float range)
        {
            settings = tuning;
            distanceLeft = range;
            gameObject.SetActive(true);
        }

        void FixedUpdate()
        {
            float distance = Mathf.Min(distanceLeft, settings.dartSpeed * Time.fixedDeltaTime);
            // Sweep the whole step so the projectile can hit a moving bull or a thin wall.
            if (Physics.SphereCast(transform.position, HitRadius, direction, out RaycastHit hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody != null && hit.rigidbody.TryGetComponent(out BullMotor bull))
                    bull.ApplyConfusion(settings.confusionSeconds);
                gameObject.SetActive(false);
                return;
            }

            transform.position += direction * distance;
            distanceLeft -= distance;
            if (distanceLeft <= 0f) gameObject.SetActive(false);
        }
    }
}
