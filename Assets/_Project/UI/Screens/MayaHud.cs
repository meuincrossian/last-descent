using AncientDungeon.Puzzle;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static LastDescent.UI.UiKit;

namespace LastDescent.UI
{
    /// <summary>
    /// The MAYA TEMPLE map's HUD in map 1's pixel style (kit font and colours), drawn from <see cref="PuzzleGame"/>:
    /// <list type="bullet">
    /// <item>Interact prompt "[E]  ..." at the bottom centre, where map 1's HUD shows it (only this machine's player).</item>
    /// <item>Collected orbs at the top left (one slot per orb of the map, lit when found, and "n / N").</item>
    /// <item>Messages (steles, puzzle results) in a framed box above the prompt, and titles at the top.</item>
    /// </list>
    /// Created with the PuzzleDungeon scene and destroyed with it; the puzzle itself no longer draws an IMGUI HUD.
    /// </summary>
    public class MayaHud : MonoBehaviour
    {
        private const string SceneName = "PuzzleDungeon"; // LastDescent.Maya.MayaTemple.SceneName

        private static readonly Color Ink = A(DeepVoid, 0.88f);

        private PuzzleGame _game;
        private TextMeshProUGUI _prompt, _toast, _title, _orbCount;
        private RectTransform _toastBox;
        private Image[] _orbs = new Image[0];
        private int[] _orbIndex = new int[0];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SceneName || IsTestRun()) return;
            var go = new GameObject(nameof(MayaHud));
            SceneManager.MoveGameObjectToScene(go, scene); // goes away with the map
            go.AddComponent<MayaHud>();
        }

        private void Awake()
        {
            AddCanvas(gameObject, 10); // map 1's HUD layer: below the voice icons (11) and the match screens (90)
            var f = Frame(transform);

            // Orbs, top left (built once the puzzle is known, see Bind).
            _orbCount = Label(f, "Orb count", "", 0, 0, 80, 14, 11, Cream);

            // Title, top centre.
            _title = Label(f, "Title", "", 140, 92, 1000, 30, 22, Title, align: TextAlignmentOptions.Center);

            // Message box above the prompt.
            _toastBox = Panel(f, "Message", 240, 488, 800, 66, Ink, Stone, 2f);
            _toast = Label(_toastBox, "Text", "", 16, 10, 768, 46, 10, Cream, align: TextAlignmentOptions.Center);
            _toast.textWrappingMode = TextWrappingModes.Normal;

            // Interact prompt, bottom centre (map 1: "[E]  Buy ...").
            _prompt = Label(f, "Interact", "", 140, 572, 1000, 20, 12, Paper, align: TextAlignmentOptions.Center);
            Outline(_prompt);
            Outline(_title);
        }

        private void LateUpdate()
        {
            if (!_game && !Bind()) { _prompt.text = _toast.text = _title.text = string.Empty; _toastBox.gameObject.SetActive(false); return; }

            int me = PuzzleGame.LocalPlayer >= 0 ? PuzzleGame.LocalPlayer : 0;
            _prompt.text = _game.Prompt(me) ?? string.Empty;

            string toast = _game.CurrentToast;
            _toastBox.gameObject.SetActive(!string.IsNullOrEmpty(toast));
            _toast.text = toast ?? string.Empty;

            string title = _game.CurrentTitle;
            _title.text = title ?? string.Empty;
            _title.alpha = title != null ? _game.TitleAlpha : 0f;

            int have = 0;
            for (int j = 0; j < _orbs.Length; j++)
            {
                int i = _orbIndex[j];
                bool got = _game.HasOrb(i);
                if (got) have++;
                var c = _game.orbColors[i];
                _orbs[j].color = got ? c : new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.3f, 0.9f);
            }
            _orbCount.text = $"{have} / {_orbs.Length}";
        }

        // Find the puzzle and lay out one slot per orb of this map.
        private bool Bind()
        {
            _game = PuzzleGame.Instance;
            if (!_game || _game.Orbs == null) return false;
            int shown = _game.mapOrbs.Length > 0 ? _game.mapOrbs.Length : _game.Orbs.Length;
            const float slot = 18f, gap = 6f, pad = 8f;
            float w = pad * 2 + shown * slot + (shown - 1) * gap;
            var f = _orbCount.transform.parent;
            var box = Panel(f, "Orbs", 24, 24, w, slot + pad * 2, Ink, Stone, 2f);
            box.SetAsFirstSibling();
            _orbs = new Image[shown];
            _orbIndex = new int[shown];
            for (int j = 0; j < shown; j++)
            {
                _orbIndex[j] = _game.mapOrbs.Length > 0 ? Mathf.Clamp(_game.mapOrbs[j], 0, _game.Orbs.Length - 1) : j;
                _orbs[j] = Box(box, "Orb " + j, pad + j * (slot + gap), pad, slot, slot, Color.white);
            }
            Place((RectTransform)_orbCount.transform, 24 + w + 10, 24 + pad + 2, 80, 14);
            return true;
        }

        private static void Outline(TextMeshProUGUI t)
        {
            t.outlineWidth = 0.25f;
            t.outlineColor = new Color32(0, 0, 0, 220);
        }
    }
}
