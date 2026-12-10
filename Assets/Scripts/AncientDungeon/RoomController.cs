using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon
{
    /// <summary>
    /// Room flow: entering an uncleared combat/boss room closes its gates, spawns enemies,
    /// and reopens the gates once every spawned enemy is destroyed.
    /// Leave the prefab slots empty to run a short demo (gates close, then reopen).
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class RoomController : MonoBehaviour
    {
        public int roomId;
        public string kind;      // lobby | combat | trader | boss
        public string tier;      // easy | medium | hard
        public int enemyCount;
        public float ambient = 0.7f;
        [Tooltip("Themed rooms: the global light fades to this colour while the player is inside.")]
        public bool tintAmbient;
        public Color ambientColor = Color.white;
        public string theme;     // "" | forest | lava ...

        public DoorController[] doors;
        public Transform[] enemySpawns;

        [Header("Prefabs (optional)")]
        public GameObject[] enemyPrefabs;
        public GameObject bossPrefab;
        public GameObject traderPrefab;

        [Header("Special points")]
        public Transform bossSpawn;
        [Tooltip("Spawn pillar at the room centre; enemy spawn points ring around it.")]
        public Transform spawner;
        public UnityEngine.Rendering.Universal.Light2D spawnerLight;
        public float spawnerFlare = 3f;
        public Transform traderPoint;
        public Transform[] shopItemPoints;
        public GameObject[] revealAfterBoss; // portal + chest

        [Tooltip("Without prefabs: how long the gates stay closed in the demo.")]
        public float demoDuration = 2f;

        public bool ExternalEncounter { get; set; }
        public bool Cleared { get; private set; }
        readonly List<GameObject> _alive = new();
        bool _running;

        void Start()
        {
            if (kind == "trader" && traderPrefab && traderPoint)
                Instantiate(traderPrefab, traderPoint.position, Quaternion.identity, transform);
            if (kind != "combat" && kind != "boss") Cleared = true;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;
            if (AmbientController.Instance) AmbientController.Instance.Enter(this);
            if (!ExternalEncounter && !Cleared && !_running) StartCoroutine(Encounter());
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (other.CompareTag("Player") && AmbientController.Instance) AmbientController.Instance.Exit(this);
        }

        IEnumerator Encounter()
        {
            _running = true;
            SetDoors(true);
            if (spawnerLight) StartCoroutine(FlareSpawner());
            yield return new WaitForSeconds(0.4f);

            if (kind == "boss")
            {
                if (bossPrefab && bossSpawn) _alive.Add(Instantiate(bossPrefab, bossSpawn.position, Quaternion.identity));
            }
            else if (enemyPrefabs != null && enemyPrefabs.Length > 0)
            {
                foreach (var p in enemySpawns)
                {
                    var prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
                    if (prefab) _alive.Add(Instantiate(prefab, p.position, Quaternion.identity));
                }
            }

            if (_alive.Count == 0)
            {
                Debug.Log($"[{name}] No enemy prefab assigned - demo mode, gates reopen in {demoDuration}s.", this);
                yield return new WaitForSeconds(demoDuration);
            }
            else
            {
                while (_alive.Exists(e => e != null)) yield return new WaitForSeconds(0.25f);
            }

            Cleared = true;
            _running = false;
            SetDoors(false);
            if (kind == "boss")
                foreach (var go in revealAfterBoss) if (go) go.SetActive(true);
        }

        /// <summary>The spawn pillar's rune light flares up while enemies emerge, then settles.</summary>
        IEnumerator FlareSpawner()
        {
            var fl = spawnerLight.GetComponent<FlickerLight2D>();
            if (!fl) yield break;
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { fl.boost = Mathf.Lerp(1f, spawnerFlare, t / 0.3f); yield return null; }
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { fl.boost = Mathf.Lerp(spawnerFlare, 1f, t / 1.5f); yield return null; }
            fl.boost = 1f;
        }

        void SetDoors(bool closed)
        {
            foreach (var d in doors) if (d) d.SetClosed(closed);
        }
    }
}
