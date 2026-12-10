using System.Collections.Generic;
using LastDescent.Boss;
using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.Enemies;
using LastDescent.Flow;
using UnityEngine;
using UnityEngine.UI;
using static LastDescent.UI.HudLayout;

namespace LastDescent.UI
{
    public sealed partial class HudRoot
    {
        private readonly Dictionary<Component, EnemyBar> _enemyBars = new();
        private readonly Stack<EnemyBar> _barPool = new();
        private readonly List<Component> _retired = new();
        private readonly List<Image> _mapMarkers = new();
        private RectTransform _map;
        private Image _localDot, _partnerDot;
        private Bounds _mapBounds;
        private bool _hasMap;
        private Trader _trader;
        private Sprite _barSprite;

        private void BuildMap()
        {
            _map = Box(_dynamic, "Minimap", TopRight, -219, -94, 342, 104);
            _map.gameObject.AddComponent<Canvas>();
            var zones = Box(_map, "Rooms and Corridors", Center, 0, 0, 0, 0);
            _mapZonesParent = zones;
            _mapMarkersParent = Box(_map, "Markers", Center, 0, 0, 0, 0);
            var players = Box(_map, "Players", Center, 0, 0, 0, 0);
            _partnerDot = MapDot(players, "Partner", 8);
            _localDot = MapDot(players, "You", 9);
        }

        private RectTransform _mapZonesParent, _mapMarkersParent;

        private void ScanWorld()
        {
            if (!_hasMap) ReadMap();
            if (!_trader) _trader = FindAnyObjectByType<Trader>();
            if (_phase == RoundPhase.Round4Boss && (!_guardian || !_guardian.IsSpawned))
                BindGuardian(FindAnyObjectByType<Guardian>());
            FindActiveCore();

            int marker = 0;
            var enemies = FindObjectsByType<Enemy>();
            foreach (var enemy in enemies)
            {
                if (!enemy.IsSpawned || !enemy.Health || !enemy.Health.IsAlive) continue;
                PutMarker(ref marker, enemy.transform.position, new Color(.70f, .18f, .24f));
                if (!_enemyBars.ContainsKey(enemy))
                {
                    var bar = _barPool.Count > 0 ? _barPool.Pop() : MakeEnemyBar();
                    bar.Bind(enemy, enemy.Health, false);
                    _enemyBars.Add(enemy, bar);
                }
            }

            // Boss pylons: a bar that is always visible while the pylon stands, so players see it can be broken.
            foreach (var pylon in FindObjectsByType<ArmorPylon>())
            {
                if (!pylon.IsSpawned || !pylon.IsActive || !pylon.Health || !pylon.Health.IsAlive) continue;
                if (_enemyBars.ContainsKey(pylon)) continue;
                var bar = _barPool.Count > 0 ? _barPool.Pop() : MakeEnemyBar();
                bar.Bind(pylon, pylon.Health, true);
                _enemyBars.Add(pylon, bar);
            }

            foreach (var pair in _enemyBars)
                if (!pair.Key || !pair.Value.Alive || (pair.Key is ArmorPylon p && !p.IsActive))
                    _retired.Add(pair.Key);
            foreach (var enemy in _retired)
            {
                var bar = _enemyBars[enemy];
                bar.Unbind();
                _barPool.Push(bar);
                _enemyBars.Remove(enemy);
            }
            _retired.Clear();

            foreach (var spawner in SpawnerRegistry.All)
                if (spawner is Component component && component)
                    PutMarker(ref marker, component.transform.position, new Color(.69f, .42f, .91f));
            if (_trader) PutMarker(ref marker, _trader.transform.position, Gold);
            for (int i = marker; i < _mapMarkers.Count; i++) _mapMarkers[i].enabled = false;
        }

        private void FindActiveCore()
        {
            if (!_local || _local.Role != PlayerRole.Defender || _phase is not
                (RoundPhase.Round2Medium or RoundPhase.Round3Hard))
            {
                _sealCore = null;
                return;
            }

            if (_sealCore && _sealCore.IsActive) return;
            _sealCore = SealCore.ForCorridor(_phase == RoundPhase.Round2Medium ? 2 : 3);
        }

        private void ReadMap()
        {
            foreach (var zone in ConfinerZone.All)
            {
                if (!zone || !zone.Shape || zone.gameObject.scene != gameObject.scene) continue;
                if (!_hasMap) _mapBounds = zone.Shape.bounds;
                else _mapBounds.Encapsulate(zone.Shape.bounds);
                _hasMap = true;
            }

            if (!_hasMap) return;
            foreach (var zone in ConfinerZone.All)
            {
                if (!zone || !zone.Shape || zone.gameObject.scene != gameObject.scene) continue;
                var bounds = zone.Shape.bounds;
                Vector2 position = MapPoint(bounds.center);
                Vector2 size = MapPoint(bounds.max) - MapPoint(bounds.min);
                bool room = zone.ZoneId != null && zone.ZoneId.StartsWith("Room");
                var image = Picture(_mapZonesParent, zone.ZoneId, Center, position.x, position.y, size.x,
                    size.y, room ? new Color(.21f, .29f, .38f) : new Color(.11f, .16f, .24f));
                if (room) Text(image.transform, "Room Number", Center, 0, 0, size.x, size.y, 9).text =
                    zone.ZoneId.Substring(4);
            }
        }

        private Image MapDot(Transform parent, string name, float size) =>
            Picture(parent, name, Center, 0, 0, size, size, Color.white);

        private Vector2 MapPoint(Vector3 point) => new(
            (point.x - _mapBounds.center.x) * 342 / Mathf.Max(1, _mapBounds.size.x),
            (point.y - _mapBounds.center.y) * 104 / Mathf.Max(1, _mapBounds.size.y));

        private void PutMarker(ref int index, Vector3 position, Color color)
        {
            if (!_hasMap || !MapContains(position)) return;
            if (index == _mapMarkers.Count) _mapMarkers.Add(MapDot(_mapMarkersParent, "World Marker", 4));
            var dot = _mapMarkers[index++];
            dot.enabled = true;
            dot.color = color;
            PlaceMarker(dot, position);
        }

        private bool MapContains(Vector3 point) => _mapBounds.Contains(new Vector3(point.x, point.y,
            _mapBounds.center.z));

        private void UpdateMapPlayers()
        {
            PlacePlayerDot(_localDot, _local);
            PlacePlayerDot(_partnerDot, _partner);
        }

        private void PlacePlayerDot(Image dot, LastDescent.Player.PlayerAvatar player)
        {
            dot.enabled = _hasMap && player && MapContains(player.transform.position);
            if (!dot.enabled) return;
            dot.color = HudPlayerRow.RoleColor(player.Role);
            PlaceMarker(dot, player.transform.position);
        }

        private void PlaceMarker(Image dot, Vector3 position)
        {
            var point = MapPoint(position);
            var snapped = new Vector2(Mathf.Round(point.x), Mathf.Round(point.y));
            if (dot.rectTransform.anchoredPosition != snapped)
                dot.rectTransform.anchoredPosition = snapped;
        }

        private EnemyBar MakeEnemyBar()
        {
            if (!_barSprite)
                _barSprite = Sprite.Create(Texture2D.whiteTexture,
                    new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                    new Vector2(.5f, .5f), Texture2D.whiteTexture.width);
            var root = new GameObject("Enemy Health");
            root.transform.SetParent(transform, false);
            var track = root.AddComponent<SpriteRenderer>();
            track.sprite = _barSprite;
            track.color = Color.black;
            track.sortingLayerName = "Overhead";
            var fillObject = new GameObject("Fill");
            fillObject.transform.SetParent(root.transform, false);
            var fill = fillObject.AddComponent<SpriteRenderer>();
            fill.sprite = _barSprite;
            fill.color = new Color32(102,20,20,255);
            fill.sortingLayerID = track.sortingLayerID;
            fill.sortingOrder = 1;
            return new EnemyBar(track, fill);
        }

        private void LateUpdate()
        {
            foreach (var bar in _enemyBars.Values) bar.Follow();
        }

        private void ClearEnemyBars()
        {
            foreach (var bar in _enemyBars.Values)
            {
                bar.Unbind();
                _barPool.Push(bar);
            }
            _enemyBars.Clear();
            foreach (var marker in _mapMarkers) marker.enabled = false;
        }

        private void OnDestroy()
        {
            if (_barSprite) Destroy(_barSprite);
            if (_bitmapFont)
            {
                Destroy(_bitmapFont.atlasTexture);
                Destroy(_bitmapFont.material);
                Destroy(_bitmapFont);
            }
        }

        private sealed class EnemyBar
        {
            private readonly SpriteRenderer _track, _fill;
            private Component _owner;
            private Health _health;
            private float _width, _height;
            private bool _always;

            internal bool Alive => _owner && _health && _health.IsSpawned && _health.IsAlive;

            internal EnemyBar(SpriteRenderer track, SpriteRenderer fill)
            {
                _track = track;
                _fill = fill;
            }

            internal void Bind(Component owner, Health health, bool always)
            {
                _owner = owner;
                _health = health;
                _always = always;
                var body = owner.GetComponent<Collider2D>();
                _width = body ? Mathf.Max(.45f, body.bounds.size.x) : .65f;
                _height = body ? body.bounds.extents.y + .28f : .65f;
                if (always) { _width = Mathf.Max(_width, 1.4f); _height = Mathf.Max(_height, 2.6f); }
                _track.transform.localScale = new Vector3(_width, .085f, 1);
                _health.Changed += Refresh;
                Refresh(_health.Current, _health.Max);
                Follow();
            }

            internal void Follow()
            {
                if (_owner && _track.enabled)
                    _track.transform.position = _owner.transform.position + Vector3.up * _height;
            }

            internal void Unbind()
            {
                if (_health) _health.Changed -= Refresh;
                _owner = null;
                _health = null;
                _track.enabled = _fill.enabled = false;
            }

            private void Refresh(float current, float max)
            {
                float fraction = max > 0 ? Mathf.Clamp01(current / max) : 0;
                _track.enabled = _fill.enabled = fraction > 0 && (fraction < 1 || _always);
                _fill.transform.localScale = new Vector3(fraction, .65f, 1);
                _fill.transform.localPosition = new Vector3((fraction - 1) * .5f, 0, 0);
            }
        }
    }
}
