using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>
/// What the parameters of an <c>id-RSASSA-PSS</c> key hold its signatures to (RFC 4055 section 3.3).
/// </summary>
/// <param name="Hash">The one hash the key signs with.</param>
/// <param name="MinimumSaltLength">
/// The shortest salt, in bytes, the key signs with. TLS's salt is as long as the hash (RFC 8446 section 4.2.3),
/// so a key that asks for a longer one signs nothing in TLS.
/// </param>
public sealed record RsaPssKeyRestriction(HashAlgorithmName Hash, int MinimumSaltLength);
