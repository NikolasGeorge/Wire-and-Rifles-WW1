// Parses what a player types into the join box. No Unity or Fish-Net
// dependency, so the test project compiles it directly.
//
// Accepted:  81.2.3.4            -> 81.2.3.4, default port
//            81.2.3.4:7771       -> 81.2.3.4, 7771
//            myhost.ddns.net     -> host name, default port
//            [2001:db8::1]:7771  -> IPv6 in brackets, 7771
//            2001:db8::1         -> bare IPv6, default port
public static class JoinAddress
{
    public static bool TryParse(string input, ushort defaultPort, out string host, out ushort port)
    {
        host = "";
        port = defaultPort;

        string text = input == null ? "" : input.Trim();

        if (text.Length == 0 || text.IndexOf(' ') >= 0)
        {
            return false;
        }

        // [IPv6] or [IPv6]:port
        if (text[0] == '[')
        {
            int close = text.IndexOf(']');

            if (close < 2)
            {
                return false;
            }

            host = text.Substring(1, close - 1);
            string rest = text.Substring(close + 1);

            if (rest.Length == 0)
            {
                return true;
            }

            return rest[0] == ':' && TryParsePort(rest.Substring(1), out port);
        }

        int firstColon = text.IndexOf(':');
        int lastColon = text.LastIndexOf(':');

        // More than one colon without brackets: a bare IPv6 address.
        if (firstColon >= 0 && firstColon != lastColon)
        {
            host = text;
            return true;
        }

        if (firstColon < 0)
        {
            host = text;
            return true;
        }

        if (firstColon == 0)
        {
            return false;
        }

        host = text.Substring(0, firstColon);
        return TryParsePort(text.Substring(firstColon + 1), out port);
    }

    private static bool TryParsePort(string text, out ushort port)
    {
        return ushort.TryParse(text, out port) && port != 0;
    }
}
