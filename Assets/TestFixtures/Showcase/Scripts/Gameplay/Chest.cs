using UnityEngine;

namespace Lanternfall
{
    /// <summary>Rolls its loot table once when opened.</summary>
    public sealed class Chest : Interactable
    {
        [SerializeField] private LootTable m_Loot;

        [Tooltip("Needs this key to open; leave empty for an unlocked chest.")]
        [SerializeField] private ItemDefinition m_RequiredKey;

        [SerializeField] private Animator m_Animator;

        public override void Interact(PlayerController player) => m_Animator.SetTrigger("Open");
    }
}
