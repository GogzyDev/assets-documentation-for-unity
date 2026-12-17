using UnityEngine;

namespace Lanternfall
{
    /// <summary>A place enemies can appear.</summary>
    public sealed class SpawnPoint : MonoBehaviour
    {
        public enum Kind
        {
            Ground,
            Rooftop,
            Well,
        }

        [SerializeField] private Kind m_Kind;

        [Tooltip("Higher is used first.")]
        [SerializeField] private int m_Priority;
    }
}
