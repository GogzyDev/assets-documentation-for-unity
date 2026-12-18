using System;
using System.Collections.Generic;
using UnityEngine;

namespace AssetsDocumentation.Samples.GettingStarted
{
    /// <summary>Which enemies a <see cref="Spawner"/> picks from, and how often each is picked.</summary>
    [CreateAssetMenu(menuName = "Assets Documentation Sample/Spawn Table")]
    public sealed class SpawnTable : ScriptableObject
    {
        [SerializeField] private List<SpawnEntry> m_Entries = new List<SpawnEntry>();

        /// <summary>The enemies and their weights.</summary>
        public IReadOnlyList<SpawnEntry> Entries => m_Entries;
    }

    /// <summary>One enemy of a <see cref="SpawnTable"/>.</summary>
    [Serializable]
    public sealed class SpawnEntry
    {
        [Tooltip("The prefab to spawn.")]
        [SerializeField] private GameObject m_Enemy;

        [Tooltip("How likely this enemy is to be picked, relative to the others.")]
        [Min(0)] [SerializeField] private float m_Weight = 1;

        /// <summary>The prefab to spawn.</summary>
        public GameObject Enemy => m_Enemy;

        /// <summary>How likely this enemy is to be picked, relative to the others.</summary>
        public float Weight => m_Weight;
    }
}
