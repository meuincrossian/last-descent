using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>Bolt fired by <see cref="CrossbowTower"/>: flies straight, hurts the first enemy it touches, stops at walls.</summary>
    public class CrossbowBolt : MonoBehaviour
    {
        Vector2 _dir;
        float _speed, _damage, _life;
        static int _wallMask = -1;

        public static void Fire(Sprite sprite, Vector3 from, Vector2 dir, float speed, float damage, float range)
        {
            var go = new GameObject("Bolt");
            go.transform.position = from;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.right, dir);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = MapLayers.SortObjects;
            sr.sortingOrder = 32000;
            var b = go.AddComponent<CrossbowBolt>();
            b._dir = dir.normalized;
            b._speed = speed;
            b._damage = damage;
            b._life = range / speed;
        }

        void Update()
        {
            if (_wallMask < 0) _wallMask = LayerMask.GetMask(MapLayers.Wall, MapLayers.Cover, MapLayers.Door);
            float step = _speed * Time.deltaTime;
            Vector2 p = transform.position;

            var wall = Physics2D.Raycast(p, _dir, step, _wallMask);
            foreach (var hit in Physics2D.CircleCastAll(p, 0.15f, _dir, step))
            {
                var h = hit.collider.GetComponentInParent<Health>();
                if (h && !h.IsDead && (!wall || hit.distance <= wall.distance))
                {
                    h.TakeDamage(_damage);
                    Destroy(gameObject);
                    return;
                }
            }
            if (wall) { Destroy(gameObject); return; }

            transform.position = p + _dir * step;
            _life -= Time.deltaTime;
            if (_life <= 0f) Destroy(gameObject);
        }
    }
}
