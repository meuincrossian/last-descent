using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>Forwards trigger callbacks from a child hitbox (saw blade, axe head) to its <see cref="ContactTrap"/>.</summary>
    [RequireComponent(typeof(Collider2D))]
    public class TrapTriggerRelay : MonoBehaviour
    {
        [SerializeField] private ContactTrap _trap;

        private void Awake()
        {
            if (!_trap) _trap = GetComponentInParent<ContactTrap>();
        }

        private void OnTriggerEnter2D(Collider2D other) { if (_trap) _trap.HandleTriggerEnter(other); }
        private void OnTriggerExit2D(Collider2D other) { if (_trap) _trap.HandleTriggerExit(other); }
    }
}
