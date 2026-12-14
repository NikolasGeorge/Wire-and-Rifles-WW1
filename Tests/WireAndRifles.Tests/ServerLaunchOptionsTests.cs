using NUnit.Framework;

namespace WireAndRifles.Tests
{
    /// <summary>
    /// The dedicated server is configured from its command line; a typo must
    /// fall back to the scene's settings, never start on a nonsense port.
    /// </summary>
    public class ServerLaunchOptionsTests
    {
        [Test]
        public void NoArgumentsMeansNotADedicatedServer()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "Game.exe" });

            Assert.That(options.Dedicated, Is.False);
            Assert.That(options.Port, Is.Null);
            Assert.That(options.MaxPlayers, Is.Null);
            Assert.That(options.MinPlayers, Is.Null);
            Assert.That(options.Problems, Is.Empty);
        }

        [Test]
        public void NullArgumentsAreSafe()
        {
            Assert.That(ServerLaunchOptions.Parse(null).Dedicated, Is.False);
        }

        [Test]
        public void ReadsTheStartServerScriptLine()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[]
            {
                "Game.exe", "-batchmode", "-nographics", "-server", "-port", "7770",
                "-maxplayers", "32", "-minplayers", "2", "-logFile", "server.log"
            });

            Assert.That(options.Dedicated, Is.True);
            Assert.That(options.Port, Is.EqualTo((ushort)7770));
            Assert.That(options.MaxPlayers, Is.EqualTo(32));
            Assert.That(options.MinPlayers, Is.EqualTo(2));
            Assert.That(options.Problems, Is.Empty);
        }

        [TestCase("-dedicated")]
        [TestCase("-SERVER")]
        public void ServerFlagSpellings(string flag)
        {
            Assert.That(ServerLaunchOptions.Parse(new[] { flag }).Dedicated, Is.True);
        }

        [Test]
        public void EqualsFormWorks()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-port=7777", "-MaxPlayers=16" });

            Assert.That(options.Port, Is.EqualTo((ushort)7777));
            Assert.That(options.MaxPlayers, Is.EqualTo(16));
        }

        [TestCase("0")]
        [TestCase("65536")]
        [TestCase("-5")]
        [TestCase("abc")]
        public void BadPortsAreIgnoredAndReported(string port)
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-port", port });

            Assert.That(options.Port, Is.Null);
            Assert.That(options.Problems, Has.Count.EqualTo(1));
        }

        [Test]
        public void MissingValueDoesNotSwallowTheNextOption()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-port", "-server" });

            Assert.That(options.Port, Is.Null);
            Assert.That(options.Dedicated, Is.True);
            Assert.That(options.Problems, Has.Count.EqualTo(1));
        }

        [Test]
        public void MaxPlayersOutOfRangeIsIgnored()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-maxplayers", "0", "-minplayers", "9999" });

            Assert.That(options.MaxPlayers, Is.Null);
            Assert.That(options.MinPlayers, Is.Null);
            Assert.That(options.Problems, Has.Count.EqualTo(2));
        }

        [Test]
        public void ReadsAPassword()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-server", "-password", "trench42" });

            Assert.That(options.Password, Is.EqualTo("trench42"));
            Assert.That(options.Problems, Is.Empty);
        }

        [Test]
        public void PasswordCanLookLikeANumber()
        {
            Assert.That(ServerLaunchOptions.Parse(new[] { "-password=1234" }).Password, Is.EqualTo("1234"));
        }

        [Test]
        public void TooLongPasswordIsRefused()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-password", new string('x', 40) });

            Assert.That(options.Password, Is.Null);
            Assert.That(options.Problems, Has.Count.EqualTo(1));
        }

        [Test]
        public void ReadsTheStartBotsLine()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[]
            {
                "Game.exe", "-batchmode", "-nographics", "-bot", "-connect", "81.2.3.4:7771",
                "-name", "Bot3", "-password", "trench42", "-logFile", "bot3.log"
            });

            Assert.That(options.Bot, Is.True);
            Assert.That(options.Dedicated, Is.False);
            Assert.That(options.Connect, Is.EqualTo("81.2.3.4:7771"));
            Assert.That(options.Name, Is.EqualTo("Bot3"));
            Assert.That(options.Password, Is.EqualTo("trench42"));
            Assert.That(options.Problems, Is.Empty);
        }

        [TestCase("attack", GameMode.AttackAndSecure)]
        [TestCase("Conquest", GameMode.Conquest)]
        public void ReadsGameMode(string text, GameMode expected)
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-server", "-mode", text });

            Assert.That(options.Mode, Is.EqualTo(expected));
            Assert.That(options.Problems, Is.Empty);

            Assert.That(ServerLaunchOptions.Parse(new[] { "-mode=" + text }).Mode, Is.EqualTo(expected));
        }

        [Test]
        public void UnknownGameModeIsAProblem()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-server", "-mode", "rush" });

            Assert.That(options.Mode, Is.Null);
            Assert.That(options.Problems, Has.Count.EqualTo(1));
        }

        [Test]
        public void BotOptionsNeedValues()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-bot", "-connect", "-name" });

            Assert.That(options.Connect, Is.Null);
            Assert.That(options.Name, Is.Null);
            Assert.That(options.Problems, Has.Count.EqualTo(2));
        }

        [Test]
        public void MinPlayersIsCappedAtMaxPlayers()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-maxplayers", "4", "-minplayers", "8" });

            Assert.That(options.MinPlayers, Is.EqualTo(4));
            Assert.That(options.Problems, Has.Count.EqualTo(1));
        }

        [Test]
        public void ReadsLagAndLoss()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-bot", "-lag", "150", "-loss=2.5%" });

            Assert.That(options.LagMs, Is.EqualTo(150));
            Assert.That(options.LossPercent, Is.EqualTo(2.5).Within(1e-9));
            Assert.That(options.Problems, Is.Empty);
        }

        [Test]
        public void NoLagOrLossByDefault()
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-bot" });

            Assert.That(options.LagMs, Is.Null);
            Assert.That(options.LossPercent, Is.Null);
        }

        [TestCase("-lag", "-1")]
        [TestCase("-lag", "5000")]
        [TestCase("-lag", "fast")]
        [TestCase("-loss", "80")]
        [TestCase("-loss", "lots")]
        public void BadLagOrLossIsAProblem(string option, string value)
        {
            ServerLaunchOptions options = ServerLaunchOptions.Parse(new[] { "-bot", option, value });

            Assert.That(options.LagMs, Is.Null);
            Assert.That(options.LossPercent, Is.Null);
            Assert.That(options.Problems, Has.Count.EqualTo(1));
        }
    }
}
