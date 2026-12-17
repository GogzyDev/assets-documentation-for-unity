using UnityEngine;

namespace Lanternfall
{
    /// <summary>Patrols, chases the player and flees from bright light.</summary>
    public sealed class EnemyBrain : MonoBehaviour
    {
        public enum State
        {
            Idle,
            Patrol,
            Chase,
            Flee,
        }

        [SerializeField] private EnemyDefinition m_Definition;
        [SerializeField] private State m_StartState = State.Patrol;

        [Tooltip("Metres at which it notices the player.")]
        [SerializeField] private float m_AggroRadius = 9f;

        [SerializeField] private Transform[] m_PatrolPoints = new Transform[0];
    }
}
