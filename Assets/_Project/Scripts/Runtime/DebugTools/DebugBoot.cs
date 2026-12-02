using LastDescent.Core;
using LastDescent.Net;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// When the game scene is played directly in the editor (or a dev build) with no session running:
    /// starts "Solo with Bot" by itself (editor menu LastDescent → Play → Auto-start Solo, on by default)
    /// or opens the <see cref="DebugOverlay"/> so a developer can pick Solo / Host / Join.
    /// Also adds the on-screen <see cref="ControlsHint"/> (H) and the <see cref="DemoAutopilot"/> (F2), which can start on its own (LastDescent → Play → Demo).
    /// </summary>
    public class DebugBoot : MonoBehaviour
    {
        /// <summary>EditorPrefs keys shared with the editor menu (LastDescent.EditorTools.PlayModeOptions).</summary>
        public const string AutoStartKey = "LD.AutoStartSolo", DemoKey = "LD.DemoOnStart";

        /// <summary>Tests set this so they start their own session (no auto Solo with Bot).</summary>
        public static bool SuppressAutoStart;

        [SerializeField] private DebugOverlay _overlay;
        [Tooltip("Start Solo with Bot automatically when nothing is running (overridden by the editor menu).")]
        [SerializeField] private bool _autoStartSolo = true;

        private void Start()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var demo = GetComponent<DemoAutopilot>();
            if (!demo) demo = gameObject.AddComponent<DemoAutopilot>();
            if (!GetComponent<ControlsHint>()) gameObject.AddComponent<ControlsHint>();
            bool autoStart = _autoStartSolo, demoOnStart = false;
#if UNITY_EDITOR
            autoStart = UnityEditor.EditorPrefs.GetBool(AutoStartKey, true);
            demoOnStart = UnityEditor.EditorPrefs.GetBool(DemoKey, false);
#endif
            demo.RunOnStart = demoOnStart;

            var nm = NetworkManager.Singleton;
            if (nm && nm.IsListening) return;
            if (!_overlay) _overlay = GetComponent<DebugOverlay>();

            if (SuppressAutoStart) return;
            if (autoStart && SessionService.Instance && SessionService.Instance.StartSoloWithBot())
            {
                GameEvents.RaiseNotify("Solo with Bot started. F1: debug panel, F2: demo autoplay.", 6f);
                return;
            }
            if (_overlay) _overlay.Visible = true;
            GameEvents.RaiseNotify("No session: press 'Solo with Bot' or 'Host Online' (F1 toggles this panel).", 6f);
        }
    }
}
