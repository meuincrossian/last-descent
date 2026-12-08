using LastDescent.Net;
using NUnit.Framework;

namespace LastDescent.Tests.EditMode
{
    public class VoiceStateTests
    {
        [Test]
        public void NewState_MicOffHeadsetOn()
        {
            var v = new VoiceState();
            Assert.IsFalse(v.MicOn);
            Assert.IsTrue(v.HeadsetOn);
            Assert.IsFalse(v.Transmitting);
        }

        [Test]
        public void ToggleMic_TurnsTransmittingOnAndOff()
        {
            var v = new VoiceState();
            v.ToggleMic();
            Assert.IsTrue(v.Transmitting);
            v.ToggleMic();
            Assert.IsFalse(v.Transmitting);
        }

        [Test]
        public void HeadsetOff_MutesMic_AndHeadsetOnRestoresIt()
        {
            var v = new VoiceState();
            v.ToggleMic();
            v.ToggleHeadset();
            Assert.IsFalse(v.HeadsetOn);
            Assert.IsFalse(v.MicOn);
            Assert.IsFalse(v.Transmitting);
            v.ToggleHeadset();
            Assert.IsTrue(v.HeadsetOn);
            Assert.IsTrue(v.MicOn, "The mic comes back as it was before deafening");
        }

        [Test]
        public void MicOnWhileDeafened_TurnsHeadsetOn()
        {
            var v = new VoiceState();
            v.ToggleHeadset();
            v.ToggleMic();
            Assert.IsTrue(v.HeadsetOn);
            Assert.IsTrue(v.Transmitting);
        }

        [Test]
        public void Reset_GoesBackToDefaults()
        {
            var v = new VoiceState();
            v.ToggleMic();
            v.ToggleHeadset();
            v.Reset();
            Assert.IsFalse(v.MicOn);
            Assert.IsTrue(v.HeadsetOn);
        }
    }
}
