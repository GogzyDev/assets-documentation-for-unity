using UnityEngine;

namespace Lanternfall
{
    /// <summary>Spawns the night's waves at the spawn points furthest from the player.</summary>
    public sealed class WaveSpawner : MonoBehaviour
    {
        [SerializeField] private WaveConfig m_Night;
        [SerializeField] private SpawnPoint[] m_SpawnPoints = new SpawnPoint[0];

        [Tooltip("Never spawn closer than this to the player, in metres.")]
        [SerializeField] private float m_MinDistance = 15f;

        public void StartNight()
        {
        }
    }
}
