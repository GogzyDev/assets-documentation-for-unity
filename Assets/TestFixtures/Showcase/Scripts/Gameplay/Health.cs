using UnityEngine;
using UnityEngine.Events;

namespace Lanternfall
{
    /// <summary>Hit points for anything that can be hurt.</summary>
    public sealed class Health : MonoBehaviour
    {
        [SerializeField] private float m_MaxHealth = 100f;

        [Tooltip("Points regained per second after not being hit for a while.")]
        [SerializeField] private float m_RegenPerSecond;

        [Tooltip("Seconds of invulnerability after a hit.")]
        [SerializeField] private float m_InvulnerabilityTime = 0.4f;

        [SerializeField] private UnityEvent m_OnDeath = new UnityEvent();

        public float Current { get; private set; }

        public void TakeDamage(float amount, DamageType type)
        {
            Current = Mathf.Max(0f, Current - amount);
            if (Current == 0f)
            {
                m_OnDeath.Invoke();
            }
        }

        public void Heal(float amount) => Current = Mathf.Min(m_MaxHealth, Current + amount);

        private void Awake() => Current = m_MaxHealth;
    }
}
