namespace Curl.Networking;

/// <summary>
/// A read of <see cref="ConnectionStream" /> found no held bytes while <see cref="ConnectionStream.ReadsHeldBytesOnly" /> was set.
/// It is an <see cref="IOException" /> because <see cref="System.Net.Security.SslStream" /> passes one on as it is, and wraps any
/// other exception of the stream under it, a cancellation its caller did not ask for included; it stays usable after it (STD-530).
/// </summary>
internal sealed class NoHeldBytesException() : IOException("Only held bytes are read, and none are left.");
