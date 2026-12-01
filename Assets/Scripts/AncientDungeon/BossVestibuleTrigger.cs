using UnityEngine;

namespace AncientDungeon
{
    /// <summary>Opens the boss gate when the player walks into the golem vestibule.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class BossVestibuleTrigger : MonoBehaviour
    {
        public DoorController bossGate;
        public FlickerLight2D[] golemEyes;
        public float eyeBoost = 1.8f;
        bool _done;

        void OnTriggerEnter2D(Collider2D other)
        {
            if (_done || !other.CompareTag("Player")) return;
            _done = true;
            if (bossGate) bossGate.SetClosed(false);
            foreach (var e in golemEyes)
            {
                if (!e) continue;
                var l = e.GetComponent<UnityEngine.Rendering.Universal.Light2D>();
                e.enabled = false;           // restore base values
                l.intensity *= eyeBoost;
                e.enabled = true;
            }
        }
    }
}
