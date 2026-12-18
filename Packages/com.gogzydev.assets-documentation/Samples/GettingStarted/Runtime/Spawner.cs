using UnityEngine;

namespace AssetsDocumentation.Samples.GettingStarted
{
    /// <summary>Spawns an enemy from a <see cref="SpawnTable"/> at a fixed interval, up to a limit.</summary>
    public sealed class Spawner : MonoBehaviour
    {
        [Tooltip("The enemies to pick from.")]
        [SerializeField] private SpawnTable m_Table;

        [Tooltip("Seconds between spawns.")]
        [Min(0.1f)] [SerializeField] private float m_Interval = 5;

        [Tooltip("How many spawned enemies may be alive at once.")]
        [Min(1)] [SerializeField] private int m_MaxAlive = 3;

        private float m_NextSpawn;

        private void Update()
        {
            if (m_Table == null || Time.time < m_NextSpawn || transform.childCount >= m_MaxAlive)
            {
                return;
            }

            m_NextSpawn = Time.time + m_Interval;
            GameObject enemy = Pick();
            if (enemy != null)
            {
                Instantiate(enemy, transform.position, Quaternion.identity, transform);
            }
        }

        /// <summary>Picks an enemy at random, by weight.</summary>
        public GameObject Pick()
        {
            float total = 0;
            foreach (SpawnEntry entry in m_Table.Entries)
            {
                total += entry.Weight;
            }

            float roll = Random.value * total;
            foreach (SpawnEntry entry in m_Table.Entries)
            {
                roll -= entry.Weight;
                if (roll <= 0)
                {
                    return entry.Enemy;
                }
            }

            return null;
        }
    }
}
