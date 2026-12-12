using UnityEngine;

namespace BullFighting
{
    sealed class BullHoofDust
    {
        readonly BullMotor motor;
        readonly ParticleSystem weak, medium, strong;
        readonly Transform[,] feet = new Transform[2, 2];
        int diagonal;
        float distanceToStep;

        public BullHoofDust(BullMotor motor)
        {
            this.motor = motor;
            weak = Create("Weak");
            medium = Create("Medium");
            strong = Create("Strong");
        }

        ParticleSystem Create(string strength)
        {
            var prefab = Resources.Load<ParticleSystem>("HoofDust/HoofDust" + strength);
            var system = Object.Instantiate(prefab, motor.transform);
            // Reuse one world-space emitter per strength. Footfalls trigger the prefab's burst manually.
            var emission = system.emission;
            emission.enabled = false;
            var main = system.main;
            main.loop = true;
            system.Play();
            return system;
        }

        public void RegisterFoot(Transform foot, int side, int leg)
        {
            feet[side == leg ? 0 : 1, side < 0 ? 0 : 1] = foot;
        }

        public void Tick(float dt)
        {
            float speed = motor.Speed;
            if (dt <= 0f || speed < 0.35f) return;
            distanceToStep -= speed * dt;
            if (distanceToStep > 0f) return;

            float ratio = speed / Mathf.Max(0.1f, motor.tuning.maxSpeed);
            var system = motor.Dashing || ratio >= 0.8f ? strong : ratio >= 0.3f ? medium : weak;
            int count = Mathf.RoundToInt(system.emission.GetBurst(0).count.constantMax);
            for (int i = 0; i < 2; i++)
            {
                var foot = feet[diagonal, i];
                var position = foot.TransformPoint(new Vector3(0f, -0.5f, 0f));
                var outward = motor.transform.right * (i == 0 ? -1f : 1f);
                var direction = outward - motor.Velocity.normalized * 0.75f;
                system.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
                system.Emit(count);
            }
            diagonal ^= 1;
            distanceToStep += Mathf.Lerp(0.65f, 1.1f, ratio);
            distanceToStep = Mathf.Max(0f, distanceToStep);
        }

        public void Clear()
        {
            weak.Clear();
            medium.Clear();
            strong.Clear();
            diagonal = 0;
            distanceToStep = 0f;
        }
    }
}
