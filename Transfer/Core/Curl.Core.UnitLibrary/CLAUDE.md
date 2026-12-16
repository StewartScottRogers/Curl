# Curl.Core.UnitLibrary

Transfer logic that is not tied to one protocol: URL parsing, scheme dispatch, redirects, resume,
retries, rate limiting, low-speed aborts (ADR-0106), IPFS gateway rewriting, and the alt-svc and
HSTS caches.

## Rules

- Never construct a `Socket`, `SslStream` or `HttpClient` here. Take `IConnection`
  so the tests in `Curl.Core.UnitTests` drive this code with no network.
- Dispatch through the `IProtocolHandler` instances given; never reference a protocol library.
- `FileSystem\PhysicalFileSystem` answers every failed open with a `FileAccessStatus`; only
  cancellation throws. Its disk tests use temporary files and run in the fast suite.
- The alt-svc and HSTS caches take time from the injected `TimeProvider` and touch no file.
- A log line carries target URLs without user information and a proxy by scheme, host and port.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
