using System;
using System.Threading.Tasks;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDescent.Net
{
    /// <summary>
    /// Voice chat between the two players (Unity Vivox, one 2D audio channel per room, named after the join code).
    /// Joins when the player is in an online room (hosting or joined) and leaves with the room; solo has no voice.
    /// The mic turns on once joined (if the browser allowed it). V toggles the mic; the HUD icons call <see cref="ToggleMic"/> / <see cref="ToggleHeadset"/>.
    /// Creates itself after the first scene and lives for the whole session (the game scene reloads on leave).
    /// </summary>
    public class VoiceChat : MonoBehaviour
    {
        /// <summary>The running instance (null before the first scene loads).</summary>
        public static VoiceChat Instance { get; private set; }

        /// <summary>Mic/headset switches shown by the HUD.</summary>
        public VoiceState State { get; } = new();
        /// <summary>True while connected to the room's voice channel.</summary>
        public bool InChannel { get; private set; }
        /// <summary>Last failure, empty when fine (e.g. the browser blocked the microphone).</summary>
        public string LastError { get; private set; } = string.Empty;
        /// <summary>True while the player is in an online room (voice is wanted, connected or not).</summary>
        public bool InRoom => WantedChannel() != null;
        /// <summary>Raised when <see cref="InChannel"/> or <see cref="LastError"/> changes.</summary>
        public event Action StatusChanged;

        private string _channel;  // joined (or joining) channel name
        private bool _busy;
        private bool _initialized;
#if UNITY_WEBGL && !UNITY_EDITOR
        // Plugins/WebGL/LdDynCallShim.jslib: restores Module.dynCall_* that Vivox's browser plugin calls back through.
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void LD_InstallDynCallShim();
        // Same file: ask the browser for the mic before joining (Vivox Web needs the permission up front).
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void LD_RequestMic();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int LD_MicState();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int LD_VivoxEnsureStream();
        // Vivox's own browser plugin. Its MuteInputDevice/MuteOutputDevice are empty on Web, so call these directly:
        // 1 = mic sends / speakers play, 0 = muted.
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void vx_setLocalCapture(int isTransmitting);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void vx_setLocalRender(int isPlaying);
#endif

        /// <summary>Seconds to wait for the player to answer the browser's microphone prompt before joining anyway.</summary>
        private const float MicPromptTimeout = 60f;
        /// <summary>Seconds to wait for Vivox's own mic stream after login before joining anyway.</summary>
        private const float StreamTimeout = 10f;

        /// <summary>True when the browser refused the microphone (voice still works one way: you can hear).</summary>
        public bool MicBlocked { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance) return;
            var go = new GameObject(nameof(VoiceChat));
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<VoiceChat>();
        }

        private void Awake() => State.Changed += Apply;

        private void OnDestroy()
        {
            State.Changed -= Apply;
            if (Instance == this) Instance = null;
        }

        /// <summary>Mic icon / V key.</summary>
        public void ToggleMic() => State.ToggleMic();

        /// <summary>Headset icon.</summary>
        public void ToggleHeadset() => State.ToggleHeadset();

        private void Update()
        {
            var kb = Keyboard.current;
            if (InChannel && kb != null && kb.vKey.wasPressedThisFrame) ToggleMic();

            if (_busy) return;
            string want = WantedChannel();
            if (want != _channel) _ = SwitchAsync(want);
        }

        // The room's channel while hosting or joined online; null otherwise (solo, menu, leaving).
        private static string WantedChannel()
        {
            var s = SessionService.Instance;
            if (!s || string.IsNullOrEmpty(s.JoinCode)) return null;
            return s.State is SessionState.Hosting or SessionState.Client ? "ld_" + s.JoinCode : null;
        }

        private async Task SwitchAsync(string channel)
        {
            _busy = true;
            try
            {
                if (_channel != null)
                {
                    string old = _channel;
                    _channel = null;
                    SetStatus(false, string.Empty);
                    if (VivoxService.Instance.IsLoggedIn) await VivoxService.Instance.LeaveChannelAsync(old);
                }
                if (channel == null) return;

                _channel = channel;
                State.Reset(); // a new room starts with the mic off and the headset on
                // Vivox rides on the Unity Services sign-in that SessionService already made for the room.
#if UNITY_WEBGL && !UNITY_EDITOR
                // Vivox Web must already have the mic when it joins, or the channel runs without it.
                LD_RequestMic();
                float until = Time.realtimeSinceStartup + MicPromptTimeout;
                while (LD_MicState() == 0 && Time.realtimeSinceStartup < until) await Task.Yield();
                MicBlocked = LD_MicState() != 1;
                if (_channel != channel) return; // left the room while the prompt was open
#endif
                if (!_initialized)
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    LD_InstallDynCallShim();
#endif
                    await VivoxService.Instance.InitializeAsync();
                    _initialized = true;
                }
                if (!VivoxService.Instance.IsLoggedIn) await VivoxService.Instance.LoginAsync();
#if UNITY_WEBGL && !UNITY_EDITOR
                // Vivox opens its mic stream asynchronously; joining before it exists drops all audio.
                float streamUntil = Time.realtimeSinceStartup + StreamTimeout;
                while (LD_VivoxEnsureStream() == 0 && Time.realtimeSinceStartup < streamUntil) await Task.Yield();
                MicBlocked = LD_MicState() != 1;
                if (_channel != channel) return;
#endif
                await VivoxService.Instance.JoinGroupChannelAsync(channel, ChatCapability.AudioOnly);
                SetStatus(true, MicBlocked ? "Microphone blocked" : string.Empty);
                // Open mic once the browser allowed it, so talking works without finding the V key; V / icon mutes.
                if (!MicBlocked && !State.MicOn) State.ToggleMic(); // raises Changed -> Apply
                else Apply();
                Debug.Log($"[LD] Voice: joined channel {channel}{(MicBlocked ? " (listen only, mic blocked)" : "")}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LD] Voice chat unavailable: {e.Message}");
                SetStatus(false, "Voice chat unavailable");
            }
            finally
            {
                _busy = false;
            }
        }

        // Push the switches to Vivox: mic = input device, headset = output device.
        private void Apply()
        {
            if (!InChannel) return;
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                vx_setLocalCapture(State.Transmitting ? 1 : 0);
                vx_setLocalRender(State.HeadsetOn ? 1 : 0);
#else
                if (State.Transmitting) VivoxService.Instance.UnmuteInputDevice();
                else VivoxService.Instance.MuteInputDevice();
                if (State.HeadsetOn) VivoxService.Instance.UnmuteOutputDevice();
                else VivoxService.Instance.MuteOutputDevice();
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LD] Voice chat mute failed: {e.Message}");
            }
        }

        private void SetStatus(bool inChannel, string error)
        {
            if (InChannel == inChannel && LastError == error) return;
            InChannel = inChannel;
            LastError = error;
            StatusChanged?.Invoke();
        }
    }
}
