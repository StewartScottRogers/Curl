using System.Security.Cryptography;

namespace Curl.Networking;

/// <summary>A padded cipher's ciphertext is empty or no whole number of blocks, which OpenSSL names apart from a wrong padding.</summary>
internal sealed class CipherFinalBlockLengthException() : CryptographicException("The ciphertext is empty or no whole number of blocks.");
