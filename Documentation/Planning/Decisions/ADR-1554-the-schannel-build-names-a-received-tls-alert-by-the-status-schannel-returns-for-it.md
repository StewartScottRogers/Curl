# ADR-1554: The Schannel build names a received TLS alert by the status Schannel returns for it

- Status: Accepted
- Date: 2026-12-07
- Task: BL-6485
- Decided by Claude under Stewart's delegation.
- Extends ADR-0140 and ADR-0987, which pinned only the `handshake_failure` and `protocol_version` alerts of the hand-built route.

## Context

With `--cacert` or `--proxy-cacert` on the Schannel build the hand-built TLS client runs the handshake, and every
alert the server sent was printed as `SEC_E_ILLEGAL_MESSAGE`, exit 35. The fitness review of 2026-12-07 (STD-331)
found that curl 8.23.0 names a status per alert, exits 60 for `unknown_ca`, and reports a reply that is no TLS record
as `SEC_E_INVALID_TOKEN`.

Measured 2026-12-07 with `C:\Windows\System32\curl.exe` 8.23.0, direct and through `-x https://` with
`--proxy-cacert`, against a loopback server that read the ClientHello, sent one record and closed. Fatal alerts
(level 2): 20 and 30 `SEC_E_MESSAGE_ALTERED`; 21 and 51 `SEC_E_DECRYPT_FAILURE`; 42, 43 and 46 `SEC_E_CERT_UNKNOWN`;
44 `CRYPT_E_REVOKED`; 45 `SEC_E_CERT_EXPIRED`; 48 `SEC_E_UNTRUSTED_ROOT` (exit 60); 49 `SEC_E_LOGON_DENIED`;
70 `SEC_E_UNSUPPORTED_FUNCTION`; 71 `SEC_E_ALGORITHM_MISMATCH`; 80 `SEC_E_INTERNAL_ERROR`; 120 an unnamed
`0x80090367`; every other alert measured (0, 10, 22, 40, 41, 47, 50, 60, 86, 90, 100, 109 to 111, 113 to 117, 121, 255)
`SEC_E_ILLEGAL_MESSAGE`. A warning (level 1) `close_notify` is `SEC_I_CONTEXT_EXPIRED`; any other warning is
`schannel: failed to receive handshake, SSL/TLS connection failed`. An HTTP reply, 64 zero bytes and an SSLv2 record are
`SEC_E_INVALID_TOKEN`. Direct and proxy runs printed the same lines. Codes are printed in lower-case hex.

## Decision

`Curl.Tls` keeps what the Schannel text needs: `TlsHandshakeFailure.ServerAlertWasWarning` (the alert's level) and
`ReceivedMalformedRecord` (a record whose content type is not 20 to 23 or whose major version is not 3, checked in both
record layers before the length is read). `SchannelReceivedAlertStatuses` is the alert-to-line table, and
`TlsFailureMessages.SchannelHandBuiltHandshakeFailure` consults it; `SchannelHandBuiltHandshakeExitCode` gives 60 when the
line is `SEC_E_UNTRUSTED_ROOT`. A range with a TLS 1.0 or 1.1 ceiling keeps ADR-0987's lines, which were measured for it.

## Consequences

Every row above prints as curl 8.23.0 does, on both routes. `FitnessStd331Tests` pins the table, the exit codes and the
provider's answers; `Tls12ClientConnectionTests` and `Tls13ClientConnectionTests` pin the two flags. Not measured: the alerts
under a TLS 1.0 or 1.1 ceiling, and alert 112 as a fatal. A server's `ech_required` alert with no ECH configured still ends
in a null reference in `HandBuiltTlsProvider.ReportEchRejection` (not part of STD-331; BL-6537).
