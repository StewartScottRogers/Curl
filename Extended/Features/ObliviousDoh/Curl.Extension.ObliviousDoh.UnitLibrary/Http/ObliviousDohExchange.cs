namespace Curl.Extension.ObliviousDoh.Http;

/// <summary>What one request to the proxy or the target came to.</summary>
/// <param name="Response">The response, or <see langword="null" /> when the exchange failed.</param>
/// <param name="ConnectFailure">Why the connection was not made, <see cref="ObliviousDohConnectFailure.None" /> when it was.</param>
public sealed record ObliviousDohExchange(ObliviousDohHttpResponse? Response, ObliviousDohConnectFailure ConnectFailure);
