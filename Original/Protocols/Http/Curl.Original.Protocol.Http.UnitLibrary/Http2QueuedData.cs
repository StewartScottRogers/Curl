namespace Curl.Original.Protocol.Http;

/// <summary>DATA put in line on an HTTP/2 connection (<see cref="Http2Session.QueueDataAsync" />), which its peer may not have taken yet.</summary>
/// <param name="Length">How many bytes were put in line, 0 when the windows were used up.</param>
/// <param name="GoneOut">Completes once they are out, or fails as the connection failed them; completed when there were none.</param>
/// <param name="RefusedAtFrame">How many frames the session had read when the windows cut the DATA short, or <see langword="null" /> when they did not.</param>
internal readonly record struct Http2QueuedData(int Length, Task GoneOut, long? RefusedAtFrame);
