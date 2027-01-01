# ADR-2042: The hand-built TLS client follows the TLS settings an administrator set in Windows

- Status: Accepted
- Date: 2026-12-29
- Task: BL-7590
- Decided by Claude under Stewart's delegation.

## Context

`SslStream` and curl's Schannel build run on Windows' own TLS, Schannel, so a TLS version, cipher suite or curve an administrator
turned off in Windows is never used. The hand-built client, which the Schannel build uses for `--cacert`, `--ciphers`, `--tls-max 1.1`
and other options, and with ADR-2034 for a client certificate from a file, did not read those settings.

What Schannel honours for a client:

| Setting | Where in `HKEY_LOCAL_MACHINE` | Source |
|---|---|---|
| Versions: `Enabled`, `DisabledByDefault` | `SYSTEM\CurrentControlSet\Control\SecurityProviders\SCHANNEL\Protocols\TLS 1.x\Client` | [TLS registry settings](https://learn.microsoft.com/en-us/windows-server/security/tls/tls-registry-settings) for `Enabled`; that page no longer names `DisabledByDefault` |
| Lowest version, by MDM | `SOFTWARE\Microsoft\PolicyManager\current\device\Cryptography`, `OverrideMinimumEnabledTLSVersionClient` | [Policy CSP](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-cryptography), which gives neither the key nor the form of the value; the key follows from where Windows defines the policy |
| Cipher suites | group policy: `SOFTWARE\Policies\Microsoft\Cryptography\Configuration\SSL\00010002`, `Functions`; MDM: `SYSTEM\CurrentControlSet\Control\Cryptography\MDMPolicies\SSL`, `CipherSuites`; else `SYSTEM\CurrentControlSet\Control\Cryptography\Configuration\Local\SSL\00010002`, `Functions` | [Manage TLS](https://learn.microsoft.com/en-us/windows-server/security/tls/manage-tls), Windows' own `CipherSuiteOrder.admx` and its MDM policy definitions |
| Curves and other groups | the same group policy and local keys, `EccCurves` | the same, and [supported groups](https://learn.microsoft.com/en-us/windows/win32/secauthn/tls-supported-groups-in-windows-11-24h2-and-later) |
| Signature algorithms | `...\Local\SSL\00010003`, `Functions` | the key's own name in Windows, `NCRYPT_SCHANNEL_SIGNATURE_INTERFACE` |
| Single algorithms: `Enabled` 0 | `SCHANNEL\Ciphers`, `Hashes`, `KeyExchangeAlgorithms` | an older Microsoft article (KB 245030); its address now leads to the first page above, which says to use the suite list instead |
| Shortest RSA key of an RSA key exchange | `SCHANNEL\KeyExchangeAlgorithms\PKCS`, `ClientMinKeyBitLength`, 2048 when not set | TLS registry settings |
| FIPS mode, which leaves out curve25519 and ML-KEM | `SYSTEM\CurrentControlSet\Control\Lsa\FipsAlgorithmPolicy`, `Enabled` or `MDMEnabled` | supported groups |

curl gives Schannel its version range as versions to leave out (`SCH_CREDENTIALS.grbitDisabledProtocols`), which can only take
versions away from what the system allows; with `--ciphers` it uses the older `SCHANNEL_CRED` (`lib/vtls/schannel.c`).

Measured on Windows 11 build 26300 by asking Schannel, inside one process, for a credential restricted by the caller, with no
setting of the computer changed: with every version left out, `AcquireCredentialsHandle` returns `SEC_E_ALGORITHM_MISMATCH`; with a
version left but no key exchange for it, the first `InitializeSecurityContext` does.

Measured on GitHub's Windows Server 2025 machine, which has a group policy of its own: it lists 10 suites (no RSA key exchange, no
CBC suite with SHA-1) and the groups `NistP384,NistP256`, and `Enabled` is 0 for TLS 1.0 and 1.1. `SslStream` offers the listed suites and
groups there, the groups in the policy's order, and not curve25519, which the local list still has. So a group policy list replaces the
local one. The other settings were not measured in force, because that needs a change to a computer.

## Decision

1. `WindowsTlsPolicy` reads all of the settings above through `IWindowsTlsSettingsReader`, read-only and once per process.
   The public constructors of both TLS providers take it for the Schannel build; the OpenSSL build does not read it.
   An engine that a test harness gives servers in memory (`EngineDialing`) does not follow it, so a test does not depend on the computer;
   no production engine has one.
2. `WindowsTlsOffer` narrows the ClientHello: the suites curl was measured to offer that Windows also lists, in Windows' order;
   the groups and signature algorithms Windows lists that the client has; the versions that are left. The handshakes already
   refuse a server that picks anything that was not offered.
3. Where the documentation leaves a doubt, the strict side is taken:
   - a value that exists but cannot be read, or has an unexpected type, allows nothing of its kind; one that cannot be read is named with the reason in Curl's own diagnostic log, at `warning` as `tls`, by each handshake of the hand-built client, and never under `-v` (BL-7618);
   - `DisabledByDefault` turns a version off, also with `--ciphers`, where curl's older credential may still ask for it;
   - an MDM lowest version whose value holds no version number leaves TLS 1.3 alone;
   - a version below a gap is not offered: with TLS 1.2 off, `--tlsv1.0` offers TLS 1.3 only;
   - a changed list counts at once, where Schannel takes it at the next restart.
4. A key or value that does not exist is no restriction, as in Windows. A policy whose list is empty counts as not configured.
5. When nothing is left to offer, the transfer ends with exit 35 before a byte is sent, with the two texts curl gives for the
   statuses measured above.
6. A server whose RSA key is too short for an RSA key exchange is refused during the handshake with exit 35. curl's text for that
   was not measured.

## Consequences

- With the settings Windows has by default the ClientHello is the same as before.
- A suite an administrator adds that curl was not measured to offer, such as a DHE suite, is not offered by the hand-built client.
  `SslStream` would offer it.
- Not followed, because they turn no version, suite or curve off: `ClientCacheTime`, `MessageLimitClient` and the
  Diffie-Hellman minimum (no DHE suite is offered).
- HTTP/3 does not follow Windows' settings, as before: it matches curl's LibreSSL build, which does not run on Schannel.
- The Integration test compares the ClientHello with the one `SslStream` sends on the same computer.
