# Curl.Cryptography.UnitLibrary

Hand-built cryptographic primitives the base class library lacks on at least one of Windows, Linux
and macOS (ADR-0118). One implementation, used on every platform. A primitive the BCL offers with
every parameter curl uses on all three platforms is taken from `System.Security.Cryptography`
instead and never rebuilt here. Namespace `Curl.Cryptography`.

## Rules

- **Base class library only.** No package, no project reference. Bytes in, bytes out:
  never open a socket or a file.
- **API shape (ADR-0118).** One public type per primitive, named as its specification
  names it; internals stay `internal`. Inputs are `ReadOnlySpan<byte>`, outputs go to a
  caller's `Span<byte>`, and no method allocates an array for its result. A caller
  mistake (a wrong length) throws `ArgumentException`; anything a peer can send (a bad
  tag, a bad signature, an invalid or low-order point, an all-zero shared secret) is a
  `false` from a `Try...` or `Verify` method, with the destination zeroed. Every
  operation that needs randomness has an overload taking the random bytes, so published
  vectors reproduce.
- **Constant time.** No branch, loop bound, array index or memory address depends on a
  secret: select and swap with masks (`ConstantTime`), fixed-width limbs, never `/`, `%`
  or `BigInteger` on a secret. Compare tags and MACs with
  `CryptographicOperations.FixedTimeEquals`. Each public type says in its XML docs
  whether it is constant-time. Camellia (ADR-0393), ARIA (ADR-0395), DES (ADR-0396),
  CAST-128 (ADR-0398), RC4 (ADR-0399), Blowfish (ADR-0400) and SM4 (ADR-1915) read their tables by masked
  scan and are.
- **Zeroing.** Every secret, `stackalloc` temporaries and intermediate key material
  included, is cleared with `CryptographicOperations.ZeroMemory` in a `finally` block or
  in `Dispose`. Keyed types copy the key in their constructor, implement `IDisposable`,
  and throw `ObjectDisposedException` after `Dispose`.
- **Pinned by published vectors.** Every primitive is tested in
  `Curl.Cryptography.UnitTests` against its specification's published test vectors,
  with the source cited beside each vector, plus negative cases (a flipped bit, an
  invalid point, a non-canonical encoding). Tests are platform-neutral; a vector that
  takes more than a second is `TestCategory=Integration`.
- **Optimized in every configuration (ADR-0426).** The project file sets
  `<Optimize>true</Optimize>`, so the masked table scans run at Release speed under the
  Debug tests; one bcrypt hash takes tens of milliseconds, not hundreds. Keep it.
- Same quality gates as every library: 100% line and branch coverage, cyclomatic
  complexity of at most 10, CRAP of at most 30.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
