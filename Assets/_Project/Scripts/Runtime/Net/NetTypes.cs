namespace LastDescent.Net
{
    /// <summary>What <see cref="SessionService"/> is doing right now.</summary>
    public enum SessionState : byte
    {
        /// <summary>Nothing running. Solo can start; online needs <see cref="SessionService.InitializeAsync"/>.</summary>
        Offline = 0,
        /// <summary>Initializing Unity Services and signing in.</summary>
        Initializing = 1,
        /// <summary>Creating or joining an online session.</summary>
        Connecting = 2,
        /// <summary>Hosting an online session (waiting for or playing with a partner).</summary>
        Hosting = 3,
        /// <summary>Connected to someone else's online session.</summary>
        Client = 4,
        /// <summary>Offline host with the AI teammate.</summary>
        Solo = 5,
        /// <summary>Shutting down.</summary>
        Leaving = 6,
    }

    /// <summary>How this run was started. Read by <see cref="PlayerSpawner"/> to decide whether to add a bot.</summary>
    public enum NetMode : byte
    {
        /// <summary>Not running.</summary>
        None = 0,
        /// <summary>Offline host + bot teammate.</summary>
        Solo = 1,
        /// <summary>Online host (Relay).</summary>
        OnlineHost = 2,
        /// <summary>Online client (Relay).</summary>
        OnlineClient = 3,
    }
}
