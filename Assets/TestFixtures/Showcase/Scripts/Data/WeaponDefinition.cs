using UnityEngine;

namespace Lanternfall
{
    /// <summary>An item the player can attack with.</summary>
    [CreateAssetMenu(menuName = "Lanternfall/Weapon")]
    public sealed class WeaponDefinition : ItemDefinition
    {
        [Tooltip("Damage per hit before resistances.")]
        [SerializeField] private float m_Damage = 10f;

        [Tooltip("Hits per second.")]
        [Range(0.2f, 4f)]
        [SerializeField] private float m_AttackRate = 1.2f;

        [SerializeField] private DamageType m_DamageType;

        [Tooltip("Played on the player's upper body layer.")]
        [SerializeField] private AnimationClip m_AttackAnimation;

        public float Damage => m_Damage;
        public DamageType DamageType => m_DamageType;
    }
}
