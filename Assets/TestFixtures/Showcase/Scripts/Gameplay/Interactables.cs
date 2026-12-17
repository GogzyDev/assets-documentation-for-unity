using UnityEngine;

namespace Lanternfall
{
    /// <summary>Something the player can use with the interact key.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        [Tooltip("Shown next to the crosshair.")]
        [SerializeField] private string m_Prompt = "Use";

        public abstract void Interact(PlayerController player);
    }
}
