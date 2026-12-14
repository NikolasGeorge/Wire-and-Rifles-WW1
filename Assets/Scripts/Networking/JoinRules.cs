using System;

public enum JoinDecision : byte
{
    Accepted = 0,
    VersionMismatch = 1,
    WrongPassword = 2,
    Kicked = 3
}

// Who the host lets in, with no Unity or Fish-Net dependency so the test
// project compiles this file directly. JoinAuthenticator applies it.
//
// The password keeps strangers who find the address out of a friends' game.
// It travels unencrypted like the rest of the game's traffic, so it is not
// a place for a password used anywhere else.
public static class JoinRules
{
    public const int MaxPasswordLength = 32;

    // How long a kicked player's address stays refused. Players at one house
    // share an address, so a kick must not lock the others out for good.
    public const float KickBanSeconds = 600f;

    // Whether a kick should refuse this address at all. Every bot and second
    // copy of the game on the host's own PC comes from loopback, so banning
    // it would refuse all of them for one kick.
    public static bool ShouldBanAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return false;
        }

        string trimmed = address.Trim();

        return !(trimmed == "::1" || trimmed.StartsWith("127.", StringComparison.Ordinal)
            || trimmed.StartsWith("::ffff:127.", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase));
    }

    public static string CleanPassword(string password)
    {
        string trimmed = (password ?? "").Trim();
        return trimmed.Length > MaxPasswordLength ? trimmed.Substring(0, MaxPasswordLength) : trimmed;
    }

    public static bool HasPassword(string serverPassword)
    {
        return CleanPassword(serverPassword).Length > 0;
    }

    // The version is checked first, so a player on an old build always
    // learns that the build is the problem, whatever else is wrong.
    public static JoinDecision Decide(string serverVersion, string clientVersion,
        string serverPassword, string clientPassword, bool kickedEarlier)
    {
        if (!string.Equals(serverVersion, clientVersion, StringComparison.Ordinal))
        {
            return JoinDecision.VersionMismatch;
        }

        if (kickedEarlier)
        {
            return JoinDecision.Kicked;
        }

        string required = CleanPassword(serverPassword);

        if (required.Length > 0 && !string.Equals(required, CleanPassword(clientPassword), StringComparison.Ordinal))
        {
            return JoinDecision.WrongPassword;
        }

        return JoinDecision.Accepted;
    }

    // What the refused player is told. Null when accepted.
    public static string RefusalMessage(JoinDecision decision, string clientVersion, string serverVersion, string clientPassword)
    {
        switch (decision)
        {
            case JoinDecision.VersionMismatch:
                return "Version mismatch: you have " + clientVersion + ", the host has " + serverVersion
                    + ". Get the same build as the host.";

            case JoinDecision.WrongPassword:
                return CleanPassword(clientPassword).Length == 0
                    ? "This game has a password. Type it in the Password box and join again."
                    : "Wrong password. Check it with the host and join again.";

            case JoinDecision.Kicked:
                return "You were kicked from this game. Try again in a few minutes.";

            default:
                return null;
        }
    }
}
