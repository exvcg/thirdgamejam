using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Camera Tuning")]
    public sealed class BullCameraTuning : ScriptableObject
    {
        [Tooltip("Half the visible height. Smaller values zoom in.")]
        [Range(3f, 20f)] public float orthographicSize = 5f;
        [Header("Dash zoom")]
        [Tooltip("Fraction of the normal view height during a dash. 1 disables zoom.")]
        [Range(0.5f, 1f)] public float dashZoomMultiplier = 0.88f;
        [Range(0f, 1f)] public float dashZoomSeconds = 0.25f;
        [Header("Follow")]
        [Range(35f, 90f)] public float pitch = 62f;
        [Tooltip("Seconds to smooth camera movement. Zero follows immediately.")]
        [Range(0f, 0.6f)] public float smoothTime = 0.14f;
        [Tooltip("Maximum distance toward the cursor in world units.")]
        [Range(0f, 5f)] public float mouseLookAhead = 1.6f;
        [Tooltip("Seconds of travel to preview in keyboard mode.")]
        [Range(0f, 0.5f)] public float lookAheadTime = 0.22f;
        [Tooltip("Maximum distance along the current velocity in keyboard mode.")]
        [Range(0f, 5f)] public float keyboardLookAhead = 1.6f;
    }
}
