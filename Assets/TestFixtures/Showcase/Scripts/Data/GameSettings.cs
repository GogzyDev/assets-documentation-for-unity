using UnityEngine;

namespace Lanternfall
{
    /// <summary>Global tuning, loaded once at startup from Resources.</summary>
    [CreateAssetMenu(menuName = "Lanternfall/Game Settings")]
    public sealed class GameSettings : ScriptableObject
    {
        [SerializeField] private Difficulty m_Difficulty = Difficulty.Normal;

        [Tooltip("Real-time minutes from dusk to dawn.")]
        [SerializeField] private float m_NightLength = 12f;

        [SerializeField] private Color m_FogColor = new Color(0.12f, 0.14f, 0.22f);

        [Tooltip("Mouse look sensitivity, horizontal and vertical.")]
        [SerializeField] private Vector2 m_LookSensitivity = new Vector2(2f, 1.5f);

        [SerializeField] private bool m_Permadeath;
    }
}
