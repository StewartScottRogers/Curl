using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Ends an <see cref="SmtpSession" /> when the server closes the connection before a reply is complete, or a read of
/// it fails: a clean close is exit 56 with <c>response reading failed (errno: N)</c>, and a read that
/// failed with a socket error, as a TCP reset does, is exit 56 with curl's <c>Recv failure: &lt;words&gt;</c> (STD-414).
/// </summary>
/// <param name="failure">What the connection threw on the read, or <see langword="null" /> for a clean close.</param>
internal sealed class SmtpReplyMissingException(IOException? failure)
    : Exception(SmtpSessionMessages.ResponseMissing(failure));
