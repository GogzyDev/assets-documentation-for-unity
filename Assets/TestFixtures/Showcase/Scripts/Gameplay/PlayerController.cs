using UnityEngine;

namespace Lanternfall
{
    /// <summary>First-person movement for the lantern keeper.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Tooltip("Walking speed in metres per second.")]
        [SerializeField] private float m_MoveSpeed = 4f;

        [SerializeField] private float m_SprintMultiplier = 1.6f;

        [Tooltip("Metres.")]
        [SerializeField] private float m_JumpHeight = 1.1f;

        [SerializeField] private LayerMask m_GroundMask = 1;
        [SerializeField] private Transform m_CameraPivot;

        [Tooltip("One is picked at random each step.")]
        [SerializeField] private AudioClip[] m_Footsteps = new AudioClip[0];

        [SerializeField] private WeaponDefinition m_StartingWeapon;

        public void Teleport(Vector3 position) => transform.position = position;
    }
}
