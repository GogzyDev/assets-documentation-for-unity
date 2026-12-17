using UnityEngine;

namespace Lanternfall
{
    /// <summary>An item lying in the world, picked up on touch.</summary>
    public sealed class Pickup : MonoBehaviour
    {
        [SerializeField] private ItemDefinition m_Item;
        [Min(1)]
        [SerializeField] private int m_Amount = 1;

        [Tooltip("Seconds before it respawns. 0 never respawns.")]
        [SerializeField] private float m_Respawn;
    }
}
