namespace Curl.Protocol.Abstractions;

/// <summary>
/// A read over TLS, made after a send met the server's reset, that found no response waiting, only the reset or the alert
/// before it. The send's failure is the transfer's, not this read's (BL-7638).
/// </summary>
/// <param name="readFailure">What the read met.</param>
public sealed class RequestMetResetException(Exception readFailure)
    : IOException("The request met the server's reset.", readFailure);
