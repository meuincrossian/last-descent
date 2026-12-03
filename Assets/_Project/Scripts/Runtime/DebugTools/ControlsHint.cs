using LastDescent.Core;
using LastDescent.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// Temporary on-screen help until the real UI lands: the controls for the local player's role (bottom-left,
    /// F3 hides it) and the current interaction prompt, e.g. "[E] Open attack chest" (bottom-centre).
    /// Listens to <see cref="Interactor.PromptChanged"/> on the local player only.
    /// </summary>
    public class ControlsHint : MonoBehaviour
    {
        private const string Common =
            "WASD  move\nLeft mouse / Space  attack (auto-aim)\nE  take / open / talk\nH  drink potion (+25% HP)\nG  give 20 gold";
        private const string NoRoleKeys = "\nShift  dash\nRun through the gate first to become the Attacker!";
        private const string AttackerKeys = "\nShift  dash (4 s)\n1 2 3  pick weapon, R  next weapon\nF  grenade";
        private const string DefenderKeys = "\nShift  armor 5 s (6 s)\n1  weapon, 2 3 4  pick trap\nLeft mouse  place trap (gold), Right mouse  cancel\nT  send supply to the Attacker\nE (next to a trap)  upgrade it (gold)";
        private const string Footer = "\n\nF1 debug panel   F2 demo autoplay   F3 hide";

        private GameObject _player;
        private IPlayerAvatar _avatar;
        private Interactor _interactor;
        private string _prompt;
        private bool _visible = true;
        private GUIStyle _box, _promptStyle;

        private void OnEnable() => GameEvents.LocalPlayerSpawned += OnLocalPlayer;
        private void OnDisable()
        {
            GameEvents.LocalPlayerSpawned -= OnLocalPlayer;
            if (_interactor) _interactor.PromptChanged -= OnPrompt;
        }

        private void OnLocalPlayer(GameObject player)
        {
            if (_interactor) _interactor.PromptChanged -= OnPrompt;
            _player = player;
            _avatar = player.GetComponent<IPlayerAvatar>();
            _interactor = player.GetComponent<Interactor>();
            if (_interactor) _interactor.PromptChanged += OnPrompt;
        }

        private void OnPrompt(string prompt) => _prompt = prompt;

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f3Key.wasPressedThisFrame) _visible = !_visible;
        }

        private void OnGUI()
        {
            if (!_player) return;
            _box ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, padding = new RectOffset(10, 10, 8, 8), richText = true };
            _promptStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold };

            if (!string.IsNullOrEmpty(_prompt))
                GUI.Box(new Rect(Screen.width * 0.5f - 170f, Screen.height - 90f, 340f, 40f), $"[E]  {_prompt}", _promptStyle);

            if (!_visible) return;
            var role = _avatar != null ? _avatar.Role : PlayerRole.None;
            string title = role switch
            {
                PlayerRole.Attacker => "<b>ATTACKER (Knight)</b>",
                PlayerRole.Defender => "<b>DEFENDER (Engineer)</b>",
                _ => "<b>No role yet</b> — first through corridor 2 becomes Attacker",
            };
            string keys = Common + role switch { PlayerRole.Attacker => AttackerKeys, PlayerRole.Defender => DefenderKeys, _ => NoRoleKeys } + Footer;
            string text = $"{title}\n{keys}";
            float h = _box.CalcHeight(new GUIContent(text), 330f);
            GUI.Box(new Rect(10f, Screen.height - h - 10f, 330f, h), text, _box);
        }
    }
}
