using UnityEngine;

namespace BullFighting
{
    public sealed class BullTauntMark : MonoBehaviour
    {
        [SerializeField] Vector2 screenOffset = new Vector2(0.38f, 0.68f);
        [SerializeField, Min(0.01f)] float minSize = 0.68f;
        [SerializeField, Min(0.01f)] float maxSize = 1.08f;
        [SerializeField, Min(0.05f)] float pulseSeconds = 0.44f;
        float phase;

        void OnEnable()
        {
            phase = 0f;
            transform.localScale = Vector3.one * minSize;
        }

        void Update()
        {
            phase = Mathf.Repeat(phase + Time.deltaTime / pulseSeconds, 1f);
            float pulse = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            transform.localScale = Vector3.one * Mathf.Lerp(minSize, maxSize, pulse);
        }

        public void Follow(bool provoked, Transform head, Transform view)
        {
            if (gameObject.activeSelf != provoked) gameObject.SetActive(provoked);
            if (!provoked) return;

            // Keep the mark above the horns in screen space, even from directly overhead.
            var position = head.position + view.right * screenOffset.x + view.up * screenOffset.y - view.forward;
            transform.SetPositionAndRotation(position, view.rotation);
        }
    }
}
