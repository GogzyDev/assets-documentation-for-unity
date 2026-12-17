using UnityEngine;

namespace Lanternfall
{
    /// <summary>A safe spot: heals the player nearby and refills the lantern.</summary>
    public sealed class Campfire : MonoBehaviour
    {
        [SerializeField] private float m_HealRadius = 4f;
        [SerializeField] private float m_HealPerSecond = 5f;
        [SerializeField] private bool m_RefillsLantern = true;
        [SerializeField] private ParticleSystem m_Embers;
    }
}
