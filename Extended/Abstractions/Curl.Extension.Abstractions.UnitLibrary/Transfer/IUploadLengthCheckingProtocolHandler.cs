namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// An extended protocol's handler that itself fails an upload ending before the length it had at the start, because it sends the
/// upload while reading it and has something to undo on the server (<c>s3</c> aborts, <c>abfs</c> deletes) or to close (<c>smb</c>).
/// Every other extended protocol's upload is held to its length by the composition (ADR-2004).
/// </summary>
public interface IUploadLengthCheckingProtocolHandler : IProtocolHandler;
