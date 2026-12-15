using System.Collections.Generic;
using AncientDungeon;
using AncientDungeon.Puzzle;
using LastDescent.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDescent.Maya
{
    /// <summary>
    /// Sound for the MAYA TEMPLE map, which has none of map 1's audio objects:
    /// <list type="bullet">
    /// <item>Spawns the game's <see cref="AudioService"/> prefab (Resources/Audio/AudioService, with its music director) and
    /// plays the <see cref="MusicTrack.Puzzle"/> music; adds an AudioListener to the camera if the scene has none.</item>
    /// <item>Puzzle sounds: a use (E/F), a door opening or closing (state seen each frame, so the guest hears the
    /// server's doors too), an orb collected, and a message (stele, puzzle solved).</item>
    /// </list>
    /// Victory/defeat jingles come from the <see cref="AudioService"/> (run ended).
    /// </summary>
    public class MayaAudio : MonoBehaviour
    {
        private const string ServicePrefab = "Audio/AudioService";

        private readonly List<DoorController> _doors = new();
        private readonly List<bool> _closed = new();
        private PuzzleGame _game;
        private bool _started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != MayaTemple.SceneName) return;
            var go = new GameObject(nameof(MayaAudio));
            SceneManager.MoveGameObjectToScene(go, scene); // goes away with the map
            go.AddComponent<MayaAudio>();
        }

        private void Start()
        {
            if (!FindAnyObjectByType<AudioListener>())
            {
                var cam = Camera.main;
                if (cam) cam.gameObject.AddComponent<AudioListener>();
            }
            if (!AudioService.Instance)
            {
                var prefab = Resources.Load<GameObject>(ServicePrefab);
                if (prefab) Instantiate(prefab, transform);
                else Debug.LogWarning($"[Maya] No Resources/{ServicePrefab}: the temple is silent.");
            }
            var music = GetComponentInChildren<MusicDirector>();
            if (music) music.PlayTrack(MusicTrack.Puzzle);

            foreach (var d in FindObjectsByType<DoorController>(FindObjectsSortMode.None)) { _doors.Add(d); _closed.Add(d.IsClosed); }
            PlayerInteractor.Used += OnUsed;
            PuzzleGame.Toasted += OnToast;
            _started = true;
        }

        private void OnDestroy()
        {
            PlayerInteractor.Used -= OnUsed;
            PuzzleGame.Toasted -= OnToast;
            if (_game) _game.OrbsChanged -= OnOrbs;
        }

        private void Update()
        {
            if (!_started) return;
            if (!_game && PuzzleGame.Instance) { _game = PuzzleGame.Instance; _game.OrbsChanged += OnOrbs; }
            for (int i = 0; i < _doors.Count; i++)
            {
                var d = _doors[i];
                if (!d || d.IsClosed == _closed[i]) continue;
                _closed[i] = d.IsClosed;
                SoundEvents.Play(d.IsClosed ? SoundId.DoorClose : SoundId.DoorOpen, d.transform.position);
            }
        }

        private static void OnUsed(Interactable it) => SoundEvents.Play(SoundId.Use, it ? it.InteractPoint : Vector2.zero);

        private static void OnToast(string text, float seconds) => SoundEvents.Play(SoundId.Message, Vector2.zero);

        private static void OnOrbs() => SoundEvents.Play(SoundId.OrbCollect, Vector2.zero);
    }
}
