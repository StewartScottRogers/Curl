namespace Curl.Original.Protocol.Ws;

/// <summary>The reply to an upgrade request: its status code, its head and what followed the head.</summary>
/// <param name="StatusCode">The status code; <c>101</c> accepts the upgrade.</param>
/// <param name="Head">The head as received, status line to blank line, for <c>-D</c> and <c>-v</c>: the last head, the one that decides the upgrade.</param>
/// <param name="Remaining">The bytes received after the head: the start of the first frames.</param>
internal sealed record WsUpgradeResponse(int StatusCode, byte[] Head, byte[] Remaining)
{
    /// <summary>
    /// The interim heads (<c>100</c>, <c>102</c>, <c>103</c> and any other <c>1xx</c> but <c>101</c>) that came
    /// before <see cref="Head" />, as received and in order; empty when none did (BL-6895).
    /// </summary>
    public byte[] InterimHeads { get; init; } = [];

    /// <summary>
    /// Whether the peer closed before the head's empty line and curl takes the head as complete: the transfer ends
    /// there, neither upgraded nor refused (BL-7127).
    /// </summary>
    public bool IsCutByClose { get; init; }

    /// <summary>Gets how much of a head the close cut curl acts on: all but a last line nothing followed (BL-7447).</summary>
    public int ActedHeadLength { get; init; }

    /// <summary>
    /// What <c>-v</c> shows of a line the close cut off that is no part of the head: the unfinished line, or the
    /// header curl dropped; empty when there is neither (BL-7139).
    /// </summary>
    public byte[] CutOffLine { get; init; } = [];

    /// <summary>Whether <see cref="CutOffLine" /> is a whole header line with no colon, which <c>-v</c> calls invalid.</summary>
    public bool CutOffLineIsInvalid { get; init; }
}
