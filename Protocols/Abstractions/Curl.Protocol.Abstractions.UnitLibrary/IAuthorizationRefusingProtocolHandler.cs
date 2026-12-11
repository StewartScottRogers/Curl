namespace Curl.Protocol.Abstractions;

/// <summary>
/// Marks a protocol handler that can never be handed an authorization (a bearer token, an <c>Authorization</c> header)
/// and refuses a transfer that carries one, so a transfer hook that would fetch a token for the transfer first can
/// refuse it before asking any server (EXT-208).
/// </summary>
public interface IAuthorizationRefusingProtocolHandler : IProtocolHandler
{
}
