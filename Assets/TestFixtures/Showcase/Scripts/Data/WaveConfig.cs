using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lanternfall
{
    /// <summary>The enemies of one night, wave by wave.</summary>
    [CreateAssetMenu(menuName = "Lanternfall/Wave Config")]
    public sealed class WaveConfig : ScriptableObject
    {
        /// <summary>A group of enemies spawned together.</summary>
        [Serializable]
        public sealed class Wave
        {
            public EnemyDefinition Enemy;
            public int Count = 3;
            [Tooltip("Seconds after the previous wave.")]
            public float Delay = 20f;
        }

        [SerializeField] private List<Wave> m_Waves = new List<Wave>();

        [Tooltip("Played when the last wave is cleared.")]
        [SerializeField] private AudioClip m_DawnSting;

        public IReadOnlyList<Wave> Waves => m_Waves;
    }
}
