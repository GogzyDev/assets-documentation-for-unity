using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lanternfall
{
    /// <summary>What a chest or an enemy drops: weighted entries rolled when it opens or dies.</summary>
    [CreateAssetMenu(menuName = "Lanternfall/Loot Table")]
    public sealed class LootTable : ScriptableObject
    {
        /// <summary>One possible drop.</summary>
        [Serializable]
        public struct Entry
        {
            public ItemDefinition Item;
            public int Min;
            public int Max;
            [Tooltip("Relative chance against the other entries.")]
            public float Weight;
        }

        [Tooltip("How many entries are rolled.")]
        [SerializeField] private Vector2Int m_Rolls = new Vector2Int(1, 2);

        [SerializeField] private List<Entry> m_Entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => m_Entries;
    }
}
