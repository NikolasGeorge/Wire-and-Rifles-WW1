using System.Text;

// Chat text cleanup and flood control, with no Unity dependency so the test
// project compiles this file directly. ChatBox uses it on the server.
public static class ChatRules
{
    public const int MaxLength = 120;

    // One line of plain text: control characters dropped, runs of whitespace
    // collapsed, and '<' '>' removed so nobody can inject rich-text tags into
    // everyone's chat. Empty means "do not send".
    public static string Sanitize(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        StringBuilder builder = new StringBuilder(System.Math.Min(text.Length, MaxLength));
        bool pendingSpace = false;

        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (char.IsControl(c) || c == '<' || c == '>' || char.IsSurrogate(c))
            {
                continue;
            }

            if (pendingSpace)
            {
                if (builder.Length + 1 >= MaxLength)
                {
                    break;
                }

                builder.Append(' ');
                pendingSpace = false;
            }

            if (builder.Length >= MaxLength)
            {
                break;
            }

            builder.Append(c);
        }

        return builder.ToString();
    }
}

// Token bucket per sender: a short burst is fine, a steady stream is not.
// Time is passed in so the rule can be tested without a clock.
public sealed class ChatRateLimiter
{
    private readonly int burst;
    private readonly float secondsPerMessage;

    private float tokens;
    private float lastTime;
    private bool started;

    public ChatRateLimiter(int burst = 4, float secondsPerMessage = 1.5f)
    {
        this.burst = System.Math.Max(1, burst);
        this.secondsPerMessage = System.Math.Max(0.01f, secondsPerMessage);
        tokens = this.burst;
    }

    public bool TryConsume(float now)
    {
        if (started)
        {
            float earned = (now - lastTime) / secondsPerMessage;

            if (earned > 0f)
            {
                tokens = System.Math.Min(burst, tokens + earned);
            }
        }

        started = true;
        lastTime = now;

        if (tokens < 1f)
        {
            return false;
        }

        tokens -= 1f;
        return true;
    }
}
