using UnityEngine;

namespace Lanternfall
{
    /// <summary>The light that keeps enemies away; burns oil and flickers as it runs low.</summary>
    public sealed class Lantern : MonoBehaviour
    {
        [Tooltip("Seconds of light from a full tank.")]
        [SerializeField] private float m_Fuel = 180f;

        [Tooltip("Fuel used per second at full brightness.")]
        [SerializeField] private float m_BurnRate = 1f;

        [SerializeField] private Light m_Light;
        [SerializeField] private Gradient m_FlameColor = new Gradient();

        [Tooltip("Intensity over the remaining fuel, 0 to 1.")]
        [SerializeField] private AnimationCurve m_Brightness = AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1f);

        [SerializeField] private ItemDefinition m_FuelItem;

        public void Refill(float seconds) => m_Fuel += seconds;
    }
}
