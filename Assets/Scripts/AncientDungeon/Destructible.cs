using UnityEngine;

namespace AncientDungeon
{
    /// <summary>Crate / barrel / sack / pot. Breaks after enough hits; explosive barrels damage everything nearby.</summary>
    public class Destructible : MonoBehaviour
    {
        public int hp = 3;
        public bool explosive;
        public float explosionRadius = 1.75f;
        public int explosionDamage = 4;
        public GameObject breakEffect;

        bool _dead;

        /// <summary>Called via SendMessage or directly by weapons.</summary>
        public void TakeDamage(int amount)
        {
            if (_dead) return;
            hp -= amount;
            if (hp <= 0) Break();
        }

        void Break()
        {
            _dead = true;
            if (breakEffect) Instantiate(breakEffect, transform.position, Quaternion.identity);
            if (explosive)
            {
                foreach (var c in Physics2D.OverlapCircleAll(transform.position + Vector3.up * 0.5f, explosionRadius))
                    if (c.transform.root != transform.root)
                        c.SendMessageUpwards("TakeDamage", explosionDamage, SendMessageOptions.DontRequireReceiver);
            }
            Destroy(gameObject);
        }
    }
}
