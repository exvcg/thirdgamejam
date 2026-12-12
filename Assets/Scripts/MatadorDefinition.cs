using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Matador Definition")]
    public sealed class MatadorDefinition : ScriptableObject
    {
        public MatadorEnemy.Variant variant;
        public string displayName;
        [Tooltip("Spawn two basic matadors together.")]
        public bool twins;

        [Tooltip("Leave empty to use the arena's default tuning.")]
        public MatadorTuning tuning;
    }
}
