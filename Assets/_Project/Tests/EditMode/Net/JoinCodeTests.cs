using LastDescent.Net;
using NUnit.Framework;

namespace LastDescent.Tests.Net
{
    public class JoinCodeTests
    {
        [Test]
        public void Normalize_StripsSeparatorsAndUppercases() =>
            Assert.AreEqual("ABCD12", JoinCode.Normalize(" ab-cd_1 2 "));

        [Test]
        public void Normalize_Null_ReturnsEmpty() => Assert.AreEqual(string.Empty, JoinCode.Normalize(null));

        [TestCase("ABC123", true)]
        [TestCase("ABCD1234", true)]
        [TestCase("ABC12", false)]      // too short
        [TestCase("ABCD12345", false)]  // too long
        [TestCase("ABC 12", false)]     // not normalized
        [TestCase("ABC!23", false)]     // bad character
        [TestCase("", false)]
        public void IsValid_ChecksLengthAndCharacters(string code, bool expected) =>
            Assert.AreEqual(expected, JoinCode.IsValid(code));

        [Test]
        public void TryNormalize_AcceptsMessyValidCode()
        {
            Assert.IsTrue(JoinCode.TryNormalize("x7k-q2p", out var code));
            Assert.AreEqual("X7KQ2P", code);
        }

        [Test]
        public void TryNormalize_RejectsNonAscii() => Assert.IsFalse(JoinCode.TryNormalize("ÄBC123", out _));
    }
}
