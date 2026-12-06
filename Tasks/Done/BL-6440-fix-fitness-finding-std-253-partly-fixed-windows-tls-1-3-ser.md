---
id: BL-6440
title: Fix fitness finding STD-253 (PARTLY FIXED): Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectionStream.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/Std192ClientCertificateRefusalTests.cs, Transfer/Networking/Curl.Networking.UnitTests/TlsAutoClientCertificateInsecureRefusalTextTests.cs, Transfer/Networking/Curl.Networking.UnitTests/TlsClientCertificateRequiredReceiveTextTests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6440 — Fix fitness finding STD-253 (PARTLY FIXED): Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl

## Goal

STD-253 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-253`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs each, two reviewers) · **Area:** HTTPS client-certificate refusal text, Windows build
- **Status:** the ghostunnel (Go TLS 1.3) cases of report 2026-12-04 now match curl 8.23.0 (a refusal with `--cacert`, and one through an HTTPS proxy with `--proxy-ssl-auto-client-cert`), and `--cacert` with no client certificate now prints `Recv failure: Connection was aborted` like curl. Two cases on an OpenSSL TLS 1.3 server still differ.
- **Server:** a Python `ssl` server on `127.0.0.1:P`:
  ```python
  import ssl, socket, threading
  ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
  ctx.minimum_version = ssl.TLSVersion.TLSv1_3
  ctx.verify_mode = ssl.CERT_REQUIRED
  ctx.load_verify_locations('root.pem')
  ctx.load_cert_chain('leaf.pem', 'leaf.key')
  s = socket.socket(); s.bind(('127.0.0.1', P)); s.listen(20)
  def h(c):
      try:
          t = ctx.wrap_socket(c, server_side=True); t.recv(1000)
          t.sendall(b'HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok')
      except Exception:
          pass
      c.close()
  while True:
      c, _ = s.accept(); threading.Thread(target=h, args=(c,), daemon=True).start()
  ```
  `leaf.pem` is issued by a self-signed `root.pem`, SAN `localhost, 127.0.0.1, ::1`, no CDP, no AIA. No certificate in the Windows user store is issued by `root.pem`.
- **Repro:**
  1. `curl-port -sS --ssl-no-revoke --cacert root.pem --ssl-auto-client-cert https://localhost:P/` (both curls send a certificate from the Windows store; the server rejects it with an `unknown_ca` alert after the handshake)
  2. `curl-port -sS --ssl-no-revoke -k https://localhost:P/`
- **Expected (`C:\Windows\System32\curl.exe` 8.23.0), both exit 56:**
  1. `curl: (56) Recv failure: Connection was aborted`
  2. `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`
- **Actual, both exit 56:**
  1. `curl: (56) schannel: failed to read data from server: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`
  2. `curl: (56) schannel: failed to read data from server: SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.`
- **Cause:** curl's text follows what the socket actually delivered (a decrypted alert, or WSAECONNABORTED). The port picks a fixed text from whether the peer was verified and whether a client certificate was presented (`SchannelRefusedCertificateReadFailure` / `SchannelNoCertificateReadFailure`, BL-6422).
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, the branch ending `presentedClientCertificate ? SchannelRefusedCertificateReadFailure : SchannelNoCertificateReadFailure` (around lines 172–184), and `SchannelHandBuiltAlertReadFailure`. Derive the text from the real read outcome.
- **Acceptance check:** repro 1 prints `curl: (56) Recv failure: Connection was aborted`; repro 2 prints the SEC_E_ILLEGAL_MESSAGE text above; both exit 56; the ghostunnel cases of report 2026-12-04 still print the SEC_E_ILLEGAL_MESSAGE text.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] repro 1 prints `curl: (56) Recv failure: Connection was aborted`; repro 2 prints the SEC_E_ILLEGAL_MESSAGE text above; both exit 56; the ghostunnel cases of report 2026-12-04 still print the SEC_E_ILLEGAL_MESSAGE text.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Earlier fixes: BL-6390 (700f8e3149, the read text follows a decrypted alert's status) and BL-6422 (under `-k`, a socket that ended after a client-certificate refusal printed a hard-coded SEC_E_UNTRUSTED_ROOT / SEC_E_CERT_UNKNOWN text, chosen by whether a client certificate was presented).
- Cause of what was left: when the server resets the socket right after its alert (Python `ssl` closes with the request unread), Windows discards the received alert if no read is waiting, and Curl had none waiting: the Schannel build holds the client's final flight until .NET's chain build is over, then reports, returns, writes the request and only then reads. curl 8.23.0 under `-k` is already reading, so it reads the alert and prints its status; verifying the server it is late too and prints the aborted receive. BL-6422's guessed status was right only for a Schannel server (bad_certificate / unknown_ca), wrong for an OpenSSL one (its alerts give SEC_E_ILLEGAL_MESSAGE).
- Fix: `ConnectionStream.StartReadAhead` reads the connection one read after another (to 64 KiB) and serves later reads from it; `SslStreamTlsProvider.ReadAheadForRefusalAlert` starts it right after the held flight is sent, only for the Schannel build, `-k`, TLS 1.3, a client-certificate request and a plain (non-tunnel) transport. The alert is then read and decrypted, and its real status is printed. The BL-6422 hard-coded texts are gone: a read that saw only the socket end after the refusal is `Recv failure: Connection was aborted`, verified or not. The STD-192 / BL-6213 / BL-6422 tests that pinned the guessed texts for a socket-only failure now pin the aborted text; decrypted-status tests pin the status texts.
- Measured on this machine (2026-12-06, System32 curl 8.23.0 Schannel vs the built Curl.Console, 3 runs each, 36 cases, 0 differences), Git's OpenSSL 3.5.9 PKI (self-signed root, leaf SAN localhost/127.0.0.1/::1, no CDP/AIA); four command lines: R1 `--cacert root.pem --ssl-auto-client-cert` (repro 1), R2 `-k` (repro 2), R3 `--cacert root.pem`, R4 `-k --ssl-auto-client-cert`, all with `-sS --ssl-no-revoke`:
  - OpenSSL server that resets after its alert (`openssl s_server -tls1_3 -Verify 1` behind a C# file-based relay that closes the client side with linger 0 when the server closes; stands in for the Python server): R1, R3 `curl: (56) Recv failure: Connection was aborted`; R2, R4 the SEC_E_ILLEGAL_MESSAGE text. Curl before the fix: R2 SEC_E_CERT_UNKNOWN, R4 SEC_E_UNTRUSTED_ROOT.
  - SslStream (Schannel) server that refuses and resets (BL-6422's case, C# file-based app): R1, R3 aborted; R2 SEC_E_CERT_UNKNOWN; R4 SEC_E_UNTRUSTED_ROOT; now from the decrypted alert, not a guess.
  - Graceful OpenSSL server (`openssl s_server -tls1_3 -Verify 1`, alert then FIN; stands in for ghostunnel's Go TLS 1.3 refusal): all four the SEC_E_ILLEGAL_MESSAGE text, unchanged.
  - Success path: `s_server -tls1_3 -verify 1 -WWW` serving 200,000 bytes, `-k` with and without `--ssl-auto-client-cert`: both curls exit 0 with the whole file.
- Not measured: the Python server itself and ghostunnel (no Python by rule, no Go here; stand-ins above); the HTTPS-proxy ghostunnel case (the read-ahead never runs inside a tunnel, and that case reads a graceful alert, unchanged); Linux and macOS (OpenSSL build; the read-ahead only runs for the Schannel build).
## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: e4e667c8 56ffd088 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. Under -k the refusal alert is read ahead of the reset; repro 1 aborted, repro 2 SEC_E_ILLEGAL_MESSAGE, 36/36 cases match curl 8.23.0
