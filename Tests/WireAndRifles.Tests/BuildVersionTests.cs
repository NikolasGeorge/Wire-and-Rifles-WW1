using NUnit.Framework;

namespace WireAndRifles.Tests
{
    /// <summary>
    /// The join check compares versions exactly, so the bump has to produce
    /// a new, well-formed version every time.
    /// </summary>
    public class BuildVersionTests
    {
        [TestCase("0.2.0", "0.2.1")]
        [TestCase("0.2.9", "0.2.10")]
        [TestCase("1.4.17", "1.4.18")]
        [TestCase("0.2", "0.2.1")]
        [TestCase("1", "1.0.1")]
        [TestCase(" 0.3.0 ", "0.3.1")]
        [TestCase("0.2.0-test", "0.2.1")]
        [TestCase("0.2.0+build5", "0.2.1")]
        public void BumpsThePatchNumber(string current, string expected)
        {
            Assert.That(BuildVersion.BumpPatch(current), Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("abc")]
        [TestCase("0.x.1")]
        [TestCase("-1.0.0")]
        public void UnreadableVersionsStartOver(string current)
        {
            Assert.That(BuildVersion.BumpPatch(current), Is.EqualTo("0.0.1"));
        }

        [TestCase("Wire and Warfare WW1", "0.2.0", "Wire_and_Warfare_WW1-v0.2.0")]
        [TestCase("Game: The Sequel!", "1.0.0", "Game_The_Sequel-v1.0.0")]
        [TestCase("", "0.1.0", "Unnamed-v0.1.0")]
        public void BuildFolderNamesAreSafeForPathsAndLinks(string product, string version, string expected)
        {
            Assert.That(BuildVersion.BuildFolderName(product, version), Is.EqualTo(expected));
        }
    }
}
