namespace Curl.Engine;

/// <summary>
/// How long a test's multi handle lets an action wait for a transfer to reach its next wait: a hang limit, not a speed.
/// The action returns as soon as the transfer gets there. With 30 seconds a busy CI computer ended the action first, and
/// the socket callback was never told the read wait (BL-7348).
/// </summary>
internal static class SocketWaitPatience
{
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);
}
