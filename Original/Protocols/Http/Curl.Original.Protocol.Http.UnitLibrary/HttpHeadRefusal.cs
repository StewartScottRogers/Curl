namespace Curl.Original.Protocol.Http;

/// <summary>
/// A response header curl 8.21.0 refuses while it reads the head, and the failure it reports
/// (<see cref="HttpResponseBodyReader.FindHeadRefusal" />).
/// </summary>
/// <param name="HeaderIndex">The refused header's index in the head's headers.</param>
/// <param name="Failure">The failure curl reports for it.</param>
internal sealed record HttpHeadRefusal(int HeaderIndex, HttpTransferException Failure)
{
    /// <summary>
    /// Gets a value indicating whether the refused header's own lines are still reported as
    /// <c>-v</c> <c>&lt;</c> lines, though not written to the header output, as curl 8.21.0
    /// writes the header past <see cref="HttpResponseHeadReader.MaximumHeaderCount" /> (measured,
    /// BL-1431 Notes). Otherwise neither it nor any line after it is reported.
    /// </summary>
    internal bool ReportsRefusedHeaderLines { get; init; }

    /// <summary>Gives the refusal of the header that arrived first, since curl stops reading the head there.</summary>
    /// <param name="first">A refusal, or <see langword="null" />.</param>
    /// <param name="second">Another refusal, or <see langword="null" />.</param>
    /// <returns>The earlier of the two, or <see langword="null" /> when there is none.</returns>
    internal static HttpHeadRefusal? Earlier(HttpHeadRefusal? first, HttpHeadRefusal? second) =>
        first is null || second?.HeaderIndex < first.HeaderIndex ? second : first;
}
