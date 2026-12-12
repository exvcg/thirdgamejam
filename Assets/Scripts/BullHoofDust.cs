using UnityEngine;

namespace BullFighting
{
    sealed class BullHoofDust
    {
        readonly BullMotor motor;
        readonly ParticleSystem weak, medium, strong;
        readonly Transform[,] feet = new Transform[2, 2];
        float distanceToStep;
        bool wasBraking;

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

        public void Tick(float dt, int landedPair)
        {
            float speed = motor.Speed;
            if (motor.Braking && !wasBraking) distanceToStep = 0f;
            wasBraking = motor.Braking;
            if (dt <= 0f || speed < 0.35f) return;
            if (motor.Braking)
            {
                distanceToStep -= speed * dt;
                if (distanceToStep > 0f) return;
                distanceToStep = Mathf.Max(0f, distanceToStep + 0.32f);
            }
            else if (landedPair < 0) return;

            float ratio = speed / Mathf.Max(0.1f, motor.MaxSpeed);
            var system = motor.Braking || motor.Dashing || ratio >= 0.8f ? strong : ratio >= 0.3f ? medium : weak;
            int count = Mathf.RoundToInt(system.emission.GetBurst(0).count.constantMax);
            for (int i = 0; i < 2; i++)
            {
                // Both front hooves dig in together during a skid.
                var foot = feet[motor.Braking ? 1 - i : landedPair, i];
                var position = foot.TransformPoint(new Vector3(0f, -0.5f, 0f));
                var outward = motor.transform.right * (i == 0 ? -1f : 1f);
                var direction = outward - motor.Velocity.normalized * 0.75f;
                system.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
                system.Emit(count);
            }
        }

        public void Stamp(int pair) => EmitStep(medium, pair, motor.transform.forward);

        void EmitStep(ParticleSystem system, int pair, Vector3 forward)
        {
            int count = Mathf.RoundToInt(system.emission.GetBurst(0).count.constantMax);
            for (int i = 0; i < 2; i++)
            {
                var foot = feet[pair, i];
                var position = foot.TransformPoint(new Vector3(0f, -0.5f, 0f));
                var outward = motor.transform.right * (i == 0 ? -1f : 1f);
                var direction = outward - forward * 0.75f;
                system.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
                system.Emit(count);
            }
        }

        public void Clear()
        {
            weak.Clear();
            medium.Clear();
            strong.Clear();
            wasBraking = false;
            distanceToStep = 0f;
        }
    }
}
