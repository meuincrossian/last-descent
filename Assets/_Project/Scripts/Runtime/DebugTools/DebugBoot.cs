using LastDescent.Core;
using LastDescent.Net;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// When the game scene is played directly in the editor (or a dev build) with no session running:
    /// starts "Solo with Bot" by itself when the editor menu LastDescent → Play → Auto-start Solo is ticked (off by default);
    /// otherwise the <see cref="RoomMenu"/> start screen lets the player create or join a room or play with the bot.
    /// Also adds the on-screen <see cref="ControlsHint"/> (H) and the <see cref="DemoAutopilot"/> (F2), which can start on its own (LastDescent → Play → Demo).
    /// </summary>
    public class DebugBoot : MonoBehaviour
    {
        /// <summary>EditorPrefs keys shared with the editor menu (LastDescent.EditorTools.PlayModeOptions).</summary>
        public const string AutoStartKey = "LD.AutoStartSolo", DemoKey = "LD.DemoOnStart";

        /// <summary>Tests set this so they start their own session (no auto Solo with Bot).</summary>
        public static bool SuppressAutoStart;

        [SerializeField] private DebugOverlay _overlay;
        private void Start()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var demo = GetComponent<DemoAutopilot>();
            if (!demo) demo = gameObject.AddComponent<DemoAutopilot>();
            if (!GetComponent<ControlsHint>()) gameObject.AddComponent<ControlsHint>();
            bool autoStart = false, demoOnStart = false; // builds always show the RoomMenu
#if UNITY_EDITOR
            autoStart = UnityEditor.EditorPrefs.GetBool(AutoStartKey, false);
            demoOnStart = UnityEditor.EditorPrefs.GetBool(DemoKey, false);
#endif
            demo.RunOnStart = demoOnStart;

            var nm = NetworkManager.Singleton;
            if (nm && nm.IsListening) return;
            if (!_overlay) _overlay = GetComponent<DebugOverlay>();

            if (SuppressAutoStart || IsTestRun()) return;
            if (autoStart && SessionService.Instance && SessionService.Instance.StartSoloWithBot())
            {
                GameEvents.RaiseNotify("Solo with Bot started. F1: debug panel, F2: demo autoplay.", 6f);
                return;
            }
            // Otherwise the RoomMenu start screen is up (create / join a room, or play with the bot).
        }

        /// <summary>
        /// True while the Unity Test Framework drives play mode. The static flag alone is not enough: the
        /// play-mode domain reload can reset it, so the runner's own object is checked too.
        /// </summary>
        private static bool IsTestRun() => GameObject.Find("Code-based tests runner") != null;
    }
}
