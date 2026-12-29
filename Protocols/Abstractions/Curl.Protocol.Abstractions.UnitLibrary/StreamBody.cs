namespace Curl.Protocol.Abstractions;

/// <summary>
/// An HTTP request body produced while sending, such as a multipart body with a file
/// part (ADR-0014).
/// </summary>
/// <param name="Content">
/// The stream the body is read from. The handler reads it but does not own it; whoever
/// built the body disposes it.
/// </param>
/// <param name="Length">
/// The body's size in bytes, sent as <c>Content-Length</c>, or <see langword="null" />
/// when the size is unknown and the body is sent with <c>Transfer-Encoding: chunked</c>,
/// as curl does.
/// </param>
/// <param name="ContentType">The value of the <c>Content-Type</c> header; never null.</param>
/// <exception cref="ArgumentNullException"><paramref name="ContentType" /> is <see langword="null" />.</exception>
public sealed record StreamBody(Stream Content, long? Length, string ContentType)
    : HttpRequestBody(ContentType)
{
    /// <summary>
    /// Gets a value indicating whether reading <see cref="Content" /> waits on nothing but this computer's memory and
    /// files, as a form of files and literal fields does. The HTTP/1.x request head then waits for the first piece and
    /// goes out with it in one write, as curl 8.24.0 sends them, however long the read takes (BL-7602). Otherwise a read
    /// that does not finish at once sends the head on its own first, so that a server can answer a silent source.
    /// </summary>
    public bool IsContentAtHand { get; init; }
}
