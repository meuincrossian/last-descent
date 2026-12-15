using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AncientDungeon.Traps
{
    /// <summary>
    /// Lets the player place traps on the floor grid.
    /// 1-6 (or mouse wheel) picks a trap, left click places it, right click removes the trap under the cursor.
    /// </summary>
    public class TrapPlacer : MonoBehaviour
    {
        [System.Serializable]
        public class TrapOption
        {
            public string name;
            [TextArea] public string description;
            public GameObject prefab;
            public Sprite icon;
            [Tooltip("Tiles the trap occupies to the right of the clicked cell, e.g. 3 for the saw rail.")]
            public int width = 1;
        }

        public TrapOption[] options;
        public Tilemap floor;
        public Tilemap walls;
        public Transform trapsRoot;
        public SpriteRenderer cursor;
        public SpriteRenderer ghost;
        public Camera cam;

        int _selected;
        readonly Dictionary<Vector3Int, GameObject> _occupied = new();
        Vector3Int _cell;
        bool _valid;
        GUIStyle _box, _label, _small;

        void Start()
        {
            if (!cam) cam = Camera.main;
            // traps already in the scene count as occupying their cells
            if (trapsRoot)
                foreach (Transform t in trapsRoot)
                {
                    var opt = FindOption(t.name);
                    var origin = floor.WorldToCell(t.position - Vector3.right * ((opt != null ? opt.width : 1) - 1) * 0.5f);
                    for (int i = 0; i < (opt != null ? opt.width : 1); i++) _occupied[origin + Vector3Int.right * i] = t.gameObject;
                }
        }

        TrapOption FindOption(string objName)
        {
            foreach (var o in options) if (o.prefab && objName.StartsWith(o.prefab.name)) return o;
            return null;
        }

        void Update()
        {
            if (options == null || options.Length == 0 || !cam) return;
            for (int i = 0; i < options.Length && i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) _selected = i;
            float wheel = Input.mouseScrollDelta.y;
            if (wheel > 0.1f) _selected = (_selected + options.Length - 1) % options.Length;
            else if (wheel < -0.1f) _selected = (_selected + 1) % options.Length;

            var opt = options[_selected];
            Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
            _cell = floor.WorldToCell(new Vector3(world.x, world.y, 0f));
            _valid = CanPlace(_cell, opt.width);

            Vector3 centre = floor.GetCellCenterWorld(_cell) + Vector3.right * (opt.width - 1) * 0.5f;
            if (cursor)
            {
                cursor.transform.position = centre;
                cursor.transform.localScale = new Vector3(opt.width, 1f, 1f);
                cursor.color = _valid ? new Color(0.45f, 1f, 0.55f, 0.9f) : new Color(1f, 0.35f, 0.3f, 0.9f);
            }
            if (ghost)
            {
                ghost.sprite = opt.icon;
                ghost.transform.position = centre;
                ghost.color = _valid ? new Color(1f, 1f, 1f, 0.55f) : new Color(1f, 0.4f, 0.4f, 0.35f);
            }

            if (Input.GetMouseButtonDown(0) && _valid) Place(opt, _cell, centre);
            if (Input.GetMouseButtonDown(1) && _occupied.TryGetValue(_cell, out var existing) && existing) Remove(existing);
        }

        /// <summary>Places option <paramref name="index"/> with its left-most tile on <paramref name="cell"/>. Returns false if blocked.</summary>
        public bool TryPlace(int index, Vector3Int cell)
        {
            if (index < 0 || index >= options.Length) return false;
            var opt = options[index];
            if (!CanPlace(cell, opt.width)) return false;
            Place(opt, cell, floor.GetCellCenterWorld(cell) + Vector3.right * (opt.width - 1) * 0.5f);
            return true;
        }

        /// <summary>Removes the trap covering <paramref name="cell"/>, if any.</summary>
        public bool TryRemove(Vector3Int cell)
        {
            if (!_occupied.TryGetValue(cell, out var trap) || !trap) return false;
            Remove(trap);
            return true;
        }

        public bool CanPlace(Vector3Int cell, int width)
        {
            for (int i = 0; i < width; i++)
            {
                var c = cell + Vector3Int.right * i;
                if (!floor.HasTile(c) || (walls && walls.HasTile(c))) return false;
                // a trap that used itself up (e.g. a spent bear trap) frees its tile again
                if (_occupied.TryGetValue(c, out var existing) && existing) return false;
            }
            return true;
        }

        void Place(TrapOption opt, Vector3Int cell, Vector3 centre)
        {
            var go = Instantiate(opt.prefab, centre, Quaternion.identity, trapsRoot);
            go.name = opt.prefab.name;
            for (int i = 0; i < opt.width; i++) _occupied[cell + Vector3Int.right * i] = go;
        }

        void Remove(GameObject trap)
        {
            var keys = new List<Vector3Int>();
            foreach (var kv in _occupied) if (kv.Value == trap) keys.Add(kv.Key);
            foreach (var k in keys) _occupied.Remove(k);
            Destroy(trap);
        }

        void OnGUI()
        {
            if (options == null || options.Length == 0) return;
            if (_box == null)
            {
                _box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.LowerCenter, fontSize = 13, wordWrap = true };
                _label = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
                _small = new GUIStyle(GUI.skin.label) { fontSize = 12 };
                _label.normal.textColor = Color.white;
                _small.normal.textColor = new Color(0.8f, 0.85f, 0.95f);
            }
            const float slot = 92f, pad = 6f;
            float total = options.Length * (slot + pad) - pad;
            float x0 = (Screen.width - total) * 0.5f, y0 = Screen.height - slot - 14f;
            for (int i = 0; i < options.Length; i++)
            {
                var r = new Rect(x0 + i * (slot + pad), y0, slot, slot);
                var old = GUI.color;
                GUI.color = i == _selected ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 1f, 1f, 0.8f);
                GUI.Box(r, $"{i + 1}. {options[i].name}", _box);
                GUI.color = old;
                if (options[i].icon)
                {
                    var tex = options[i].icon.texture;
                    var tr = options[i].icon.textureRect;
                    var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
                    float s = 48f, aspect = tr.width / tr.height;
                    float w = aspect >= 1f ? s : s * aspect, h = aspect >= 1f ? s / aspect : s;
                    GUI.DrawTextureWithTexCoords(new Rect(r.center.x - w * 0.5f, r.y + 8f + (s - h) * 0.5f, w, h), tex, uv);
                }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) _selected = i;
            }
            var sel = options[_selected];
            GUI.Label(new Rect(x0, y0 - 46f, total, 44f), $"<b>{sel.name}</b> - {sel.description}", new GUIStyle(_label) { richText = true });
            GUI.Label(new Rect(12f, 10f, 520f, 22f), "1-6 / mouse wheel: pick trap   |   Left click: place   |   Right click: remove", _small);
        }
    }
}
