using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>
/// What the parameters of an <c>id-RSASSA-PSS</c> key hold its signatures to (RFC 4055 section 3.3).
/// </summary>
/// <param name="Hash">The one hash the key signs with. One that no TLS signature scheme uses, such as SHA512/256, leaves it nothing to sign.</param>
/// <param name="MaskHash">The hash MGF1 uses, which need not be <paramref name="Hash" />: SHA1, SHA256, SHA384 or SHA512, or by its name SHA224, SHA512/224 or SHA512/256.</param>
/// <param name="MinimumSaltLength">
/// The shortest salt, in bytes, the key signs with. TLS's salt is as long as the hash (RFC 8446 section 4.2.3),
/// so a key that asks for a longer one signs nothing in TLS.
/// </param>
public sealed record RsaPssKeyRestriction(HashAlgorithmName Hash, HashAlgorithmName MaskHash, int MinimumSaltLength);
