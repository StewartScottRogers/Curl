using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>Encrypts or decrypts one block of a keyed block cipher.</summary>
/// <param name="source">The block to transform.</param>
/// <param name="destination">Where the transformed block goes; never the same memory as <paramref name="source" />.</param>
public delegate void BlockTransform(ReadOnlySpan<byte> source, Span<byte> destination);

/// <summary>
/// Decryption in the modes of NIST SP 800-38A over any block cipher, for the ciphers and modes the BCL has none of (ADR-1915). The
/// stream modes work on whole blocks of feedback (CFB128 for a 16-byte block). Nothing here removes padding.
/// </summary>
/// <remarks>Constant-time in the data, as far as the block transform is. Every buffer that held keystream or plaintext is zeroed.</remarks>
public static class BlockCipherModes
{
    /// <summary>Decrypts in electronic codebook mode (section 6.1).</summary>
    /// <param name="decryptBlock">The cipher's block decryption.</param>
    /// <param name="blockSize">The cipher's block size in bytes.</param>
    /// <param name="ciphertext">A whole number of blocks.</param>
    /// <returns>The plaintext, with its padding.</returns>
    /// <exception cref="CryptographicException"><paramref name="ciphertext" /> is not a whole number of blocks.</exception>
    public static byte[] DecryptEcb(BlockTransform decryptBlock, int blockSize, ReadOnlySpan<byte> ciphertext)
    {
        RequireWholeBlocks(ciphertext.Length, blockSize);
        byte[] plaintext = new byte[ciphertext.Length];
        for (int offset = 0; offset < ciphertext.Length; offset += blockSize)
        {
            decryptBlock(ciphertext.Slice(offset, blockSize), plaintext.AsSpan(offset, blockSize));
        }

        return plaintext;
    }

    /// <summary>Decrypts in cipher block chaining mode (section 6.2).</summary>
    /// <param name="decryptBlock">The cipher's block decryption.</param>
    /// <param name="initializationVector">The initialization vector, as long as the cipher's block.</param>
    /// <param name="ciphertext">A whole number of blocks.</param>
    /// <returns>The plaintext, with its padding.</returns>
    /// <exception cref="CryptographicException"><paramref name="ciphertext" /> is not a whole number of blocks.</exception>
    public static byte[] DecryptCbc(BlockTransform decryptBlock, ReadOnlySpan<byte> initializationVector, ReadOnlySpan<byte> ciphertext)
    {
        byte[] plaintext = DecryptEcb(decryptBlock, initializationVector.Length, ciphertext);
        for (int index = 0; index < plaintext.Length; index++)
        {
            plaintext[index] ^= index < initializationVector.Length ? initializationVector[index] : ciphertext[index - initializationVector.Length];
        }

        return plaintext;
    }

    /// <summary>Decrypts in cipher feedback mode with whole blocks of feedback (section 6.3).</summary>
    /// <param name="encryptBlock">The cipher's block encryption, which this mode decrypts with too.</param>
    /// <param name="initializationVector">The initialization vector, as long as the cipher's block.</param>
    /// <param name="ciphertext">Any number of bytes.</param>
    /// <returns>The plaintext, as long as the ciphertext.</returns>
    public static byte[] DecryptCfb(BlockTransform encryptBlock, ReadOnlySpan<byte> initializationVector, ReadOnlySpan<byte> ciphertext)
    {
        byte[] plaintext = new byte[ciphertext.Length];
        byte[] feedback = initializationVector.ToArray();
        byte[] keyStream = new byte[feedback.Length];
        for (int offset = 0; offset < ciphertext.Length; offset += feedback.Length)
        {
            encryptBlock(feedback, keyStream);
            ReadOnlySpan<byte> block = ciphertext[offset..Math.Min(offset + feedback.Length, ciphertext.Length)];
            ExclusiveOr(block, keyStream, plaintext.AsSpan(offset));
            block.CopyTo(feedback);
        }

        CryptographicOperations.ZeroMemory(keyStream);
        return plaintext;
    }

    /// <summary>Decrypts, or encrypts, in output feedback mode (section 6.4).</summary>
    /// <param name="encryptBlock">The cipher's block encryption, which this mode decrypts with too.</param>
    /// <param name="initializationVector">The initialization vector, as long as the cipher's block.</param>
    /// <param name="source">Any number of bytes.</param>
    /// <returns>The transformed bytes, as many as in <paramref name="source" />.</returns>
    public static byte[] ApplyOfb(BlockTransform encryptBlock, ReadOnlySpan<byte> initializationVector, ReadOnlySpan<byte> source)
    {
        byte[] result = new byte[source.Length];
        byte[] input = initializationVector.ToArray();
        byte[] keyStream = new byte[input.Length];
        for (int offset = 0; offset < source.Length; offset += input.Length)
        {
            encryptBlock(input, keyStream);
            ExclusiveOr(source[offset..Math.Min(offset + input.Length, source.Length)], keyStream, result.AsSpan(offset));
            keyStream.CopyTo(input, 0);
        }

        CryptographicOperations.ZeroMemory(keyStream);
        CryptographicOperations.ZeroMemory(input);
        return result;
    }

    /// <summary>Decrypts, or encrypts, in counter mode (section 6.5), the counter being the whole block, big-endian, and wrapping to zero.</summary>
    /// <param name="encryptBlock">The cipher's block encryption, which this mode decrypts with too.</param>
    /// <param name="initialCounter">The first counter block, as long as the cipher's block.</param>
    /// <param name="source">Any number of bytes.</param>
    /// <returns>The transformed bytes, as many as in <paramref name="source" />.</returns>
    public static byte[] ApplyCtr(BlockTransform encryptBlock, ReadOnlySpan<byte> initialCounter, ReadOnlySpan<byte> source)
    {
        byte[] result = new byte[source.Length];
        byte[] counter = initialCounter.ToArray();
        byte[] keyStream = new byte[counter.Length];
        for (int offset = 0; offset < source.Length; offset += counter.Length)
        {
            encryptBlock(counter, keyStream);
            ExclusiveOr(source[offset..Math.Min(offset + counter.Length, source.Length)], keyStream, result.AsSpan(offset));
            AesCtr.Increment(counter);
        }

        CryptographicOperations.ZeroMemory(keyStream);
        return result;
    }

    private static void ExclusiveOr(ReadOnlySpan<byte> source, ReadOnlySpan<byte> keyStream, Span<byte> destination)
    {
        for (int index = 0; index < source.Length; index++)
        {
            destination[index] = (byte)(source[index] ^ keyStream[index]);
        }
    }

    private static void RequireWholeBlocks(int length, int blockSize)
    {
        if (length % blockSize != 0)
        {
            throw new CryptographicException($"The ciphertext is {length} bytes, not a whole number of {blockSize}-byte blocks.");
        }
    }
}
