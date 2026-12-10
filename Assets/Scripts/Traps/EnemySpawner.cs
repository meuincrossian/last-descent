using UnityEngine;
using UnityEngine.Rendering;

namespace AncientDungeon.Traps
{
    /// <summary>Spawns test enemies on a timer so traps can be tried out. Alternates between enemy types.</summary>
    public class EnemySpawner : MonoBehaviour
    {
        [System.Serializable]
        public class EnemyType
        {
            public string name = "Goblin";
            public Texture2D walkSheet, deathSheet;
            public float hp = 40f, speed = 1.6f, walkFps = 10f, feetPivot = 0.33f;
        }

        public EnemyType[] types;
        public Transform[] waypoints;
        public float interval = 2.5f;
        public int maxAlive = 12;
        public Sprite whiteSprite;

        float _next;
        int _count;

        public int Killed { get; private set; }
        public int Escaped { get; private set; }

        void Update()
        {
            if (types == null || types.Length == 0 || waypoints == null || waypoints.Length < 2) return;
            if (Time.time < _next || Health.All.Count >= maxAlive) return;
            _next = Time.time + interval;
            Spawn(types[_count++ % types.Length]);
        }

        void Spawn(EnemyType t)
        {
            var go = new GameObject(t.name);
            go.layer = LayerMask.NameToLayer(MapLayers.Enemy) >= 0 ? LayerMask.NameToLayer(MapLayers.Enemy) : 0;
            go.transform.position = waypoints[0].position;
            go.AddComponent<SortingGroup>().sortingLayerName = MapLayers.SortObjects;
            go.AddComponent<YSortOrder>().dynamic = true;

            var body = new GameObject("Body").AddComponent<SpriteRenderer>();
            body.transform.SetParent(go.transform, false);

            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.3f;
            col.offset = new Vector2(0f, 0.2f);

            var health = go.AddComponent<Health>();
            health.ResetHealth(t.hp);

            var enemy = go.AddComponent<TrapEnemy>();
            enemy.walkSheet = t.walkSheet;
            enemy.deathSheet = t.deathSheet;
            enemy.speed = t.speed;
            enemy.walkFps = t.walkFps;
            enemy.feetPivot = t.feetPivot;
            enemy.body = body;
            enemy.path = new Vector2[waypoints.Length];
            for (int i = 0; i < waypoints.Length; i++) enemy.path[i] = waypoints[i].position;

            // health bar
            var bar = new GameObject("HpBar").transform;
            bar.SetParent(go.transform, false);
            bar.localPosition = new Vector3(0f, 1.25f, 0f);
            bar.localScale = new Vector3(0.8f, 0.09f, 1f);
            var bg = bar.gameObject.AddComponent<SpriteRenderer>();
            bg.sprite = whiteSprite; bg.color = new Color(0.05f, 0.05f, 0.08f, 0.9f); bg.sortingOrder = 10;
            var fill = new GameObject("Fill").AddComponent<SpriteRenderer>();
            fill.transform.SetParent(bar, false);
            fill.sprite = whiteSprite; fill.sortingOrder = 11;
            enemy.hpBar = bar;
            enemy.hpFill = fill.transform;

            health.Died += _ => Killed++;
        }
    }
}
