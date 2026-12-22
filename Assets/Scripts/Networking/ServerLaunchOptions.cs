using System;
using System.Collections.Generic;
using System.Globalization;

// Command-line options for running the game as a dedicated server, e.g.
//   "Wire and Warfare WW1.exe" -batchmode -nographics -server -port 7770 -maxplayers 32
// or as a bot player for load testing (BotClient), e.g.
//   "Wire and Warfare WW1.exe" -batchmode -nographics -bot -connect 127.0.0.1 -name Bot1
// optionally with a bad connection: -lag 150 -loss 2 (Development builds only)
//
// No Unity dependency, so the test project compiles this file directly.
// DedicatedServerBoot applies the result.
public sealed class ServerLaunchOptions
{
    public const int MaxPlayersLimit = 256;
    public const int MaxPasswordLength = 32;
    public const int MaxLagMs = 2000;
    public const double MaxLossPercent = 50;

    // -server or -dedicated: start a server with no local player.
    public bool Dedicated;

    // -port N. Null keeps the transport's own port.
    public ushort? Port;

    // -maxplayers N. Null keeps the transport's own limit.
    public int? MaxPlayers;

    // -minplayers N: players needed to leave warmup. Null keeps the scene's.
    public int? MinPlayers;

    // -password WORD: players must type it to join. Null for none.
    // A bot sends it when joining.
    public string Password;

    // -mode front|conquest|attack: the game mode. Null keeps the scene's setting.
    public GameMode? Mode;

    // -bot: join a game as a computer-controlled player.
    public bool Bot;

    // -connect ADDRESS: where a bot joins (IP, IP:port or host name).
    public string Connect;

    // -name NAME: a bot's player name.
    public string Name;

    // -lag MS: a bot delays everything it sends by this many milliseconds
    // (Fish-Net's latency simulator; Development builds only).
    public int? LagMs;

    // -loss PERCENT: a bot drops this share of the unreliable packets it
    // sends, e.g. 2 for 2%. Development builds only.
    public double? LossPercent;

    // Options that were recognised but had a bad value, for the log.
    public readonly List<string> Problems = new List<string>();

    // Accepts "-port 7770" and "-port=7770", any case. Anything else on the
    // command line (Unity's own options) is ignored.
    public static ServerLaunchOptions Parse(string[] args)
    {
        ServerLaunchOptions options = new ServerLaunchOptions();

        if (args == null)
        {
            return options;
        }

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i] ?? "";
            string name = arg;
            string value = null;
            int equals = arg.IndexOf('=');

            if (equals > 0)
            {
                name = arg.Substring(0, equals);
                value = arg.Substring(equals + 1);
            }

            name = name.ToLowerInvariant();

            switch (name)
            {
                case "-server":
                case "-dedicated":
                    options.Dedicated = true;
                    continue;

                case "-bot":
                    options.Bot = true;
                    continue;

                case "-connect":
                case "-name":
                case "-port":
                case "-maxplayers":
                case "-minplayers":
                case "-password":
                case "-mode":
                case "-lag":
                case "-loss":
                    break;

                default:
                    continue;
            }

            if (value == null)
            {
                if (i + 1 < args.Length && !IsOptionName(args[i + 1]))
                {
                    value = args[++i];
                }
                else
                {
                    options.Problems.Add(name + " needs a value after it.");
                    continue;
                }
            }

            if (name == "-connect" || name == "-name")
            {
                string text = value.Trim();

                if (text.Length == 0)
                {
                    options.Problems.Add(name + " needs a value after it.");
                }
                else if (name == "-connect")
                {
                    options.Connect = text;
                }
                else
                {
                    options.Name = text;
                }

                continue;
            }

            if (name == "-mode")
            {
                if (AttackSecureRules.TryParse(value, out GameMode mode))
                {
                    options.Mode = mode;
                }
                else
                {
                    options.Problems.Add("-mode \"" + value + "\" is not a game mode (use front, conquest or attack).");
                }

                continue;
            }

            if (name == "-password")
            {
                string password = value.Trim();

                if (password.Length == 0 || password.Length > MaxPasswordLength)
                {
                    options.Problems.Add("-password must be 1 to " + MaxPasswordLength + " characters.");
                }
                else
                {
                    options.Password = password;
                }

                continue;
            }

            if (name == "-loss")
            {
                if (!double.TryParse(value.Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out double loss)
                    || double.IsNaN(loss) || loss < 0 || loss > MaxLossPercent)
                {
                    options.Problems.Add("-loss must be a percentage from 0 to " + MaxLossPercent + ", got \"" + value + "\".");
                }
                else
                {
                    options.LossPercent = loss;
                }

                continue;
            }

            if (!int.TryParse(value.Trim(), out int number))
            {
                options.Problems.Add(name + " \"" + value + "\" is not a number.");
                continue;
            }

            switch (name)
            {
                case "-port":
                    if (number < 1 || number > ushort.MaxValue)
                    {
                        options.Problems.Add("-port must be 1 to 65535, got " + number + ".");
                    }
                    else
                    {
                        options.Port = (ushort)number;
                    }

                    break;

                case "-maxplayers":
                    if (number < 1 || number > MaxPlayersLimit)
                    {
                        options.Problems.Add("-maxplayers must be 1 to " + MaxPlayersLimit + ", got " + number + ".");
                    }
                    else
                    {
                        options.MaxPlayers = number;
                    }

                    break;

                case "-lag":
                    if (number < 0 || number > MaxLagMs)
                    {
                        options.Problems.Add("-lag must be 0 to " + MaxLagMs + " ms, got " + number + ".");
                    }
                    else
                    {
                        options.LagMs = number;
                    }

                    break;

                case "-minplayers":
                    if (number < 1 || number > MaxPlayersLimit)
                    {
                        options.Problems.Add("-minplayers must be 1 to " + MaxPlayersLimit + ", got " + number + ".");
                    }
                    else
                    {
                        options.MinPlayers = number;
                    }

                    break;
            }
        }

        if (options.MinPlayers.HasValue && options.MaxPlayers.HasValue && options.MinPlayers > options.MaxPlayers)
        {
            options.Problems.Add("-minplayers " + options.MinPlayers + " is more than -maxplayers "
                + options.MaxPlayers + "; using " + options.MaxPlayers + ".");
            options.MinPlayers = options.MaxPlayers;
        }

        return options;
    }

    // "-5" is a negative number, not an option name.
    private static bool IsOptionName(string arg)
    {
        return !string.IsNullOrEmpty(arg) && arg[0] == '-' && arg.Length > 1 && !char.IsDigit(arg[1]);
    }
}
