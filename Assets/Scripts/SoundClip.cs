using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Sound Clip")]
    public sealed class SoundClip : ScriptableObject
    {
        [Tooltip("Played in sequence. Add variations for repeated sounds such as hoofbeats.")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.7f;
        [Range(0.5f, 1.5f)] public float basePitch = 1f;
        [Range(0f, 0.2f)] public float pitchVariation;
        [Tooltip("Minimum real time in seconds between plays, including during hit stop.")]
        [Min(0f)] public float minimumInterval;
    }
}
