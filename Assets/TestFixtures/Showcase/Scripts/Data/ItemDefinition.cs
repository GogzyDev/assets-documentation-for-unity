using UnityEngine;

namespace Lanternfall
{
    /// <summary>Anything the player can carry: shared data for every item in the inventory.</summary>
    [CreateAssetMenu(menuName = "Lanternfall/Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Name shown in the inventory and pickup prompts.")]
        [SerializeField] private string m_DisplayName = "New Item";

        [Tooltip("Icon from the UI atlas.")]
        [SerializeField] private Sprite m_Icon;

        [SerializeField] private Rarity m_Rarity;

        [Tooltip("How many fit in one inventory slot.")]
        [Min(1)]
        [SerializeField] private int m_StackSize = 1;

        [Tooltip("Price at the merchant, in silver coins.")]
        [SerializeField] private int m_Value = 5;

        [TextArea]
        [SerializeField] private string m_Description;

        public string DisplayName => m_DisplayName;
        public Sprite Icon => m_Icon;
        public int StackSize => m_StackSize;
    }
}
