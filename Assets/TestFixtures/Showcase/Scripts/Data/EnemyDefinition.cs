using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lanternfall
{
    /// <summary>Stats shared by every enemy of one kind; prefabs point to one of these.</summary>
    [CreateAssetMenu(menuName = "Lanternfall/Enemy")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        /// <summary>A damage multiplier for one damage type.</summary>
        [Serializable]
        public struct Resistance
        {
            public DamageType Type;
            [Tooltip("0.5 halves the damage, 2 doubles it.")]
            public float Multiplier;
        }

        [SerializeField] private string m_DisplayName = "Enemy";
        [SerializeField] private float m_MaxHealth = 50f;

        [Tooltip("Metres per second while chasing.")]
        [SerializeField] private float m_MoveSpeed = 3.5f;

        [SerializeField] private float m_Damage = 8f;

        [Tooltip("Enemies flee from lantern light brighter than this.")]
        [Range(0f, 1f)]
        [SerializeField] private float m_FearOfLight = 0.6f;

        [SerializeField] private List<Resistance> m_Resistances = new List<Resistance>();
        [SerializeField] private LootTable m_Loot;
        [SerializeField] private GameObject m_Prefab;

        public float MaxHealth => m_MaxHealth;
        public GameObject Prefab => m_Prefab;
    }
}
