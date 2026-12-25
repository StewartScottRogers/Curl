# Curl.Original.Protocol.Ssh.UnitLibrary

File transfer over SSH.

**URL schemes:** `scp`, `sftp`

## Rules

- Reference `Curl.Protocol.Abstractions.UnitLibrary` and the hand-built libraries ADR-0120 lists
  (today `Curl.Cryptography.UnitLibrary`). Referencing another protocol library is a build break,
  and `Curl.Protocol.Abstractions.UnitTests` fails if one appears.
- Never construct a `Socket`, `SslStream` or `HttpClient` here. Take `IConnection`, so the tests
  drive this code from a recorded byte stream with no network. The one exception is the local
  ssh-agent, behind `ISshAgentConnector` (ADR-0271) and `IPageantWindow` (ADR-0304), in methods
  excluded from coverage under ADR-0083.
- A new algorithm registers in `SshKeyExchangeMethods`, `SshSignatureVerifiers`,
  `SshPacketProtections` or `SshCompressionMethods`; `SshAlgorithmCatalogue.Implemented` offers
  it from then on.
- Failure messages and their libssh2 codes are measured from the reference builds (ADR-0122,
  ADR-0206, ADR-0212).

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
