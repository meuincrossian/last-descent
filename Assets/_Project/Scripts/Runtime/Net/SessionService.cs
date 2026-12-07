using System;
using System.Text;
using System.Threading.Tasks;
using LastDescent.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace LastDescent.Net
{
    /// <summary>
    /// Starts and stops runs: online through Unity Sessions + Relay (join by short code), or solo with the bot
    /// on a local host that needs no internet or Unity Cloud. Lives on the NetworkBootstrap prefab.
    /// Every call is safe to make from UI buttons; failures are reported through <see cref="Error"/>.
    /// </summary>
    public class SessionService : SceneSingleton<SessionService>
    {
        [Tooltip("Local port for solo play (loopback only). Next ports are tried if it is taken.")]
        [SerializeField] private ushort _soloPort = 7777;
        [Tooltip("Reload the active scene after leaving so the next run starts clean.")]
        [SerializeField] private bool _reloadSceneOnLeave = true;

        private NetworkManager _manager;
        private ISession _session;
        private bool _leavingOnPurpose;

        /// <summary>Current state.</summary>
        public SessionState State { get; private set; } = SessionState.Offline;
        /// <summary>How the current run was started.</summary>
        public NetMode Mode { get; private set; } = NetMode.None;
        /// <summary>Join code of the current online session, or empty.</summary>
        public string JoinCode { get; private set; } = string.Empty;
        /// <summary>Last error text, or empty.</summary>
        public string LastError { get; private set; } = string.Empty;
        /// <summary>True once Unity Services are initialized and the player is signed in.</summary>
        public bool IsSignedIn => UnityServices.State == ServicesInitializationState.Initialized
                                  && AuthenticationService.Instance.IsSignedIn;

        /// <summary>Mode of the live service, or <see cref="NetMode.None"/> if there is none.</summary>
        public static NetMode CurrentMode => Instance ? Instance.Mode : NetMode.None;

        /// <summary>Raised when <see cref="State"/> changes.</summary>
        public event Action<SessionState> StateChanged;
        /// <summary>Raised on the host when the join code is known.</summary>
        public event Action<string> JoinCodeReady;
        /// <summary>Raised with a readable message when something fails.</summary>
        public event Action<string> Error;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            if (Instance != this) return;
            _manager = GetComponent<NetworkManager>();
            if (!_manager) _manager = NetworkManager.Singleton;
        }

        private void OnEnable()
        {
            if (!_manager) return;
            _manager.OnClientDisconnectCallback += OnClientDisconnected;
            _manager.OnTransportFailure += OnTransportFailure;
        }

        private void OnDisable()
        {
            if (!_manager) return;
            _manager.OnClientDisconnectCallback -= OnClientDisconnected;
            _manager.OnTransportFailure -= OnTransportFailure;
        }

        /// <summary>Initialize Unity Services and sign in anonymously. Returns false (and raises <see cref="Error"/>) on failure.</summary>
        public async Task<bool> InitializeAsync()
        {
            if (IsSignedIn) return true;
            if (string.IsNullOrEmpty(Application.cloudProjectId))
            {
                Fail("This project is not linked to Unity Cloud, so online play is unavailable. " +
                     "Link it in Edit > Project Settings > Services. Solo with Bot still works.");
                return false;
            }

            var before = State;
            SetState(SessionState.Initializing);
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(AuthProfile()));
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                SetState(before == SessionState.Initializing ? SessionState.Offline : before);
                return true;
            }
            catch (Exception e)
            {
                SetState(SessionState.Offline);
                Fail($"Could not sign in to Unity Services ({e.Message}). Check the internet connection and the " +
                     "Unity Cloud link. Solo with Bot still works.");
                return false;
            }
        }

        /// <summary>
        /// Anonymous sign-in profile. The editor and a build on the same Mac share PlayerPrefs, so without
        /// separate profiles both would sign in as the same player and could not join each other.
        /// A build may pass "-profile name"; otherwise each build launch gets a fresh profile.
        /// </summary>
        private static string AuthProfile()
        {
            if (Application.isEditor) return "editor";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-profile") return args[i + 1];
            return "p" + Guid.NewGuid().ToString("N").Substring(0, 12);
        }

        /// <summary>
        /// Relay over secure WebSockets on every platform: browsers (WebGL) can only use WebSockets, and host and
        /// client must use the same protocol, so desktop builds use it too and a web player can join a Mac/Windows host.
        /// </summary>
        private NetworkOptions RelayOverWebSockets()
        {
            if (_manager && _manager.TryGetComponent(out UnityTransport transport)) transport.UseWebSockets = true;
            return new NetworkOptions { RelayProtocol = RelayProtocol.WSS };
        }

        /// <summary>Create a private online session for 2 players over Relay and start hosting. Returns the join code, or null.</summary>
        public async Task<string> CreateSessionAsync()
        {
            if (!CanStart()) return null;
            if (!await InitializeAsync()) return null;

            SetState(SessionState.Connecting);
            Mode = NetMode.OnlineHost;
            try
            {
                var options = new SessionOptions { MaxPlayers = NetworkBootstrap.MaxPlayers, IsPrivate = true }
                    .WithRelayNetwork()
                    .WithNetworkOptions(RelayOverWebSockets());
                // The Sessions package configures UnityTransport for Relay and calls NetworkManager.StartHost().
                _session = await MultiplayerService.Instance.CreateSessionAsync(options);
                Watch(_session);
                JoinCode = _session.Code ?? string.Empty;
                SetState(SessionState.Hosting);
                JoinCodeReady?.Invoke(JoinCode);
                Debug.Log($"[LD] Session created, join code {JoinCode}");
                GameEvents.RaiseNotify($"Join code: {JoinCode}", 6f);
                return JoinCode;
            }
            catch (Exception e)
            {
                Mode = NetMode.None;
                SetState(SessionState.Offline);
                Fail($"Could not create the session: {Describe(e)}");
                return null;
            }
        }

        /// <summary>Join a friend's session with its code. Returns false (and raises <see cref="Error"/>) on failure.</summary>
        public async Task<bool> JoinByCodeAsync(string code)
        {
            if (!Net.JoinCode.TryNormalize(code, out var clean))
            {
                Fail($"\"{code}\" is not a valid join code ({Net.JoinCode.MinLength}-{Net.JoinCode.MaxLength} letters or digits).");
                return false;
            }
            if (!CanStart()) return false;
            if (!await InitializeAsync()) return false;

            SetState(SessionState.Connecting);
            Mode = NetMode.OnlineClient;
            // Tells the host who we are, so a reconnect gets our own avatar back (NetworkBootstrap, PlayerSpawner).
            _manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(AuthenticationService.Instance.PlayerId ?? string.Empty);
            try
            {
                // The Sessions package configures Relay and calls NetworkManager.StartClient().
                _session = await MultiplayerService.Instance.JoinSessionByCodeAsync(clean,
                    new JoinSessionOptions().WithNetworkOptions(RelayOverWebSockets()));
                Watch(_session);
                JoinCode = clean;
                SetState(SessionState.Client);
                return true;
            }
            catch (Exception e)
            {
                Mode = NetMode.None;
                SetState(SessionState.Offline);
                Fail($"Could not join session {clean}: {Describe(e)}");
                return false;
            }
        }

        /// <summary>
        /// Start an offline host on the loopback address; PlayerSpawner adds the bot teammate. No services needed.
        /// In a browser (WebGL) a page cannot listen on a port, so the solo host runs through a private Relay
        /// session instead (starts asynchronously; the state goes Connecting → Solo).
        /// </summary>
        public bool StartSoloWithBot()
        {
            if (!CanStart()) return false;
#if UNITY_WEBGL && !UNITY_EDITOR
            _ = StartSoloOverRelayAsync();
            return true;
#endif
            if (!_manager.TryGetComponent(out UnityTransport transport))
            {
                Fail("NetworkManager has no UnityTransport.");
                return false;
            }

            Mode = NetMode.Solo; // Set before StartHost: approval and PlayerSpawner read it.
            transport.UseWebSockets = false; // local loopback host (online sessions switch it on)
            for (ushort i = 0; i < 4; i++)
            {
                transport.SetConnectionData(true, "127.0.0.1", (ushort)(_soloPort + i), "127.0.0.1");
                if (_manager.StartHost())
                {
                    JoinCode = string.Empty;
                    SetState(SessionState.Solo);
                    return true;
                }
                if (_manager.ShutdownInProgress || _manager.IsListening) _manager.Shutdown();
            }
            Mode = NetMode.None;
            Fail("Could not start a local host (ports in use?).");
            return false;
        }

        private async Task StartSoloOverRelayAsync()
        {
            if (!await InitializeAsync()) return;
            SetState(SessionState.Connecting);
            Mode = NetMode.Solo; // before the host starts: approval rejects joiners and PlayerSpawner adds the bot
            try
            {
                var options = new SessionOptions { MaxPlayers = NetworkBootstrap.MaxPlayers, IsPrivate = true }
                    .WithRelayNetwork()
                    .WithNetworkOptions(RelayOverWebSockets());
                _session = await MultiplayerService.Instance.CreateSessionAsync(options);
                Watch(_session);
                JoinCode = string.Empty;
                SetState(SessionState.Solo);
            }
            catch (Exception e)
            {
                Mode = NetMode.None;
                SetState(SessionState.Offline);
                Fail($"Could not start the solo game: {Describe(e)}");
            }
        }

        /// <summary>Leave the session or stop the solo host, then reload the scene for a clean start.</summary>
        public async Task LeaveAsync()
        {
            if (State == SessionState.Offline || State == SessionState.Leaving) return;
            _leavingOnPurpose = true;
            SetState(SessionState.Leaving);
            try
            {
                if (_session != null)
                {
                    var s = _session;
                    _session = null;
                    Unwatch(s);
                    if (s.IsHost) await s.AsHost().DeleteAsync();
                    else await s.LeaveAsync();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LD] Leaving the session failed: {e.Message}");
            }
            finally
            {
                if (_manager && _manager.IsListening) _manager.Shutdown();
                ResetToOffline();
                _leavingOnPurpose = false;
            }
        }

        private bool CanStart()
        {
            if (!_manager) { Fail("No NetworkManager in the scene (add the NetworkBootstrap prefab)."); return false; }
            if (State != SessionState.Offline || _manager.IsListening)
            {
                Fail("Already in a run. Press Leave first.");
                return false;
            }
            return true;
        }

        private void ResetToOffline()
        {
            Mode = NetMode.None;
            JoinCode = string.Empty;
            SetState(SessionState.Offline);
            if (_reloadSceneOnLeave) StartCoroutine(ReloadWhenShutDown());
        }

        private System.Collections.IEnumerator ReloadWhenShutDown()
        {
            // NetworkManager.Shutdown finishes on a later frame.
            while (_manager && (_manager.IsListening || _manager.ShutdownInProgress)) yield return null;
            NetworkSceneFlow.ReloadLocally();
        }

        private void OnClientDisconnected(ulong clientId)
        {
            // On a client this fires for itself when the host is gone or we were rejected.
            if (_leavingOnPurpose || _manager.IsServer || clientId != _manager.LocalClientId) return;
            string reason = string.IsNullOrEmpty(_manager.DisconnectReason) ? "Lost connection to the host." : _manager.DisconnectReason;
            Fail(reason);
            _ = LeaveAsync();
        }

        private void OnTransportFailure()
        {
            if (_leavingOnPurpose) return;
            Fail("Network transport failed.");
            _ = LeaveAsync();
        }

        private void Watch(ISession s)
        {
            s.Deleted += OnSessionGone;
            s.RemovedFromSession += OnSessionGone;
        }

        private void Unwatch(ISession s)
        {
            s.Deleted -= OnSessionGone;
            s.RemovedFromSession -= OnSessionGone;
        }

        private void OnSessionGone()
        {
            if (_leavingOnPurpose || Mode != NetMode.OnlineClient) return;
            Fail("The host closed the session.");
            _ = LeaveAsync();
        }

        private void SetState(SessionState s)
        {
            if (State == s) return;
            State = s;
            StateChanged?.Invoke(s);
        }

        private void Fail(string message)
        {
            LastError = message;
            Debug.LogWarning($"[LD] {message}");
            Error?.Invoke(message);
            GameEvents.RaiseNotify(message, 5f);
        }

        private static string Describe(Exception e) => e is SessionException se ? $"{se.Error} - {se.Message}" : e.Message;
    }
}
