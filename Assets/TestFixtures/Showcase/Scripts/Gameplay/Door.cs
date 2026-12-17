using UnityEngine;

namespace Lanternfall
{
    /// <summary>Opens away from the player; enemies can break it.</summary>
    public sealed class Door : Interactable
    {
        [SerializeField] private bool m_Locked;
        [SerializeField] private ItemDefinition m_Key;

        [Tooltip("Hits before enemies break through. 0 makes it unbreakable.")]
        [SerializeField] private int m_Durability = 6;

        [SerializeField] private AudioClip m_CreakSound;

        public override void Interact(PlayerController player)
        {
        }
    }
}
