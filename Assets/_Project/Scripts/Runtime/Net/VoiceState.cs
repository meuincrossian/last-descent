using System;

namespace LastDescent.Net
{
    /// <summary>
    /// Mic and headset switches for voice chat, Discord style. Plain C# so it is unit-tested apart from Vivox.
    /// The mic starts off and the headset on. Turning the headset off silences the teammate and also mutes the mic;
    /// turning it back on restores the mic as it was. Turning the mic on while deafened turns the headset on too.
    /// </summary>
    public sealed class VoiceState
    {
        private bool _micBeforeDeafen;

        /// <summary>The player wants to talk (only sent while the headset is on).</summary>
        public bool MicOn { get; private set; }
        /// <summary>The player hears the teammate.</summary>
        public bool HeadsetOn { get; private set; } = true;
        /// <summary>The microphone actually transmits.</summary>
        public bool Transmitting => MicOn && HeadsetOn;

        /// <summary>Raised after any change.</summary>
        public event Action Changed;

        /// <summary>Mic icon or the V key.</summary>
        public void ToggleMic()
        {
            if (!HeadsetOn) { HeadsetOn = true; MicOn = true; }
            else MicOn = !MicOn;
            Changed?.Invoke();
        }

        /// <summary>Headset icon.</summary>
        public void ToggleHeadset()
        {
            if (HeadsetOn) { _micBeforeDeafen = MicOn; MicOn = false; HeadsetOn = false; }
            else { HeadsetOn = true; MicOn = _micBeforeDeafen; }
            Changed?.Invoke();
        }

        /// <summary>Back to the defaults (mic off, headset on), e.g. when a new room starts.</summary>
        public void Reset()
        {
            MicOn = false;
            HeadsetOn = true;
            _micBeforeDeafen = false;
            Changed?.Invoke();
        }
    }
}
