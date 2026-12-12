using UnityEngine;

namespace BullFighting
{
    [CreateAssetMenu(menuName = "Bull Fighting/Matador Sequence")]
    public sealed class MatadorSequence : ScriptableObject
    {
        public MatadorDefinition[] stages = System.Array.Empty<MatadorDefinition>();
        public string victoryTitle = "CLEAR!";
        [Tooltip("Duration of the full victory lap, in seconds.")]
        [Min(1f)] public float victorySeconds = 2.5f;

        public int FindStage(int start, MatadorEnemy.Variant? variant = null)
        {
            for (int i = start; i < stages.Length; i++)
                if (stages[i] && (!variant.HasValue || stages[i].variant == variant.Value)) return i;
            return -1;
        }
    }
}
