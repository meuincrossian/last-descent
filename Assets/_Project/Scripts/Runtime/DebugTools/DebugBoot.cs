using LastDescent.Core;
using LastDescent.Net;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// When the game scene is played directly in the editor (or a dev build) with no session running,
    /// opens the <see cref="DebugOverlay"/> so a developer can press "Solo with Bot". Optionally starts solo by itself.
    /// </summary>
    public class DebugBoot : MonoBehaviour
    {
        [SerializeField] private DebugOverlay _overlay;
        [Tooltip("Start Solo with Bot automatically when nothing is running (editor only).")]
        [SerializeField] private bool _autoStartSolo;

        private void Start()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var nm = NetworkManager.Singleton;
            if (nm && nm.IsListening) return;

            if (!_overlay) _overlay = GetComponent<DebugOverlay>();
            if (_overlay) _overlay.Visible = true;

            if (_autoStartSolo && Application.isEditor && SessionService.Instance)
                SessionService.Instance.StartSoloWithBot();
            else
                GameEvents.RaiseNotify("No session: press 'Solo with Bot' or 'Host Online' (F1 toggles this panel).", 6f);
        }
    }
}
